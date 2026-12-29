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
// Modified to add scoped API key authentication (2026-12-23).
// Modified to route device authorization through the signed-in user (2026-12-25).

import { type ReactNode } from 'react'
import { Navigate, Outlet, Route, Routes, useLocation } from 'react-router-dom'
import { ConsoleLayout } from './shared/components/ConsoleLayout'
import { LoginPage } from './shared/components/LoginPage'
import { DeviceApprovalPage } from './shared/components/DeviceApprovalPage'
import { AuthCallbackPage, ForbiddenPage, NotFoundPage } from './shared/components/AuthPages'
import { useAuth } from './shared/auth'
import { canAny, type Permission } from './shared/permissions'
import { OverviewPage } from './admin/pages/OverviewPage'
import { CallsPage } from './admin/pages/CallsPage'
import { SuppliersPage } from './admin/pages/SuppliersPage'
import { RoutingPage } from './admin/pages/RoutingPage'
import { OrganizationsPage } from './admin/pages/OrganizationsPage'
import { UsersPage } from './admin/pages/UsersPage'
import { MigrationPage } from './admin/pages/MigrationPage'
import { SyncPage } from './admin/pages/SyncPage'
import { PermissionsPage } from './admin/pages/PermissionsPage'
import { WorkloadsPage } from './admin/pages/WorkloadsPage'
import { DevicesPage as AdminDevicesPage } from './admin/pages/DevicesPage'
import { AssetInsightsPage } from './admin/pages/AssetInsightsPage'
import { AssetCatalogPage } from './admin/pages/AssetCatalogPage'
import { AgentsPage, McpPage, PromptsPage, SkillsPage, ToolsPage } from './admin/pages/ResourcesPage'
import { CostsPage as AdminCostsPage } from './admin/pages/CostsPage'
import { BudgetsPage } from './admin/pages/BudgetsPage'
import { QuotasPage as AdminQuotasPage } from './admin/pages/QuotasPage'
import { RateLimitsPage } from './admin/pages/RateLimitsPage'
import { SecurityPage } from './admin/pages/SecurityPage'
import { RetentionPage } from './admin/pages/RetentionPage'
import { LegalHoldPage } from './admin/pages/LegalHoldPage'
import { CompliancePage } from './admin/pages/CompliancePage'
import { AlertsPage } from './admin/pages/AlertsPage'
import { AuditLogsPage } from './admin/pages/AuditLogsPage'
import { DeveloperPortalPage } from './admin/pages/DeveloperPortalPage'
import { SettingsPage } from './admin/pages/SettingsPage'
import { ConfigReleasesPage } from './admin/pages/ConfigReleasesPage'
import { DiagnosticsPage } from './admin/pages/DiagnosticsPage'
import { EmployeeOverviewPage } from './employee/pages/EmployeeOverviewPage'
import { WorkspacePage } from './employee/pages/WorkspacePage'
import { ModelsPage as EmployeeModelsPage } from './employee/pages/ModelsPage'
import { PersonalRoutingPage } from './employee/pages/PersonalRoutingPage'
import { SuppliersPage as EmployeeSuppliersPage } from './employee/pages/SuppliersPage'
import { UsagePage } from './employee/pages/UsagePage'
import { ApprovalEventsPage } from './employee/pages/ApprovalEventsPage'
import { QuotasPage as EmployeeQuotasPage } from './employee/pages/QuotasPage'
import { CostsPage as EmployeeCostsPage } from './employee/pages/CostsPage'
import { DevicesPage as EmployeeDevicesPage } from './employee/pages/DevicesPage'
import { ApiKeysPage } from './employee/pages/ApiKeysPage'
import { HelpPage } from './employee/pages/HelpPage'

function RequireAuth({ children }: { children?: ReactNode }) {
  const { user, ready } = useAuth()
  const location = useLocation()
  if (!ready) return null
  return user ? (children ?? <Outlet />) : <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />
}

function PermissionRoute({ permission, children }: { permission: Permission | Permission[]; children?: ReactNode }) {
  const { user } = useAuth()
  return canAny(user, Array.isArray(permission) ? permission : [permission]) ? (children ?? <Outlet />) : <ForbiddenPage />
}

function Landing() {
  const { user } = useAuth()
  if (!user) return <Navigate to="/login" replace />
  const employeeOnly =
    user.roles.includes('employee') &&
    !user.roles.includes('platform-admin') &&
    !user.roles.includes('org-admin') &&
    !user.roles.includes('node-admin') &&
    !user.roles.includes('security-auditor') &&
    !user.roles.includes('read-only') &&
    !user.roles.includes('developer')
  return <Navigate to={employeeOnly ? '/employee' : '/admin'} replace />
}

function AdminLayout() {
  return (
    <RequireAuth>
      <PermissionRoute permission="admin:access">
        <ConsoleLayout variant="admin" />
      </PermissionRoute>
    </RequireAuth>
  )
}

function EmployeeLayout() {
  return (
    <RequireAuth>
      <PermissionRoute permission="employee:access">
        <ConsoleLayout variant="employee" />
      </PermissionRoute>
    </RequireAuth>
  )
}

