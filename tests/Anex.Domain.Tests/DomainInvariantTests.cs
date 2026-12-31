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
// Modified to cover converted route selection and locked call cost fields (2026-12-25).
// Modified to cover cached personal prices and reservation state transitions (2026-12-25).
// Modified to cover fractional monetary and whole-number quota limits (2026-12-29).
// Modified to cover pending reservation lease extension (2026-12-29).
// Modified to verify immutable session authentication context during refresh (2026-12-31).
// Modified to distinguish pending requests from recorded approval resolutions (2026-12-31).

using Anex.Domain;
using Anex.Domain.Catalog;
using Anex.Domain.Cost;
using Anex.Domain.Iam;
using Anex.Domain.Routing;
using Anex.Domain.Security;
using Anex.Domain.Telemetry;

namespace Anex.Domain.Tests;

public sealed class DomainInvariantTests
{
    [Fact]
    public void OrganizationMoveRejectsCycles()
    {
        var parents = new Dictionary<Guid, Guid?>
        {
            [Guid.NewGuid()] = null,
            [Guid.NewGuid()] = null,
            [Guid.NewGuid()] = null
        };
        var root = parents.Keys.First();
        var child = parents.Keys.Skip(1).First();
        var grandchild = parents.Keys.Last();
        parents[child] = root;
        parents[grandchild] = child;

        Assert.True(Organization.WouldCreateCycle(root, grandchild, parents));
        Assert.False(Organization.WouldCreateCycle(grandchild, root, parents));
    }

