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
// Modified for the soot and lime console redesign (2026-12-23).
// Modified to keep parent and child navigation items at equal width (2026-12-23).
// Modified to synchronize navigation state and improve mobile keyboard access (2026-12-29).
// Modified to keep the browser document title aligned with the active route (2026-12-29).
// Modified to use the shared workspace destination and prevent duplicate sign-out actions (2026-12-30).
// Modified to keep mobile breadcrumbs and language controls readable on narrow screens (2026-12-30).
// Modified to retain personal route context when opening the model center (2026-12-31).

import { Suspense, useEffect, useId, useState, type ReactNode } from 'react'
import { Link, Outlet, useLocation } from 'react-router-dom'
import AppBar from '@mui/material/AppBar'
import Box from '@mui/material/Box'
import CircularProgress from '@mui/material/CircularProgress'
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
import CloseIcon from '@mui/icons-material/Close'
import ExpandLessIcon from '@mui/icons-material/ExpandLess'
import ExpandMoreIcon from '@mui/icons-material/ExpandMore'
import NotificationsNoneOutlinedIcon from '@mui/icons-material/NotificationsNoneOutlined'
import LogoutIcon from '@mui/icons-material/Logout'
import ChevronRightIcon from '@mui/icons-material/ChevronRight'
import { useAuth } from '../auth'
import { canAny, defaultRouteForUser } from '../permissions'
import { adminNavigation, employeeNavigation, findNavigationItem, type NavItem } from '../navigation'
import { useRealtime } from '../realtime'
import { AppButton } from '../../components/ui/AppButton'
import { LoadingState } from '../../components/ui/StatePanels'
import { tokens } from '../../theme/tokens'
import { useI18n } from '../i18n'

const drawerWidth = tokens.layout.drawerWidth

