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
// Modified to lazy-load route pages and reduce the initial JavaScript bundle (2026-12-29).
// Modified to reset scroll and focus across route and layout changes (2026-12-29).

import { lazy, type ReactNode } from 'react'
import { Navigate, Outlet, Route, Routes, useLocation } from 'react-router-dom'
import { ConsoleLayout } from './shared/components/ConsoleLayout'
import { RouteNavigationEffects } from './shared/components/RouteNavigationEffects'
import { LoginPage } from './shared/components/LoginPage'
import { DeviceApprovalPage } from './shared/components/DeviceApprovalPage'
import { AuthCallbackPage, ForbiddenPage, NotFoundPage } from './shared/components/AuthPages'
import { useAuth } from './shared/auth'
import { canAny, type Permission } from './shared/permissions'
const OverviewPage = lazy(() =>
  import('./admin/pages/OverviewPage').then((module) => ({
    default: module.OverviewPage,
  })),
)
const CallsPage = lazy(() =>
  import('./admin/pages/CallsPage').then((module) => ({
    default: module.CallsPage,
  })),
)
const SuppliersPage = lazy(() =>
  import('./admin/pages/SuppliersPage').then((module) => ({
    default: module.SuppliersPage,
  })),
)
const RoutingPage = lazy(() =>
  import('./admin/pages/RoutingPage').then((module) => ({
    default: module.RoutingPage,
  })),
)
const OrganizationsPage = lazy(() =>
  import('./admin/pages/OrganizationsPage').then((module) => ({
    default: module.OrganizationsPage,
  })),
)
const UsersPage = lazy(() =>
  import('./admin/pages/UsersPage').then((module) => ({
    default: module.UsersPage,
  })),
)
const MigrationPage = lazy(() =>
  import('./admin/pages/MigrationPage').then((module) => ({
    default: module.MigrationPage,
  })),
)
const SyncPage = lazy(() =>
  import('./admin/pages/SyncPage').then((module) => ({
    default: module.SyncPage,
  })),
)
const PermissionsPage = lazy(() =>
  import('./admin/pages/PermissionsPage').then((module) => ({
    default: module.PermissionsPage,
  })),
)
const WorkloadsPage = lazy(() =>
  import('./admin/pages/WorkloadsPage').then((module) => ({
    default: module.WorkloadsPage,
  })),
)
const AdminDevicesPage = lazy(() =>
  import('./admin/pages/DevicesPage').then((module) => ({
    default: module.DevicesPage,
  })),
)
const AssetInsightsPage = lazy(() =>
  import('./admin/pages/AssetInsightsPage').then((module) => ({
    default: module.AssetInsightsPage,
  })),
)
const AssetCatalogPage = lazy(() =>
  import('./admin/pages/AssetCatalogPage').then((module) => ({
    default: module.AssetCatalogPage,
  })),
)
const AgentsPage = lazy(() =>
  import('./admin/pages/ResourcesPage').then((module) => ({
    default: module.AgentsPage,
  })),
)
const McpPage = lazy(() =>
  import('./admin/pages/ResourcesPage').then((module) => ({
    default: module.McpPage,
  })),
)
const PromptsPage = lazy(() =>
  import('./admin/pages/ResourcesPage').then((module) => ({
    default: module.PromptsPage,
  })),
)
const SkillsPage = lazy(() =>
  import('./admin/pages/ResourcesPage').then((module) => ({
    default: module.SkillsPage,
  })),
)
const ToolsPage = lazy(() =>
  import('./admin/pages/ResourcesPage').then((module) => ({
    default: module.ToolsPage,
  })),
)
const AdminCostsPage = lazy(() =>
  import('./admin/pages/CostsPage').then((module) => ({
    default: module.CostsPage,
  })),
)
const BudgetsPage = lazy(() =>
  import('./admin/pages/BudgetsPage').then((module) => ({
    default: module.BudgetsPage,
  })),
)
const AdminQuotasPage = lazy(() =>
  import('./admin/pages/QuotasPage').then((module) => ({
    default: module.QuotasPage,
  })),
)
const RateLimitsPage = lazy(() =>
  import('./admin/pages/RateLimitsPage').then((module) => ({
    default: module.RateLimitsPage,
  })),
)
const SecurityPage = lazy(() =>
  import('./admin/pages/SecurityPage').then((module) => ({
    default: module.SecurityPage,
  })),
)
const RetentionPage = lazy(() =>
  import('./admin/pages/RetentionPage').then((module) => ({
    default: module.RetentionPage,
  })),
)
const LegalHoldPage = lazy(() =>
  import('./admin/pages/LegalHoldPage').then((module) => ({
    default: module.LegalHoldPage,
  })),
)
const CompliancePage = lazy(() =>
  import('./admin/pages/CompliancePage').then((module) => ({
    default: module.CompliancePage,
  })),
)
const AlertsPage = lazy(() =>
  import('./admin/pages/AlertsPage').then((module) => ({
    default: module.AlertsPage,
  })),
)
const AuditLogsPage = lazy(() =>
  import('./admin/pages/AuditLogsPage').then((module) => ({
    default: module.AuditLogsPage,
  })),
)
const DeveloperPortalPage = lazy(() =>
  import('./admin/pages/DeveloperPortalPage').then((module) => ({
    default: module.DeveloperPortalPage,
  })),
)
const SettingsPage = lazy(() =>
  import('./admin/pages/SettingsPage').then((module) => ({
    default: module.SettingsPage,
  })),
)
const ConfigReleasesPage = lazy(() =>
  import('./admin/pages/ConfigReleasesPage').then((module) => ({
    default: module.ConfigReleasesPage,
  })),
)
const DiagnosticsPage = lazy(() =>
  import('./admin/pages/DiagnosticsPage').then((module) => ({
    default: module.DiagnosticsPage,
  })),
)
const EmployeeOverviewPage = lazy(() =>
  import('./employee/pages/EmployeeOverviewPage').then((module) => ({
    default: module.EmployeeOverviewPage,
  })),
)
const WorkspacePage = lazy(() =>
  import('./employee/pages/WorkspacePage').then((module) => ({
    default: module.WorkspacePage,
  })),
)
const EmployeeModelsPage = lazy(() =>
  import('./employee/pages/ModelsPage').then((module) => ({
    default: module.ModelsPage,
  })),
)
const PersonalRoutingPage = lazy(() =>
  import('./employee/pages/PersonalRoutingPage').then((module) => ({
    default: module.PersonalRoutingPage,
  })),
)
const EmployeeSuppliersPage = lazy(() =>
  import('./employee/pages/SuppliersPage').then((module) => ({
    default: module.SuppliersPage,
  })),
)
const UsagePage = lazy(() =>
  import('./employee/pages/UsagePage').then((module) => ({
    default: module.UsagePage,
  })),
)
const ApprovalEventsPage = lazy(() =>
  import('./employee/pages/ApprovalEventsPage').then((module) => ({
    default: module.ApprovalEventsPage,
  })),
)
const EmployeeQuotasPage = lazy(() =>
  import('./employee/pages/QuotasPage').then((module) => ({
    default: module.QuotasPage,
  })),
)
const EmployeeCostsPage = lazy(() =>
  import('./employee/pages/CostsPage').then((module) => ({
    default: module.CostsPage,
  })),
)
const EmployeeDevicesPage = lazy(() =>
  import('./employee/pages/DevicesPage').then((module) => ({
    default: module.DevicesPage,
  })),
)
const ApiKeysPage = lazy(() =>
  import('./employee/pages/ApiKeysPage').then((module) => ({
    default: module.ApiKeysPage,
  })),
)
const HelpPage = lazy(() =>
  import('./employee/pages/HelpPage').then((module) => ({
    default: module.HelpPage,
  })),
)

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

function AppRoutes() {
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

export function AppRouter() {
  return (
    <>
      <RouteNavigationEffects />
      <AppRoutes />
    </>
  )
}
