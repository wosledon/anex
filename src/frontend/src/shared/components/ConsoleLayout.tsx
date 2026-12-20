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

import { useState, type ReactNode } from 'react'
import { Link, Outlet, useLocation } from 'react-router-dom'
import AppBar from '@mui/material/AppBar'
import Box from '@mui/material/Box'
import Drawer from '@mui/material/Drawer'
import IconButton from '@mui/material/IconButton'
import List from '@mui/material/List'
import ListItemButton from '@mui/material/ListItemButton'
import ListItemIcon from '@mui/material/ListItemIcon'
import ListItemText from '@mui/material/ListItemText'
import ListSubheader from '@mui/material/ListSubheader'
import Collapse from '@mui/material/Collapse'
import Toolbar from '@mui/material/Toolbar'
import Typography from '@mui/material/Typography'
import Stack from '@mui/material/Stack'
import Menu from '@mui/material/Menu'
import MenuItem from '@mui/material/MenuItem'
import Divider from '@mui/material/Divider'
import Tooltip from '@mui/material/Tooltip'
import MenuIcon from '@mui/icons-material/Menu'
import ExpandLessIcon from '@mui/icons-material/ExpandLess'
import ExpandMoreIcon from '@mui/icons-material/ExpandMore'
import NotificationsNoneOutlinedIcon from '@mui/icons-material/NotificationsNoneOutlined'
import LogoutIcon from '@mui/icons-material/Logout'
import ChevronRightIcon from '@mui/icons-material/ChevronRight'
import { useAuth } from '../auth'
import { can } from '../permissions'
import { adminNavigation, employeeNavigation, findNavigationItem, type NavItem } from '../navigation'
import { useRealtime } from '../realtime'
import { AppButton } from '../../components/ui/AppButton'
import { alpha } from '@mui/material/styles'
import { tokens } from '../../theme/tokens'
import { useI18n } from '../i18n'

const drawerWidth = 264

function Brand() {
  const { t } = useI18n()
  return (
    <Stack direction="row" spacing={1.5} alignItems="center" sx={{ px: 2.5, py: 3 }}>
      <Box component="svg" viewBox="0 0 32 32" sx={{ width: 30, height: 30 }} aria-hidden="true">
        <path d="M5 26 16 5l11 21h-6l-5-10-5 10H5Z" fill="currentColor" />
        <path d="M12 23h8" stroke="currentColor" strokeWidth="2.5" />
      </Box>
      <Box>
        <Typography variant="h5" sx={{ color: 'secondary.contrastText' }}>Anex</Typography>
        <Typography variant="caption" sx={{ color: 'secondary.contrastText', opacity: 0.58 }}>{t('AI operations console')}</Typography>
      </Box>
    </Stack>
  )
}

function NavigationItem({ item, depth = 0 }: { item: NavItem; depth?: number }) {
  const { user } = useAuth()
  const { t } = useI18n()
  const location = useLocation()
  const [open, setOpen] = useState(item.children?.some((child) => location.pathname === child.path) ?? false)
  if (item.permission && !can(user, item.permission)) return null
  const active = item.end ? location.pathname === item.path : location.pathname === item.path || Boolean(item.children?.some((child) => location.pathname === child.path))
  const Icon = item.icon
  const content = (
    <>
      {Icon ? <ListItemIcon sx={{ color: 'secondary.contrastText', opacity: active ? 1 : 0.62, minWidth: 34 }}><Icon fontSize="small" /></ListItemIcon> : <Box sx={{ width: 34 }} />}
      <ListItemText
        primary={t(item.label)}
        slotProps={{ primary: { variant: 'body2', sx: { color: 'secondary.contrastText', opacity: active ? 1 : 0.72, fontWeight: active ? 600 : 400 } } }}
      />
      {item.children ? open ? <ExpandLessIcon sx={{ color: 'secondary.contrastText', opacity: 0.6 }} fontSize="small" /> : <ExpandMoreIcon sx={{ color: 'secondary.contrastText', opacity: 0.6 }} fontSize="small" /> : null}
    </>
  )

  return (
    <>
      <ListItemButton
        component={Link}
        to={item.path}
        onClick={() => item.children && setOpen((value) => !value)}
        aria-current={active ? 'page' : undefined}
        aria-expanded={item.children ? open : undefined}
        sx={{
          mx: 1,
          mb: 0.25,
          pl: depth ? 4.5 : 2.5,
          pr: 1.5,
          borderRadius: 1.5,
          bgcolor: active && depth === 0 ? 'rgba(15,118,110,.34)' : 'transparent',
          '&:hover': { bgcolor: alpha(tokens.color.white, 0.07) },
          '&:focus-visible': { outline: `2px solid ${tokens.color.tealBright}`, outlineOffset: -2 },
        }}
      >
        {content}
      </ListItemButton>
      {item.children ? (
        <Collapse in={open} unmountOnExit>
          <List component="div" disablePadding>
            {item.children.map((child) => <NavigationItem key={child.path} item={child} depth={depth + 1} />)}
          </List>
        </Collapse>
      ) : null}
    </>
  )
}

