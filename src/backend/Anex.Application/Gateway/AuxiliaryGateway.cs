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
// Modified to tie downloaded content disposal to its upstream response (2026-12-30).

using System.Net;
using System.Text.Json;
using Anex.Contracts.Protocols;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Catalog;

namespace Anex.Application.Gateway;

public sealed record AuxiliaryUpstreamRequest(
    Uri Endpoint,
    SupplierCredential Credential,
    ModelProtocol Protocol,
    HttpMethod Method,
    string Path,
    JsonElement? Body,
    string TraceId,
    IReadOnlyDictionary<string, string> Headers,
    Stream? FileContent = null,
    string? FileName = null,
    string? FileContentType = null,
    string? FilePurpose = null);

public interface IAuxiliaryUpstreamTransport
{
    Task<HttpResponseMessage> SendAsync(AuxiliaryUpstreamRequest request, CancellationToken cancellationToken = default);
}

public sealed record DownloadedFile(Stream Content, string ContentType, string FileName, long? ContentLength);

internal sealed class ResponseOwnedStream(Stream inner, HttpResponseMessage response) : Stream
{
    private bool _disposed;

    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => inner.CanSeek;
    public override bool CanWrite => inner.CanWrite;
    public override long Length => inner.Length;
    public override long Position { get => inner.Position; set => inner.Position = value; }

    public override void Flush() => inner.Flush();
    public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
    public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        inner.ReadAsync(buffer, offset, count, cancellationToken);
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        inner.ReadAsync(buffer, cancellationToken);
    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
    public override void SetLength(long value) => inner.SetLength(value);
    public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        inner.WriteAsync(buffer, offset, count, cancellationToken);
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
        inner.WriteAsync(buffer, cancellationToken);

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            try
            {
                inner.Dispose();
            }
            finally
            {
                response.Dispose();
            }
        }

        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            try
            {
                await inner.DisposeAsync();
            }
            finally
            {
                response.Dispose();
            }
        }

        GC.SuppressFinalize(this);
    }
}

public sealed record BatchDescriptor(BatchStatusResponse Status, string Endpoint, string CompletionWindow);

public interface IAuxiliaryGatewayService
{
    Task<Result<FileMetadataResponse>> UploadFileAsync(FileUploadMetadataRequest request, Stream content,
        CancellationToken cancellationToken = default);

    Task<Result<FileMetadataResponse>> GetFileAsync(string id, CancellationToken cancellationToken = default);

    Task<Result<FileListResponse>> ListFilesAsync(FileQueryRequest request, CancellationToken cancellationToken = default);

    Task<Result<FileDeleteResponse>> DeleteFileAsync(string id, CancellationToken cancellationToken = default);

    Task<Result<DownloadedFile>> DownloadFileAsync(string id, CancellationToken cancellationToken = default);

    Task<Result<BatchSubmitResponse>> SubmitBatchAsync(BatchSubmitRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<BatchStatusResponse>> GetBatchAsync(string id, CancellationToken cancellationToken = default);

    Task<Result<BatchDescriptor>> GetBatchDescriptorAsync(string id, CancellationToken cancellationToken = default);

    Task<Result<Anex.Contracts.Common.PagedResponse<BatchDescriptor>>> ListBatchDescriptorsAsync(int page, int pageSize,
        CancellationToken cancellationToken = default);

    Task<Result<Anex.Contracts.Common.PagedResponse<BatchStatusResponse>>> ListBatchesAsync(int page, int pageSize,
        CancellationToken cancellationToken = default);

    Task<Result<BatchResultResponse>> GetBatchResultsAsync(string id, CancellationToken cancellationToken = default);

    Task<Result<DownloadedFile>> DownloadBatchResultsAsync(string id, CancellationToken cancellationToken = default);

    Task<Result<BatchRetryResponse>> RetryBatchAsync(BatchRetryRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<BatchStatusResponse>> CancelBatchAsync(string id, CancellationToken cancellationToken = default);

    Task<Result<TokenCountResponse>> CountTokensAsync(TokenCountRequest request,
        CancellationToken cancellationToken = default);
}
