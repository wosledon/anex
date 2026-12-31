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
// Modified to share permission-aware destinations and route context across navigation surfaces (2026-12-31).

import DashboardOutlinedIcon from '@mui/icons-material/DashboardOutlined'
import InsightsOutlinedIcon from '@mui/icons-material/InsightsOutlined'
import HubOutlinedIcon from '@mui/icons-material/HubOutlined'
import AccountTreeOutlinedIcon from '@mui/icons-material/AccountTreeOutlined'
import GroupsOutlinedIcon from '@mui/icons-material/GroupsOutlined'
import AdminPanelSettingsOutlinedIcon from '@mui/icons-material/AdminPanelSettingsOutlined'
import DevicesOutlinedIcon from '@mui/icons-material/DevicesOutlined'
import AutoAwesomeOutlinedIcon from '@mui/icons-material/AutoAwesomeOutlined'
import Inventory2OutlinedIcon from '@mui/icons-material/Inventory2Outlined'
import PaidOutlinedIcon from '@mui/icons-material/PaidOutlined'
import SpeedOutlinedIcon from '@mui/icons-material/SpeedOutlined'
import SecurityOutlinedIcon from '@mui/icons-material/SecurityOutlined'
import NotificationsActiveOutlinedIcon from '@mui/icons-material/NotificationsActiveOutlined'
import ReceiptLongOutlinedIcon from '@mui/icons-material/ReceiptLongOutlined'
import CodeOutlinedIcon from '@mui/icons-material/CodeOutlined'
import SettingsOutlinedIcon from '@mui/icons-material/SettingsOutlined'
import PublishOutlinedIcon from '@mui/icons-material/PublishOutlined'
import MonitorHeartOutlinedIcon from '@mui/icons-material/MonitorHeartOutlined'
import TravelExploreOutlinedIcon from '@mui/icons-material/TravelExploreOutlined'
import AlternateEmailOutlinedIcon from '@mui/icons-material/AlternateEmailOutlined'
import QueryStatsOutlinedIcon from '@mui/icons-material/QueryStatsOutlined'
import KeyOutlinedIcon from '@mui/icons-material/KeyOutlined'
import SupportAgentOutlinedIcon from '@mui/icons-material/SupportAgentOutlined'
import type { Location } from 'react-router-dom'
import { canAccessRoute, canAny, type Permission, type SessionUser } from './permissions'

export type NavItem = {
  label: string
  path: string
  icon?: typeof DashboardOutlinedIcon
  permission?: Permission | Permission[]
  end?: boolean
  children?: NavItem[]
}

export type NavSection = { label: string; items: NavItem[] }

