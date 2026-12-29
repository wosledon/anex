// Copyright (c) 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified to stop automatic models.dev catalog sync (2026-12-23).
// Modified to add scoped API key authentication (2026-12-23).
// Modified to register the external identity provider client (2026-12-24).
// Modified to partition authentication and model rate limits by caller (2026-12-29).

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Threading.RateLimiting;
using Anex.Application.Common;
using Anex.Application.Iam;
using Anex.Contracts.Common;
using Anex.Core.Primitives;
using Anex.Gateway.Auth;
using Anex.Gateway.Extensions;
using Anex.Gateway.Filters;
using Anex.Gateway.Hubs;
using Anex.Gateway.Middleware;
using Anex.Gateway.OpenApi;
using Anex.Gateway.Options;
using Anex.Infrastructure;
using Anex.Infrastructure.Jobs;
using Anex.Infrastructure.Persistence;
using Anex.Protocol.Http;
using Hangfire;
using Hangfire.Dashboard;
using Hangfire.PostgreSql;
using Hangfire.SQLite;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using OpenIddict.Server;
using OpenIddict.Validation;
using OpenIddict.Validation.AspNetCore;
using Serilog;
using ApplicationException = Anex.Application.Common.ApplicationException;
using DataProtectionOptions = Anex.Gateway.Options.DataProtectionOptions;
using SharedProblemDetails = Anex.Contracts.Common.ProblemDetails;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables();
builder.WebHost.ConfigureKestrel(options => options.ConfigureHttpsDefaults(https =>
{
    var mode = builder.Configuration["Auth:ClientCertificateMode"];
    if (Enum.TryParse<Microsoft.AspNetCore.Server.Kestrel.Https.ClientCertificateMode>(mode, true, out var certificateMode))
    {
        https.ClientCertificateMode = certificateMode;
    }
}));
builder.Host.UseSerilog((context, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.With<LogRedactionEnricher>()
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services.AddAnexInfrastructure(builder.Configuration);
builder.Services.AddAnexObservability(builder.Configuration);
builder.Services.AddSingleton<IClock, Anex.Core.Primitives.SystemClock>();
builder.Services.AddSingleton<IApplicationClock, SystemApplicationClock>();
builder.Services.AddScoped<IPermissionContextAccessor, PermissionContextAccessor>();
builder.Services.AddSingleton<ITraceContextAccessor, HttpTraceContextAccessor>();
builder.Services.AddScoped<IEmployeeTokenIssuer, EmployeeTokenIssuer>();
builder.Services.AddScoped<IWorkloadTokenIssuer, WorkloadTokenIssuer>();
builder.Services.AddScoped<IExternalIdentityClient, OidcClient>();
builder.Services.AddScoped<IWorkloadAuthenticator, ClientCertificateWorkloadAuthenticator>();
builder.Services.AddScoped<IRealtimePublisher, SignalRRealtimePublisher>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient("oidc", client => client.Timeout = TimeSpan.FromSeconds(30));

var issuer = builder.Configuration["Auth:Issuer"] ?? "http://127.0.0.1:5080";
builder.Services.AddOpenIddict()
    .AddServer(options =>
    {
        options.SetIssuer(new Uri(issuer));
        options.AllowAuthorizationCodeFlow();
        options.AllowDeviceAuthorizationFlow();
        options.RequireProofKeyForCodeExchange();
        options.RegisterScopes("openid", "profile", "email", "offline_access", "model:invoke", "workspace:report",
            "telemetry:write", "tool:report", "mcp:report");
        options.SetAuthorizationEndpointUris("/oauth/authorize");
        options.SetTokenEndpointUris("/oauth/token");
        options.SetDeviceAuthorizationEndpointUris("/oauth/device_authorization");
        options.SetEndUserVerificationEndpointUris("/oauth/device");
        options.SetUserInfoEndpointUris("/oauth/userinfo");
        options.SetRevocationEndpointUris("/oauth/revoke");
        options.DisableAccessTokenEncryption();
        var certificatePath = builder.Configuration["Auth:SigningCertificatePath"];
        if (!string.IsNullOrWhiteSpace(certificatePath))
        {
            options.AddSigningCertificate(X509CertificateLoader.LoadPkcs12FromFile(certificatePath,
                builder.Configuration["Auth:SigningCertificatePassword"]));
        }
        else
        {
            options.AddEphemeralSigningKey();
        }

        options.AddEphemeralEncryptionKey();
    });

JsonWebTokenHandler.DefaultInboundClaimTypeMap.Clear();
builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = "AnexAuth";
        options.DefaultAuthenticateScheme = "AnexAuth";
        options.DefaultChallengeScheme = "AnexAuth";
    })
    .AddPolicyScheme("AnexAuth", "AnexAuth", options =>
    {
        options.ForwardDefaultSelector = context => ApiKeyCredentials.IsApiKeyRequest(context.Request)
            ? ApiKeyAuthenticationHandler.SchemeName
            : JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.RequireHttpsMetadata = false;
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.HttpContext.Request.Path.StartsWithSegments("/api/v1/realtime"))
                {
                    var accessToken = context.HttpContext.Request.Cookies["anex_access"];
                    if (!string.IsNullOrWhiteSpace(accessToken))
                    {
                        context.Token = accessToken;
                    }
                }

                return Task.CompletedTask;
            }
        };
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = "anex-api",
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = "role",
            NameClaimType = "sub"
        };
    })
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptionsMonitor<OpenIddictServerOptions>>((options, server) =>
    {
        options.TokenValidationParameters.IssuerSigningKeys = server.CurrentValue.SigningCredentials.Select(c => c.Key);
    });