function SidebarContent({ variant }: { variant: 'admin' | 'employee' }) {
  const navigation = variant === 'admin' ? adminNavigation : employeeNavigation
  const { t } = useI18n()
  return (
    <Box sx={{ height: '100%', bgcolor: 'secondary.main', color: 'white', overflowY: 'auto' }}>
      <Link to="/" style={{ textDecoration: 'none', color: 'inherit' }} aria-label="Anex home"><Brand /></Link>
      <Divider sx={{ borderColor: alpha(tokens.color.white, 0.1) }} />
      <List component="nav" aria-label={variant === 'admin' ? 'Administration' : 'Employee workspace'} sx={{ py: 1.5 }}>
        {navigation.map((section) => (
          <Box key={section.label}>
            <ListSubheader disableSticky sx={{ bgcolor: 'transparent', color: 'secondary.contrastText', opacity: 0.42, lineHeight: 2.4, px: 3.5 }}>{t(section.label)}</ListSubheader>
            {section.items.map((item) => <NavigationItem key={item.path} item={item} />)}
          </Box>
        ))}
      </List>
      <Box sx={{ p: 2.5, mt: 'auto' }}>
        <Typography variant="caption" sx={{ color: 'secondary.contrastText', opacity: 0.44 }}>Anex v0.1 · Apache 2.0</Typography>
      </Box>
    </Box>
  )
}

export function ConsoleLayout({ variant, children }: { variant: 'admin' | 'employee'; children?: ReactNode }) {
  const { user, logout } = useAuth()
  const { connected, simulated } = useRealtime()
  const { locale, setLocale, t } = useI18n()
  const [mobileOpen, setMobileOpen] = useState(false)
  const [anchor, setAnchor] = useState<HTMLElement | null>(null)
  const location = useLocation()
  const navigation = variant === 'admin' ? adminNavigation : employeeNavigation
  const current = findNavigationItem(navigation, location.pathname)
  const root = variant === 'admin' ? '/admin' : '/employee'
  const home = user?.roles.includes('employee') && !user.roles.includes('platform-admin') ? '/employee' : '/admin'

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh', bgcolor: 'background.default' }}>
      <Box component="aside" sx={{ display: { xs: 'none', md: 'block' }, width: drawerWidth, flexShrink: 0, position: 'fixed', insetY: 0, left: 0 }}>
        <SidebarContent variant={variant} />
      </Box>
      <Drawer open={mobileOpen} onClose={() => setMobileOpen(false)} ModalProps={{ keepMounted: true }} sx={{ display: { xs: 'block', md: 'none' }, '& .MuiDrawer-paper': { width: drawerWidth, border: 0 } }}>
        <SidebarContent variant={variant} />
      </Drawer>
      <Box component="div" sx={{ width: { md: `calc(100% - ${drawerWidth}px)` }, ml: { md: `${drawerWidth}px` }, minWidth: 0 }}>
        <AppBar position="sticky" color="inherit" elevation={0} sx={{ bgcolor: 'background.paper', borderBottom: 1, borderColor: 'divider' }}>
          <Toolbar variant="dense" sx={{ minHeight: 58, gap: 1 }}>
            <IconButton edge="start" aria-label="Open navigation" onClick={() => setMobileOpen(true)} sx={{ display: { md: 'none' } }}><MenuIcon /></IconButton>
            <Stack direction="row" spacing={0.75} alignItems="center" sx={{ minWidth: 0 }}>
              <Typography component={Link} to={root} variant="caption" sx={{ color: 'text.secondary', textDecoration: 'none' }}>{t(variant === 'admin' ? 'Administration' : 'My workspace')}</Typography>
              <ChevronRightIcon sx={{ color: 'text.disabled', fontSize: 16 }} />
              <Typography noWrap sx={{ fontSize: 13, fontWeight: 500 }}>{t(current?.label ?? 'Overview')}</Typography>
            </Stack>
            <Box sx={{ flexGrow: 1 }} />
            <Tooltip title={simulated ? 'Demo realtime stream' : connected ? 'Live updates connected' : 'Live updates reconnecting'}>
              <Stack direction="row" spacing={0.75} alignItems="center" sx={{ mr: 1 }}>
                <Box sx={{ width: 7, height: 7, borderRadius: '50%', bgcolor: simulated || connected ? 'success.main' : 'warning.main' }} />
                <Typography variant="caption" color="text.secondary" sx={{ display: { xs: 'none', sm: 'block' } }}>{simulated ? 'Demo stream' : connected ? 'Live' : 'Reconnecting'}</Typography>
              </Stack>
            </Tooltip>
            <AppButton size="small" variant="text" onClick={() => setLocale(locale === 'en' ? 'zh-CN' : 'en')} aria-label={t(locale === 'en' ? 'Switch to 简体中文' : 'Switch to English')}>{locale === 'en' ? '中文' : 'EN'}</AppButton>
            <Tooltip title="Notifications"><IconButton component={Link} to={variant === 'admin' ? '/admin/alerts' : '/employee/usage'} aria-label="Notifications"><NotificationsNoneOutlinedIcon fontSize="small" /></IconButton></Tooltip>
            <AppButton color="inherit" variant="text" size="small" onClick={(event) => setAnchor(event.currentTarget)} aria-haspopup="menu" sx={{ whiteSpace: 'nowrap' }}>
              {user?.name}
            </AppButton>
          </Toolbar>
        </AppBar>
        <Menu anchorEl={anchor} open={Boolean(anchor)} onClose={() => setAnchor(null)}>
          <MenuItem disabled sx={{ opacity: 1 }}><Box><Typography variant="body2">{user?.email}</Typography><Typography variant="caption" color="text.secondary">{user?.organization}</Typography></Box></MenuItem>
          <Divider />
          <MenuItem component={Link} to={home} onClick={() => setAnchor(null)}>Go to {home === '/admin' ? 'administration' : 'my workspace'}</MenuItem>
          <MenuItem onClick={() => { setAnchor(null); void logout() }}><LogoutIcon fontSize="small" sx={{ mr: 1.5 }} />Sign out</MenuItem>
        </Menu>
        <Box component="main" sx={{ p: { xs: 2.5, md: 4 }, maxWidth: 1680, mx: 'auto' }}>
          {children ?? <Outlet />}
        </Box>
      </Box>
    </Box>
  )
}
