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

namespace Anex.Client.Core.Authentication;

public sealed record ClientTokenStatus
{
    public bool IsAuthenticated { get; init; }

    public bool IsAccessTokenValid { get; init; }

    public string? EmployeeId { get; init; }

    public string? OrganizationId { get; init; }

    public string? DeviceId { get; init; }

    public string? SessionId { get; init; }

    public string? Scope { get; init; }

    public DateTimeOffset? AccessTokenExpiresAt { get; init; }

    public DateTimeOffset? RefreshTokenExpiresAt { get; init; }

    public DateTimeOffset? LastRefreshedAt { get; init; }

    public bool ReplayDetected { get; init; }
}