builder.Services.AddAuthorization();

var dataProtectionOptions = builder.Configuration.GetSection("Security").Get<DataProtectionOptions>() ?? new DataProtectionOptions();
builder.Services.AddDataProtection()
    .SetApplicationName("Anex")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.GetFullPath(dataProtectionOptions.DataProtectionKeysDirectory)));

var cors = builder.Configuration.GetSection("Cors").Get<CorsOptions>() ?? new CorsOptions { AllowedOrigins = ["http://127.0.0.1:5173"] };
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(cors.AllowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        var httpContext = context.HttpContext;
        var traceId = HttpTraceHeaders.ReadOrCreate(httpContext);
        httpContext.Response.ContentType = "application/problem+json";
        var problem = SharedProblemDetails.Create(429, "Too many requests",
            "https://anex.example/problems/rate-limit-exceeded", traceId,
            "The request rate limit was exceeded.", httpContext.Request.Path, "rate_limit_exceeded");
        await httpContext.Response.WriteAsync(JsonSerializer.Serialize(problem, ContractJson.DefaultOptions), cancellationToken);
    };
    options.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            $"{context.Connection.RemoteIpAddress}:{context.Request.Path}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    options.AddPolicy("model", context =>
    {
        var identity = context.User.FindFirst("workload_id")?.Value ?? context.User.FindFirst("sub")?.Value;
        var partitionKey = string.IsNullOrWhiteSpace(identity)
            ? $"ip:{context.Connection.RemoteIpAddress}"
            : $"identity:{identity}";
        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 120,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
});
builder.Services.AddControllers(options =>
{
    options.Filters.Add<DeniedResultAuditFilter>();
    options.Filters.Add<PaginationValidationFilter>();
})
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = ContractJson.DefaultOptions.PropertyNamingPolicy;
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        options.JsonSerializerOptions.DefaultIgnoreCondition = ContractJson.DefaultOptions.DefaultIgnoreCondition;
        foreach (var converter in ContractJson.DefaultOptions.Converters)
        {
            options.JsonSerializerOptions.Converters.Add(converter);
        }
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var traceId = HttpTraceHeaders.ReadOrCreate(context.HttpContext);
            var errors = context.ModelState.Where(entry => entry.Value?.Errors.Count > 0)
                .ToDictionary(entry => entry.Key, entry => entry.Value!.Errors.Select(error => error.ErrorMessage).ToArray());
            var result = new ObjectResult(SharedProblemDetails.Create(400, "Validation failed",
                "https://anex.example/problems/validation-error", traceId,
                "One or more fields are invalid.", context.HttpContext.Request.Path, "validation_error", errors))
            {
                StatusCode = StatusCodes.Status400BadRequest
            };
            result.ContentTypes.Add("application/problem+json");
            return result;
        };
    });
