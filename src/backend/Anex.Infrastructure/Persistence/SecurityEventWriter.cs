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
using Anex.Application.Security;
using Anex.Domain;
using Anex.Domain.Security;

namespace Anex.Infrastructure.Persistence;

public sealed class SecurityEventWriter(IUnitOfWork unitOfWork, IApplicationClock clock) : ISecurityEventWriter
{
    public async Task<Guid> RecordAsync(string eventType, SecurityRisk risk, Guid? employeeId, Guid? workloadIdentityId,
        Guid organizationId, string traceId, string? policyId = null, string? metadataHash = null,
        string? contextReference = null, DateTimeOffset? retainUntil = null, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var policy = unitOfWork.Repository<SecurityPolicy>().Query()
            .Where(candidate => candidate.Enabled && (candidate.OrganizationId == organizationId || candidate.OrganizationId == null))
            .OrderByDescending(candidate => candidate.OrganizationId == organizationId).FirstOrDefault();
        var effectiveRetention = policy is null ? now.AddDays(30) :
            policy.ZeroDataRetention ? now.AddDays(Math.Max(1, policy.AuditRetentionDays)) : policy.ContextExpiry(now) ?? now.AddDays(30);
        if (retainUntil is { } explicitRetention && explicitRetention < effectiveRetention)
        {
            effectiveRetention = explicitRetention;
        }

        var securityEvent = new SecurityEvent(Guid.NewGuid(), eventType, risk, employeeId, workloadIdentityId,
            organizationId, traceId, now);
        securityEvent.SetContext(contextReference, metadataHash, effectiveRetention);
        if (policyId is not null)
        {
            securityEvent.SetPolicy(policyId);
        }

        await unitOfWork.Repository<SecurityEvent>().AddAsync(securityEvent, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return securityEvent.Id;
    }
}
