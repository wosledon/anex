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

using Anex.Gateway.Middleware;
using Anex.Gateway.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Extensions;

public static class ObservabilityExtensions
{
    public static IServiceCollection AddAnexObservability(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ObservabilityOptions>(configuration.GetSection("Observability"));
        services.Configure<CorsOptions>(configuration.GetSection("Cors"));
        services.Configure<DataProtectionOptions>(configuration.GetSection("Security"));
        services.Configure<AuthHostOptions>(configuration.GetSection("Auth"));
        services.AddOptions<ObservabilityOptions>().Validate(o => !o.Enabled || !string.IsNullOrWhiteSpace(o.OtlpEndpoint),
            "Observability:OtlpEndpoint is required when Observability:Enabled=true.").ValidateOnStart();
        services.AddOptions<CorsOptions>().Validate(o => o.AllowedOrigins.Length > 0, "At least one CORS origin is required.").ValidateOnStart();
        services.AddOptions<AuthHostOptions>().Validate(o => Uri.TryCreate(o.Issuer, UriKind.Absolute, out _), "Auth:Issuer must be an absolute URI.").ValidateOnStart();
        services.AddSingleton<GatewayMetrics>();

        var options = configuration.GetSection("Observability").Get<ObservabilityOptions>() ?? new ObservabilityOptions();
        if (!options.Enabled)
        {
            return services;
        }

        var endpoint = new Uri(options.OtlpEndpoint!);
        services.AddSingleton(Sdk.CreateTracerProviderBuilder()
            .AddSource("Anex.Gateway", "Anex.Application")
            .AddOtlpExporter(exporter => exporter.Endpoint = endpoint)
            .Build());
        services.AddSingleton(Sdk.CreateMeterProviderBuilder()
            .AddMeter(GatewayMetrics.MeterName)
            .AddOtlpExporter(exporter => exporter.Endpoint = endpoint)
            .Build());
        services.AddLogging(logging => logging.AddOpenTelemetry(logOptions =>
        {
            logOptions.IncludeFormattedMessage = false;
            logOptions.IncludeScopes = true;
            logOptions.AddOtlpExporter(exporter => exporter.Endpoint = endpoint);
        }));
        return services;
    }
}