    [Theory]
    [InlineData("requested", false)]
    [InlineData("approved", true)]
    [InlineData("revoked", true)]
    public void ApprovalRecordsOnlySourceReportedResolutions(string status, bool resolved)
    {
        var now = DateTimeOffset.UtcNow;
        var approval = new ApprovalEvent(Guid.NewGuid(), "event", "source-approval", Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), "trace", "tool", status, now, "tool-source", "hash");
        approval.Resolve(status, "source-user", "source-reason", now.AddMinutes(1));
        Assert.Equal(status, approval.Status);
        Assert.Equal(resolved ? now.AddMinutes(1) : (DateTimeOffset?)null, approval.ResolvedAt);
        Assert.Equal(resolved ? "source-user" : null, approval.ApproverId);
    }

    [Fact]
    public void RefreshingASessionDoesNotReplaceItsOriginalAuthenticationContext()
    {
        var now = DateTimeOffset.UtcNow;
        var authenticatedAt = now.AddMinutes(-20).ToOffset(TimeSpan.FromHours(2));
        var session = new Session(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "cli", "model:invoke",
            now, now.AddHours(8), authenticatedAt, ["pwd", " pwd ", ""]);

        session.RotateAccessToken(now.AddMinutes(5), now.AddMinutes(20));

        Assert.Equal(authenticatedAt, session.AuthenticationTime);
        Assert.Equal(TimeSpan.Zero, session.AuthenticationTime!.Value.Offset);
        Assert.Equal(["pwd"], session.GetAuthenticationMethods());
        Assert.Empty(new Session(Guid.NewGuid(), session.UserId, session.DeviceId, session.OrganizationId, "cli", "model:invoke",
            now, now.AddHours(8)).GetAuthenticationMethods());
    }

    [Fact]
    public void RefreshTokenIsSingleUseAndReplayRevokesSession()
    {
        var now = DateTimeOffset.UtcNow;
        var session = new Session(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "cli", "model:invoke", now, now.AddHours(8));
        var token = new RefreshToken(Guid.NewGuid(), session.Id, "hash", now.AddHours(8));
        session.RefreshTokens.Add(token);

        token.Consume(Guid.NewGuid(), now);
        Assert.Throws<InvalidOperationException>(() => token.Consume(Guid.NewGuid(), now));
        session.RecordReplay(now);

        Assert.False(session.IsActive(now));
        Assert.Equal(1, session.ReplayCount);
        Assert.Equal(EntityStatus.Disabled, token.Status);
    }

    [Fact]
    public void PersonalRouteCostFallsBackToPriorityWhenPricesMissing()
    {
        var now = DateTimeOffset.UtcNow;
        var route = new PersonalRoute(Guid.NewGuid(), Guid.NewGuid(), "model", RouteStrategy.LowestCost,
            Guid.NewGuid(), Guid.NewGuid(), null, null);
        var primary = new PersonalModelOffer { Id = route.PrimaryModelOfferId, SupplierId = route.PrimarySupplierId, InputPricePerMillion = null };
        var priced = new PersonalModelOffer { Id = Guid.NewGuid(), SupplierId = route.PrimarySupplierId, InputPricePerMillion = 1, OutputPricePerMillion = 2 };

        Assert.Same(priced, route.SelectOffer([primary, priced], 100, 10));
        Assert.Same(primary, route.SelectOffer([primary], 100, 10));
    }

    [Fact]
    public void RouteGraphRejectsCyclesAndUnhealthySuppliers()
    {
        var now = DateTimeOffset.UtcNow;
        var route = new RouteDefinition(Guid.NewGuid(), "route", 1, now);
        var entry = route.AddNode(RouteNodeKind.ExposedModel, "model");
        var strategy = route.AddNode(RouteNodeKind.Strategy, "strategy", "{\"strategy\":\"Priority\"}");
        var supplierId = Guid.NewGuid();
        var supplier = route.AddNode(RouteNodeKind.Supplier, "supplier",
            "{\"supplierId\":\"" + supplierId + "\",\"modelId\":\"" + Guid.NewGuid() + "\"}");
        route.AddEdge(entry.Id, strategy.Id);
        route.AddEdge(strategy.Id, supplier.Id);
        route.AddEdge(supplier.Id, entry.Id);

        var issues = RouteGraphValidator.Validate(route, new HashSet<Guid> { Guid.NewGuid() },
            new HashSet<Guid> { supplierId }, new HashSet<Guid> { supplierId });
        Assert.Contains(issues, issue => issue.Contains("cycle", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ZeroRetentionOverridesContentRecordingAndLegalHoldOverridesDeletion()
    {
        var now = DateTimeOffset.UtcNow;
        var policy = new SecurityPolicy(Guid.NewGuid(), "policy", null, 30, 365, now);
        policy.Configure(false, true, 30, 365, DataClassification.Sensitive, null, now);
        Assert.True(policy.MayRetainContent);

        policy.Configure(true, true, 30, 365, DataClassification.Sensitive, null, now);
        Assert.False(policy.MayRetainContent);
        Assert.Equal(now, policy.ContextExpiry(now));

        var log = new AuditLog(Guid.NewGuid(), "action", "resource", "id", "actor", "Success", "trace", now, null);
        Assert.True(log.VerifyIntegrity());
        log.RetainUntil = now.AddDays(-1);
        Assert.True(log.CanDelete(now));
        log.LegalHold = true;
        Assert.False(log.CanDelete(now));
    }

    [Fact]
    public void SuccessfulCallsRemainSuccessfulUnlessARealFailureExists()
    {
        var now = DateTimeOffset.UtcNow;
        var success = new CallRecord(Guid.NewGuid(), "trace-success", ModelProtocol.OpenAiCompletions, "model", 200, now, now);
        success.SetFailure(null, "none", 0, 0, false, false);
        Assert.True(success.Success);
        Assert.Null(success.ErrorCode);
        Assert.Null(success.ErrorCategory);

        var upstreamError = new CallRecord(Guid.NewGuid(), "trace-error", ModelProtocol.OpenAiCompletions, "model", 200, now, now);
        upstreamError.SetFailure("upstream_error", "Upstream", 0, 0, false, false);
        Assert.False(upstreamError.Success);

        var timeout = new CallRecord(Guid.NewGuid(), "trace-timeout", ModelProtocol.OpenAiCompletions, "model", 200, now, now);
        timeout.SetFailure("none", null, 0, 0, true, false);
        Assert.False(timeout.Success);
        Assert.True(timeout.TimedOut);

        var httpFailure = new CallRecord(Guid.NewGuid(), "trace-http", ModelProtocol.OpenAiCompletions, "model", 500, now, now);
        httpFailure.SetFailure(null, null, 0, 0, false, false);
        Assert.False(httpFailure.Success);
    }

    [Fact]
    public void FileMetadataRejectsCredentialsAndInvalidHashes()
    {
        var now = DateTimeOffset.UtcNow;
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("content"u8.ToArray())).ToLowerInvariant();
        var file = new Anex.Domain.Gateway.FileRecord(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null,
            Guid.NewGuid(), Guid.NewGuid(), "supplier-file", "input.jsonl", "application/jsonl", 7, hash, "batch", "{}", now);
        file.MarkProcessing();
        file.MarkProcessed(now.AddDays(1));
        Assert.Equal("Processed", file.Status);
        Assert.Throws<ArgumentException>(() => new Anex.Domain.Gateway.FileRecord(Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), null, Guid.NewGuid(), Guid.NewGuid(), "supplier-file", "input.jsonl", "application/jsonl", 7,
            "invalid", "batch", "{}", now));
        Assert.Throws<ArgumentException>(() => new Anex.Domain.Gateway.FileRecord(Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), null, Guid.NewGuid(), Guid.NewGuid(), "supplier-file", "input.jsonl", "application/jsonl", 7,
            hash, "batch", "{\"accessToken\":\"secret\"}", now));
    }

    [Fact]
    public void QuotaRejectsByDefaultAndNotifyAllowRequiresExplicitConfiguration()
    {
        var quota = new Quota(Guid.NewGuid(), "requests", QuotaDimension.Requests, QuotaPeriod.Day, 10, null, null, null, null);
        Assert.False(quota.CanProceed(10, 1));

        quota.ConfigureRates(0, 0, 0, 0, OverQuotaPolicy.NotifyAndAllow, false);
        Assert.False(quota.CanProceed(10, 1));
        quota.ConfigureRates(0, 0, 0, 0, OverQuotaPolicy.NotifyAndAllow, true);
        Assert.True(quota.CanProceed(10, 1));
    }

    [Fact]
    public void AmountQuotasAllowFractionsWhileCountQuotasRequireWholeNumbers()
    {
        var amount = new Quota(Guid.NewGuid(), "amount", QuotaDimension.Amount, QuotaPeriod.Day, 0.75m,
            null, null, null, null, "CNY");
        Assert.Equal(0.75m, amount.Limit);
        Assert.False(amount.CanProceed(0.5m, 0.3m));

        Assert.Throws<ArgumentException>(() => new Quota(Guid.NewGuid(), "requests", QuotaDimension.Requests,
            QuotaPeriod.Day, 1.5m, null, null, null, null));
    }

    [Fact]
    public void AuditChecksumIncludesFinalOrganizationAssignment()
    {
        var now = DateTimeOffset.UtcNow;
        var log = new AuditLog(Guid.NewGuid(), "action", "resource", "id", "actor", "Success", "trace", now, null);
        var before = log.Checksum;
        var organizationId = Guid.NewGuid().ToString();
        log.SetOrganization(organizationId);
        Assert.True(log.VerifyIntegrity());
        Assert.NotEqual(before, log.Checksum);
    }

    [Fact]
    public void SecurityContextWithoutRetentionIsNotImmediatelyDeletable()
    {
        var now = DateTimeOffset.UtcNow;
        var securityEvent = new SecurityEvent(Guid.NewGuid(), "test", SecurityRisk.Low, null, null,
            Guid.NewGuid(), "trace", now);
        Assert.False(securityEvent.CanDelete(now.AddYears(1)));
        securityEvent.SetContext(null, null, now.AddDays(30));
        Assert.False(securityEvent.CanDelete(now));
        Assert.True(securityEvent.CanDelete(now.AddDays(31)));
    }

    [Fact]
    public void AuthorizationRequestCannotBeConsumedTwice()
    {
        var now = DateTimeOffset.UtcNow;
        var request = new Anex.Domain.Iam.AuthorizationRequest(Guid.NewGuid(), "client", "device", "http://localhost/callback",
            "challenge", "S256", "openid", now.AddMinutes(5), "protected", "nonce", true);
        request.AttachDeviceCode("hash");
        request.Complete(now);
        Assert.Throws<InvalidOperationException>(() => request.Complete(now));
    }

    [Fact]
    public void RolePresetsKeepEmployeeWorkloadAndReadOnlyRolesFreeOfManagementPermissions()
    {
        foreach (var preset in new[] { Permissions.Employee, Permissions.WorkloadOwner, Permissions.Finance, Permissions.ReadOnlyAuditor })
        {
            Assert.DoesNotContain(preset, permission => permission.EndsWith(":manage", StringComparison.Ordinal) ||
                permission == Permissions.SessionRevoke || permission == Permissions.PermissionManage);
        }

        Assert.Contains(Permissions.NodeAdmin, permission => permission == Permissions.UserManage);
        Assert.Contains(Permissions.NodeAdmin, permission => permission == Permissions.QuotaManage);
        Assert.DoesNotContain(Permissions.SecurityAuditor, permission => permission == Permissions.SecurityManage);
        Assert.Contains(Permissions.Finance, permission => permission == Permissions.CostRead);
    }

    [Fact]
    public void LowestCostRouteComparesConvertedCurrenciesAndSkipsMissingRates()
    {
        var now = DateTimeOffset.UtcNow;
        var route = new RouteDefinition(Guid.NewGuid(), "route", 1, now);
        var entry = route.AddNode(RouteNodeKind.ExposedModel, "model");
        var strategy = route.AddNode(RouteNodeKind.Strategy, "strategy", "{\"strategy\":\"LowestCost\"}");
        var usdNode = route.AddNode(RouteNodeKind.Supplier, "usd");
        var cnyNode = route.AddNode(RouteNodeKind.Supplier, "cny");
        route.AddEdge(entry.Id, strategy.Id);
        route.AddEdge(strategy.Id, usdNode.Id);
        route.AddEdge(strategy.Id, cnyNode.Id);
        var candidates = new Dictionary<Guid, RouteCandidate>
        {
            [usdNode.Id] = new(usdNode.Id, Guid.NewGuid(), Guid.NewGuid(), "usd", "USD supplier",
                ModelProtocol.OpenAiCompletions, 0, 1, 10, 1m, 1m, "USD", true, false, 0.5m),
            [cnyNode.Id] = new(cnyNode.Id, Guid.NewGuid(), Guid.NewGuid(), "cny", "CNY supplier",
                ModelProtocol.OpenAiCompletions, 0, 1, 10, 10m, 10m, "CNY", true, false)
        };
        var evaluator = new RouteEvaluator();

        var converted = evaluator.Evaluate(route, new RouteEvaluationInput("model", Guid.NewGuid(), new HashSet<Guid>(),
            new Dictionary<string, string>(), 1_000_000, 0, "trace", CostCurrency: "CNY",
            ExchangeRate: (from, to) => from == "USD" && to == "CNY" ? 7m : null), candidates);
        Assert.Equal(usdNode.Id, converted.Selected.UpstreamId);
        Assert.Equal(7m, converted.EstimatedCost);

        var missing = evaluator.Evaluate(route, new RouteEvaluationInput("model", Guid.NewGuid(), new HashSet<Guid>(),
            new Dictionary<string, string>(), 1_000_000, 0, "trace", CostCurrency: "CNY"), candidates);
        Assert.Equal(cnyNode.Id, missing.Selected.UpstreamId);

        var cached = candidates[usdNode.Id].EstimatedCost(1_000_000, 0, "CNY",
            (from, to) => from == "USD" && to == "CNY" ? 7m : null, cachedInputTokens: 1_000_000);
        Assert.Equal(3.5m, cached);
    }

    [Fact]
    public void PersonalRouteSelectsLowestConvertedOfferAndFallsBackWhenRateIsMissing()
    {
        var route = new PersonalRoute(Guid.NewGuid(), Guid.NewGuid(), "model", RouteStrategy.LowestCost,
            Guid.NewGuid(), Guid.NewGuid(), null, null);
        var primary = new PersonalModelOffer
        {
            Id = route.PrimaryModelOfferId,
            SupplierId = route.PrimarySupplierId,
            InputPricePerMillion = 10,
            OutputPricePerMillion = 10,
            Currency = "CNY"
        };
        var usd = new PersonalModelOffer
        {
            Id = Guid.NewGuid(),
            SupplierId = route.PrimarySupplierId,
            InputPricePerMillion = 1,
            OutputPricePerMillion = 1,
            Currency = "USD"
        };

        Assert.Same(usd, route.SelectOffer([primary, usd], 1_000_000, 0, "CNY",
            (from, to) => from == "USD" && to == "CNY" ? 7m : null));
        Assert.Same(primary, route.SelectOffer([primary, usd], 1_000_000, 0, "CNY"));
    }

    [Fact]
    public void CallRecordLocksNormalizedCostAndCachedSavings()
    {
        var now = DateTimeOffset.UtcNow;
        var call = new CallRecord(Guid.NewGuid(), "trace", ModelProtocol.OpenAiCompletions, "model", 200, now, now);
        call.RecordUsage(100, 50, 20, 0, 10m, "USD", 9m, 7m, "CNY", 2m);
        Assert.Equal("USD", call.Currency);
        Assert.Equal("CNY", call.BaseCurrency);
        Assert.Equal(7m, call.ExchangeRate);
        Assert.Equal(63m, call.NormalizedCost);
        Assert.Equal(14m, call.NormalizedCachedSavings);
    }

    [Fact]
    public void PersonalModelCachedPriceRequiresBasePrices()
    {
        var supplier = new PersonalSupplier(Guid.NewGuid(), Guid.NewGuid(), "Personal",
            ModelProtocol.OpenAiCompletions, new Uri("http://127.0.0.1:8787/v1"), "BearerToken", "protected");
        Assert.Throws<ArgumentException>(() => supplier.AddModel("cached-only", "cached-only", null, null, "CNY", 4096, 0.5m));
        Assert.Throws<ArgumentException>(() => supplier.AddModel("missing-output", "missing-output", 1m, null, "CNY", 4096, 0.5m));
        var offer = supplier.AddModel("valid", "valid", 1m, 2m, "CNY", 4096, 0.5m);
        Assert.Equal(0.5m, offer.CachedInputPerMillion);
    }

    [Fact]
    public void UsageReservationTransitionsAreOneWay()
    {
        var now = DateTimeOffset.UtcNow;
        var reservation = new UsageReservation(Guid.NewGuid(), Guid.NewGuid(), "trace", now, now.AddMinutes(5), now, "[]");
        reservation.Release(now.AddSeconds(1));
        reservation.Settle(now.AddSeconds(2));
        Assert.Equal(UsageReservation.ReleasedStatus, reservation.Status);
        Assert.True(reservation.IsReserved is false);
        var settled = new UsageReservation(Guid.NewGuid(), Guid.NewGuid(), "trace-2", now, now.AddMinutes(5), now, "[]");
        settled.Settle(now.AddSeconds(1));
        settled.Release(now.AddSeconds(2));
        Assert.Equal(UsageReservation.SettledStatus, settled.Status);
    }

    [Fact]
    public void PendingReservationLeaseOnlyExtendsForward()
    {
        var now = DateTimeOffset.UtcNow;
        var reservation = new UsageReservation(Guid.NewGuid(), Guid.NewGuid(), "trace", now, now.AddMinutes(5), now, "[]");
        reservation.MarkPendingSettlement("{}", "{}");

        reservation.Extend(now.AddMinutes(10));
        reservation.Extend(now.AddMinutes(2));

        Assert.Equal(now.AddMinutes(10), reservation.ExpiresAt);
        Assert.True(reservation.HasPendingSettlement);
        reservation.Settle(now.AddMinutes(11));
        Assert.False(reservation.HasPendingSettlement);
    }

    [Fact]
    public void AlertLifecycleRequiresResolutionBeforeClose()
    {
        var alert = new AlertEvent(Guid.NewGuid(), Guid.NewGuid(), "title", AlertCategory.Model, AlertSeverity.Warning,
            null, null, DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => alert.Close(DateTimeOffset.UtcNow));
        alert.Acknowledge("admin", DateTimeOffset.UtcNow);
        Assert.Equal(AlertStatus.Acknowledged, alert.Status);
        alert.Resolve("fixed", DateTimeOffset.UtcNow);
        alert.Close(DateTimeOffset.UtcNow);
        Assert.Equal(AlertStatus.Closed, alert.Status);
    }
}