builder.Services.AddSignalR().AddJsonProtocol(options =>
{
    options.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.PayloadSerializerOptions.PropertyNameCaseInsensitive = true;
    foreach (var converter in ContractJson.DefaultOptions.Converters)
    {
        options.PayloadSerializerOptions.Converters.Add(converter);
    }
});
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<ContractSchemaTransformer>();
builder.Services.AddOpenApi("v1", options => options.AddDocumentTransformer<ContractSchemaTransformer>());
builder.Services.AddSwaggerGen();
builder.Services.AddHangfire(configuration => configuration
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings());
var databaseProvider = builder.Configuration["Database:Provider"] ?? "Sqlite";
SqliteConnection? hangfireConnection = null;
if (databaseProvider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
{
    builder.Configuration["ConnectionStrings:AnexHangfire"] = builder.Configuration["Database:ConnectionString"];
    GlobalConfiguration.Configuration.UsePostgreSqlStorage(options =>
        options.UseNpgsqlConnection(builder.Configuration["Database:ConnectionString"]));
}
else
{
    var sqliteBuilder = new SqliteConnectionStringBuilder(builder.Configuration["Database:ConnectionString"]);
    if (!string.IsNullOrWhiteSpace(sqliteBuilder.DataSource) && sqliteBuilder.DataSource != ":memory:" &&
        sqliteBuilder.Mode != SqliteOpenMode.Memory && !sqliteBuilder.DataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
    {
        sqliteBuilder.DataSource = Path.GetFullPath(sqliteBuilder.DataSource);
        Directory.CreateDirectory(Path.GetDirectoryName(sqliteBuilder.DataSource)!);
    }

    builder.Configuration["Database:ConnectionString"] = sqliteBuilder.ToString();
    builder.Configuration["ConnectionStrings:AnexHangfire"] = sqliteBuilder.ToString();
    hangfireConnection = new SqliteConnection(sqliteBuilder.ToString());
    hangfireConnection.Open();
    GlobalConfiguration.Configuration.UseStorage(new SQLiteStorage(hangfireConnection));
}
builder.Services.AddHangfireServer(options =>
{
    options.WorkerCount = 5;
    options.Queues = ["default", "critical"];
    options.ShutdownTimeout = TimeSpan.FromSeconds(30);
});
builder.Services.Configure<KestrelServerOptions>(options => options.Limits.MaxRequestBodySize = 20 * 1024 * 1024);
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = 20 * 1024 * 1024);

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
}

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});
app.UseMiddleware<RequestTraceMiddleware>();
app.UseMiddleware<RequestMetricsMiddleware>();
app.UseExceptionHandler(errorApp => errorApp.Run(context =>
    ErrorHandling.WriteAsync(context, context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error
        ?? new InvalidOperationException("Unknown request failure."),
        context.RequestServices.GetRequiredService<ILogger<Program>>())));
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseResponseCompression();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseMiddleware<IdentityLogScopeMiddleware>();
app.UseMiddleware<AdminAccessMiddleware>();
app.UseMiddleware<NetworkAccessMiddleware>();
app.UseMiddleware<SessionValidationMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapFallback(context =>
{
    var path = context.Request.Path.Value ?? string.Empty;
    if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/v1/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/oauth/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/health", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/openapi", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/.well-known", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/hangfire", StringComparison.OrdinalIgnoreCase) ||
        (context.Request.Method != HttpMethods.Get && context.Request.Method != HttpMethods.Head))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }

    if (!app.Environment.WebRootFileProvider.GetFileInfo("index.html").Exists)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }

    return context.Response.SendFileAsync("index.html");
});
app.MapHub<RealtimeHub>("/api/v1/realtime/dashboard");
app.MapHub<RealtimeHub>("/api/v1/realtime/alerts");
app.MapHub<RealtimeHub>("/api/v1/realtime/routing");
app.MapHub<RealtimeHub>("/api/v1/realtime/usage");
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false, ResponseWriter = HealthResponseWriter.WriteAsync });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync });
app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync });
app.MapOpenApi();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Anex API v1"));
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new PlatformAdminDashboardAuthorizationFilter()]
});
RecurringJob.AddOrUpdate<IOutboxDispatcher>("anex-outbox", job => job.ExecuteAsync(), Cron.Minutely);
RecurringJob.AddOrUpdate<IOrganizationSyncSchedulerJob>("anex-organization-sync", job => job.ExecuteAsync(), Cron.Daily);
RecurringJob.AddOrUpdate<ICostCalibrationJob>("anex-cost-calibration", job => job.ExecuteAsync(), Cron.Hourly);
RecurringJob.AddOrUpdate<IQuotaRefreshJob>("anex-quota-refresh", job => job.ExecuteAsync(), Cron.Daily);
RecurringJob.RemoveIfExists("anex-models-dev-sync");
RecurringJob.AddOrUpdate<IHealthCheckJob>("anex-health-checks", job => job.ExecuteAsync(), "*/5 * * * *");
RecurringJob.AddOrUpdate<IRetentionCleanupJob>("anex-retention", job => job.ExecuteAsync(), Cron.Daily);
RecurringJob.AddOrUpdate<IAlertEscalationJob>("anex-alert-escalation", job => job.ExecuteAsync(), Cron.Minutely);
RecurringJob.AddOrUpdate<IAuditArchiveJob>("anex-audit-archive", job => job.ExecuteAsync(), Cron.Daily);
try
{
    await app.RunAsync();
}
finally
{
    hangfireConnection?.Dispose();
}

public partial class Program;

public sealed class PlatformAdminDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext dashboardContext)
    {
        var user = dashboardContext.GetHttpContext().User;
        return user.Identity?.IsAuthenticated == true &&
            (user.IsInRole("PlatformAdmin") || user.HasClaim("permission", Anex.Domain.Permissions.PlatformAdmin));
    }
}
