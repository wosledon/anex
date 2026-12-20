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

using System.ComponentModel.DataAnnotations;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Options;

public sealed class ObservabilityOptions
{
    public bool Enabled { get; set; }
    public string? OtlpEndpoint { get; set; }
}

public sealed class CorsOptions
{
    [Required]
    public string[] AllowedOrigins { get; set; } = [];
}

public sealed class DataProtectionOptions
{
    [Required]
    public string DataProtectionKeysDirectory { get; set; } = "./keys";
}

public sealed class AuthHostOptions
{
    [Required]
    public string Issuer { get; set; } = "http://127.0.0.1:5080";
    public string? Authority { get; set; }
    public string ClientId { get; set; } = "anex-employee";
    public string? SigningCertificatePath { get; set; }
    public string? SigningCertificatePassword { get; set; }
}