export function AppRouter() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/auth/callback" element={<AuthCallbackPage />} />
      <Route path="/auth/device" element={<RequireAuth><DeviceApprovalPage /></RequireAuth>} />
      <Route path="/" element={<Landing />} />
      <Route element={<AdminLayout />}>
        <Route
          index
          path="/admin"
          element={
            <PermissionRoute permission="overview:read">
              <OverviewPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/calls"
          element={
            <PermissionRoute permission="calls:read">
              <CallsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/suppliers"
          element={
            <PermissionRoute permission={['suppliers:manage', 'suppliers:read']}>
              <SuppliersPage />
            </PermissionRoute>
          }
        />
        <Route path="/admin/models" element={<Navigate to="/admin/suppliers" replace />} />
        <Route
          path="/admin/routing"
          element={
            <PermissionRoute permission={['routing:manage', 'routing:read']}>
              <RoutingPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/organizations"
          element={
            <PermissionRoute permission="organizations:manage">
              <OrganizationsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/users"
          element={
            <PermissionRoute permission="users:manage">
              <UsersPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/migration"
          element={
            <PermissionRoute permission="organizations:manage">
              <MigrationPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/sync"
          element={
            <PermissionRoute permission="organizations:manage">
              <SyncPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/permissions"
          element={
            <PermissionRoute permission="permissions:manage">
              <PermissionsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/workloads"
          element={
            <PermissionRoute permission="permissions:manage">
              <WorkloadsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/devices"
          element={
            <PermissionRoute permission="devices:manage">
              <AdminDevicesPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/assets/insights"
          element={
            <PermissionRoute permission="assets:manage">
              <AssetInsightsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/assets/catalog"
          element={
            <PermissionRoute permission="assets:manage">
              <AssetCatalogPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/resources/prompts"
          element={
            <PermissionRoute permission="resources:manage">
              <PromptsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/resources/skills"
          element={
            <PermissionRoute permission="resources:manage">
              <SkillsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/resources/tools"
          element={
            <PermissionRoute permission="resources:manage">
              <ToolsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/resources/mcp"
          element={
            <PermissionRoute permission="resources:manage">
              <McpPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/resources/agents"
          element={
            <PermissionRoute permission="resources:manage">
              <AgentsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/costs"
          element={
            <PermissionRoute permission="costs:read">
              <AdminCostsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/budgets"
          element={
            <PermissionRoute permission="budgets:manage">
              <BudgetsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/quotas"
          element={
            <PermissionRoute permission="quotas:manage">
              <AdminQuotasPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/rate-limits"
          element={
            <PermissionRoute permission="quotas:manage">
              <RateLimitsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/security"
          element={
            <PermissionRoute permission="security:read">
              <SecurityPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/retention"
          element={
            <PermissionRoute permission="security:manage">
              <RetentionPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/legal-hold"
          element={
            <PermissionRoute permission="security:manage">
              <LegalHoldPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/compliance"
          element={
            <PermissionRoute permission="security:read">
              <CompliancePage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/alerts"
          element={
            <PermissionRoute permission="alerts:manage">
              <AlertsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/audit-logs"
          element={
            <PermissionRoute permission="audit:read">
              <AuditLogsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/developer-portal"
          element={
            <PermissionRoute permission="developer:access">
              <DeveloperPortalPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/settings"
          element={
            <PermissionRoute permission="settings:manage">
              <SettingsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/config-releases"
          element={
            <PermissionRoute permission="releases:manage">
              <ConfigReleasesPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/admin/diagnostics"
          element={
            <PermissionRoute permission="diagnostics:read">
              <DiagnosticsPage />
            </PermissionRoute>
          }
        />
      </Route>
      <Route element={<EmployeeLayout />}>
        <Route path="/employee" element={<EmployeeOverviewPage />} />
        <Route
          path="/employee/workspace"
          element={
            <PermissionRoute permission="workspace:read">
              <WorkspacePage />
            </PermissionRoute>
          }
        />
        <Route
          path="/employee/models"
          element={
            <PermissionRoute permission="models:read">
              <EmployeeModelsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/employee/routing"
          element={
            <PermissionRoute permission="personal-routes:write">
              <PersonalRoutingPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/employee/suppliers"
          element={
            <PermissionRoute permission="personal-suppliers:write">
              <EmployeeSuppliersPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/employee/usage"
          element={
            <PermissionRoute permission="usage:read-self">
              <UsagePage />
            </PermissionRoute>
          }
        />
        <Route
          path="/employee/approval-events"
          element={
            <PermissionRoute permission="approvals:read-self">
              <ApprovalEventsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/employee/quotas"
          element={
            <PermissionRoute permission="quotas:read-self">
              <EmployeeQuotasPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/employee/costs"
          element={
            <PermissionRoute permission="quotas:read-self">
              <EmployeeCostsPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/employee/devices"
          element={
            <PermissionRoute permission="devices:manage-self">
              <EmployeeDevicesPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/employee/api-keys"
          element={
            <PermissionRoute permission="devices:manage-self">
              <ApiKeysPage />
            </PermissionRoute>
          }
        />
        <Route
          path="/employee/help"
          element={
            <PermissionRoute permission="help:read">
              <HelpPage />
            </PermissionRoute>
          }
        />
      </Route>
      <Route path="*" element={<NotFoundPage />} />
    </Routes>
  )
}
