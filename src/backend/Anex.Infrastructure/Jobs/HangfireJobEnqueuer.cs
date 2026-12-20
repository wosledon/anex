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
using Hangfire;

namespace Anex.Infrastructure.Jobs;

public sealed class HangfireJobEnqueuer : IJobEnqueuer
{
    public Task EnqueueOrganizationSyncAsync(Guid runId)
    {
        BackgroundJob.Enqueue<IOrganizationSyncJob>(job => job.ExecuteAsync(runId));
        return Task.CompletedTask;
    }

    public Task EnqueueModelsDevSyncAsync()
    {
        BackgroundJob.Enqueue<IModelsDevSyncJob>(job => job.ExecuteAsync());
        return Task.CompletedTask;
    }

    public Task EnqueueHealthChecksAsync()
    {
        BackgroundJob.Enqueue<IHealthCheckJob>(job => job.ExecuteAsync());
        return Task.CompletedTask;
    }

    public Task EnqueueRetentionCleanupAsync()
    {
        BackgroundJob.Enqueue<IRetentionCleanupJob>(job => job.ExecuteAsync());
        return Task.CompletedTask;
    }

    public Task EnqueueAlertEscalationAsync()
    {
        BackgroundJob.Enqueue<IAlertEscalationJob>(job => job.ExecuteAsync());
        return Task.CompletedTask;
    }
}
