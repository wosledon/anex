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
// Modified to harden auxiliary pagination, cursor queries, and download ownership (2026-12-30).

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anex.Application.Common;
using Anex.Contracts.Protocols;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Catalog;
using Anex.Domain.Gateway;
using Anex.Domain.Iam;
using ApplicationException = Anex.Application.Common.ApplicationException;
using BatchStatus = Anex.Contracts.Protocols.BatchStatus;
using FileStatus = Anex.Contracts.Protocols.FileStatus;

namespace Anex.Application.Gateway;

public sealed class AuxiliaryGatewayService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuxiliaryUpstreamTransport transport, IAuditWriter auditWriter, IApplicationClock clock,
    ITraceContextAccessor traceContext)
    : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext), IAuxiliaryGatewayService
{
    public Task<Result<FileMetadataResponse>> UploadFileAsync(FileUploadMetadataRequest request, Stream content,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(async () =>
        {
            var organizationId = RequireOrganization();
            RequireMetadata(request.Metadata);
            var target = ResolveDefaultTarget();
            var localId = Guid.NewGuid();
            var record = new FileRecord(localId, Permissions.Current.SubjectId, Permissions.Current.EmployeeId,
                Permissions.Current.WorkloadIdentityId, organizationId, target.Credential.SupplierId, "failed-upload-" + Guid.NewGuid(),
                request.FileName, request.ContentType, request.ContentLength, request.ContentSha256, request.Purpose,
                JsonSerializer.Serialize(request.Metadata ?? new Dictionary<string, string>()), Clock.UtcNow);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(180));
            using var response = await transport.SendAsync(new AuxiliaryUpstreamRequest(target.Credential.Endpoint,
                target.Credential, target.Supplier.Protocol, HttpMethod.Post, "/v1/files", null, TraceContext.TraceId,
                new Dictionary<string, string>(), content, request.FileName, request.ContentType, request.Purpose), timeout.Token);
            var document = await ReadJsonAsync(response, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                record.MarkFailed("The supplier rejected the file upload.");
                await UnitOfWork.Repository<FileRecord>().AddAsync(record, cancellationToken);
                await UnitOfWork.SaveChangesAsync(cancellationToken);
                throw SupplierFailure(response.StatusCode, "supplier_file_upload_failed");
            }

            record.MarkProcessing();
            var supplierFileId = RequiredString(document.RootElement, "id");
            var file = RehydrateFile(record, supplierFileId);
            file.MarkProcessed(ReadTimestamp(document.RootElement, "expires_at"));
            await UnitOfWork.Repository<FileRecord>().AddAsync(file, cancellationToken);
            await UnitOfWork.SaveChangesAsync(cancellationToken);
            await AuditAsync("file.upload", "File", localId.ToString(), Serialize(new { request.Purpose, request.ContentLength, request.ContentSha256 }), "Gateway");
            return ToFileResponse(file);
        }, Anex.Domain.Permissions.ModelInvoke);

    public Task<Result<FileMetadataResponse>> GetFileAsync(string id, CancellationToken cancellationToken = default) =>
        ExecuteAsync(() =>
        {
            var file = FindFile(id);
            return Task.FromResult(ToFileResponse(file));
        }, Anex.Domain.Permissions.ModelInvoke);

    public Task<Result<FileListResponse>> ListFilesAsync(FileQueryRequest request,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(() =>
        {
            request ??= new FileQueryRequest();
            var query = ScopedFiles().Where(f => f.Status != FileStatus.Deleted.ToString());
            if (!string.IsNullOrWhiteSpace(request.Purpose))
            {
                query = query.Where(f => f.Purpose == request.Purpose);
            }

            if (request.Status is not null)
            {
                var status = request.Status.Value.ToString();
                query = query.Where(f => f.Status == status);
            }

            if (!string.IsNullOrWhiteSpace(request.After))
            {
                if (!Guid.TryParse(request.After, out var afterId))
                {
                    return Task.FromResult(EmptyFileList());
                }

                var cursor = query.FirstOrDefault(f => f.Id == afterId);
                if (cursor is null)
                {
                    return Task.FromResult(EmptyFileList());
                }

                query = query.Where(f => f.CreatedAt < cursor.CreatedAt ||
                    f.CreatedAt == cursor.CreatedAt && f.Id.ToString().CompareTo(cursor.Id.ToString()) > 0);
            }

            if (!string.IsNullOrWhiteSpace(request.Before) && Guid.TryParse(request.Before, out var beforeId))
            {
                var cursor = query.FirstOrDefault(f => f.Id == beforeId);
                if (cursor is not null)
                {
                    query = query.Where(f => f.CreatedAt > cursor.CreatedAt ||
                        f.CreatedAt == cursor.CreatedAt && f.Id.ToString().CompareTo(cursor.Id.ToString()) < 0);
                }
            }

            // Textual GUID ordering is consistent across database providers and cursor predicates.
            var ascending = string.Equals(request.Order, "asc", StringComparison.OrdinalIgnoreCase);
            var ordered = ascending
                ? query.OrderBy(f => f.CreatedAt).ThenByDescending(f => f.Id.ToString())
                : query.OrderByDescending(f => f.CreatedAt).ThenBy(f => f.Id.ToString());
            var limit = Math.Clamp(request.Limit ?? 100, 1, 500);
            var page = ordered.Take(limit + 1).ToArray();
            var hasMore = page.Length > limit;
            if (hasMore)
            {
                page = page[..limit];
            }

            return Task.FromResult(new FileListResponse("list", page.Select(ToFileResponse).ToArray(),
                page.Length > 0 ? page[0].Id.ToString() : null, page.Length > 0 ? page[^1].Id.ToString() : null, hasMore));
        }, Anex.Domain.Permissions.ModelInvoke);

    public Task<Result<FileDeleteResponse>> DeleteFileAsync(string id, CancellationToken cancellationToken = default) =>
        ExecuteAsync(async () =>
        {
            var file = FindFile(id);
            if (file.Status != FileStatus.Deleted.ToString())
            {
                var target = ResolveTarget(file.SupplierId);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(60));
                using var response = await transport.SendAsync(new AuxiliaryUpstreamRequest(target.Credential.Endpoint,
                    target.Credential, target.Supplier.Protocol, HttpMethod.Delete, $"/v1/files/{file.SupplierFileId}",
                    null, TraceContext.TraceId, new Dictionary<string, string>()), timeout.Token);
                if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.NotFound)
                {
                    throw SupplierFailure(response.StatusCode, "supplier_file_delete_failed");
                }

                file.MarkDeleted(Clock.UtcNow);
                await UnitOfWork.SaveChangesAsync(cancellationToken);
                await AuditAsync("file.delete", "File", file.Id.ToString(), category: "Gateway");
            }

            return new FileDeleteResponse(file.Id.ToString(), true, file.DeletedAt);
        }, Anex.Domain.Permissions.ModelInvoke);

    public Task<Result<DownloadedFile>> DownloadFileAsync(string id, CancellationToken cancellationToken = default) =>
        ExecuteAsync(async () =>
        {
            var file = FindFile(id);
            if (file.Status == FileStatus.Deleted.ToString())
            {
                throw new ApplicationException(404, "file_deleted", "The file has been deleted.");
            }

            var target = ResolveTarget(file.SupplierId);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(120));
            var response = await transport.SendAsync(new AuxiliaryUpstreamRequest(target.Credential.Endpoint,
                target.Credential, target.Supplier.Protocol, HttpMethod.Get, $"/v1/files/{file.SupplierFileId}/content",
                null, TraceContext.TraceId, new Dictionary<string, string>()), timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                var status = response.StatusCode;
                response.Dispose();
                throw SupplierFailure(status, "supplier_file_download_failed");
            }

            return await CreateDownloadAsync(response, response.Content.Headers.ContentType?.MediaType ?? file.ContentType,
                file.FileName, response.Content.Headers.ContentLength ?? file.ContentLength, cancellationToken);
        }, Anex.Domain.Permissions.ModelInvoke);

    public Task<Result<BatchSubmitResponse>> SubmitBatchAsync(BatchSubmitRequest request,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(async () =>
        {
            var organizationId = RequireOrganization();
            var endpoint = NormalizeEndpoint(request.Endpoint);
            RequireMetadata(request.Metadata);
            var file = FindFile(request.InputFileId);
            if (file.Status != FileStatus.Processed.ToString())
            {
                throw new ApplicationException(409, "file_not_ready", "The input file must be processed before batch submission.");
            }

            var target = ResolveTarget(file.SupplierId);
            var body = new JsonObject
            {
                ["input_file_id"] = file.SupplierFileId,
                ["endpoint"] = endpoint,
                ["completion_window"] = string.IsNullOrWhiteSpace(request.CompletionWindow) ? "24h" : request.CompletionWindow
            };
            if (request.Metadata is not null)
            {
                body["metadata"] = JsonSerializer.SerializeToNode(request.Metadata);
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            using var response = await transport.SendAsync(new AuxiliaryUpstreamRequest(target.Credential.Endpoint,
                target.Credential, target.Supplier.Protocol, HttpMethod.Post, "/v1/batches",
                JsonSerializer.SerializeToElement(body), TraceContext.TraceId, new Dictionary<string, string>()), timeout.Token);
            var document = await ReadJsonAsync(response, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw SupplierFailure(response.StatusCode, "supplier_batch_submit_failed");
            }

            var now = Clock.UtcNow;
            var createdAt = ReadTimestamp(document.RootElement, "created_at") ?? now;
            var record = new BatchRecord(Guid.NewGuid(), Permissions.Current.SubjectId, Permissions.Current.EmployeeId,
                Permissions.Current.WorkloadIdentityId, organizationId, target.Credential.SupplierId,
                RequiredString(document.RootElement, "id"), file.Id, endpoint, body["completion_window"]!.GetValue<string>(),
                ReadBatchStatus(document.RootElement).ToString(), ReadCounts(document.RootElement).Total,
                JsonSerializer.Serialize(request.Metadata ?? new Dictionary<string, string>()), createdAt);
            ApplyBatchStatus(record, document.RootElement, now);
            await UnitOfWork.Repository<BatchRecord>().AddAsync(record, cancellationToken);
            await UnitOfWork.SaveChangesAsync(cancellationToken);
            await AuditAsync("batch.submit", "Batch", record.Id.ToString(), Serialize(new { endpoint, record.CompletionWindow, record.TotalRequests }), "Gateway");
            return ToBatchSubmitResponse(record);
        }, Anex.Domain.Permissions.ModelInvoke);

    public Task<Result<BatchStatusResponse>> GetBatchAsync(string id, CancellationToken cancellationToken = default) =>
        ExecuteAsync(async () =>
        {
            var batch = FindBatch(id);
            var target = ResolveTarget(batch.SupplierId);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            using var response = await transport.SendAsync(new AuxiliaryUpstreamRequest(target.Credential.Endpoint,
                target.Credential, target.Supplier.Protocol, HttpMethod.Get, $"/v1/batches/{batch.UpstreamBatchId}",
                null, TraceContext.TraceId, new Dictionary<string, string>()), timeout.Token);
            var document = await ReadJsonAsync(response, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw SupplierFailure(response.StatusCode, "supplier_batch_status_failed");
            }

            ApplyBatchStatus(batch, document.RootElement, Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync(cancellationToken);
            return ToBatchResponse(batch);
        }, Anex.Domain.Permissions.ModelInvoke);

    public async Task<Result<BatchDescriptor>> GetBatchDescriptorAsync(string id, CancellationToken cancellationToken = default)
    {
        try
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ModelInvoke);
            var result = await GetBatchAsync(id, cancellationToken);
            if (result.IsFailure)
            {
                return Result<BatchDescriptor>.Failure(result.Error!);
            }

            var batch = FindBatch(id);
            return Result<BatchDescriptor>.Success(new BatchDescriptor(result.Value, batch.Endpoint, batch.CompletionWindow));
        }
        catch (Exception exception)
        {
            return ResultFactory.FromException<BatchDescriptor>(exception);
        }
    }

    public Task<Result<Anex.Contracts.Common.PagedResponse<BatchDescriptor>>> ListBatchDescriptorsAsync(int page, int pageSize,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(() =>
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 500);
            var query = ScopedBatches().OrderByDescending(b => b.CreatedAt).ThenBy(b => b.Id);
            var count = query.Count();
            var offset = (long)(page - 1) * pageSize;
            var items = offset >= count ? [] : query.Skip((int)offset).Take(pageSize).ToArray()
                .Select(b => new BatchDescriptor(ToBatchResponse(b), b.Endpoint, b.CompletionWindow)).ToArray();
            return Task.FromResult(new Anex.Contracts.Common.PagedResponse<BatchDescriptor>(items, page, pageSize, count));
        }, Anex.Domain.Permissions.ModelInvoke);

    public Task<Result<Anex.Contracts.Common.PagedResponse<BatchStatusResponse>>> ListBatchesAsync(int page, int pageSize,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(() =>
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 500);
            var query = ScopedBatches().OrderByDescending(b => b.CreatedAt).ThenBy(b => b.Id);
            var count = query.Count();
            var offset = (long)(page - 1) * pageSize;
            var items = offset >= count ? [] : query.Skip((int)offset).Take(pageSize).ToArray().Select(ToBatchResponse).ToArray();
            return Task.FromResult(new Anex.Contracts.Common.PagedResponse<BatchStatusResponse>(items, page, pageSize, count));
        }, Anex.Domain.Permissions.ModelInvoke);

    public Task<Result<BatchResultResponse>> GetBatchResultsAsync(string id, CancellationToken cancellationToken = default) =>
        ExecuteAsync(() =>
        {
            var batch = FindBatch(id);
            var result = new BatchResultResponse(batch.Id.ToString(), Enum.Parse<BatchStatus>(batch.Status),
                new BatchResultSummary(batch.TotalRequests, batch.CompletedRequests, batch.FailedRequests, 0, 0, 0, 0),
                ResolveLocalFileId(batch, batch.OutputFileId), ResolveLocalFileId(batch, batch.ErrorFileId));
            return Task.FromResult(result);
        }, Anex.Domain.Permissions.ModelInvoke);

    public Task<Result<DownloadedFile>> DownloadBatchResultsAsync(string id, CancellationToken cancellationToken = default) =>
        ExecuteAsync(async () =>
        {
            var batch = FindBatch(id);
            var supplierFileId = batch.OutputFileId ?? batch.ErrorFileId;
            if (supplierFileId is null)
            {
                throw new ApplicationException(409, "batch_results_not_ready", "The batch has no result file yet.");
            }

            var target = ResolveTarget(batch.SupplierId);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            var response = await transport.SendAsync(new AuxiliaryUpstreamRequest(target.Credential.Endpoint,
                target.Credential, target.Supplier.Protocol, HttpMethod.Get, $"/v1/files/{supplierFileId}/content",
                null, TraceContext.TraceId, new Dictionary<string, string>()), timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                var status = response.StatusCode;
                response.Dispose();
                throw SupplierFailure(status, "supplier_batch_result_failed");
            }

            return await CreateDownloadAsync(response, response.Content.Headers.ContentType?.MediaType ?? "application/jsonl",
                "batch-results.jsonl", response.Content.Headers.ContentLength, cancellationToken);
        }, Anex.Domain.Permissions.ModelInvoke);

    public async Task<Result<BatchRetryResponse>> RetryBatchAsync(BatchRetryRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ModelInvoke);
            var original = FindBatch(request.BatchId);
            if (original.Status is not ("Failed" or "Cancelled" or "Completed"))
            {
                throw new ApplicationException(409, "batch_not_retryable", "Only failed, cancelled, or completed batches can be retried.");
            }

            var file = FindFile(original.InputFileId.ToString());
            var retried = await SubmitBatchAsync(new BatchSubmitRequest(file.Id.ToString(), original.Endpoint,
                original.CompletionWindow, ReadMetadata(original.MetadataJson)), cancellationToken);
            if (retried.IsFailure)
            {
                return Result<BatchRetryResponse>.Failure(retried.Error!);
            }

            await AuditAsync("batch.retry", "Batch", original.Id.ToString(), Serialize(new { retried.Value.BatchId }), "Gateway");
            return Result<BatchRetryResponse>.Success(new BatchRetryResponse(retried.Value.BatchId, retried.Value.Status,
                original.TotalRequests, retried.Value.CreatedAt));
        }
        catch (Exception exception)
        {
            return ResultFactory.FromException<BatchRetryResponse>(exception);
        }
    }

    public Task<Result<BatchStatusResponse>> CancelBatchAsync(string id, CancellationToken cancellationToken = default) =>
        ExecuteAsync<BatchStatusResponse>(async () =>
        {
            var batch = FindBatch(id);
            var target = ResolveTarget(batch.SupplierId);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            using var response = await transport.SendAsync(new AuxiliaryUpstreamRequest(target.Credential.Endpoint,
                target.Credential, target.Supplier.Protocol, HttpMethod.Post, $"/v1/batches/{batch.UpstreamBatchId}/cancel",
                JsonSerializer.SerializeToElement(new JsonObject()), TraceContext.TraceId, new Dictionary<string, string>()), timeout.Token);
            var document = await ReadJsonAsync(response, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw SupplierFailure(response.StatusCode, "supplier_batch_cancel_failed");
            }

            ApplyBatchStatus(batch, document.RootElement, Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync(cancellationToken);
            await AuditAsync("batch.cancel", "Batch", batch.Id.ToString(), category: "Gateway");
            return ToBatchResponse(batch);
        }, Anex.Domain.Permissions.ModelInvoke);

    public Task<Result<TokenCountResponse>> CountTokensAsync(TokenCountRequest request,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(() =>
        {
            var model = UnitOfWork.Repository<ModelDefinition>().Query().FirstOrDefault(m => m.Code == request.Model &&
                m.Status == EntityStatus.Enabled) ?? throw new ApplicationException(404, "model_not_found", "The model is unavailable.");
            var organizationId = RequireOrganization();
            var grants = UnitOfWork.Repository<ModelGrant>().Query().Where(g => g.Enabled &&
                (g.UserId == Permissions.Current.SubjectId || g.OrganizationId == organizationId || Permissions.Current.IsPlatformAdmin))
                .Select(g => g.ModelId).ToHashSet();
            if (grants.Count > 0 && !grants.Contains(model.Id))
            {
                throw new UnauthorizedAccessException("The model is not available to this caller.");
            }

            var characters = request.Messages.Sum(m => CountContent(m.Content) + m.Role.Length + 4);
            if (request.System is { } system)
            {
                characters += CountContent(system);
            }

            if (request.Tools is not null)
            {
                characters += request.Tools.Sum(t => t.Function.Name.Length + t.Function.Description?.Length ?? 0);
            }

            var inputTokens = Math.Max(1, (characters + 3) / 4);
            var outputTokens = Math.Max(0, request.MaxTokens ?? 0);
            return Task.FromResult(new TokenCountResponse(request.Model, inputTokens, inputTokens + outputTokens, true,
                request.MaxTokens, "anex-estimate-v1", false, "Estimated locally with a conservative character-based tokenizer."));
        }, Anex.Domain.Permissions.ModelInvoke);

    private static FileListResponse EmptyFileList() => new("list", []);

    private FileRecord FindFile(string id)
    {
        var parsedId = ParseId(id);
        return ScopedFiles().FirstOrDefault(f => f.Id == parsedId)
            ?? throw new ApplicationException(404, "file_not_found", "The file was not found.");
    }

    private BatchRecord FindBatch(string id)
    {
        var parsedId = ParseId(id);
        return ScopedBatches().FirstOrDefault(b => b.Id == parsedId)
            ?? throw new ApplicationException(404, "batch_not_found", "The batch was not found.");
    }

    private IQueryable<FileRecord> ScopedFiles()
    {
        var query = UnitOfWork.Repository<FileRecord>().Query();
        return Scope(query, f => f.EmployeeId, f => f.WorkloadIdentityId, f => f.OrganizationId);
    }

    private IQueryable<BatchRecord> ScopedBatches()
    {
        var query = UnitOfWork.Repository<BatchRecord>().Query();
        return Scope(query, b => b.EmployeeId, b => b.WorkloadIdentityId, b => b.OrganizationId);
    }

    private IQueryable<T> Scope<T>(IQueryable<T> query, System.Linq.Expressions.Expression<Func<T, Guid?>> employee,
        System.Linq.Expressions.Expression<Func<T, Guid?>> workload, System.Linq.Expressions.Expression<Func<T, Guid>> organization)
    {
        var context = Permissions.Current;
        if (context.IsPlatformAdmin)
        {
            return query;
        }

        if (context.EmployeeId is { } employeeId)
        {
            return query.Where(BuildPredicate(employee, employeeId));
        }

        if (context.WorkloadIdentityId is { } workloadId)
        {
            return query.Where(BuildPredicate(workload, workloadId));
        }

        if (context.Scope is DataScopeKind.Organization or DataScopeKind.Enterprise or DataScopeKind.Custom &&
            context.OrganizationId is { } organizationId)
        {
            var scope = context.OrganizationScope.Append(organizationId).ToHashSet();
            return query.Where(BuildOrganizationPredicate(organization, scope));
        }

        return query.Where(_ => false);
    }

    private static System.Linq.Expressions.Expression<Func<T, bool>> BuildPredicate<T>(
        System.Linq.Expressions.Expression<Func<T, Guid?>> selector, Guid value)
    {
        var parameter = selector.Parameters[0];
        var body = System.Linq.Expressions.Expression.Equal(selector.Body,
            System.Linq.Expressions.Expression.Convert(System.Linq.Expressions.Expression.Constant(value), typeof(Guid?)));
        return System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    private static System.Linq.Expressions.Expression<Func<T, bool>> BuildOrganizationPredicate<T>(
        System.Linq.Expressions.Expression<Func<T, Guid>> selector, IReadOnlySet<Guid> values)
    {
        var parameter = selector.Parameters[0];
        var contains = typeof(System.Linq.Enumerable).GetMethods().Single(m => m.Name == nameof(Enumerable.Contains) &&
            m.GetParameters().Length == 2).MakeGenericMethod(typeof(Guid));
        var body = System.Linq.Expressions.Expression.Call(contains,
            System.Linq.Expressions.Expression.Constant(values), selector.Body);
        return System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    private (Supplier Supplier, SupplierCredential Credential) ResolveDefaultTarget()
    {
        var supplier = UnitOfWork.Repository<Supplier>().Query(s => s.Credentials, s => s.Models)
            .Where(s => s.Status == EntityStatus.Enabled && s.Protocol != ModelProtocol.AnthropicMessages)
            .ToArray().FirstOrDefault(s => s.Credentials.Any(c => c.Status == EntityStatus.Enabled) &&
                s.Models.Any(m => m.Status == EntityStatus.Enabled));
        if (supplier is null)
        {
            throw new ApplicationException(503, "no_file_upstream", "No enabled OpenAI-compatible supplier is configured.");
        }

        var credential = supplier.Credentials.First(c => c.Status == EntityStatus.Enabled);
        return (supplier, credential);
    }

    private (Supplier Supplier, SupplierCredential Credential) ResolveTarget(Guid supplierId)
    {
        var supplier = UnitOfWork.Repository<Supplier>().Query(s => s.Credentials, s => s.Models)
            .FirstOrDefault(s => s.Id == supplierId && s.Status == EntityStatus.Enabled)
            ?? throw new ApplicationException(503, "supplier_unavailable", "The file supplier is unavailable.");
        var credential = supplier.Credentials.FirstOrDefault(c => c.Status == EntityStatus.Enabled)
            ?? throw new ApplicationException(503, "supplier_credential_unavailable", "The file supplier credential is unavailable.");
        return (supplier, credential);
    }

    private Guid RequireOrganization() => Permissions.Current.OrganizationId
        ?? throw new ApplicationException(403, "organization_required", "An organization attribution is required.");

    private static async Task<DownloadedFile> CreateDownloadAsync(HttpResponseMessage response, string contentType,
        string fileName, long? contentLength, CancellationToken cancellationToken)
    {
        try
        {
            var content = await response.Content.ReadAsStreamAsync(cancellationToken);
            return new DownloadedFile(new ResponseOwnedStream(content, response), contentType, fileName, contentLength);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await response.Content.LoadIntoBufferAsync(cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            return JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            throw new ApplicationException(502, "invalid_supplier_response", "The supplier returned an invalid response.");
        }
    }

    private static ApplicationException SupplierFailure(HttpStatusCode status, string code)
    {
        var httpStatus = status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ? 502 :
            status == HttpStatusCode.TooManyRequests ? 503 : 502;
        return new ApplicationException(httpStatus, code, "The supplier rejected the auxiliary request.");
    }

    private static string RequiredString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new ApplicationException(502, "invalid_supplier_response", $"The supplier response is missing {name}.");
        }

        return value.GetString()!;
    }

    private static string? OptionalString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString() : null;

    private static DateTimeOffset? ReadTimestamp(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt64(out var seconds))
        {
            return null;
        }

        try
        {
            return DateTimeOffset.FromUnixTimeSeconds(seconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static FileStatus ReadFileStatus(JsonElement element) =>
        Enum.TryParse<FileStatus>(OptionalString(element, "status"), true, out var status) ? status : FileStatus.Processing;

    private static BatchStatus ReadBatchStatus(JsonElement element) =>
        Enum.TryParse<BatchStatus>(OptionalString(element, "status"), true, out var status) ? status : BatchStatus.Validating;

    private static (int Completed, int Failed, int Total) ReadCounts(JsonElement element)
    {
        if (!element.TryGetProperty("request_counts", out var counts) || counts.ValueKind != JsonValueKind.Object)
        {
            return (0, 0, 0);
        }

        return (ReadInt(counts, "completed"), ReadInt(counts, "failed"), ReadInt(counts, "total"));
    }

    private static int ReadInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? Math.Max(0, number) : 0;

    private static FileRecord RehydrateFile(FileRecord pending, string supplierFileId) => new(pending.Id,
        pending.OwnerSubjectId, pending.EmployeeId, pending.WorkloadIdentityId, pending.OrganizationId,
        pending.SupplierId, supplierFileId, pending.FileName, pending.ContentType, pending.ContentLength,
        pending.ContentSha256, pending.Purpose, pending.MetadataJson, pending.CreatedAt);

    private void ApplyBatchStatus(BatchRecord batch, JsonElement element, DateTimeOffset observedAt)
    {
        var counts = ReadCounts(element);
        var total = counts.Total > 0 ? counts.Total : batch.TotalRequests;
        var status = ReadBatchStatus(element);
        batch.UpdateStatus(status.ToString(), counts.Completed, counts.Failed, total,
            OptionalString(element, "output_file_id"), OptionalString(element, "error_file_id"),
            ReadTimestamp(element, "completed_at"), ReadTimestamp(element, "failed_at"),
            ReadTimestamp(element, "cancelled_at"), ReadTimestamp(element, "expires_at"), observedAt);
        EnsureBatchFileReference(batch, batch.OutputFileId, "batch_output");
        EnsureBatchFileReference(batch, batch.ErrorFileId, "batch_error");
    }

    private void EnsureBatchFileReference(BatchRecord batch, string? supplierFileId, string purpose)
    {
        if (supplierFileId is null)
        {
            return;
        }

        var exists = UnitOfWork.Repository<FileRecord>().Query().Any(file => file.OwnerSubjectId == batch.OwnerSubjectId &&
            file.SupplierId == batch.SupplierId && file.SupplierFileId == supplierFileId);
        if (!exists)
        {
            UnitOfWork.Repository<FileRecord>().AddAsync(FileRecord.ReferenceSupplierFile(Guid.NewGuid(), batch.OwnerSubjectId,
                batch.EmployeeId, batch.WorkloadIdentityId, batch.OrganizationId, batch.SupplierId, supplierFileId, purpose,
                Clock.UtcNow)).GetAwaiter().GetResult();
        }
    }

    private string? ResolveLocalFileId(BatchRecord batch, string? supplierFileId) =>
        supplierFileId is null ? null : UnitOfWork.Repository<FileRecord>().Query()
            .Where(file => file.OwnerSubjectId == batch.OwnerSubjectId && file.SupplierId == batch.SupplierId &&
                file.SupplierFileId == supplierFileId).Select(file => file.Id.ToString()).FirstOrDefault();

    private static FileMetadataResponse ToFileResponse(FileRecord file) => new(file.Id.ToString(), file.FileName,
        file.ContentType, file.ContentLength, file.ContentSha256, file.Purpose,
        Enum.Parse<FileStatus>(file.Status), file.CreatedAt, file.ExpiresAt, file.StatusDetails,
        ReadMetadata(file.MetadataJson));

    private static BatchSubmitResponse ToBatchSubmitResponse(BatchRecord batch) => new(batch.Id.ToString(),
        Enum.Parse<BatchStatus>(batch.Status), batch.CreatedAt, batch.ExpiresAt);

    private BatchStatusResponse ToBatchResponse(BatchRecord batch) => new(batch.Id.ToString(),
        Enum.Parse<BatchStatus>(batch.Status), new BatchRequestCounts(batch.CompletedRequests, batch.FailedRequests,
            batch.TotalRequests), batch.InputFileId.ToString(), batch.CreatedAt,
        ResolveLocalFileId(batch, batch.OutputFileId), ResolveLocalFileId(batch, batch.ErrorFileId),
        batch.CompletedAt, batch.FailedAt, batch.CancelledAt, batch.ExpiresAt, ReadMetadata(batch.MetadataJson));

    private static IReadOnlyDictionary<string, string> ReadMetadata(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();

    private static void RequireMetadata(IReadOnlyDictionary<string, string>? metadata)
    {
        if (metadata is null || metadata.Count <= 100)
        {
            return;
        }

        throw new ApplicationException(400, "invalid_metadata", "A maximum of 100 metadata entries is supported.");
    }

    private static string NormalizeEndpoint(string endpoint)
    {
        var normalized = "/" + endpoint.Trim().TrimStart('/');
        return normalized switch
        {
            "/v1/chat/completions" or "/v1/responses" or "/v1/embeddings" or "/v1/rerank" => normalized,
            _ => throw new ApplicationException(400, "unsupported_batch_endpoint", "The batch endpoint is not supported.")
        };
    }

    private static int CountContent(JsonElement? content)
    {
        if (content is null)
        {
            return 0;
        }

        return CountContent(content.Value);
    }

    private static int CountContent(JsonElement content)
    {
        if (content.ValueKind == JsonValueKind.String)
        {
            return content.GetString()?.Length ?? 0;
        }

        if (content.ValueKind == JsonValueKind.Array)
        {
            return content.EnumerateArray().Sum(item =>
                item.ValueKind == JsonValueKind.String ? item.GetString()?.Length ?? 0 :
                item.ValueKind == JsonValueKind.Object && item.TryGetProperty("text", out var text) &&
                text.ValueKind == JsonValueKind.String ? text.GetString()?.Length ?? 0 : 0);
        }

        if (content.ValueKind == JsonValueKind.Object && content.TryGetProperty("text", out var value) &&
            value.ValueKind == JsonValueKind.String)
        {
            return value.GetString()?.Length ?? 0;
        }

        return 0;
    }

}
