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

using Serilog.Core;
using Serilog.Events;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Middleware;

public sealed class LogRedactionEnricher : ILogEventEnricher
{
    private static readonly string[] SensitiveNames =
    [
        "authorization", "token", "accesstoken", "refreshtoken", "password", "secret", "credential",
        "apikey", "api_key", "rawprompt", "rawresponse", "prompt", "response", "requestbody", "responsebody"
    ];

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        foreach (var property in logEvent.Properties.ToArray())
        {
            if (!IsSensitive(property.Key))
            {
                continue;
            }

            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(property.Key, "[REDACTED]"));
        }
    }

    private static bool IsSensitive(string name)
    {
        var normalized = name.Replace("_", string.Empty).Replace("-", string.Empty).ToLowerInvariant();
        return SensitiveNames.Any(sensitive => normalized.Contains(sensitive.Replace("_", string.Empty), StringComparison.Ordinal));
    }
}
