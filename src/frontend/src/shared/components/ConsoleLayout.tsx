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
// Modified for buyer acceptance and live journey hardening (2026-12-22).
// Modified for the cross-surface Anex console redesign (2026-12-20).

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
import { canAny } from '../permissions'
import { adminNavigation, employeeNavigation, findNavigationItem, type NavItem } from '../navigation'
import { useRealtime } from '../realtime'
import { AppButton } from '../../components/ui/AppButton'
import { alpha } from '@mui/material/styles'
import { tokens } from '../../theme/tokens'
import { useI18n } from '../i18n'

const drawerWidth = tokens.layout.drawerWidth

function Brand({ variant }: { variant: 'admin' | 'employee' }) {
  const { t } = useI18n()
  return (
    <Stack direction="row" spacing={1.5} alignItems="center" sx={{ px: 3, py: 3 }}>
      <Box
        sx={{
          width: 34,
          height: 34,
          display: 'grid',
          placeItems: 'center',
          flexShrink: 0,
          borderRadius: `${tokens.radius.small}px`,
          bgcolor: 'primary.main',
          color: 'white',
        }}
      >
        <Box component="svg" viewBox="0 0 32 32" sx={{ width: 22, height: 22 }} aria-hidden="true">
          <path d="M5 26 16 5l11 21h-6l-5-10-5 10H5Z" fill="currentColor" />
          <path d="M12 23h8" stroke="currentColor" strokeWidth="2.5" />
        </Box>
      </Box>
      <Box sx={{ minWidth: 0 }}>
        <Typography
          variant="h5"
          component="div"
          sx={{ color: 'secondary.contrastText', lineHeight: 1.1, letterSpacing: '-0.025em' }}
          translate="no"
        >
          Anex
        </Typography>
        <Typography variant="caption" sx={{ color: tokens.color.navMuted, display: 'block', mt: 0.5 }}>
          {t(variant === 'admin' ? 'AI operations console' : 'Personal AI workspace')}
        </Typography>
      </Box>
    </Stack>
  )
}

function NavigationItem({ item, depth = 0, onNavigate }: { item: NavItem; depth?: number; onNavigate?: () => void }) {
  const { user } = useAuth()
  const { t } = useI18n()
  const location = useLocation()
  const [open, setOpen] = useState(item.children?.some((child) => location.pathname === child.path) ?? false)
  if (item.permission && !canAny(user, Array.isArray(item.permission) ? item.permission : [item.permission])) return null
  const active = item.end
    ? location.pathname === item.path
    : location.pathname === item.path || Boolean(item.children?.some((child) => location.pathname === child.path))
  const Icon = item.icon
  const content = (
    <>
      {Icon ? (
        <ListItemIcon
          sx={{
            color: 'secondary.contrastText',
            opacity: active ? 1 : 0.62,
            minWidth: 34,
          }}
        >
          <Icon fontSize="small" />
        </ListItemIcon>
      ) : (
        <Box sx={{ width: 34 }} />
      )}
      <ListItemText
        primary={t(item.label)}
        slotProps={{
          primary: {
            variant: 'body2',
            noWrap: true,
            sx: {
              color: 'secondary.contrastText',
              opacity: active ? 1 : 0.72,
              fontWeight: active ? 600 : 400,
            },
          },
        }}
      />
      {item.children ? (
        open ? (
          <ExpandLessIcon sx={{ color: 'secondary.contrastText', opacity: 0.6 }} fontSize="small" />
        ) : (
          <ExpandMoreIcon sx={{ color: 'secondary.contrastText', opacity: 0.6 }} fontSize="small" />
        )
      ) : null}
    </>
  )

  return (
    <>
      <ListItemButton
        {...(item.children
          ? { component: 'button' as const, type: 'button' as const }
          : { component: Link, to: item.path })}
        onClick={() => {
          if (item.children) setOpen((value) => !value)
          else onNavigate?.()
        }}
        aria-current={!item.children && active ? 'page' : undefined}
        aria-expanded={item.children ? open : undefined}
        sx={{
          mx: 1.5,
          mb: 0.5,
          pl: depth ? 4.5 : 2,
          pr: 1.5,
          minHeight: 42,
          borderRadius: tokens.radius.small,
          borderLeft: 2,
          borderColor: active && depth === 0 ? 'primary.light' : 'transparent',
          color: 'secondary.contrastText',
          bgcolor: active ? (depth === 0 ? alpha(tokens.color.tealBright, 0.14) : alpha(tokens.color.white, 0.07)) : 'transparent',
          '&:hover': {
            bgcolor: active ? alpha(tokens.color.tealBright, 0.2) : alpha(tokens.color.white, 0.07),
          },
          '&:focus-visible': {
            outline: `2px solid ${tokens.color.tealBright}`,
            outlineOffset: -2,
          },
        }}
      >
        {content}
      </ListItemButton>
      {item.children ? (
        <Collapse in={open} unmountOnExit>
          <List component="div" disablePadding>
            {item.children.map((child) => (
              <NavigationItem key={child.path} item={child} depth={depth + 1} onNavigate={onNavigate} />
            ))}
          </List>
        </Collapse>
      ) : null}
    </>
  )
}

