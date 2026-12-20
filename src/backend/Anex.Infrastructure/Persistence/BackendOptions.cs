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

using Anex.Application.Common;
using Anex.Application.Gateway;
using Anex.Application.Iam;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Anex.Infrastructure.Persistence;

public sealed class TokenPolicyOptions(IConfiguration configuration) : ITokenPolicy
{
    public TimeSpan AccessTokenLifetime => TimeSpan.FromMinutes(Math.Clamp(configuration.GetValue("Auth:AccessTokenMinutes", 15), 1, 60));
    public TimeSpan RefreshTokenLifetime => TimeSpan.FromHours(Math.Clamp(configuration.GetValue("Auth:RefreshTokenHours", 8), 1, 720));
}

public sealed class AuthConfiguration(IConfiguration configuration) : IAuthConfiguration
{
    public bool DevelopmentIdentitiesEnabled => configuration.GetValue("Auth:DevelopmentIdentitiesEnabled", false);
    public string DevelopmentSubject => configuration["Auth:DevelopmentSubject"] ?? "dev-platform-admin";
    public string Issuer => configuration["Auth:Issuer"] ?? "http://127.0.0.1:5080";
    public IReadOnlyCollection<string> AllowedRedirectUris => configuration.GetSection("Auth:AllowedRedirectUris").Get<string[]>() ?? [];
}

public sealed class ProviderDatabaseStatus(IDatabaseProvider provider) : IDatabaseStatus
{
    public string ProviderName => provider.Name;
}

public sealed class DatabaseHealthCheck(AnexDbContext context) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext healthContext,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await context.Database.CanConnectAsync(cancellationToken);
            return canConnect ? HealthCheckResult.Healthy("Database is reachable.") : HealthCheckResult.Unhealthy("Database is unavailable.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("Database health check failed.", exception);
        }
    }
}

public sealed class ReliabilityOptions(IConfiguration configuration) : IModelReliabilityPolicy
{
    public int MaxRetries => Math.Clamp(configuration.GetValue("Models:MaxRetries", 2), 0, 5);
    public int MaxConcurrentRequests => Math.Clamp(configuration.GetValue("Models:MaxConcurrentRequests", 10), 1, 1000);
    public TimeSpan TotalTimeout => TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Models:DefaultTimeoutSeconds", 120), 1, 3600));
}