export const adminNavigation: NavSection[] = [
  {
    label: 'Workbench',
    items: [
      {
        label: 'Overview',
        path: '/admin',
        icon: DashboardOutlinedIcon,
        permission: 'overview:read',
        children: [
          { label: 'Overview', path: '/admin', icon: DashboardOutlinedIcon, permission: 'overview:read', end: true },
          { label: 'Call analysis', path: '/admin/calls', icon: InsightsOutlinedIcon, permission: 'calls:read' },
        ],
      },
      {
        label: 'Suppliers & models',
        path: '/admin/suppliers',
        icon: HubOutlinedIcon,
        permission: ['suppliers:manage', 'suppliers:read'],
      },
      {
        label: 'Routing & reliability',
        path: '/admin/routing',
        icon: AccountTreeOutlinedIcon,
        permission: ['routing:manage', 'routing:read'],
      },
      {
        label: 'Organizations & users',
        path: '/admin/organizations',
        icon: GroupsOutlinedIcon,
        permission: 'organizations:manage',
        children: [
          {
            label: 'Organizations',
            path: '/admin/organizations',
            icon: GroupsOutlinedIcon,
            permission: 'organizations:manage',
          },
          { label: 'Users', path: '/admin/users', icon: GroupsOutlinedIcon, permission: 'users:manage' },
          {
            label: 'Migration',
            path: '/admin/migration',
            icon: TravelExploreOutlinedIcon,
            permission: 'organizations:manage',
          },
          {
            label: 'Directory sync',
            path: '/admin/sync',
            icon: MonitorHeartOutlinedIcon,
            permission: 'organizations:manage',
          },
          {
            label: 'Permissions',
            path: '/admin/permissions',
            icon: AdminPanelSettingsOutlinedIcon,
            permission: 'permissions:manage',
          },
          {
            label: 'Workload identities',
            path: '/admin/workloads',
            icon: KeyOutlinedIcon,
            permission: 'permissions:manage',
          },
        ],
      },
      { label: 'Login & devices', path: '/admin/devices', icon: DevicesOutlinedIcon, permission: 'devices:manage' },
    ],
  },
  {
    label: 'Governance & operations',
    items: [
      {
        label: 'Agent assets',
        path: '/admin/assets/insights',
        icon: AutoAwesomeOutlinedIcon,
        permission: 'assets:manage',
        children: [
          {
            label: 'Asset insights',
            path: '/admin/assets/insights',
            icon: AutoAwesomeOutlinedIcon,
            permission: 'assets:manage',
          },
          {
            label: 'Enterprise assets',
            path: '/admin/assets/catalog',
            icon: Inventory2OutlinedIcon,
            permission: 'assets:manage',
          },
        ],
      },
      {
        label: 'Agent resources',
        path: '/admin/resources/prompts',
        icon: Inventory2OutlinedIcon,
        permission: 'resources:manage',
        children: [
          {
            label: 'Prompts',
            path: '/admin/resources/prompts',
            icon: AlternateEmailOutlinedIcon,
            permission: 'resources:manage',
          },
          {
            label: 'SKILL registry',
            path: '/admin/resources/skills',
            icon: AutoAwesomeOutlinedIcon,
            permission: 'resources:manage',
          },
          {
            label: 'Tool registry',
            path: '/admin/resources/tools',
            icon: CodeOutlinedIcon,
            permission: 'resources:manage',
          },
          {
            label: 'MCP registry',
            path: '/admin/resources/mcp',
            icon: HubOutlinedIcon,
            permission: 'resources:manage',
          },
          {
            label: 'Agent routing',
            path: '/admin/resources/agents',
            icon: AccountTreeOutlinedIcon,
            permission: 'resources:manage',
          },
        ],
      },
      {
        label: 'Costs & budgets',
        path: '/admin/costs',
        icon: PaidOutlinedIcon,
        permission: 'costs:read',
        children: [
          { label: 'Costs', path: '/admin/costs', icon: PaidOutlinedIcon, permission: 'costs:read' },
          { label: 'Budgets', path: '/admin/budgets', icon: QueryStatsOutlinedIcon, permission: 'budgets:manage' },
        ],
      },
      {
        label: 'Quotas & rate limits',
        path: '/admin/quotas',
        icon: SpeedOutlinedIcon,
        permission: 'quotas:manage',
        children: [
          { label: 'Quotas', path: '/admin/quotas', icon: SpeedOutlinedIcon, permission: 'quotas:manage' },
          {
            label: 'Rate limits',
            path: '/admin/rate-limits',
            icon: MonitorHeartOutlinedIcon,
            permission: 'quotas:manage',
          },
        ],
      },
      {
        label: 'Security & compliance',
        path: '/admin/security',
        icon: SecurityOutlinedIcon,
        permission: 'security:read',
        children: [
          {
            label: 'Security center',
            path: '/admin/security',
            icon: SecurityOutlinedIcon,
            permission: 'security:read',
          },
          {
            label: 'Retention & deletion',
            path: '/admin/retention',
            icon: ReceiptLongOutlinedIcon,
            permission: 'security:manage',
          },
          { label: 'Legal hold', path: '/admin/legal-hold', icon: SecurityOutlinedIcon, permission: 'security:manage' },
          {
            label: 'Compliance reports',
            path: '/admin/compliance',
            icon: ReceiptLongOutlinedIcon,
            permission: 'security:read',
          },
        ],
      },
      {
        label: 'Alert center',
        path: '/admin/alerts',
        icon: NotificationsActiveOutlinedIcon,
        permission: 'alerts:manage',
      },
      { label: 'Audit logs', path: '/admin/audit-logs', icon: ReceiptLongOutlinedIcon, permission: 'audit:read' },
    ],
  },
  {
    label: 'Developer center',
    items: [
      {
        label: 'Developer portal',
        path: '/admin/developer-portal',
        icon: CodeOutlinedIcon,
        permission: 'developer:access',
      },
    ],
  },
  {
    label: 'System',
    items: [
      { label: 'Settings', path: '/admin/settings', icon: SettingsOutlinedIcon, permission: 'settings:manage' },
      {
        label: 'Config releases',
        path: '/admin/config-releases',
        icon: PublishOutlinedIcon,
        permission: 'releases:manage',
      },
      {
        label: 'Diagnostics',
        path: '/admin/diagnostics',
        icon: MonitorHeartOutlinedIcon,
        permission: 'diagnostics:read',
      },
    ],
  },
]

