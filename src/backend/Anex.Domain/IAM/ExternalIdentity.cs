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

namespace Anex.Domain.Iam;

public sealed class ExternalIdentity : AggregateRoot
{
    public ExternalIdentity(Guid id, Guid userId, string providerId, string subject, string? tenantId)
        : base(id)
    {
        UserId = userId;
        ProviderId = Require(providerId, nameof(providerId));
        Subject = Require(subject, nameof(subject));
        TenantId = NormalizeTenantId(tenantId);
        CreatedAt = DateTimeOffset.UtcNow;
    }

    private ExternalIdentity() : base(Guid.NewGuid()) { }

    public Guid UserId { get; private set; }
    public string ProviderId { get; private set; } = string.Empty;
    public string Subject { get; private set; } = string.Empty;
    public string TenantId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
    public User? User { get; private set; }

    private static string Require(string value, string parameter) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("An external identity value is required.", parameter) : value.Trim();

    private static string NormalizeTenantId(string? value) => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
}

public sealed class LocalPasswordCredential : AggregateRoot
{
    public LocalPasswordCredential(Guid id, Guid userId, string normalizedUsername, string passwordHash,
        string salt, int iterations)
        : base(id)
    {
        UserId = userId;
        NormalizedUsername = Require(normalizedUsername, nameof(normalizedUsername));
        PasswordHash = Require(passwordHash, nameof(passwordHash));
        Salt = Require(salt, nameof(salt));
        Iterations = iterations > 0 ? iterations : throw new ArgumentOutOfRangeException(nameof(iterations));
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private LocalPasswordCredential() : base(Guid.NewGuid()) { }

    public Guid UserId { get; private set; }
    public string NormalizedUsername { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string Salt { get; private set; } = string.Empty;
    public int Iterations { get; private set; }
    public int FailedAttempts { get; private set; }
    public DateTimeOffset? LockedUntil { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public User? User { get; private set; }

    public bool IsLocked(DateTimeOffset now) => LockedUntil is not null && LockedUntil > now;

    public void RecordFailure(DateTimeOffset now)
    {
        FailedAttempts++;
        if (FailedAttempts >= 5)
        {
            LockedUntil = now.AddMinutes(15);
            FailedAttempts = 0;
        }
    }

    public void ResetFailures(DateTimeOffset now)
    {
        FailedAttempts = 0;
        LockedUntil = null;
        UpdatedAt = now;
    }

    public void ChangePassword(string normalizedUsername, string passwordHash, string salt, int iterations,
        DateTimeOffset now)
    {
        NormalizedUsername = Require(normalizedUsername, nameof(normalizedUsername));
        PasswordHash = Require(passwordHash, nameof(passwordHash));
        Salt = Require(salt, nameof(salt));
        Iterations = iterations > 0 ? iterations : throw new ArgumentOutOfRangeException(nameof(iterations));
        ResetFailures(now);
    }

    private static string Require(string value, string parameter) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("A credential value is required.", parameter) : value.Trim();
}
