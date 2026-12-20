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

using System.Text.Json;
using Anex.Application.Common;
using Anex.Domain;
using Anex.Domain.Configuration;
using Anex.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace Anex.Infrastructure.Persistence;

public sealed class AuditWriter(AnexDbContext context, IPermissionContextAccessor permissions, ITraceContextAccessor traceContext,
    IApplicationClock clock) : IAuditWriter
{
    private static readonly SemaphoreSlim Sync = new(1, 1);

    public async Task WriteAsync(string action, string resourceType, string resourceId, string result,
        string traceId, string metadataJson = "{}", string category = "Management", Guid? organizationId = null,
        CancellationToken cancellationToken = default)
    {
        await Sync.WaitAsync(cancellationToken);
        try
        {
            var previous = await context.AuditLogs.OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id)
                .Select(a => a.Checksum).FirstOrDefaultAsync(cancellationToken);
            var actor = permissions.Current.SubjectId == Guid.Empty ? "system" : permissions.Current.SubjectId.ToString();
            var log = new AuditLog(Guid.NewGuid(), action, resourceType, resourceId, actor, result,
                string.IsNullOrWhiteSpace(traceId) ? traceContext.TraceId : traceId,
                clock.UtcNow, previous, metadataJson, category);
            log.SetOrganization(organizationId?.ToString() ?? permissions.Current.OrganizationId?.ToString());
            context.AuditLogs.Add(log);
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            Sync.Release();
        }
    }
}

public sealed class OutboxWriter(AnexDbContext context, IApplicationClock clock) : IOutboxWriter
{
    public async Task PublishAsync(string eventType, object payload, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var eventId = Guid.NewGuid();
        context.OutboxEvents.Add(new OutboxEvent(Guid.NewGuid(), eventId.ToString(), eventType,
            JsonSerializer.Serialize(payload), now));
        await context.SaveChangesAsync(cancellationToken);
    }
}