export const employeeNavigation: NavSection[] = [
  {
    label: 'Workspace',
    items: [
      { label: 'Overview', path: '/employee', icon: DashboardOutlinedIcon, permission: 'employee:access', end: true },
      {
        label: 'Workspace context',
        path: '/employee/workspace',
        icon: TravelExploreOutlinedIcon,
        permission: 'workspace:read',
      },
      { label: 'Model center', path: '/employee/models', icon: QueryStatsOutlinedIcon, permission: 'models:read' },
      {
        label: 'Personal routes',
        path: '/employee/routing',
        icon: AccountTreeOutlinedIcon,
        permission: 'personal-routes:write',
      },
      {
        label: 'Suppliers',
        path: '/employee/suppliers',
        icon: HubOutlinedIcon,
        permission: 'personal-suppliers:write',
      },
      {
        label: 'Usage & approvals',
        path: '/employee/usage',
        icon: InsightsOutlinedIcon,
        permission: 'usage:read-self',
        children: [
          {
            label: 'Usage records',
            path: '/employee/usage',
            icon: InsightsOutlinedIcon,
            permission: 'usage:read-self',
          },
          {
            label: 'Approval events',
            path: '/employee/approval-events',
            icon: SecurityOutlinedIcon,
            permission: 'approvals:read-self',
          },
        ],
      },
      {
        label: 'Quotas & costs',
        path: '/employee/quotas',
        icon: PaidOutlinedIcon,
        permission: 'quotas:read-self',
        children: [
          {
            label: 'Quotas',
            path: '/employee/quotas',
            icon: PaidOutlinedIcon,
            permission: 'quotas:read-self',
          },
          {
            label: 'Cost details',
            path: '/employee/costs',
            icon: QueryStatsOutlinedIcon,
            permission: 'quotas:read-self',
          },
        ],
      },
      {
        label: 'Login devices',
        path: '/employee/devices',
        icon: DevicesOutlinedIcon,
        permission: 'devices:manage-self',
      },
      {
        label: 'API keys',
        path: '/employee/api-keys',
        icon: KeyOutlinedIcon,
        permission: 'devices:manage-self',
      },
      { label: 'Connect & help', path: '/employee/help', icon: SupportAgentOutlinedIcon, permission: 'help:read' },
    ],
  },
]

export function visibleNavigation(sections: NavSection[], user: SessionUser | null): NavSection[] {
  const permitted = (item: NavItem) => canAccessRoute(user, item.path) &&
    (!item.permission || canAny(user, Array.isArray(item.permission) ? item.permission : [item.permission]))
  return sections.map((section) => ({
    ...section,
    items: section.items.filter(permitted).map((item) => ({
      ...item,
      children: item.children?.filter(permitted),
    })),
  })).filter((section) => section.items.length)
}

export function navigationState(path: string, location: Pick<Location, 'pathname' | 'search'>) {
  return path === '/employee/models' && location.pathname === '/employee/routing'
    ? { from: location.pathname + location.search }
    : undefined
}

export function flattenNavigation(sections: NavSection[]): NavItem[] {
  return sections.flatMap((section) => section.items.flatMap((item) => (item.children?.length ? item.children : [item])))
}

export function findNavigationItem(sections: NavSection[], pathname: string) {
  return flattenNavigation(sections).find((item) => item.path === pathname)
}
