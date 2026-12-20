// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// http://www.apache.org/licenses/LICENSE-2.0
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Globalization;
using System.Text.RegularExpressions;

namespace Anex.Client.Core.Security;

public static class LogRedactor
{
    private static readonly Regex BearerToken = new(
        @"(?i)\bBearer\s+[A-Za-z0-9._~+/=-]+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex Jwt = new(
        @"(?i)\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex SensitiveAssignment = new(
        @"(?i)(""?(?:access_token|refresh_token|id_token|authorization|api[_-]?key|client_secret|password|code_verifier)""?\s*[:=]\s*""?)([^""\s,;}&]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Redact(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var redacted = BearerToken.Replace(value, "Bearer [redacted]");
        redacted = Jwt.Replace(redacted, "[redacted-jwt]");
        redacted = SensitiveAssignment.Replace(redacted, match =>
            string.Create(CultureInfo.InvariantCulture, $"{match.Groups[1].Value}[redacted]"));
        return redacted;
    }
}
