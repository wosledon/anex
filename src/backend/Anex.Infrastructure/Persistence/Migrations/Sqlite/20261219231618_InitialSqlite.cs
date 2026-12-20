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
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Anex.Infrastructure.Persistence.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261219231618_InitialSqlite : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AlertRules",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Category = table.Column<string>(type: "TEXT", nullable: false),
                Metric = table.Column<string>(type: "TEXT", nullable: false),
                Threshold = table.Column<string>(type: "TEXT", nullable: false),
                DurationSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                Severity = table.Column<string>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: true),
                ChannelsJson = table.Column<string>(type: "TEXT", nullable: true),
                RecipientsJson = table.Column<string>(type: "TEXT", nullable: true),
                SuppressionSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                EscalationMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AlertRules", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ApprovalEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                EventId = table.Column<string>(type: "TEXT", nullable: false),
                SourceApprovalId = table.Column<string>(type: "TEXT", nullable: false),
                EmployeeId = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                SessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                TraceId = table.Column<string>(type: "TEXT", nullable: false),
                ToolName = table.Column<string>(type: "TEXT", nullable: false),
                McpServer = table.Column<string>(type: "TEXT", nullable: true),
                McpTool = table.Column<string>(type: "TEXT", nullable: true),
                RiskLevel = table.Column<string>(type: "TEXT", nullable: false),
                ParameterSummaryHash = table.Column<string>(type: "TEXT", nullable: true),
                SourcePolicyId = table.Column<string>(type: "TEXT", nullable: true),
                SourcePolicyVersion = table.Column<string>(type: "TEXT", nullable: true),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                ApproverId = table.Column<string>(type: "TEXT", nullable: true),
                Reason = table.Column<string>(type: "TEXT", nullable: true),
                RequestedAt = table.Column<long>(type: "INTEGER", nullable: false),
                ResolvedAt = table.Column<long>(type: "INTEGER", nullable: true),
                SourceSystem = table.Column<string>(type: "TEXT", nullable: false),
                SignatureOrHash = table.Column<string>(type: "TEXT", nullable: false),
                ReceivedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AssetObservations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Kind = table.Column<string>(type: "TEXT", nullable: false),
                ResourceKey = table.Column<string>(type: "TEXT", nullable: false),
                ResourceId = table.Column<string>(type: "TEXT", nullable: true),
                ContentHash = table.Column<string>(type: "TEXT", nullable: true),
                InferredOrganizationId = table.Column<string>(type: "TEXT", nullable: true),
                FirstSeenAt = table.Column<long>(type: "INTEGER", nullable: false),
                LastSeenAt = table.Column<long>(type: "INTEGER", nullable: false),
                CallCount = table.Column<long>(type: "INTEGER", nullable: false),
                SuccessCount = table.Column<long>(type: "INTEGER", nullable: false),
                ActiveUserCount = table.Column<long>(type: "INTEGER", nullable: false),
                OrganizationCount = table.Column<long>(type: "INTEGER", nullable: false),
                AverageLatencyMs = table.Column<double>(type: "REAL", nullable: false),
                TotalCost = table.Column<string>(type: "TEXT", nullable: false),
                ReuseScore = table.Column<double>(type: "REAL", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                RecommendationJson = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssetObservations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Action = table.Column<string>(type: "TEXT", nullable: false),
                ResourceType = table.Column<string>(type: "TEXT", nullable: false),
                ResourceId = table.Column<string>(type: "TEXT", nullable: false),
                ActorId = table.Column<string>(type: "TEXT", nullable: false),
                Result = table.Column<string>(type: "TEXT", nullable: false),
                TraceId = table.Column<string>(type: "TEXT", nullable: false),
                Category = table.Column<string>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<string>(type: "TEXT", nullable: true),
                MetadataJson = table.Column<string>(type: "TEXT", nullable: false),
                OccurredAt = table.Column<long>(type: "INTEGER", nullable: false),
                PreviousHash = table.Column<string>(type: "TEXT", nullable: true),
                Checksum = table.Column<string>(type: "TEXT", nullable: false),
                RetainUntil = table.Column<long>(type: "INTEGER", nullable: true),
                LegalHold = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AuthorizationRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ClientId = table.Column<string>(type: "TEXT", nullable: false),
                DeviceId = table.Column<string>(type: "TEXT", nullable: true),
                RedirectUri = table.Column<string>(type: "TEXT", nullable: false),
                CodeChallenge = table.Column<string>(type: "TEXT", nullable: false),
                CodeChallengeMethod = table.Column<string>(type: "TEXT", nullable: false),
                ProtectedCodeVerifier = table.Column<string>(type: "TEXT", nullable: false),
                Nonce = table.Column<string>(type: "TEXT", nullable: false),
                Scopes = table.Column<string>(type: "TEXT", nullable: false),
                AuthorizationCodeHash = table.Column<string>(type: "TEXT", nullable: true),
                UserCodeHash = table.Column<string>(type: "TEXT", nullable: true),
                UserId = table.Column<Guid>(type: "TEXT", nullable: true),
                StateHash = table.Column<string>(type: "TEXT", nullable: true),
                NonceHash = table.Column<string>(type: "TEXT", nullable: true),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                ExpiresAt = table.Column<long>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                DeviceFlow = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuthorizationRequests", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Budgets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: true),
                ModelId = table.Column<Guid>(type: "TEXT", nullable: true),
                Amount = table.Column<string>(type: "TEXT", nullable: false),
                UsedAmount = table.Column<string>(type: "TEXT", nullable: false),
                Currency = table.Column<string>(type: "TEXT", nullable: false),
                PeriodStart = table.Column<long>(type: "INTEGER", nullable: false),
                PeriodEnd = table.Column<long>(type: "INTEGER", nullable: false),
                WarningThreshold = table.Column<string>(type: "TEXT", nullable: false),
                LegalHold = table.Column<bool>(type: "INTEGER", nullable: false),
                OverQuotaPolicy = table.Column<string>(type: "TEXT", nullable: false),
                NotifyAndAllowExplicitlyConfigured = table.Column<bool>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Budgets", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CallDetails",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TraceId = table.Column<string>(type: "TEXT", nullable: false),
                Protocol = table.Column<string>(type: "TEXT", nullable: false),
                ModelCode = table.Column<string>(type: "TEXT", nullable: false),
                UpstreamModelId = table.Column<string>(type: "TEXT", nullable: false),
                DeviceId = table.Column<string>(type: "TEXT", nullable: true),
                EmployeeId = table.Column<Guid>(type: "TEXT", nullable: true),
                WorkloadIdentityId = table.Column<Guid>(type: "TEXT", nullable: true),
                SessionId = table.Column<Guid>(type: "TEXT", nullable: true),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                SupplierId = table.Column<Guid>(type: "TEXT", nullable: true),
                SupplierName = table.Column<string>(type: "TEXT", nullable: true),
                RouteDecisionJson = table.Column<string>(type: "TEXT", nullable: true),
                StatusCode = table.Column<int>(type: "INTEGER", nullable: false),
                Success = table.Column<bool>(type: "INTEGER", nullable: false),
                ErrorCode = table.Column<string>(type: "TEXT", nullable: true),
                ErrorCategory = table.Column<string>(type: "TEXT", nullable: true),
                RetryCount = table.Column<int>(type: "INTEGER", nullable: false),
                FailoverCount = table.Column<int>(type: "INTEGER", nullable: false),
                InputTokens = table.Column<long>(type: "INTEGER", nullable: false),
                OutputTokens = table.Column<long>(type: "INTEGER", nullable: false),
                CachedInputTokens = table.Column<long>(type: "INTEGER", nullable: false),
                ReasoningTokens = table.Column<long>(type: "INTEGER", nullable: false),
                EstimatedCost = table.Column<string>(type: "TEXT", nullable: false),
                Currency = table.Column<string>(type: "TEXT", nullable: false),
                SupplierReportedCost = table.Column<string>(type: "TEXT", nullable: true),
                FirstTokenLatencyMs = table.Column<long>(type: "INTEGER", nullable: false),
                DurationMs = table.Column<long>(type: "INTEGER", nullable: false),
                TimedOut = table.Column<bool>(type: "INTEGER", nullable: false),
                Cancelled = table.Column<bool>(type: "INTEGER", nullable: false),
                StartedAt = table.Column<long>(type: "INTEGER", nullable: false),
                CompletedAt = table.Column<long>(type: "INTEGER", nullable: false),
                WorkspaceId = table.Column<string>(type: "TEXT", nullable: true),
                AgentId = table.Column<string>(type: "TEXT", nullable: true),
                ResourceId = table.Column<string>(type: "TEXT", nullable: true),
                ResourceVersion = table.Column<string>(type: "TEXT", nullable: true),
                IdempotencyKeyHash = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CallDetails", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ConfigVersions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Version = table.Column<int>(type: "INTEGER", nullable: false),
                SnapshotJson = table.Column<string>(type: "TEXT", nullable: false),
                ContentHash = table.Column<string>(type: "TEXT", nullable: false),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: false),
                RunMode = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                ValidationSummary = table.Column<string>(type: "TEXT", nullable: true),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                PublishedAt = table.Column<long>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ConfigVersions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CostAllocationRules",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                AllocationJson = table.Column<string>(type: "TEXT", nullable: false),
                Enabled = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CostAllocationRules", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Devices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Identifier = table.Column<string>(type: "TEXT", nullable: false),
                ClientType = table.Column<string>(type: "TEXT", nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", nullable: true),
                OperatingSystem = table.Column<string>(type: "TEXT", nullable: true),
                LocationHash = table.Column<string>(type: "TEXT", nullable: true),
                FirstSeenAt = table.Column<long>(type: "INTEGER", nullable: false),
                LastSeenAt = table.Column<long>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Devices", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ExchangeRates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                BaseCurrency = table.Column<string>(type: "TEXT", nullable: false),
                QuoteCurrency = table.Column<string>(type: "TEXT", nullable: false),
                Rate = table.Column<string>(type: "TEXT", nullable: false),
                EffectiveAt = table.Column<long>(type: "INTEGER", nullable: false),
                Source = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExchangeRates", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ModelAccessGrants",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ModelId = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: true),
                RoleId = table.Column<Guid>(type: "TEXT", nullable: true),
                UserId = table.Column<Guid>(type: "TEXT", nullable: true),
                Enabled = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModelAccessGrants", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NetworkAccessPolicies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                AllowedCidrsJson = table.Column<string>(type: "TEXT", nullable: true),
                DeniedCidrsJson = table.Column<string>(type: "TEXT", nullable: true),
                AllowPrivateNetworks = table.Column<bool>(type: "INTEGER", nullable: false),
                Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NetworkAccessPolicies", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Organizations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Code = table.Column<string>(type: "TEXT", nullable: false),
                ParentId = table.Column<Guid>(type: "TEXT", nullable: true),
                SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                ExternalId = table.Column<string>(type: "TEXT", nullable: true),
                ManagerEmployeeId = table.Column<Guid>(type: "TEXT", nullable: true),
                InheritancePolicyJson = table.Column<string>(type: "TEXT", nullable: true),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                InheritsParentPolicy = table.Column<bool>(type: "INTEGER", nullable: false),
                SyncConflictPending = table.Column<bool>(type: "INTEGER", nullable: false),
                UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Organizations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OrganizationSyncConflicts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                EntityType = table.Column<string>(type: "TEXT", nullable: false),
                EntityId = table.Column<string>(type: "TEXT", nullable: false),
                SourceValue = table.Column<string>(type: "TEXT", nullable: true),
                LocalValue = table.Column<string>(type: "TEXT", nullable: true),
                Resolution = table.Column<string>(type: "TEXT", nullable: false),
                ResolvedAt = table.Column<long>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrganizationSyncConflicts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                EventId = table.Column<string>(type: "TEXT", nullable: false),
                EventType = table.Column<string>(type: "TEXT", nullable: false),
                PayloadJson = table.Column<string>(type: "TEXT", nullable: false),
                OccurredAt = table.Column<long>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                AttemptCount = table.Column<int>(type: "INTEGER", nullable: false),
                NextAttemptAt = table.Column<long>(type: "INTEGER", nullable: true),
                DeliveredAt = table.Column<long>(type: "INTEGER", nullable: true),
                LastErrorCode = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Quotas",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Dimension = table.Column<string>(type: "TEXT", nullable: false),
                Period = table.Column<string>(type: "TEXT", nullable: false),
                Limit = table.Column<long>(type: "INTEGER", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: true),
                EmployeeId = table.Column<Guid>(type: "TEXT", nullable: true),
                WorkloadIdentityId = table.Column<Guid>(type: "TEXT", nullable: true),
                ModelId = table.Column<Guid>(type: "TEXT", nullable: true),
                RequestRatePerMinute = table.Column<int>(type: "INTEGER", nullable: false),
                TokenRatePerMinute = table.Column<int>(type: "INTEGER", nullable: false),
                ConcurrencyLimit = table.Column<int>(type: "INTEGER", nullable: false),
                QueueLimit = table.Column<int>(type: "INTEGER", nullable: false),
                OverQuotaPolicy = table.Column<string>(type: "TEXT", nullable: false),
                NotifyAndAllowExplicitlyConfigured = table.Column<bool>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Quotas", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RateLimitRules",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                SubjectType = table.Column<string>(type: "TEXT", nullable: false),
                SubjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                ModelId = table.Column<Guid>(type: "TEXT", nullable: true),
                SupplierId = table.Column<Guid>(type: "TEXT", nullable: true),
                RequestsPerSecond = table.Column<string>(type: "TEXT", nullable: true),
                InputTokensPerMinute = table.Column<long>(type: "INTEGER", nullable: true),
                OutputTokensPerMinute = table.Column<long>(type: "INTEGER", nullable: true),
                MaxConcurrentRequests = table.Column<int>(type: "INTEGER", nullable: true),
                QueuePolicy = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RateLimitRules", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ResourceContents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ResourceId = table.Column<Guid>(type: "TEXT", nullable: false),
                Version = table.Column<string>(type: "TEXT", nullable: false),
                Content = table.Column<string>(type: "TEXT", nullable: false),
                ContentHash = table.Column<string>(type: "TEXT", nullable: false),
                Classification = table.Column<string>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                RetainUntil = table.Column<long>(type: "INTEGER", nullable: true),
                LegalHold = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceContents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ResourceDefinitions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Kind = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Version = table.Column<string>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: true),
                ContentHash = table.Column<string>(type: "TEXT", nullable: true),
                OwnerUserId = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                Priority = table.Column<int>(type: "INTEGER", nullable: false),
                Source = table.Column<string>(type: "TEXT", nullable: true),
                DependenciesJson = table.Column<string>(type: "TEXT", nullable: true),
                ParameterSchemaJson = table.Column<string>(type: "TEXT", nullable: true),
                ConfigurationJson = table.Column<string>(type: "TEXT", nullable: true),
                CredentialReference = table.Column<string>(type: "TEXT", nullable: true),
                ContentStorageReference = table.Column<string>(type: "TEXT", nullable: true),
                Classification = table.Column<string>(type: "TEXT", nullable: false),
                RequestQuotaPerPeriod = table.Column<int>(type: "INTEGER", nullable: false),
                ConcurrentQuota = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceDefinitions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Roles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: false),
                IsSystem = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Roles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RouteDefinitions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Version = table.Column<int>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                PublishedAt = table.Column<long>(type: "INTEGER", nullable: true),
                PublishedBy = table.Column<string>(type: "TEXT", nullable: true),
                RolledBackFromVersion = table.Column<string>(type: "TEXT", nullable: true),
                Active = table.Column<bool>(type: "INTEGER", nullable: false),
                DefinitionJson = table.Column<string>(type: "TEXT", nullable: true),
                ReliabilityJson = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RouteDefinitions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SecurityEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                EventType = table.Column<string>(type: "TEXT", nullable: false),
                Risk = table.Column<string>(type: "TEXT", nullable: false),
                EmployeeId = table.Column<Guid>(type: "TEXT", nullable: true),
                WorkloadIdentityId = table.Column<Guid>(type: "TEXT", nullable: true),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                TraceId = table.Column<string>(type: "TEXT", nullable: false),
                OccurredAt = table.Column<long>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                PolicyId = table.Column<string>(type: "TEXT", nullable: true),
                MetadataHash = table.Column<string>(type: "TEXT", nullable: true),
                ContextReference = table.Column<string>(type: "TEXT", nullable: true),
                AssignedTo = table.Column<string>(type: "TEXT", nullable: true),
                Resolution = table.Column<string>(type: "TEXT", nullable: true),
                RetainUntil = table.Column<long>(type: "INTEGER", nullable: true),
                LegalHold = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SecurityEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SecurityPolicies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: true),
                Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                ZeroDataRetention = table.Column<bool>(type: "INTEGER", nullable: false),
                RecordRawContent = table.Column<bool>(type: "INTEGER", nullable: false),
                SecurityContextRetentionDays = table.Column<int>(type: "INTEGER", nullable: false),
                AuditRetentionDays = table.Column<int>(type: "INTEGER", nullable: false),
                DetectSensitiveData = table.Column<bool>(type: "INTEGER", nullable: false),
                DetectPromptInjection = table.Column<bool>(type: "INTEGER", nullable: false),
                ValidateToolParameters = table.Column<bool>(type: "INTEGER", nullable: false),
                ValidateOutputCompliance = table.Column<bool>(type: "INTEGER", nullable: false),
                MaximumEgressClassification = table.Column<string>(type: "TEXT", nullable: false),
                AllowedSupplierIdsJson = table.Column<string>(type: "TEXT", nullable: true),
                ClassificationRulesJson = table.Column<string>(type: "TEXT", nullable: true),
                SupplierPoliciesJson = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SecurityPolicies", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Suppliers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Protocol = table.Column<string>(type: "TEXT", nullable: false),
                Endpoint = table.Column<string>(type: "TEXT", nullable: false),
                Region = table.Column<string>(type: "TEXT", nullable: true),
                AuthenticationMode = table.Column<string>(type: "TEXT", nullable: false),
                ZeroDataRetention = table.Column<bool>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                Healthy = table.Column<bool>(type: "INTEGER", nullable: false),
                LastCheckedAt = table.Column<long>(type: "INTEGER", nullable: true),
                ErrorRate = table.Column<double>(type: "REAL", nullable: false),
                AverageLatencyMs = table.Column<double>(type: "REAL", nullable: false),
                DataPolicySummary = table.Column<string>(type: "TEXT", nullable: false),
                CredentialReference = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Suppliers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SystemSettings",
            columns: table => new
            {
                Key = table.Column<string>(type: "TEXT", nullable: false),
                ValueJson = table.Column<string>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                UpdatedBy = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SystemSettings", x => x.Key);
            });

        migrationBuilder.CreateTable(
            name: "UsageEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                EventId = table.Column<string>(type: "TEXT", nullable: false),
                SchemaVersion = table.Column<int>(type: "INTEGER", nullable: false),
                EventType = table.Column<string>(type: "TEXT", nullable: false),
                OccurredAt = table.Column<long>(type: "INTEGER", nullable: false),
                ReceivedAt = table.Column<long>(type: "INTEGER", nullable: false),
                EmployeeId = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                SessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                DeviceId = table.Column<string>(type: "TEXT", nullable: false),
                WorkspaceId = table.Column<string>(type: "TEXT", nullable: true),
                AgentId = table.Column<string>(type: "TEXT", nullable: true),
                TraceId = table.Column<string>(type: "TEXT", nullable: false),
                PayloadJson = table.Column<string>(type: "TEXT", nullable: false),
                PayloadHash = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UsageEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "UserDataScopes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SubjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                Kind = table.Column<string>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: true),
                WorkloadIdentityId = table.Column<Guid>(type: "TEXT", nullable: true),
                CustomScopeJson = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserDataScopes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WorkloadIdentities",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                OwnerUserId = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                CertificateThumbprint = table.Column<string>(type: "TEXT", nullable: false),
                QuotaId = table.Column<Guid>(type: "TEXT", nullable: true),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                LastUsedAt = table.Column<long>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkloadIdentities", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WorkspaceContexts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                EmployeeId = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                WorkspaceId = table.Column<string>(type: "TEXT", nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", nullable: false),
                ProjectCode = table.Column<string>(type: "TEXT", nullable: true),
                RepoRemoteHash = table.Column<string>(type: "TEXT", nullable: true),
                LocalPathHash = table.Column<string>(type: "TEXT", nullable: true),
                ActiveAgentId = table.Column<string>(type: "TEXT", nullable: true),
                ActiveResourcesJson = table.Column<string>(type: "TEXT", nullable: true),
                StartedAt = table.Column<long>(type: "INTEGER", nullable: false),
                LastSeenAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkspaceContexts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AlertEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                RuleId = table.Column<Guid>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                Category = table.Column<string>(type: "TEXT", nullable: false),
                Severity = table.Column<string>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: true),
                SecurityEventId = table.Column<Guid>(type: "TEXT", nullable: true),
                TriggeredAt = table.Column<long>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                AssignedTo = table.Column<string>(type: "TEXT", nullable: true),
                Resolution = table.Column<string>(type: "TEXT", nullable: true),
                AcknowledgedAt = table.Column<long>(type: "INTEGER", nullable: true),
                ResolvedAt = table.Column<long>(type: "INTEGER", nullable: true),
                OccurrenceCount = table.Column<int>(type: "INTEGER", nullable: false),
                EscalationLevel = table.Column<int>(type: "INTEGER", nullable: false),
                Suppressed = table.Column<bool>(type: "INTEGER", nullable: false),
                SuppressedUntil = table.Column<long>(type: "INTEGER", nullable: true),
                DeduplicationKey = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AlertEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_AlertEvents_AlertRules_RuleId",
                    column: x => x.RuleId,
                    principalTable: "AlertRules",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AssetRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Kind = table.Column<string>(type: "TEXT", nullable: false),
                ObservationId = table.Column<Guid>(type: "TEXT", nullable: false),
                ResourceId = table.Column<string>(type: "TEXT", nullable: false),
                ResourceVersion = table.Column<string>(type: "TEXT", nullable: false),
                OwnerUserId = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                SharingScope = table.Column<string>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: true),
                ContentHash = table.Column<string>(type: "TEXT", nullable: false),
                ContentPermissionsJson = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssetRecords", x => x.Id);
                table.ForeignKey(
                    name: "FK_AssetRecords_AssetObservations_ObservationId",
                    column: x => x.ObservationId,
                    principalTable: "AssetObservations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ConfigReleases",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ConfigVersionId = table.Column<Guid>(type: "TEXT", nullable: false),
                ReleaseType = table.Column<string>(type: "TEXT", nullable: false),
                ScopeJson = table.Column<string>(type: "TEXT", nullable: false),
                ConfirmationTokenHash = table.Column<string>(type: "TEXT", nullable: false),
                CreatedBy = table.Column<string>(type: "TEXT", nullable: false),
                ConfirmedBy = table.Column<string>(type: "TEXT", nullable: true),
                RollbackTargetVersion = table.Column<int>(type: "INTEGER", nullable: true),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                CompletedAt = table.Column<long>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ConfigReleases", x => x.Id);
                table.ForeignKey(
                    name: "FK_ConfigReleases_ConfigVersions_ConfigVersionId",
                    column: x => x.ConfigVersionId,
                    principalTable: "ConfigVersions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "OrganizationSyncRuns",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: true),
                Source = table.Column<string>(type: "TEXT", nullable: false),
                TriggerType = table.Column<string>(type: "TEXT", nullable: false),
                StartedAt = table.Column<long>(type: "INTEGER", nullable: false),
                CompletedAt = table.Column<long>(type: "INTEGER", nullable: true),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                CreatedCount = table.Column<int>(type: "INTEGER", nullable: false),
                UpdatedCount = table.Column<int>(type: "INTEGER", nullable: false),
                DisabledCount = table.Column<int>(type: "INTEGER", nullable: false),
                ConflictCount = table.Column<int>(type: "INTEGER", nullable: false),
                FailedCount = table.Column<int>(type: "INTEGER", nullable: false),
                ErrorCode = table.Column<string>(type: "TEXT", nullable: true),
                ErrorSummary = table.Column<string>(type: "TEXT", nullable: true),
                ChangesJson = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrganizationSyncRuns", x => x.Id);
                table.ForeignKey(
                    name: "FK_OrganizationSyncRuns_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Subject = table.Column<string>(type: "TEXT", nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", nullable: false),
                Email = table.Column<string>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                LastLoginAt = table.Column<long>(type: "INTEGER", nullable: true),
                AuthenticationMethods = table.Column<string>(type: "TEXT", nullable: true),
                UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
                table.ForeignKey(
                    name: "FK_Users_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "QuotaUsages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                QuotaId = table.Column<Guid>(type: "TEXT", nullable: false),
                PeriodStart = table.Column<long>(type: "INTEGER", nullable: false),
                PeriodEnd = table.Column<long>(type: "INTEGER", nullable: false),
                Used = table.Column<long>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<uint>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuotaUsages", x => x.Id);
                table.ForeignKey(
                    name: "FK_QuotaUsages_Quotas_QuotaId",
                    column: x => x.QuotaId,
                    principalTable: "Quotas",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ResourceAuthorizations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ResourceId = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: true),
                RoleId = table.Column<Guid>(type: "TEXT", nullable: true),
                UserId = table.Column<Guid>(type: "TEXT", nullable: true),
                CanViewContent = table.Column<bool>(type: "INTEGER", nullable: false),
                CanInvoke = table.Column<bool>(type: "INTEGER", nullable: false),
                CanExport = table.Column<bool>(type: "INTEGER", nullable: false),
                QuotaPerPeriod = table.Column<int>(type: "INTEGER", nullable: false),
                Enabled = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceAuthorizations", x => x.Id);
                table.ForeignKey(
                    name: "FK_ResourceAuthorizations_ResourceDefinitions_ResourceId",
                    column: x => x.ResourceId,
                    principalTable: "ResourceDefinitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RolePermissions",
            columns: table => new
            {
                RoleId = table.Column<Guid>(type: "TEXT", nullable: false),
                Permission = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RolePermissions", x => new { x.RoleId, x.Permission });
                table.ForeignKey(
                    name: "FK_RolePermissions_Roles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "Roles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RouteNodes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                RouteDefinitionId = table.Column<Guid>(type: "TEXT", nullable: false),
                Kind = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                ConfigurationJson = table.Column<string>(type: "TEXT", nullable: false),
                X = table.Column<double>(type: "REAL", nullable: false),
                Y = table.Column<double>(type: "REAL", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RouteNodes", x => x.Id);
                table.ForeignKey(
                    name: "FK_RouteNodes_RouteDefinitions_RouteDefinitionId",
                    column: x => x.RouteDefinitionId,
                    principalTable: "RouteDefinitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Models",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Code = table.Column<string>(type: "TEXT", nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: true),
                SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
                Protocol = table.Column<string>(type: "TEXT", nullable: false),
                UpstreamModelId = table.Column<string>(type: "TEXT", nullable: false),
                Capabilities = table.Column<string>(type: "TEXT", nullable: false),
                ContextLength = table.Column<int>(type: "INTEGER", nullable: false),
                MaxOutputTokens = table.Column<int>(type: "INTEGER", nullable: false),
                Version = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                ConfigurationSource = table.Column<string>(type: "TEXT", nullable: false),
                IsCustomOverride = table.Column<bool>(type: "INTEGER", nullable: false),
                AverageLatencyMs = table.Column<double>(type: "REAL", nullable: false),
                SuccessRate = table.Column<double>(type: "REAL", nullable: false),
                UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Models", x => x.Id);
                table.ForeignKey(
                    name: "FK_Models_Suppliers_SupplierId",
                    column: x => x.SupplierId,
                    principalTable: "Suppliers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SupplierCredentials",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                AuthenticationMode = table.Column<string>(type: "TEXT", nullable: false),
                EncryptedSecret = table.Column<string>(type: "TEXT", nullable: false),
                SecretReference = table.Column<string>(type: "TEXT", nullable: true),
                Endpoint = table.Column<string>(type: "TEXT", nullable: false),
                Region = table.Column<string>(type: "TEXT", nullable: true),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                UsageCount = table.Column<int>(type: "INTEGER", nullable: false),
                LastUsedAt = table.Column<long>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SupplierCredentials", x => x.Id);
                table.ForeignKey(
                    name: "FK_SupplierCredentials_Suppliers_SupplierId",
                    column: x => x.SupplierId,
                    principalTable: "Suppliers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PersonalSuppliers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                EmployeeId = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Protocol = table.Column<string>(type: "TEXT", nullable: false),
                Endpoint = table.Column<string>(type: "TEXT", nullable: false),
                Region = table.Column<string>(type: "TEXT", nullable: true),
                AuthenticationMode = table.Column<string>(type: "TEXT", nullable: false),
                EncryptedSecret = table.Column<string>(type: "TEXT", nullable: false),
                IsEnterpriseDefault = table.Column<bool>(type: "INTEGER", nullable: false),
                PolicyConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                ZeroDataRetention = table.Column<bool>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                Healthy = table.Column<bool>(type: "INTEGER", nullable: false),
                AverageLatencyMs = table.Column<double>(type: "REAL", nullable: false),
                UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                LastCheckedAt = table.Column<long>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PersonalSuppliers", x => x.Id);
                table.ForeignKey(
                    name: "FK_PersonalSuppliers_Users_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Sessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                DeviceId = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                ClientId = table.Column<string>(type: "TEXT", nullable: false),
                Scopes = table.Column<string>(type: "TEXT", nullable: false),
                StartedAt = table.Column<long>(type: "INTEGER", nullable: false),
                AccessExpiresAt = table.Column<long>(type: "INTEGER", nullable: false),
                RefreshExpiresAt = table.Column<long>(type: "INTEGER", nullable: false),
                LastActivityAt = table.Column<long>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                RevocationReason = table.Column<string>(type: "TEXT", nullable: true),
                RefreshCount = table.Column<int>(type: "INTEGER", nullable: false),
                ReplayCount = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sessions", x => x.Id);
                table.ForeignKey(
                    name: "FK_Sessions_Devices_DeviceId",
                    column: x => x.DeviceId,
                    principalTable: "Devices",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Sessions_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserRoles",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                RoleId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_UserRoles_Roles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "Roles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_UserRoles_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RouteEdges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                RouteDefinitionId = table.Column<Guid>(type: "TEXT", nullable: false),
                SourceNodeId = table.Column<Guid>(type: "TEXT", nullable: false),
                TargetNodeId = table.Column<Guid>(type: "TEXT", nullable: false),
                Weight = table.Column<int>(type: "INTEGER", nullable: false),
                Priority = table.Column<int>(type: "INTEGER", nullable: false),
                ConditionJson = table.Column<string>(type: "TEXT", nullable: true),
                FailoverOrder = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RouteEdges", x => x.Id);
                table.ForeignKey(
                    name: "FK_RouteEdges_RouteDefinitions_RouteDefinitionId",
                    column: x => x.RouteDefinitionId,
                    principalTable: "RouteDefinitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RouteEdges_RouteNodes_SourceNodeId",
                    column: x => x.SourceNodeId,
                    principalTable: "RouteNodes",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_RouteEdges_RouteNodes_TargetNodeId",
                    column: x => x.TargetNodeId,
                    principalTable: "RouteNodes",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "ModelAliases",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ModelId = table.Column<Guid>(type: "TEXT", nullable: false),
                Alias = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModelAliases", x => x.Id);
                table.ForeignKey(
                    name: "FK_ModelAliases_Models_ModelId",
                    column: x => x.ModelId,
                    principalTable: "Models",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ModelPrices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ModelId = table.Column<Guid>(type: "TEXT", nullable: false),
                InputPerMillion = table.Column<string>(type: "TEXT", nullable: false),
                OutputPerMillion = table.Column<string>(type: "TEXT", nullable: false),
                CachedInputPerMillion = table.Column<string>(type: "TEXT", nullable: true),
                Currency = table.Column<string>(type: "TEXT", nullable: false),
                EffectiveFrom = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModelPrices", x => x.Id);
                table.ForeignKey(
                    name: "FK_ModelPrices_Models_ModelId",
                    column: x => x.ModelId,
                    principalTable: "Models",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PersonalModelOffers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
                ModelName = table.Column<string>(type: "TEXT", nullable: false),
                UpstreamModelId = table.Column<string>(type: "TEXT", nullable: false),
                InputPricePerMillion = table.Column<string>(type: "TEXT", nullable: true),
                OutputPricePerMillion = table.Column<string>(type: "TEXT", nullable: true),
                Currency = table.Column<string>(type: "TEXT", nullable: false),
                ContextLength = table.Column<int>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PersonalModelOffers", x => x.Id);
                table.ForeignKey(
                    name: "FK_PersonalModelOffers_PersonalSuppliers_SupplierId",
                    column: x => x.SupplierId,
                    principalTable: "PersonalSuppliers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RefreshTokens",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                TokenHash = table.Column<string>(type: "TEXT", nullable: false),
                IssuedAt = table.Column<long>(type: "INTEGER", nullable: false),
                ExpiresAt = table.Column<long>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                ReplacedById = table.Column<Guid>(type: "TEXT", nullable: true),
                RevocationReason = table.Column<string>(type: "TEXT", nullable: true),
                ConsumedAt = table.Column<long>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RefreshTokens", x => x.Id);
                table.ForeignKey(
                    name: "FK_RefreshTokens_Sessions_SessionId",
                    column: x => x.SessionId,
                    principalTable: "Sessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PersonalRoutes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                EmployeeId = table.Column<Guid>(type: "TEXT", nullable: false),
                ModelName = table.Column<string>(type: "TEXT", nullable: false),
                Strategy = table.Column<string>(type: "TEXT", nullable: false),
                PrimarySupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
                PrimaryModelOfferId = table.Column<Guid>(type: "TEXT", nullable: false),
                FallbackSupplierId = table.Column<Guid>(type: "TEXT", nullable: true),
                FallbackModelOfferId = table.Column<Guid>(type: "TEXT", nullable: true),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                StopReason = table.Column<string>(type: "TEXT", nullable: true),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PersonalRoutes", x => x.Id);
                table.ForeignKey(
                    name: "FK_PersonalRoutes_PersonalModelOffers_FallbackModelOfferId",
                    column: x => x.FallbackModelOfferId,
                    principalTable: "PersonalModelOffers",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_PersonalRoutes_PersonalModelOffers_PrimaryModelOfferId",
                    column: x => x.PrimaryModelOfferId,
                    principalTable: "PersonalModelOffers",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_PersonalRoutes_PersonalSuppliers_FallbackSupplierId",
                    column: x => x.FallbackSupplierId,
                    principalTable: "PersonalSuppliers",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_PersonalRoutes_PersonalSuppliers_PrimarySupplierId",
                    column: x => x.PrimarySupplierId,
                    principalTable: "PersonalSuppliers",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_PersonalRoutes_Users_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Users",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_PersonalRoutes_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_AlertEvents_OrganizationId_Status",
            table: "AlertEvents",
            columns: new[] { "OrganizationId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_AlertEvents_RuleId",
            table: "AlertEvents",
            column: "RuleId");

        migrationBuilder.CreateIndex(
            name: "IX_AlertRules_Category_Metric",
            table: "AlertRules",
            columns: new[] { "Category", "Metric" });

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalEvents_EventId",
            table: "ApprovalEvents",
            column: "EventId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalEvents_TraceId",
            table: "ApprovalEvents",
            column: "TraceId");

        migrationBuilder.CreateIndex(
            name: "IX_AssetObservations_Kind_ResourceKey",
            table: "AssetObservations",
            columns: new[] { "Kind", "ResourceKey" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AssetRecords_ObservationId",
            table: "AssetRecords",
            column: "ObservationId");

        migrationBuilder.CreateIndex(
            name: "IX_AssetRecords_ResourceId_ResourceVersion",
            table: "AssetRecords",
            columns: new[] { "ResourceId", "ResourceVersion" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_OrganizationId_OccurredAt",
            table: "AuditLogs",
            columns: new[] { "OrganizationId", "OccurredAt" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_TraceId",
            table: "AuditLogs",
            column: "TraceId");

        migrationBuilder.CreateIndex(
            name: "IX_AuthorizationRequests_AuthorizationCodeHash",
            table: "AuthorizationRequests",
            column: "AuthorizationCodeHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AuthorizationRequests_UserCodeHash",
            table: "AuthorizationRequests",
            column: "UserCodeHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Budgets_OrganizationId_PeriodStart_PeriodEnd",
            table: "Budgets",
            columns: new[] { "OrganizationId", "PeriodStart", "PeriodEnd" });

        migrationBuilder.CreateIndex(
            name: "IX_CallDetails_EmployeeId_StartedAt",
            table: "CallDetails",
            columns: new[] { "EmployeeId", "StartedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_CallDetails_OrganizationId_StartedAt",
            table: "CallDetails",
            columns: new[] { "OrganizationId", "StartedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_CallDetails_TraceId",
            table: "CallDetails",
            column: "TraceId");

        migrationBuilder.CreateIndex(
            name: "IX_CallDetails_WorkloadIdentityId_StartedAt",
            table: "CallDetails",
            columns: new[] { "WorkloadIdentityId", "StartedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ConfigReleases_ConfigVersionId",
            table: "ConfigReleases",
            column: "ConfigVersionId");

        migrationBuilder.CreateIndex(
            name: "IX_ConfigVersions_Version",
            table: "ConfigVersions",
            column: "Version",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Devices_Identifier_ClientType",
            table: "Devices",
            columns: new[] { "Identifier", "ClientType" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ExchangeRates_BaseCurrency_QuoteCurrency_EffectiveAt",
            table: "ExchangeRates",
            columns: new[] { "BaseCurrency", "QuoteCurrency", "EffectiveAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ModelAccessGrants_ModelId_OrganizationId_RoleId_UserId",
            table: "ModelAccessGrants",
            columns: new[] { "ModelId", "OrganizationId", "RoleId", "UserId" });

        migrationBuilder.CreateIndex(
            name: "IX_ModelAliases_ModelId_Alias",
            table: "ModelAliases",
            columns: new[] { "ModelId", "Alias" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ModelPrices_ModelId_EffectiveFrom",
            table: "ModelPrices",
            columns: new[] { "ModelId", "EffectiveFrom" });

        migrationBuilder.CreateIndex(
            name: "IX_Models_Code",
            table: "Models",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Models_SupplierId",
            table: "Models",
            column: "SupplierId");

        migrationBuilder.CreateIndex(
            name: "IX_Organizations_Code",
            table: "Organizations",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Organizations_ParentId",
            table: "Organizations",
            column: "ParentId");

        migrationBuilder.CreateIndex(
            name: "IX_OrganizationSyncRuns_OrganizationId",
            table: "OrganizationSyncRuns",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxEvents_EventId",
            table: "OutboxEvents",
            column: "EventId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxEvents_Status_NextAttemptAt",
            table: "OutboxEvents",
            columns: new[] { "Status", "NextAttemptAt" });

        migrationBuilder.CreateIndex(
            name: "IX_PersonalModelOffers_SupplierId_ModelName",
            table: "PersonalModelOffers",
            columns: new[] { "SupplierId", "ModelName" });

        migrationBuilder.CreateIndex(
            name: "IX_PersonalRoutes_EmployeeId_ModelName",
            table: "PersonalRoutes",
            columns: new[] { "EmployeeId", "ModelName" });

        migrationBuilder.CreateIndex(
            name: "IX_PersonalRoutes_FallbackModelOfferId",
            table: "PersonalRoutes",
            column: "FallbackModelOfferId");

        migrationBuilder.CreateIndex(
            name: "IX_PersonalRoutes_FallbackSupplierId",
            table: "PersonalRoutes",
            column: "FallbackSupplierId");

        migrationBuilder.CreateIndex(
            name: "IX_PersonalRoutes_PrimaryModelOfferId",
            table: "PersonalRoutes",
            column: "PrimaryModelOfferId");

        migrationBuilder.CreateIndex(
            name: "IX_PersonalRoutes_PrimarySupplierId",
            table: "PersonalRoutes",
            column: "PrimarySupplierId");

        migrationBuilder.CreateIndex(
            name: "IX_PersonalRoutes_UserId",
            table: "PersonalRoutes",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_PersonalSuppliers_EmployeeId_Name",
            table: "PersonalSuppliers",
            columns: new[] { "EmployeeId", "Name" });

        migrationBuilder.CreateIndex(
            name: "IX_Quotas_OrganizationId_EmployeeId_WorkloadIdentityId_ModelId",
            table: "Quotas",
            columns: new[] { "OrganizationId", "EmployeeId", "WorkloadIdentityId", "ModelId" });

        migrationBuilder.CreateIndex(
            name: "IX_QuotaUsages_QuotaId_PeriodStart_PeriodEnd",
            table: "QuotaUsages",
            columns: new[] { "QuotaId", "PeriodStart", "PeriodEnd" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RateLimitRules_SubjectType_SubjectId",
            table: "RateLimitRules",
            columns: new[] { "SubjectType", "SubjectId" });

        migrationBuilder.CreateIndex(
            name: "IX_RefreshTokens_SessionId",
            table: "RefreshTokens",
            column: "SessionId");

        migrationBuilder.CreateIndex(
            name: "IX_RefreshTokens_TokenHash",
            table: "RefreshTokens",
            column: "TokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ResourceAuthorizations_ResourceId",
            table: "ResourceAuthorizations",
            column: "ResourceId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceContents_ResourceId_Version",
            table: "ResourceContents",
            columns: new[] { "ResourceId", "Version" });

        migrationBuilder.CreateIndex(
            name: "IX_ResourceDefinitions_Kind_Name_Version",
            table: "ResourceDefinitions",
            columns: new[] { "Kind", "Name", "Version" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Roles_Name",
            table: "Roles",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RouteDefinitions_Name_Version",
            table: "RouteDefinitions",
            columns: new[] { "Name", "Version" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RouteEdges_RouteDefinitionId",
            table: "RouteEdges",
            column: "RouteDefinitionId");

        migrationBuilder.CreateIndex(
            name: "IX_RouteEdges_SourceNodeId",
            table: "RouteEdges",
            column: "SourceNodeId");

        migrationBuilder.CreateIndex(
            name: "IX_RouteEdges_TargetNodeId",
            table: "RouteEdges",
            column: "TargetNodeId");

        migrationBuilder.CreateIndex(
            name: "IX_RouteNodes_RouteDefinitionId",
            table: "RouteNodes",
            column: "RouteDefinitionId");

        migrationBuilder.CreateIndex(
            name: "IX_SecurityEvents_OrganizationId_OccurredAt",
            table: "SecurityEvents",
            columns: new[] { "OrganizationId", "OccurredAt" });

        migrationBuilder.CreateIndex(
            name: "IX_SecurityEvents_TraceId",
            table: "SecurityEvents",
            column: "TraceId");

        migrationBuilder.CreateIndex(
            name: "IX_SecurityPolicies_OrganizationId",
            table: "SecurityPolicies",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Sessions_DeviceId",
            table: "Sessions",
            column: "DeviceId");

        migrationBuilder.CreateIndex(
            name: "IX_Sessions_UserId_Status",
            table: "Sessions",
            columns: new[] { "UserId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_SupplierCredentials_SupplierId",
            table: "SupplierCredentials",
            column: "SupplierId");

        migrationBuilder.CreateIndex(
            name: "IX_Suppliers_Name",
            table: "Suppliers",
            column: "Name");

        migrationBuilder.CreateIndex(
            name: "IX_UsageEvents_EmployeeId_EventId",
            table: "UsageEvents",
            columns: new[] { "EmployeeId", "EventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UsageEvents_OrganizationId_OccurredAt",
            table: "UsageEvents",
            columns: new[] { "OrganizationId", "OccurredAt" });

        migrationBuilder.CreateIndex(
            name: "IX_UsageEvents_TraceId",
            table: "UsageEvents",
            column: "TraceId");

        migrationBuilder.CreateIndex(
            name: "IX_UserDataScopes_SubjectId",
            table: "UserDataScopes",
            column: "SubjectId");

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_RoleId",
            table: "UserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_Users_OrganizationId",
            table: "Users",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Users_Subject",
            table: "Users",
            column: "Subject",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WorkloadIdentities_Name",
            table: "WorkloadIdentities",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WorkspaceContexts_EmployeeId_WorkspaceId",
            table: "WorkspaceContexts",
            columns: new[] { "EmployeeId", "WorkspaceId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AlertEvents");

        migrationBuilder.DropTable(
            name: "ApprovalEvents");

        migrationBuilder.DropTable(
            name: "AssetRecords");

        migrationBuilder.DropTable(
            name: "AuditLogs");

        migrationBuilder.DropTable(
            name: "AuthorizationRequests");

        migrationBuilder.DropTable(
            name: "Budgets");

        migrationBuilder.DropTable(
            name: "CallDetails");

        migrationBuilder.DropTable(
            name: "ConfigReleases");

        migrationBuilder.DropTable(
            name: "CostAllocationRules");

        migrationBuilder.DropTable(
            name: "ExchangeRates");

        migrationBuilder.DropTable(
            name: "ModelAccessGrants");

        migrationBuilder.DropTable(
            name: "ModelAliases");

        migrationBuilder.DropTable(
            name: "ModelPrices");

        migrationBuilder.DropTable(
            name: "NetworkAccessPolicies");

        migrationBuilder.DropTable(
            name: "OrganizationSyncConflicts");

        migrationBuilder.DropTable(
            name: "OrganizationSyncRuns");

        migrationBuilder.DropTable(
            name: "OutboxEvents");

        migrationBuilder.DropTable(
            name: "PersonalRoutes");

        migrationBuilder.DropTable(
            name: "QuotaUsages");

        migrationBuilder.DropTable(
            name: "RateLimitRules");

        migrationBuilder.DropTable(
            name: "RefreshTokens");

        migrationBuilder.DropTable(
            name: "ResourceAuthorizations");

        migrationBuilder.DropTable(
            name: "ResourceContents");

        migrationBuilder.DropTable(
            name: "RolePermissions");

        migrationBuilder.DropTable(
            name: "RouteEdges");

        migrationBuilder.DropTable(
            name: "SecurityEvents");

        migrationBuilder.DropTable(
            name: "SecurityPolicies");

        migrationBuilder.DropTable(
            name: "SupplierCredentials");

        migrationBuilder.DropTable(
            name: "SystemSettings");

        migrationBuilder.DropTable(
            name: "UsageEvents");

        migrationBuilder.DropTable(
            name: "UserDataScopes");

        migrationBuilder.DropTable(
            name: "UserRoles");

        migrationBuilder.DropTable(
            name: "WorkloadIdentities");

        migrationBuilder.DropTable(
            name: "WorkspaceContexts");

        migrationBuilder.DropTable(
            name: "AlertRules");

        migrationBuilder.DropTable(
            name: "AssetObservations");

        migrationBuilder.DropTable(
            name: "ConfigVersions");

        migrationBuilder.DropTable(
            name: "Models");

        migrationBuilder.DropTable(
            name: "PersonalModelOffers");

        migrationBuilder.DropTable(
            name: "Quotas");

        migrationBuilder.DropTable(
            name: "Sessions");

        migrationBuilder.DropTable(
            name: "ResourceDefinitions");

        migrationBuilder.DropTable(
            name: "RouteNodes");

        migrationBuilder.DropTable(
            name: "Roles");

        migrationBuilder.DropTable(
            name: "Suppliers");

        migrationBuilder.DropTable(
            name: "PersonalSuppliers");

        migrationBuilder.DropTable(
            name: "Devices");

        migrationBuilder.DropTable(
            name: "RouteDefinitions");

        migrationBuilder.DropTable(
            name: "Users");

        migrationBuilder.DropTable(
            name: "Organizations");
    }
}
