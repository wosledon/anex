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
// Modified to route using request estimates and configured personal offers (2026-12-25).
// Modified to hold the actual supplier's concurrency permit for the stream lifetime (2026-12-25).
// Modified to account invocation costs with target currency, cached prices, and locked exchange rates (2026-12-25).
// Modified to reserve quota and budget capacity before invocation and settle it on completion (2026-12-25).
// Modified to commit call records and reservation settlement atomically (2026-12-29).
// Modified to resolve duplicate model codes deterministically and scope concurrency quotas (2026-12-29).

using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anex.Application.Common;
using Anex.Application.Cost;
using Anex.Application.Routing;
using Anex.Application.Security;
using Anex.Application.Telemetry;
using Anex.Contracts.Catalog;
using Anex.Contracts.Telemetry;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Catalog;
using Anex.Domain.Cost;
using Anex.Domain.Iam;
using Anex.Domain.Routing;
using Anex.Domain.Security;
using Anex.Domain.Telemetry;
using ApplicationException = Anex.Application.Common.ApplicationException;
using CatalogProtocol = Anex.Domain.ModelProtocol;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;
using PersonalSupplierEntity = Anex.Domain.Catalog.PersonalSupplier;

namespace Anex.Application.Gateway;

public sealed class ModelInvocationService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    ITelemetryService telemetry, IRoutingService routing, ICostService costs, IUpstreamTransport transport,
    IConcurrencyLimiter concurrency, ICircuitBreaker circuits, IIdempotencyStore idempotency,
    IContentSecurityInspector inspector, ISecurityEventWriter securityEvents, IApplicationClock clock,
    IModelReliabilityPolicy reliability, IOutboundEndpointPolicy endpointPolicy, ICurrencyConverter currencies) : IModelInvocationService
{
    public async Task<Result<ModelInvocationOutcome>> InvokeAsync(ModelInvocationRequest request,
        CancellationToken cancellationToken = default)
    {
        var started = clock.UtcNow;
        var timer = Stopwatch.StartNew();
        UsageReservationLease? reservation = null;
        var reservationFinalized = false;
        var streamOwnsReservation = false;
        var context = permissions.Current;
        if (!context.Has(Anex.Domain.Permissions.ModelInvoke))
        {
            return Result<ModelInvocationOutcome>.Failure(new ResultError(ResultErrorKind.Forbidden, "forbidden", "Model invocation is not allowed."));
        }

        try
        {
            var modelCode = ReadString(request.Body, "model") ?? throw new ApplicationException(400, "invalid_request", "The model field is required.");
            var idempotencyKey = BuildIdempotencyKey(request);
            if (!request.Stream && idempotencyKey is not null)
            {
                var cached = await idempotency.GetAsync(idempotencyKey, cancellationToken);
                if (cached is not null)
                {
                    return Result.Success(new ModelInvocationOutcome(Guid.NewGuid(), 200, ContentType(request.Protocol), null,
                        cached, null, null, null, request.Protocol, modelCode));
                }
            }

            if (context.OrganizationId is not { } organizationId)
            {
                throw new ApplicationException(403, "organization_required", "An organization attribution is required.");
            }

            var modelCandidates = unitOfWork.Repository<ModelDefinition>().Query(m => m.Prices, m => m.Aliases)
                .Where(m => m.Code == modelCode && m.Status == EntityStatus.Enabled).ToArray();
            var protocolCandidates = modelCandidates.Where(m => m.Protocol == request.Protocol)
                .OrderBy(candidate => candidate.Id).ToArray();
            if (protocolCandidates.Length == 0)
            {
                if (modelCandidates.Length > 0)
                {
                    throw new ApplicationException(400, "protocol_mismatch", "The request protocol does not match the model protocol.");
                }
                throw new ApplicationException(404, "model_not_found", "The requested model is unavailable.");
            }

            var model = protocolCandidates.FirstOrDefault(candidate => HasModelAccess(candidate.Id, organizationId))
                ?? throw new ApplicationException(403, "model_access_denied", "The model is not granted to this identity.");

            if (context.EmployeeId is { } employeeId)
            {
                var user = unitOfWork.Repository<User>().Query().SingleOrDefault(u => u.Id == employeeId);
                if (user is null || user.Status != EntityStatus.Enabled)
                {
                    throw new ApplicationException(403, "account_disabled", "The employee account is disabled.");
                }
            }

            if (request.Body.TryGetProperty("tools", out var tools) && tools.ValueKind == JsonValueKind.Array &&
                tools.GetArrayLength() > 0 && !model.Supports(ModelCapabilities.ToolCalling))
            {
                throw new ApplicationException(400, "unsupported_capability", "The model does not support tool calling.");
            }

            var inspection = await inspector.InspectAsync(request.Body, cancellationToken);
            if (!inspection.Allowed)
            {
                await securityEvents.RecordAsync("content.blocked", SecurityRisk.High, context.SubjectId,
                    context.WorkloadIdentityId, organizationId, request.TraceId, metadataHash: Hash(request.Body.GetRawText()));
                throw new ApplicationException(403, "content_blocked", inspection.Reason ?? "The request was blocked by content policy.");
            }

            var inputTokens = EstimateInputTokens(request.Body);
            var outputTokens = ReadOutputTokens(request.Body, model.MaxOutputTokens);
            var targets = await ResolveTargetsAsync(model, request.Protocol, organizationId, request.TraceId, inputTokens, outputTokens);
            if (targets.Count == 0)
            {
                throw new ApplicationException(503, "no_healthy_upstream", "No healthy upstream is available for this model.");
            }

            var allowedTargets = new List<InvocationTarget>();
            var securityDenied = false;
            foreach (var target in targets)
            {
                try
                {
                    OutboundEndpointValidator.Validate(target.Endpoint, endpointPolicy.AllowLoopback);
                    if (await IsSecurityPolicyAllowedAsync(target, inspection.Classification, organizationId, request.TraceId))
                    {
                        allowedTargets.Add(target);
                    }
                    else
                    {
                        securityDenied = true;
                    }
                }
                catch (ApplicationException exception) when (exception.Code == "endpoint_not_allowed")
                {
                    securityDenied = true;
                }
            }

            targets = allowedTargets;
            if (targets.Count == 0)
            {
                throw new ApplicationException(securityDenied ? 403 : 503,
                    securityDenied ? "security_policy_denied" : "no_healthy_upstream",
                    securityDenied ? "No candidate satisfies the configured security and endpoint policies." : "No healthy upstream is available for this model.");
            }

            var reportCurrency = currencies.DefaultCurrency;
            var costedTargets = new List<(InvocationTarget Target, decimal BaseCost)>();
            var missingRate = false;
            foreach (var target in targets)
            {
                var targetCost = EstimateTargetCost(target, inputTokens, outputTokens);
                if (targetCost == 0)
                {
                    costedTargets.Add((target, 0));
                    continue;
                }

                var rate = currencies.Rate(target.Currency, reportCurrency, started);
                if (rate is null)
                {
                    missingRate = true;
                    continue;
                }

                costedTargets.Add((target, targetCost * rate.Value));
            }

            if (costedTargets.Count == 0)
            {
                throw new ApplicationException(missingRate ? 409 : 503,
                    missingRate ? "exchange_rate_missing" : "no_healthy_upstream",
                    missingRate ? "No exchange rate is configured for a priced model candidate." : "No healthy upstream is available for this model.");
            }

            targets = costedTargets.Select(item => item.Target).ToList();
            var selected = targets[0];
            var price = costedTargets.Max(item => item.BaseCost);
            var reservationResult = await costs.ReserveUsageAsync(model.Code, inputTokens, outputTokens, price,
                reportCurrency, started + reliability.TotalTimeout + TimeSpan.FromMinutes(1), cancellationToken, model.Id);
            if (!reservationResult.IsSuccess)
            {
                if (reservationResult.Error!.Code is "quota-exceeded" or "budget-exceeded")
                {
                    await securityEvents.RecordAsync("quota.rejected", SecurityRisk.Medium, context.SubjectId,
                        context.WorkloadIdentityId, organizationId, request.TraceId,
                        metadataHash: Hash(reservationResult.Error.Code));
                }

                return Result<ModelInvocationOutcome>.Failure(reservationResult.Error);
            }

            reservation = reservationResult.Value;

            var concurrencyLimit = CostService.ScopeToInvocation(unitOfWork.Repository<Quota>().Query(), context,
                    organizationId, model.Id)
                .Where(q => q.ConcurrencyLimit > 0).Select(q => q.ConcurrencyLimit).ToArray().DefaultIfEmpty(0).Min();
            var safeToRetry = request.IdempotencyKey is not null || request.Protocol is CatalogProtocol.Embeddings or CatalogProtocol.Rerank;
            var maxAttempts = safeToRetry ? Math.Clamp(reliability.MaxRetries, 0, 5) : 0;
            Exception? lastException = null;
            var overloaded = false;
            for (var targetIndex = 0; targetIndex < targets.Count; targetIndex++)
            {
                var target = targets[targetIndex];
                if (!circuits.Allow(target.SupplierId.ToString()))
                {
                    continue;
                }

                var concurrencyKey = target.SupplierId.ToString();
                if (!concurrency.TryEnter(concurrencyKey, concurrencyLimit > 0 ? concurrencyLimit : reliability.MaxConcurrentRequests))
                {
                    overloaded = true;
                    continue;
                }

                var streamOwnsPermit = false;
                var permitReleased = 0;
                void ReleasePermit()
                {
                    if (Interlocked.Exchange(ref permitReleased, 1) == 0)
                    {
                        concurrency.Exit(concurrencyKey);
                    }
                }

                try
                {
                    for (var attempt = 0; attempt <= maxAttempts; attempt++)
                    {
                        HttpResponseMessage? response = null;
                        try
                        {
                            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                            timeout.CancelAfter(reliability.TotalTimeout);
                            await PersistInvocationIntentAsync(request, model, target, organizationId, started,
                                inputTokens, outputTokens, targetIndex, attempt, reservation?.Id ?? Guid.Empty,
                                reportCurrency);
                            response = await transport.SendAsync(new UpstreamRequest(target.Endpoint, PathFor(request.Protocol),
                                target.EnterpriseCredential, target.PersonalSupplier, target.Protocol, request.Body,
                                target.UpstreamModelId, request.TraceId, request.RequestHeaders), timeout.Token);
                            if (!response.IsSuccessStatusCode)
                            {
                                var statusCode = (int)response.StatusCode;
                                var failover = IsFailoverStatus(response.StatusCode);
                                var (code, message, type) = await ReadErrorAsync(response);
                                if (failover)
                                {
                                    circuits.RecordFailure(target.SupplierId.ToString());
                                }
                                else
                                {
                                    circuits.RecordSuccess(target.SupplierId.ToString());
                                }

                                response.Dispose();
                                if (failover && targetIndex < targets.Count - 1)
                                {
                                    break;
                                }

                                await RecordFailureAsync(request, model, target, organizationId, started, timer.ElapsedMilliseconds,
                                    statusCode, code, type, false, cancellationToken.IsCancellationRequested,
                                    targetIndex, attempt, reservation?.Id ?? Guid.Empty, CancellationToken.None);
                                reservationFinalized = true;
                                return Result.Success(ErrorOutcome(request, model.Code, statusCode, code, message, type));
                            }

                            circuits.RecordSuccess(target.SupplierId.ToString());
                            if (request.Stream)
                            {
                                var streamingOutcome = new ModelInvocationOutcome(Guid.NewGuid(), (int)response.StatusCode,
                                    response.Content.Headers.ContentType?.ToString() ?? "text/event-stream", response, null,
                                    null, null, null, request.Protocol, model.Code,
                                    async (usage, completed, cancelled, timedOut, ct) =>
                                    {
                                        try
                                        {
                                            var status = cancelled ? 499 : timedOut ? 504 : completed ? 200 : 502;
                                            var cost = CalculateCost(target, usage.InputTokens, usage.OutputTokens, usage.CachedInputTokens);
                                            var cachedSavings = CalculateCachedSavings(target, usage.CachedInputTokens);
                                            var record = await RecordCallAndSettleAsync(CallInput(request, model, target, organizationId,
                                                started, timer.ElapsedMilliseconds, status, !cancelled && !timedOut && completed, usage, cost,
                                                cancelled ? "request_cancelled" : timedOut ? "request_timeout" : completed ? null : "stream_interrupted",
                                                cancelled ? "cancelled" : timedOut ? "timeout" : completed ? null : "stream", targetIndex, attempt,
                                                cancelled: cancelled, timedOut: timedOut, cancellationToken: ct,
                                                currency: target.Currency, exchangeRate: RateToBase(target, started),
                                                baseCurrency: reportCurrency, cachedSavings: cachedSavings),
                                                reservation?.Id ?? Guid.Empty,
                                                new UsageSettlement(1, usage.InputTokens, usage.OutputTokens, cost, target.Currency));
                                            if (record.IsFailure)
                                            {
                                                return Result<StreamingUsage>.Failure(record.Error!);
                                            }

                                            reservationFinalized = true;
                                            return record.Map(_ => usage);
                                        }
                                        finally
                                        {
                                            response.Dispose();
                                            ReleasePermit();
                                        }
                                    });
                                streamOwnsPermit = true;
                                streamOwnsReservation = true;
                                return Result.Success(streamingOutcome);
                            }

                            var bytes = await response.Content.ReadAsByteArrayAsync(timeout.Token);
                            var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/json";
                            response.Dispose();
                            var actualUsage = ExtractUsage(bytes, request.Protocol);
                            var actualCost = CalculateCost(target, actualUsage.InputTokens, actualUsage.OutputTokens, actualUsage.CachedInputTokens);
                            var cachedSavings = CalculateCachedSavings(target, actualUsage.CachedInputTokens);
                            var supplierCost = NormalizeSupplierCost(ExtractSupplierCost(bytes), target.Currency, started);
                            var billableCost = supplierCost ?? actualCost;
                            var recorded = await RecordCallAndSettleAsync(CallInput(request, model, target, organizationId, started,
                                timer.ElapsedMilliseconds, 200, true, actualUsage, actualCost, null, null, targetIndex, attempt,
                                cancellationToken: cancellationToken, supplierReportedCost: supplierCost,
                                currency: target.Currency, exchangeRate: RateToBase(target, started),
                                baseCurrency: reportCurrency, cachedSavings: cachedSavings),
                                reservation?.Id ?? Guid.Empty,
                                new UsageSettlement(1, actualUsage.InputTokens, actualUsage.OutputTokens, billableCost, target.Currency));
                            if (recorded.IsFailure)
                            {
                                return Result<ModelInvocationOutcome>.Failure(recorded.Error!);
                            }

                            reservationFinalized = true;
                            if (idempotencyKey is not null)
                            {
                                await idempotency.StoreAsync(idempotencyKey, bytes, TimeSpan.FromMinutes(5), cancellationToken);
                            }

                            return Result.Success(new ModelInvocationOutcome(Guid.NewGuid(), 200, contentType, null, bytes,
                                null, null, null, request.Protocol, model.Code));
                        }
                        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                        {
                            response?.Dispose();
                            await RecordFailureAsync(request, model, target, organizationId, started, timer.ElapsedMilliseconds,
                                499, "request_cancelled", "cancelled", true, true, targetIndex, attempt,
                                reservation?.Id ?? Guid.Empty, CancellationToken.None);
                            reservationFinalized = true;
                            throw;
                        }
                        catch (OperationCanceledException exception)
                        {
                            response?.Dispose();
                            lastException = exception;
                            circuits.RecordFailure(target.SupplierId.ToString());
                            if (attempt < maxAttempts)
                            {
                                await Task.Delay(Backoff(attempt), cancellationToken);
                                continue;
                            }

                            break;
                        }
                        catch (Exception exception) when (exception is HttpRequestException or JsonException)
                        {
                            response?.Dispose();
                            lastException = exception;
                            circuits.RecordFailure(target.SupplierId.ToString());
                            if (attempt < maxAttempts)
                            {
                                await Task.Delay(Backoff(attempt), cancellationToken);
                            }
                        }
                    }
                }
                finally
                {
                    if (!streamOwnsPermit)
                    {
                        ReleasePermit();
                    }
                }
            }

            var timedOut = lastException is OperationCanceledException;
            await RecordFailureAsync(request, model, selected, organizationId, started, timer.ElapsedMilliseconds,
                timedOut ? 504 : 503, timedOut ? "request_timeout" : "upstream_unavailable", timedOut ? "timeout" : "upstream",
                timedOut, cancellationToken.IsCancellationRequested, targets.Count - 1, maxAttempts,
                reservation?.Id ?? Guid.Empty, CancellationToken.None);
            reservationFinalized = true;
            return Result<ModelInvocationOutcome>.Failure(new ResultError(ResultErrorKind.Unavailable,
                timedOut ? "request_timeout" : overloaded ? "overloaded" : "upstream_unavailable",
                timedOut ? "The model request timed out." : overloaded ? "The upstream concurrency limit has been reached." : "No healthy upstream completed the request."));
        }
        catch (ApplicationException exception)
        {
            await ReleaseOwnedReservationAsync(reservation, reservationFinalized, streamOwnsReservation);
            return Result<ModelInvocationOutcome>.Failure(new ResultError(
                exception.StatusCode switch
                {
                    400 => ResultErrorKind.Validation,
                    401 => ResultErrorKind.Unauthorized,
                    403 => ResultErrorKind.Forbidden,
                    404 => ResultErrorKind.NotFound,
                    409 => ResultErrorKind.Conflict,
                    503 => ResultErrorKind.Unavailable,
                    _ => ResultErrorKind.Failure
                }, exception.Code, exception.Message));
        }
        catch (Exception)
        {
            await ReleaseOwnedReservationAsync(reservation, reservationFinalized, streamOwnsReservation);
            return Result<ModelInvocationOutcome>.Failure(new ResultError(ResultErrorKind.Failure,
                "internal_error", "The model invocation could not be completed."));
        }
    }

    private async Task ReleaseOwnedReservationAsync(UsageReservationLease? reservation, bool finalized, bool streamOwnsReservation)
    {
        if (reservation is { Reserved: true } && !finalized && !streamOwnsReservation)
        {
            await costs.ReleaseUsageAsync(reservation.Id, CancellationToken.None);
        }
    }

    private async Task PersistInvocationIntentAsync(ModelInvocationRequest request, ModelDefinition model,
        InvocationTarget target, Guid organizationId, DateTimeOffset started, long inputTokens, long outputTokens,
        int targetIndex, int attempt, Guid reservationId, string reportCurrency)
    {
        if (reservationId == Guid.Empty)
        {
            return;
        }

        var estimatedCost = EstimateTargetCost(target, inputTokens, outputTokens);
        var intent = CallInput(request, model, target, organizationId, started, 0, 502, false,
            new StreamingUsage(inputTokens, outputTokens), estimatedCost, "invocation_incomplete", "recovery",
            targetIndex, attempt, currency: target.Currency, exchangeRate: RateToBase(target, started),
            baseCurrency: reportCurrency);
        var result = await costs.MarkUsageSettlementPendingAsync(reservationId, intent,
            new UsageSettlement(1, inputTokens, outputTokens, estimatedCost, target.Currency), CancellationToken.None,
            clock.UtcNow + reliability.TotalTimeout + TimeSpan.FromMinutes(1));
        if (result.IsFailure)
        {
            throw new ApplicationException(503, "settlement-intent-failed",
                "The invocation could not be started because its settlement intent could not be persisted.");
        }
    }

    private async Task<Result<CallDetail>> RecordCallAndSettleAsync(CallRecordInput input, Guid reservationId,
        UsageSettlement settlement)
    {
        var linkedInput = input with { ReservationId = reservationId == Guid.Empty ? null : reservationId };
        // Once an upstream response exists, settlement must survive caller cancellation.
        var persistenceToken = CancellationToken.None;
        if (reservationId != Guid.Empty)
        {
            // The atomic attempt below still runs if this recovery write fails.
            await costs.MarkUsageSettlementPendingAsync(reservationId, linkedInput, settlement, persistenceToken,
                clock.UtcNow + reliability.TotalTimeout + TimeSpan.FromMinutes(1));
        }

        var result = await unitOfWork.InTransactionAsync(async () =>
        {
            var record = await telemetry.RecordCallAsync(linkedInput);
            if (record.IsFailure)
            {
                return record;
            }

            if (reservationId != Guid.Empty)
            {
                var settled = await costs.SettleUsageAsync(reservationId, settlement, persistenceToken);
                if (settled.IsFailure)
                {
                    return Result<CallDetail>.Failure(settled.Error!);
                }
            }

            return record;
        }, persistenceToken);

        if (result.IsFailure && !RequiresDurableSettlement(input, settlement) && reservationId != Guid.Empty)
        {
            await costs.ReleaseUsageAsync(reservationId, CancellationToken.None);
        }

        return result;
    }

    private static bool RequiresDurableSettlement(CallRecordInput input, UsageSettlement settlement) =>
        input.Success || input.InputTokens > 0 || input.OutputTokens > 0 || input.CachedInputTokens > 0 ||
        input.ReasoningTokens > 0 || settlement.Cost > 0;

    public Task<Result<StreamingUsage>> CompleteStreamingAsync(ModelInvocationOutcome outcome, StreamingUsage usage,
        bool completed, bool cancelled, bool timedOut = false, CancellationToken cancellationToken = default) =>
        outcome.CompleteAsync is null ? Task.FromResult(Result.Success(usage)) :
        outcome.CompleteAsync(usage, completed, cancelled, timedOut, cancellationToken);

    private async Task<IReadOnlyList<InvocationTarget>> ResolveTargetsAsync(ModelDefinition model, CatalogProtocol protocol,
        Guid organizationId, string traceId, long inputTokens, long outputTokens)
    {
        var targets = new List<InvocationTarget>();
        var personalRoutes = unitOfWork.Repository<PersonalRoute>().Query(r => r.PrimarySupplier, r => r.FallbackSupplier,
            r => r.PrimaryModelOffer, r => r.FallbackModelOffer).Where(r => r.EmployeeId == permissions.Current.SubjectId &&
                r.ModelName == model.Code && r.Status == EntityStatus.Enabled && r.StopReason == null).ToArray();
        if (personalRoutes.Length > 0)
        {
            foreach (var route in personalRoutes)
            {
                var candidates = new[]
                {
                    (Supplier: route.PrimarySupplier, Offer: route.PrimaryModelOffer),
                    (Supplier: route.FallbackSupplier, Offer: route.FallbackModelOffer)
                }.Where(pair => pair.Supplier is not null && pair.Offer is not null &&
                    pair.Supplier.Status == EntityStatus.Enabled && pair.Supplier.Healthy &&
                    pair.Supplier.Protocol == protocol && pair.Offer.Status == EntityStatus.Enabled &&
                    pair.Offer.SupplierId == pair.Supplier.Id).ToArray();
                var offers = candidates.Select(pair => pair.Offer!).DistinctBy(offer => offer.Id).ToArray();
                if (offers.Length == 0)
                {
                    continue;
                }

                var selectedOffer = route.SelectOffer(offers, inputTokens, outputTokens, currencies.DefaultCurrency,
                    (from, to) => currencies.Rate(from, to, clock.UtcNow));
                var selectedSupplier = candidates.First(pair => pair.Offer!.Id == selectedOffer.Id).Supplier!;

                var decision = System.Text.Json.JsonSerializer.Serialize(new
                {
                    routeId = route.Id,
                    strategy = route.Strategy.ToString(),
                    model = route.ModelName,
                    supplierId = selectedSupplier.Id,
                    modelOfferId = selectedOffer.Id,
                    explanation = "Employee personal route"
                });
                targets.Add(new InvocationTarget(selectedSupplier.Id, selectedSupplier.Id, selectedOffer.Id,
                    selectedOffer.UpstreamModelId, selectedSupplier.Name, selectedSupplier.Endpoint, protocol,
                    selectedOffer.InputPricePerMillion, selectedOffer.OutputPricePerMillion,
                    selectedOffer.CachedInputPerMillion, selectedOffer.Currency,
                    selectedSupplier.ZeroDataRetention, null, selectedSupplier, 0, 1, selectedSupplier.AverageLatencyMs, decision));
                foreach (var candidate in candidates.Where(pair => pair.Offer!.Id != selectedOffer.Id).DistinctBy(pair => pair.Offer!.Id))
                {
                    var fallback = candidate.Supplier!;
                    var fallbackOffer = candidate.Offer!;
                    targets.Add(new InvocationTarget(fallback.Id, fallback.Id, fallbackOffer.Id, fallbackOffer.UpstreamModelId,
                        fallback.Name, fallback.Endpoint, protocol, fallbackOffer.InputPricePerMillion,
                        fallbackOffer.OutputPricePerMillion, fallbackOffer.CachedInputPerMillion, fallbackOffer.Currency,
                        fallback.ZeroDataRetention, null, fallback, 1, 1,
                        fallback.AverageLatencyMs, decision));
                }
            }

            return targets;
        }

        var enterprise = await routing.ResolveEnterpriseRouteAsync(model.Code, organizationId, new Dictionary<string, string>(),
            inputTokens, outputTokens, traceId, permissions.Current.SessionId?.ToString(), model.Id);
        if (enterprise.IsSuccess)
        {
            var decision = enterprise.Value;
            foreach (var candidate in decision.Candidates.OrderByDescending(c => c.UpstreamId == decision.Selected.UpstreamId))
            {
                var upstreamModel = unitOfWork.Repository<ModelDefinition>().Query(m => m.Prices)
                    .Single(m => m.Id == candidate.ModelId);
                if (upstreamModel.Protocol != protocol)
                {
                    continue;
                }

                var supplier = unitOfWork.Repository<Supplier>().Query(s => s.Credentials).Single(s => s.Id == candidate.SupplierId);
                var credential = supplier.Credentials.FirstOrDefault(c => c.Status == EntityStatus.Enabled)
                                 ?? throw new ApplicationException(503, "credential_missing", "The supplier has no enabled credential.");
                targets.Add(new InvocationTarget(candidate.UpstreamId, supplier.Id, upstreamModel.Id, candidate.UpstreamModelId,
                    supplier.Name, supplier.Endpoint, protocol, candidate.InputPricePerMillion, candidate.OutputPricePerMillion,
                    candidate.CachedInputPerMillion, string.IsNullOrWhiteSpace(candidate.Currency) ? currencies.DefaultCurrency : candidate.Currency,
                    candidate.ZeroDataRetention, credential, null, candidate.Priority, candidate.Weight, candidate.AverageLatencyMs,
                    decision.DecisionJson));
            }
        }

        return targets;
    }

    private async Task<bool> IsSecurityPolicyAllowedAsync(InvocationTarget target, DataClassification classification,
        Guid organizationId, string traceId)
    {
        var policy = unitOfWork.Repository<SecurityPolicy>().Query()
            .Where(p => p.Enabled && (p.OrganizationId == organizationId || p.OrganizationId == null))
            .OrderByDescending(p => p.OrganizationId == organizationId).FirstOrDefault();
        if (policy is null)
        {
            return true;
        }

        if (!policy.MayEgress(classification, target.SupplierId))
        {
            await securityEvents.RecordAsync("egress.blocked", SecurityRisk.High, permissions.Current.SubjectId,
                permissions.Current.WorkloadIdentityId, organizationId, traceId, policy.Id.ToString());
            return false;
        }

        if (policy.ZeroDataRetention && !target.ZeroDataRetention)
        {
            await securityEvents.RecordAsync("retention.policy.conflict", SecurityRisk.Medium, permissions.Current.SubjectId,
                permissions.Current.WorkloadIdentityId, organizationId, traceId, policy.Id.ToString());
            return false;
        }

        return true;
    }

    private bool HasModelAccess(Guid modelId, Guid organizationId)
    {
        if (permissions.Current.IsPlatformAdmin)
        {
            return true;
        }

        var roleIds = unitOfWork.Repository<UserRole>().Query().Where(r => r.UserId == permissions.Current.SubjectId)
            .Select(r => r.RoleId).ToArray();
        var organizationIds = OrganizationHierarchy.GetSelfAndAncestorIds(unitOfWork, organizationId);
        var applicableGrants = unitOfWork.Repository<ModelGrant>().Query().Where(g => g.Enabled &&
            (g.UserId == permissions.Current.SubjectId ||
             (g.OrganizationId != null && organizationIds.Contains(g.OrganizationId.Value)) ||
             (g.RoleId != null && roleIds.Contains(g.RoleId.Value)))).ToArray();
        return applicableGrants.Length == 0 || applicableGrants.Any(g => g.ModelId == modelId);
    }

    private async Task RecordFailureAsync(ModelInvocationRequest request, ModelDefinition model, InvocationTarget target,
        Guid organizationId, DateTimeOffset started, long duration, int status, string code, string category,
        bool timedOut, bool cancelled, int failoverCount, int retryCount, Guid reservationId, CancellationToken cancellationToken)
    {
        var usage = new StreamingUsage();
        await RecordCallAndSettleAsync(CallInput(request, model, target, organizationId, started, duration, status,
                false, usage, 0, code, category, failoverCount, retryCount,
                cancelled: cancelled, timedOut: timedOut, cancellationToken: cancellationToken,
                currency: target.Currency, exchangeRate: RateToBase(target, started), baseCurrency: currencies.DefaultCurrency),
            reservationId, new UsageSettlement(1, 0, 0, 0, target.Currency));
    }

    private CallRecordInput CallInput(ModelInvocationRequest request, ModelDefinition model, InvocationTarget target,
        Guid organizationId, DateTimeOffset started, long duration, int status, bool success, StreamingUsage usage,
        decimal cost, string? errorCode, string? category, int failoverCount, int retryCount,
        CancellationToken cancellationToken = default, bool cancelled = false, bool timedOut = false,
        decimal? supplierReportedCost = null, string? currency = null, decimal exchangeRate = 1m,
        string? baseCurrency = null, decimal cachedSavings = 0)
    {
        var context = permissions.Current;
        var callCurrency = string.IsNullOrWhiteSpace(currency) ? target.Currency : currency;
        return new CallRecordInput(request.TraceId, model.Protocol, model.Code, target.UpstreamModelId,
            context.EmployeeId, context.WorkloadIdentityId, context.SessionId, organizationId,
            target.SupplierId, target.SupplierName, target.DecisionJson, status, success, usage.InputTokens,
            usage.OutputTokens, usage.CachedInputTokens, usage.ReasoningTokens, cost, callCurrency, supplierReportedCost,
            usage.FirstTokenLatencyMs, duration, retryCount, failoverCount, timedOut, cancelled,
            errorCode, category, request.WorkspaceId, request.AgentId, request.ResourceId, request.ResourceVersion,
            Hash(request.IdempotencyKey ?? string.Empty), exchangeRate, baseCurrency ?? currencies.DefaultCurrency,
            cachedSavings, StartedAt: started);
    }

    private static ModelInvocationOutcome ErrorOutcome(ModelInvocationRequest request, string model, int status,
        string code, string message, string type) =>
        new(Guid.NewGuid(), status, "application/json", null, null, code, message, type, request.Protocol, model);

    private static StreamingUsage ExtractUsage(byte[] bytes, CatalogProtocol protocol)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes);
            return Extract(document.RootElement, protocol);
        }
        catch (JsonException)
        {
            return new StreamingUsage();
        }
    }

    private static (decimal? Cost, string? Currency) ExtractSupplierCost(byte[] bytes)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            foreach (var path in new[]
            {
                (Scope: root, Property: "cost"),
                (Scope: root, Property: "total_cost"),
                (Scope: root.TryGetProperty("billing", out var billing) ? billing : default, Property: "total_cost"),
                (Scope: root.TryGetProperty("usage", out var usage) ? usage : default, Property: "cost")
            })
            {
                if (path.Scope.ValueKind == JsonValueKind.Object && path.Scope.TryGetProperty(path.Property, out var value) &&
                    value.TryGetDecimal(out var cost))
                {
                    var currency = path.Scope.TryGetProperty("currency", out var scopeCurrency) &&
                                   scopeCurrency.ValueKind == JsonValueKind.String
                        ? scopeCurrency.GetString()
                        : root.TryGetProperty("currency", out var rootCurrency) && rootCurrency.ValueKind == JsonValueKind.String
                            ? rootCurrency.GetString()
                            : null;
                    return (cost, currency);
                }
            }
        }
        catch (JsonException)
        {
        }

        return (null, null);
    }

    private decimal? NormalizeSupplierCost((decimal? Cost, string? Currency) reported, string targetCurrency, DateTimeOffset at)
    {
        if (reported.Cost is null or < 0)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(reported.Currency))
        {
            return reported.Cost;
        }

        var code = CurrencyConverter.Normalize(reported.Currency);
        if (code is null)
        {
            return null;
        }

        return string.Equals(code, targetCurrency, StringComparison.OrdinalIgnoreCase)
            ? reported.Cost
            : currencies.Convert(reported.Cost.Value, code, targetCurrency, at);
    }

    private static StreamingUsage Extract(JsonElement root, CatalogProtocol protocol)
    {
        if (!root.TryGetProperty("usage", out var usage) || usage.ValueKind != JsonValueKind.Object)
        {
            return new StreamingUsage();
        }

        var input = ReadLong(usage, "prompt_tokens", "input_tokens");
        var output = ReadLong(usage, "completion_tokens", "output_tokens");
        var cached = ReadLong(usage, "cache_read_input_tokens");
        if (usage.TryGetProperty("prompt_tokens_details", out var promptDetails))
        {
            cached = ReadLong(promptDetails, "cached_tokens");
        }
        else if (usage.TryGetProperty("input_tokens_details", out var inputDetails))
        {
            cached = ReadLong(inputDetails, "cached_tokens");
        }

        if (input == 0 && output == 0 && protocol is CatalogProtocol.Embeddings or CatalogProtocol.Rerank)
        {
            input = ReadLong(usage, "total_tokens");
        }

        var reasoning = ReadLong(usage, "reasoning_tokens");
        if (usage.TryGetProperty("completion_tokens_details", out var completionDetails))
        {
            reasoning = ReadLong(completionDetails, "reasoning_tokens");
        }
        else if (usage.TryGetProperty("output_tokens_details", out var outputDetails))
        {
            reasoning = ReadLong(outputDetails, "reasoning_tokens");
        }

        return new StreamingUsage(input, output, cached, reasoning);
    }

    private static async Task<(string Code, string Message, string Type)> ReadErrorAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.TryGetProperty("error", out var error))
            {
                var message = error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var m) ? m.ToString() : error.ToString();
                var type = error.ValueKind == JsonValueKind.Object && error.TryGetProperty("type", out var t) ? t.ToString() : "api_error";
                var code = error.ValueKind == JsonValueKind.Object && error.TryGetProperty("code", out var c) ? c.ToString() : type;
                return (Truncate(code), Truncate(message), type);
            }
        }
        catch (JsonException)
        {
        }

        return ("upstream_error", "The upstream model request failed.", "api_error");
    }

    private static string PathFor(CatalogProtocol protocol) => protocol switch
    {
        CatalogProtocol.OpenAiCompletions => "/chat/completions",
        CatalogProtocol.OpenAiResponses => "/responses",
        CatalogProtocol.AnthropicMessages => "/v1/messages",
        CatalogProtocol.Embeddings => "/embeddings",
        CatalogProtocol.Rerank => "/rerank",
        _ => throw new ApplicationException(400, "unsupported_protocol", "The protocol is not supported.")
    };

    private static string ContentType(CatalogProtocol protocol) => protocol == CatalogProtocol.AnthropicMessages
        ? "application/json" : "application/json";

    private static long EstimateInputTokens(JsonElement body) => Math.Max(1, Encoding.UTF8.GetByteCount(body.GetRawText()) / 4);

    private static int ReadOutputTokens(JsonElement body, int maximum)
    {
        foreach (var name in new[] { "max_tokens", "max_completion_tokens", "max_output_tokens" })
        {
            if (body.TryGetProperty(name, out var value) && value.TryGetInt32(out var tokens) && tokens > 0)
            {
                return Math.Min(tokens, maximum);
            }
        }

        return Math.Min(4096, maximum);
    }

    private static decimal EstimateTargetCost(InvocationTarget target, long input, long output) =>
        target.InputPricePerMillion is null || target.OutputPricePerMillion is null ? 0 :
            (input * target.InputPricePerMillion.Value + output * target.OutputPricePerMillion.Value) / 1_000_000m;

    private static decimal CalculateCost(InvocationTarget target, long input, long output, long cached)
    {
        if (target.InputPricePerMillion is null || target.OutputPricePerMillion is null)
        {
            return 0;
        }

        var cachedTokens = Math.Min(Math.Max(0, input), Math.Max(0, cached));
        var cachedPrice = target.CachedInputPerMillion ?? target.InputPricePerMillion.Value;
        return ((input - cachedTokens) * target.InputPricePerMillion.Value +
                cachedTokens * cachedPrice + output * target.OutputPricePerMillion.Value) / 1_000_000m;
    }

    private static decimal CalculateCachedSavings(InvocationTarget target, long cached)
    {
        if (target.InputPricePerMillion is null || target.CachedInputPerMillion is null || cached <= 0)
        {
            return 0;
        }

        var savings = cached * (target.InputPricePerMillion.Value - target.CachedInputPerMillion.Value) / 1_000_000m;
        return Math.Max(0, savings);
    }

    private decimal RateToBase(InvocationTarget target, DateTimeOffset at)
    {
        if (string.Equals(target.Currency, currencies.DefaultCurrency, StringComparison.OrdinalIgnoreCase))
        {
            return 1m;
        }

        var rate = currencies.Rate(target.Currency, currencies.DefaultCurrency, at);
        if (rate is not null)
        {
            return rate.Value;
        }

        if (target.InputPricePerMillion is null || target.OutputPricePerMillion is null)
        {
            return 1m;
        }

        throw new ApplicationException(409, "exchange_rate_missing",
            $"No exchange rate from {target.Currency} to {currencies.DefaultCurrency} is effective at {at:O}.");
    }

    private string? BuildIdempotencyKey(ModelInvocationRequest request) =>
        string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null :
        Hash($"{permissions.Current.SubjectId}:{permissions.Current.OrganizationId}:{request.IdempotencyKey}:{request.Body.GetRawText()}");

    private static bool IsFailoverStatus(HttpStatusCode status) => status is HttpStatusCode.TooManyRequests or HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;

    private static TimeSpan Backoff(int attempt) => TimeSpan.FromMilliseconds(100 * Math.Pow(2, attempt));

    private static string? ReadString(JsonElement body, string name) =>
        body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static long ReadLong(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.TryGetInt64(out var number))
            {
                return number;
            }
        }

        return 0;
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static string Truncate(string value) => value.Length <= 1024 ? value : value[..1024];

    private sealed record InvocationTarget(Guid UpstreamId, Guid SupplierId, Guid ModelId, string UpstreamModelId,
        string SupplierName, Uri Endpoint, CatalogProtocol Protocol, decimal? InputPricePerMillion,
        decimal? OutputPricePerMillion, decimal? CachedInputPerMillion, string Currency, bool ZeroDataRetention, SupplierCredential? EnterpriseCredential,
        PersonalSupplierEntity? PersonalSupplier, int Priority, int Weight, double AverageLatencyMs, string DecisionJson);
}

public interface IModelReliabilityPolicy
{
    int MaxRetries { get; }
    int MaxConcurrentRequests { get; }
    TimeSpan TotalTimeout { get; }
}

public sealed class ModelReliabilityPolicy : IModelReliabilityPolicy
{
    public int MaxRetries { get; set; } = 2;
    public int MaxConcurrentRequests { get; set; } = 10;
    public TimeSpan TotalTimeout { get; set; } = TimeSpan.FromSeconds(120);
}