function SidebarContent({ variant, onNavigate }: { variant: 'admin' | 'employee'; onNavigate?: () => void }) {
  const navigation = variant === 'admin' ? adminNavigation : employeeNavigation
  const { t } = useI18n()
  return (
    <Box
      sx={{
        display: 'flex',
        flexDirection: 'column',
        height: '100%',
        bgcolor: 'secondary.main',
        color: 'white',
      }}
    >
      <Box
        component={Link}
        to="/"
        sx={{ display: 'block', minHeight: 48, color: 'inherit', textDecoration: 'none' }}
        aria-label={t('Anex home')}
        onClick={onNavigate}
      >
        <Brand variant={variant} />
      </Box>
      <Divider sx={{ borderColor: alpha(tokens.color.white, 0.1) }} />
      <List
        component="nav"
        aria-label={t(variant === 'admin' ? 'Administration navigation' : 'Employee workspace navigation')}
        sx={{ py: 1.5, flexGrow: 1, overflowY: 'auto' }}
      >
        {navigation.map((section) => (
          <Box key={section.label}>
            <ListSubheader
              disableSticky
              sx={{
                bgcolor: 'transparent',
                color: 'secondary.contrastText',
                opacity: 0.46,
                lineHeight: 2.4,
                px: 3.5,
                fontSize: 11,
                fontWeight: 600,
                letterSpacing: '0.03em',
              }}
            >
              {t(section.label)}
            </ListSubheader>
            {section.items.map((item) => (
              <NavigationItem key={item.path} item={item} onNavigate={onNavigate} />
            ))}
          </Box>
        ))}
      </List>
      <Box
        sx={{
          px: 3,
          py: 2.5,
          borderTop: 1,
          borderColor: alpha(tokens.color.white, 0.1),
        }}
      >
        <Typography variant="caption" sx={{ color: 'secondary.contrastText', opacity: 0.44 }} translate="no">
          Anex v1.0 · Apache 2.0
        </Typography>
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
    <Box
      sx={{
        display: 'flex',
        minHeight: '100vh',
        bgcolor: 'background.default',
      }}
    >
      <Box
        component="a"
        href="#main-content"
        sx={{
          position: 'fixed',
          top: 8,
          left: 8,
          zIndex: (theme) => theme.zIndex.modal + 1,
          px: 2,
          py: 1,
          borderRadius: tokens.radius.small,
          bgcolor: 'primary.main',
          color: 'primary.contrastText',
          transform: 'translateY(-150%)',
          '&:focus': { transform: 'translateY(0)' },
        }}
      >
        {t('Skip to main content')}
      </Box>
      <Box
        component="aside"
        sx={{
          display: { xs: 'none', md: 'block' },
          width: drawerWidth,
          flexShrink: 0,
          position: 'fixed',
          top: 0,
          bottom: 0,
          left: 0,
          borderRight: 1,
          borderColor: 'divider',
        }}
      >
        <SidebarContent variant={variant} />
      </Box>
      <Drawer
        open={mobileOpen}
        onClose={() => setMobileOpen(false)}
        ModalProps={{ keepMounted: true }}
        sx={{
          display: { xs: 'block', md: 'none' },
          '& .MuiDrawer-paper': { width: drawerWidth, border: 0 },
        }}
      >
        <SidebarContent variant={variant} onNavigate={() => setMobileOpen(false)} />
      </Drawer>
      <Box
        sx={{
          width: { md: `calc(100% - ${drawerWidth}px)` },
          ml: { md: `${drawerWidth}px` },
          minWidth: 0,
          display: 'flex',
          flexDirection: 'column',
          minHeight: '100vh',
        }}
      >
        <AppBar
          position="sticky"
          color="inherit"
          elevation={0}
          sx={{
            bgcolor: 'rgba(255,255,255,0.96)',
            borderBottom: 1,
            borderColor: 'divider',
          }}
        >
          <Toolbar
            variant="dense"
            sx={{
              minHeight: tokens.layout.topbarHeight,
              gap: 1,
              px: { xs: 2, md: 3 },
            }}
          >
            <IconButton
              edge="start"
              aria-label={t('Open navigation')}
              onClick={() => setMobileOpen(true)}
              sx={{ display: { md: 'none' } }}
            >
              <MenuIcon />
            </IconButton>
            <Stack direction="row" spacing={0.75} alignItems="center" sx={{ minWidth: 0 }}>
              <Typography
                component={Link}
                to={root}
                variant="caption"
                sx={{
                  color: 'text.secondary',
                  textDecoration: 'none',
                  whiteSpace: 'nowrap',
                }}
              >
                {t(variant === 'admin' ? 'Administration' : 'My workspace')}
              </Typography>
              <ChevronRightIcon sx={{ color: 'text.disabled', fontSize: 16 }} aria-hidden="true" />
              <Typography noWrap sx={{ fontSize: 13, fontWeight: 600 }}>
                {t(current?.label ?? 'Overview')}
              </Typography>
            </Stack>
            <Box sx={{ flexGrow: 1 }} />
            <Tooltip
              title={
                simulated
                  ? t('Demo realtime stream')
                  : connected
                    ? t('Live updates connected')
                    : t('Live updates reconnecting')
              }
            >
              <Stack direction="row" spacing={0.75} alignItems="center" sx={{ mr: { xs: 0, sm: 1 } }}>
                <Box
                  sx={{
                    width: 7,
                    height: 7,
                    borderRadius: '50%',
                    bgcolor: simulated || connected ? 'success.main' : 'warning.main',
                  }}
                  aria-hidden="true"
                />
                <Typography variant="caption" color="text.secondary" sx={{ display: { xs: 'none', sm: 'block' } }}>
                  {simulated ? t('Demo stream') : connected ? t('Live') : t('Reconnecting')}
                </Typography>
              </Stack>
            </Tooltip>
            <AppButton
              size="small"
              variant="text"
              onClick={() => setLocale(locale === 'en' ? 'zh-CN' : 'en')}
              aria-label={t(locale === 'en' ? 'Switch to 简体中文' : 'Switch to English')}
            >
              {locale === 'en' ? '中文' : 'EN'}
            </AppButton>
            <Tooltip title={t('Notifications')}>
              <IconButton
                component={Link}
                to={variant === 'admin' ? '/admin/alerts' : '/employee/usage'}
                aria-label={t('Notifications')}
              >
                <NotificationsNoneOutlinedIcon fontSize="small" />
              </IconButton>
            </Tooltip>
            <AppButton
              color="inherit"
              variant="text"
              size="small"
              onClick={(event) => setAnchor(event.currentTarget)}
              aria-haspopup="menu"
              aria-label={t('Account menu')}
              sx={{
                whiteSpace: 'nowrap',
                maxWidth: { xs: 140, sm: 220 },
                overflow: 'hidden',
                textOverflow: 'ellipsis',
              }}
            >
              <Box
                sx={{
                  display: { xs: 'grid', sm: 'none' },
                  placeItems: 'center',
                  width: 26,
                  height: 26,
                  borderRadius: '50%',
                  bgcolor: tokens.color.tealSoft,
                  color: 'primary.main',
                  fontSize: 12,
                  fontWeight: 700,
                }}
                aria-hidden="true"
              >
                {user?.name?.trim().charAt(0).toUpperCase() || '?'}
              </Box>
              <Typography
                component="span"
                sx={{
                  display: { xs: 'none', sm: 'block' },
                  overflow: 'hidden',
                  textOverflow: 'ellipsis',
                  whiteSpace: 'nowrap',
                }}
              >
                {user?.name}
              </Typography>
            </AppButton>
          </Toolbar>
        </AppBar>
        <Menu
          anchorEl={anchor}
          open={Boolean(anchor)}
          onClose={() => setAnchor(null)}
          slotProps={{ paper: { sx: { mt: 0.5, minWidth: 240 } } }}
        >
          <MenuItem disabled sx={{ opacity: 1 }}>
            <Box sx={{ minWidth: 0 }}>
              <Typography variant="body2" noWrap>
                {user?.email}
              </Typography>
              <Typography variant="caption" color="text.secondary" noWrap>
                {user?.organization}
              </Typography>
            </Box>
          </MenuItem>
          <Divider />
          <MenuItem component={Link} to={home} onClick={() => setAnchor(null)}>
            {t('Go to {area}', {
              area: t(home === '/admin' ? 'administration' : 'my workspace'),
            })}
          </MenuItem>
          <MenuItem
            onClick={() => {
              setAnchor(null)
              void logout()
            }}
          >
            <LogoutIcon fontSize="small" sx={{ mr: 1.5 }} aria-hidden="true" />
            {t('Sign out')}
          </MenuItem>
        </Menu>
        <Box
          component="main"
          id="main-content"
          tabIndex={-1}
          sx={{
            p: { xs: 2, md: `${tokens.layout.gutter}px` },
            pt: { xs: 3, md: 4 },
            maxWidth: tokens.layout.contentMaxWidth,
            mx: 'auto',
            width: '100%',
            flexGrow: 1,
          }}
        >
          {children ?? <Outlet />}
        </Box>
      </Box>
    </Box>
  )
}