function Brand({ variant, reserveCloseSpace = false }: { variant: 'admin' | 'employee'; reserveCloseSpace?: boolean }) {
  const { t } = useI18n()
  return (
    <Stack
      direction="row"
      spacing={1.5}
      alignItems="center"
      sx={{ px: 2.5, pr: reserveCloseSpace ? 7 : 2.5, py: 2.25 }}
    >
      <Box
        sx={{
          width: 32,
          height: 32,
          display: 'grid',
          placeItems: 'center',
          flexShrink: 0,
          borderRadius: `${tokens.radius.small + 2}px`,
          bgcolor: 'primary.main',
          color: 'primary.contrastText',
        }}
      >
        <Box component="svg" viewBox="0 0 32 32" sx={{ width: 18, height: 18 }} aria-hidden="true">
          <path d="M5 26 16 5l11 21h-6l-5-10-5 10H5Z" fill="currentColor" />
          <path d="M12 23h8" stroke="currentColor" strokeWidth="2.5" />
        </Box>
      </Box>
      <Box sx={{ minWidth: 0 }}>
        <Typography
          variant="h5"
          component="div"
          sx={{ color: 'text.primary', lineHeight: 1.05, letterSpacing: '-0.03em' }}
          translate="no"
        >
          Anex
        </Typography>
        <Typography
          variant="caption"
          sx={{
            color: tokens.color.inkSubtle,
            display: 'block',
            mt: 0.5,
            fontFamily: tokens.font.mono,
            fontSize: 10.5,
            letterSpacing: '0.01em',
          }}
        >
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
  const childrenId = useId()
  const hasActiveChild = item.children?.some((child) => location.pathname === child.path) ?? false
  const [openState, setOpenState] = useState({ active: hasActiveChild, open: hasActiveChild })
  if (openState.active !== hasActiveChild) {
    setOpenState({ active: hasActiveChild, open: hasActiveChild || openState.open })
  }
  const { open } = openState
  if (item.permission && !canAny(user, Array.isArray(item.permission) ? item.permission : [item.permission]))
    return null
  const active = item.end ? location.pathname === item.path : location.pathname === item.path || hasActiveChild
  const activeSurface = active && !item.children?.length
  const Icon = item.icon
  const content = (
    <>
      {Icon ? (
        <ListItemIcon
          sx={{
            color: active ? 'primary.main' : tokens.color.inkMuted,
            minWidth: 32,
          }}
        >
          <Icon sx={{ fontSize: 18 }} />
        </ListItemIcon>
      ) : (
        <Box sx={{ width: 32 }} />
      )}
      <ListItemText
        primary={t(item.label)}
        slotProps={{
          primary: {
            variant: 'body2',
            noWrap: true,
            sx: {
              color: active ? 'primary.main' : tokens.color.inkMuted,
              fontWeight: active ? 500 : 400,
              fontSize: 13.5,
            },
          },
        }}
      />
      {item.children ? (
        open ? (
          <ExpandLessIcon sx={{ color: active ? 'primary.main' : tokens.color.inkSubtle }} fontSize="small" />
        ) : (
          <ExpandMoreIcon sx={{ color: active ? 'primary.main' : tokens.color.inkSubtle }} fontSize="small" />
        )
      ) : null}
    </>
  )

  return (
    <>
      <ListItemButton
        {...(item.children
          ? { component: 'button' as const, type: 'button' as const }
          : {
              component: Link,
              to: item.path,
              state: item.path === '/employee/models' && location.pathname === '/employee/routing'
                ? { from: location.pathname + location.search }
                : undefined,
            })}
        onClick={() => {
          if (item.children) setOpenState((current) => ({ ...current, open: !current.open }))
          else onNavigate?.()
        }}
        aria-current={!item.children && active ? 'page' : undefined}
        aria-expanded={item.children ? open : undefined}
        aria-controls={item.children ? childrenId : undefined}
        sx={{
          mx: 1,
          width: 'calc(100% - 16px)',
          mb: 0.25,
          pl: depth ? 4 : 1.5,
          pr: 1,
          minHeight: 36,
          borderRadius: `${tokens.radius.small + 2}px`,
          borderLeft: 2,
          borderColor: activeSurface && depth === 0 ? 'primary.main' : 'transparent',
          color: active ? 'primary.main' : tokens.color.inkMuted,
          bgcolor: activeSurface ? tokens.color.accentSoft : 'transparent',
          '&:hover': {
            bgcolor: tokens.color.accentSoft,
            color: 'text.primary',
          },
          '&:focus-visible': {
            outline: `2px solid ${tokens.color.accent}`,
            outlineOffset: -2,
          },
        }}
      >
        {content}
      </ListItemButton>
      {item.children ? (
        <Collapse id={childrenId} in={open} unmountOnExit>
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
        bgcolor: 'background.default',
        color: 'text.primary',
      }}
    >
      <Box sx={{ position: 'relative', flexShrink: 0 }}>
        <Box
          component={Link}
          to="/"
          sx={{
            display: 'block',
            minHeight: 48,
            color: 'inherit',
            textDecoration: 'none',
          }}
          aria-label={t('Anex home')}
          onClick={onNavigate}
        >
          <Brand variant={variant} reserveCloseSpace={Boolean(onNavigate)} />
        </Box>
        {onNavigate ? (
          <IconButton
            aria-label={t('Close navigation')}
            onClick={onNavigate}
            size="large"
            sx={{ position: 'absolute', right: 8, top: 8 }}
          >
            <CloseIcon fontSize="small" />
          </IconButton>
        ) : null}
      </Box>
      <Divider sx={{ borderColor: 'divider' }} />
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
                color: tokens.color.inkSubtle,
                lineHeight: 2.2,
                px: 2.5,
                pt: 1.5,
                fontFamily: tokens.font.mono,
                fontSize: 10.5,
                fontWeight: 500,
                letterSpacing: '0.02em',
                textTransform: 'none',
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
          px: 2.5,
          py: 2,
          borderTop: 1,
          borderColor: 'divider',
          display: 'flex',
          alignItems: 'center',
          gap: 1,
        }}
      >
        <Box aria-hidden="true" sx={{ width: 6, height: 6, borderRadius: '50%', bgcolor: 'primary.main' }} />
        <Typography
          variant="caption"
          sx={{ color: tokens.color.inkSubtle, fontFamily: tokens.font.mono, fontSize: 10.5 }}
          translate="no"
        >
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
  const location = useLocation()
  const [mobileNavigation, setMobileNavigation] = useState({ open: false, pathname: location.pathname })
  if (mobileNavigation.pathname !== location.pathname) {
    setMobileNavigation({ open: false, pathname: location.pathname })
  }
  const mobileOpen = mobileNavigation.open && mobileNavigation.pathname === location.pathname
  const closeMobileNavigation = () => setMobileNavigation({ open: false, pathname: location.pathname })
  const [anchor, setAnchor] = useState<HTMLElement | null>(null)
  const [loggingOut, setLoggingOut] = useState(false)
  const fullBleed = location.pathname === '/admin/routing' || location.pathname.startsWith('/admin/routing/')
  const navigation = variant === 'admin' ? adminNavigation : employeeNavigation
  const current = findNavigationItem(navigation, location.pathname)
  const root = variant === 'admin' ? '/admin' : '/employee'
  const home = defaultRouteForUser(user)

  useEffect(() => {
    document.title = `${t(current?.label ?? (variant === 'admin' ? 'Administration' : 'My workspace'))} · Anex`
    return () => {
      document.title = 'Anex · Enterprise AI gateway'
    }
  }, [current?.label, t, variant])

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
          borderRadius: `${tokens.radius.small + 2}px`,
          bgcolor: 'primary.main',
          color: 'primary.contrastText',
          fontWeight: 500,
          textDecoration: 'none',
          display: 'inline-flex',
          alignItems: 'center',
          minHeight: { xs: tokens.buttonHeightLarge, md: 'auto' },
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
          bgcolor: 'background.default',
        }}
      >
        <SidebarContent variant={variant} />
      </Box>
      <Drawer
        open={mobileOpen}
        onClose={closeMobileNavigation}
        ModalProps={{ keepMounted: true }}
        PaperProps={{ id: 'mobile-navigation' }}
        sx={{
          display: { xs: 'block', md: 'none' },
          '& .MuiDrawer-paper': { width: drawerWidth, border: 0, bgcolor: 'background.default' },
        }}
      >
        <SidebarContent variant={variant} onNavigate={closeMobileNavigation} />
      </Drawer>
      <Box
        sx={{
          width: { md: `calc(100% - ${drawerWidth}px)` },
          ml: { md: `${drawerWidth}px` },
          minWidth: 0,
          display: 'flex',
          flexDirection: 'column',
          minHeight: '100vh',
          bgcolor: 'background.default',
        }}
      >
        <AppBar
          position="sticky"
          color="inherit"
          elevation={0}
          sx={{
            bgcolor: 'background.default',
            backgroundImage: 'none',
            borderBottom: 1,
            borderColor: 'divider',
          }}
        >
          <Toolbar
            variant="dense"
            sx={{
              minHeight: tokens.layout.topbarHeight,
              gap: { xs: 0.5, sm: 1 },
              px: { xs: 1, sm: 2, md: 3 },
            }}
          >
            <IconButton
              edge="start"
              aria-label={t('Open navigation')}
              aria-expanded={mobileOpen}
              aria-controls="mobile-navigation"
              onClick={() => setMobileNavigation({ open: true, pathname: location.pathname })}
              sx={{
                display: { md: 'none' },
                ml: 0,
                width: { xs: tokens.buttonHeightLarge, md: tokens.controlHeight },
                height: { xs: tokens.buttonHeightLarge, md: tokens.controlHeight },
              }}
            >
              <MenuIcon />
            </IconButton>
            <Stack direction="row" spacing={0.75} alignItems="center" sx={{ minWidth: 0, flexShrink: 1 }}>
              <Typography
                component={Link}
                to={root}
                variant="caption"
                sx={{
                  color: 'text.secondary',
                  textDecoration: 'none',
                  whiteSpace: 'nowrap',
                  display: { xs: 'none', sm: 'inline-flex' },
                  alignItems: 'center',
                  minHeight: { xs: tokens.buttonHeightLarge, md: 'auto' },
                  fontFamily: tokens.font.mono,
                  fontSize: 11,
                }}
              >
                {t(variant === 'admin' ? 'Administration' : 'My workspace')}
              </Typography>
              <ChevronRightIcon
                sx={{ color: 'text.disabled', fontSize: 14, display: { xs: 'none', sm: 'block' } }}
                aria-hidden="true"
              />
              <Typography noWrap sx={{ fontSize: 13, fontWeight: 500, minWidth: 0 }}>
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
                    animation: simulated || connected ? 'anex-breathe 2.4s ease-in-out infinite' : 'none',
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
              sx={{
                minHeight: { xs: tokens.buttonHeightLarge, md: tokens.controlHeightSmall },
                minWidth: { xs: tokens.buttonHeightLarge },
                px: { xs: 1, sm: 1.5 },
                flexShrink: 0,
                whiteSpace: 'nowrap',
              }}
            >
              {locale === 'en' ? '中文' : 'EN'}
            </AppButton>
            <Tooltip title={t('Notifications')}>
              <IconButton
                component={Link}
                to={variant === 'admin' ? '/admin/alerts' : '/employee/usage'}
                aria-label={t('Notifications')}
                sx={{
                  width: { xs: tokens.buttonHeightLarge, md: tokens.controlHeight },
                  height: { xs: tokens.buttonHeightLarge, md: tokens.controlHeight },
                }}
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
                minHeight: { xs: tokens.buttonHeightLarge, md: tokens.controlHeightSmall },
                minWidth: { xs: tokens.buttonHeightLarge },
                px: { xs: 0.75, sm: 1.5 },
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
                  bgcolor: tokens.color.accentSoft,
                  color: 'primary.main',
                  fontSize: 12,
                  fontWeight: 600,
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
          <Divider sx={{ borderColor: 'divider', my: 0.5 }} />
          <MenuItem component={Link} to={home} onClick={() => setAnchor(null)}>
            {t('Go to {area}', {
              area: t(home === '/admin' ? 'administration' : 'my workspace'),
            })}
          </MenuItem>
          <MenuItem
            disabled={loggingOut}
            onClick={() => {
              if (loggingOut) return
              setLoggingOut(true)
              void logout()
            }}
          >
            {loggingOut ? (
              <CircularProgress size={16} sx={{ mr: 1.5 }} aria-hidden="true" />
            ) : (
              <LogoutIcon fontSize="small" sx={{ mr: 1.5 }} aria-hidden="true" />
            )}
            {t(loggingOut ? 'Signing out…' : 'Sign out')}
          </MenuItem>
        </Menu>
        <Box
          component="main"
          id="main-content"
          tabIndex={-1}
          sx={{
            p: fullBleed ? 0 : { xs: 2.5, md: `${tokens.layout.gutter}px` },
            pt: fullBleed ? 0 : { xs: 3, md: 4 },
            maxWidth: fullBleed ? 'none' : tokens.layout.contentMaxWidth,
            mx: fullBleed ? 0 : 'auto',
            width: '100%',
            flexGrow: 1,
            height: fullBleed ? `calc(100vh - ${tokens.layout.topbarHeight}px)` : undefined,
            minHeight: fullBleed ? 0 : undefined,
            overflow: fullBleed ? { xs: 'auto', md: 'hidden' } : undefined,
            display: 'flex',
            flexDirection: 'column',
          }}
        >
          <Suspense fallback={<LoadingState />}>{children ?? <Outlet />}</Suspense>
        </Box>
      </Box>
    </Box>
  )
}
