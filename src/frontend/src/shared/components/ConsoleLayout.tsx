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
// Modified to keep page titles and mobile account shortcuts readable (2026-12-31).
// Modified for buyer acceptance and live journey hardening (2026-12-22).
// Modified for the cross-surface Anex console redesign (2026-12-20).
// Modified for the soot and lime console redesign (2026-12-23).
// Modified to keep parent and child navigation items at equal width (2026-12-23).
// Modified to synchronize navigation state and improve mobile keyboard access (2026-12-29).
// Modified to keep the browser document title aligned with the active route (2026-12-29).
// Modified to use the shared workspace destination and prevent duplicate sign-out actions (2026-12-30).
// Modified to keep mobile breadcrumbs and language controls readable on narrow screens (2026-12-30).
// Modified to retain personal route context when opening the model center (2026-12-31).
// Modified to add a compact sidebar and permission-aware page search (2026-12-31).

import { Suspense, useEffect, useId, useMemo, useRef, useState, type MouseEventHandler, type ReactNode } from 'react'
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
import MenuOpenIcon from '@mui/icons-material/MenuOpen'
import CloseIcon from '@mui/icons-material/Close'
import ExpandLessIcon from '@mui/icons-material/ExpandLess'
import ExpandMoreIcon from '@mui/icons-material/ExpandMore'
import NotificationsNoneOutlinedIcon from '@mui/icons-material/NotificationsNoneOutlined'
import LogoutIcon from '@mui/icons-material/Logout'
import ChevronRightIcon from '@mui/icons-material/ChevronRight'
import { useAuth } from '../auth'
import { canAccessRoute, defaultRouteForUser } from '../permissions'
import { adminNavigation, employeeNavigation, findNavigationItem, navigationState, visibleNavigation, type NavItem, type NavSection } from '../navigation'
import { PageFinderButton, PageFinderDialog } from './PageFinder'
import { useRealtime } from '../realtime'
import { AppButton } from '../../components/ui/AppButton'
import { LoadingState } from '../../components/ui/StatePanels'
import { tokens } from '../../theme/tokens'
import { useI18n } from '../i18n'

const drawerWidth = tokens.layout.drawerWidth

function Brand({ variant, compact, reserveCloseSpace }: { variant: 'admin' | 'employee'; compact?: boolean; reserveCloseSpace?: boolean }) {
  const { t } = useI18n()
  return (
    <Stack
      direction="row"
      spacing={compact ? 0 : 1.5}
      alignItems="center"
      justifyContent={compact ? 'center' : 'flex-start'}
      sx={{ px: compact ? 1 : 2.5, pr: reserveCloseSpace ? 7 : undefined, py: 2.25 }}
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
      <Box sx={{ minWidth: 0, display: compact ? 'none' : 'block' }}>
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

function NavigationItem({ item, depth = 0, compact, onNavigate }: {
  item: NavItem
  depth?: number
  compact?: boolean
  onNavigate?: () => void
}) {
  const { t } = useI18n()
  const location = useLocation()
  const childrenId = useId()
  const activeLink = useRef<HTMLDivElement | null>(null)
  const [menuAnchor, setMenuAnchor] = useState<HTMLElement | null>(null)
  const hasActiveChild = item.children?.some((child) => location.pathname === child.path) ?? false
  const [openState, setOpenState] = useState({ path: location.pathname, open: hasActiveChild })
  if (openState.path !== location.pathname) {
    setOpenState({ path: location.pathname, open: hasActiveChild })
  }
  const open = compact ? Boolean(menuAnchor) : openState.open
  const active = hasActiveChild || (!item.children && location.pathname === item.path)
  const ExpandIcon = open ? ExpandLessIcon : ExpandMoreIcon
  const Icon = item.icon
  useEffect(() => {
    activeLink.current?.scrollIntoView?.({ block: 'nearest' })
  }, [active, compact])

  const handleClick: MouseEventHandler<HTMLElement> = (event) => {
    if (!item.children) onNavigate?.()
    else if (compact) setMenuAnchor(event.currentTarget)
    else setOpenState({ path: location.pathname, open: !open })
  }
  const button = (
    <ListItemButton
      ref={active && !item.children ? activeLink : undefined}
      aria-label={compact ? t(item.label) : undefined}
      {...(item.children
        ? { component: 'button' as const, type: 'button' as const, 'aria-haspopup': compact ? 'menu' as const : undefined }
        : { component: Link, to: item.path, state: navigationState(item.path, location) })}
      onClick={handleClick}
      selected={active}
      aria-current={active && !item.children ? 'page' : undefined}
      aria-expanded={item.children ? open : undefined}
      aria-controls={item.children ? childrenId : undefined}
      sx={{
        mx: 1,
        width: 'calc(100% - 16px)',
        mb: 0.25,
        px: compact ? 1 : 1.5,
        pl: compact ? 1 : depth ? 4 : 1.5,
        minHeight: 40,
        justifyContent: compact ? 'center' : 'flex-start',
        borderRadius: `${tokens.radius.small + 2}px`,
        borderLeft: compact ? 0 : 2,
        borderColor: active && depth === 0 ? 'primary.main' : 'transparent',
        color: active ? 'primary.main' : tokens.color.inkMuted,
        bgcolor: active ? tokens.color.accentSoft : 'transparent',
      }}
    >
      {Icon ? (
        <ListItemIcon sx={{ color: 'inherit', minWidth: compact ? 0 : 32 }}><Icon sx={{ fontSize: 18 }} /></ListItemIcon>
      ) : null}
      {compact ? null : (
        <>
          <ListItemText
            primary={t(item.label)}
            slotProps={{ primary: { variant: 'body2', noWrap: true, sx: { fontWeight: active ? 500 : 400 } } }}
          />
          {item.children ? <ExpandIcon fontSize="small" /> : null}
        </>
      )}
    </ListItemButton>
  )
  return (
    <>
      {compact ? <Tooltip title={t(item.label)} placement="right">{button}</Tooltip> : button}
      {compact && item.children ? (
        <Menu
          id={childrenId}
          anchorEl={menuAnchor}
          open={open}
          onClose={() => setMenuAnchor(null)}
          anchorOrigin={{ vertical: 'top', horizontal: 'right' }}
          transformOrigin={{ vertical: 'top', horizontal: 'left' }}
          slotProps={{ list: { 'aria-label': t(item.label), dense: true } }}
        >
          {item.children.map((child) => (
            <MenuItem
              key={child.path}
              component={Link}
              to={child.path}
              state={navigationState(child.path, location)}
              selected={child.path === location.pathname}
              aria-current={child.path === location.pathname ? 'page' : undefined}
              onClick={() => { setMenuAnchor(null); onNavigate?.() }}
            >
              {t(child.label)}
            </MenuItem>
          ))}
        </Menu>
      ) : null}
      {!compact && item.children ? (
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

function SidebarContent({ variant, home, navigation, compact, onToggle, onNavigate, onFind }: {
  variant: 'admin' | 'employee'
  home: string
  navigation: NavSection[]
  compact?: boolean
  onToggle?: () => void
  onNavigate?: () => void
  onFind: () => void
}) {
  const { t } = useI18n()
  const toggleLabel = t(compact ? 'Expand sidebar' : 'Collapse sidebar')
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
          to={home}
          sx={{ display: 'block', minHeight: 48, color: 'inherit', textDecoration: 'none' }}
          aria-label={t('Anex home')}
          onClick={onNavigate}
        >
          <Brand variant={variant} compact={compact} reserveCloseSpace={Boolean(onNavigate)} />
        </Box>
        {onToggle ? (
          <Tooltip title={toggleLabel} placement="right">
            <IconButton
              size="small"
              aria-label={toggleLabel}
              aria-expanded={!compact}
              onClick={onToggle}
              sx={compact ? { display: 'flex', mx: 'auto', mb: 1 } : { position: 'absolute', right: 12, top: 20 }}
            >
              {compact ? <MenuOpenIcon fontSize="small" /> : <MenuIcon fontSize="small" />}
            </IconButton>
          </Tooltip>
        ) : null}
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
      <PageFinderButton compact={compact} onClick={onFind} />
      <Divider sx={{ borderColor: 'divider' }} />
      <List
        component="nav"
        aria-label={t(variant === 'admin' ? 'Administration navigation' : 'Employee workspace navigation')}
        sx={{ py: 1.5, flexGrow: 1, minHeight: 0, overflowY: 'auto' }}
      >
        {navigation.map((section) => (
          <Box key={section.label}>
            {compact ? <Divider sx={{ mx: 2, my: 1 }} /> : (
              <ListSubheader
                disableSticky
                sx={{
                  bgcolor: 'transparent',
                  color: tokens.color.inkSubtle,
                  lineHeight: 2.2,
                  px: 2.5,
                  pt: 1.5,
                  fontFamily: tokens.font.mono,
                  fontSize: 11.5,
                  fontWeight: 500,
                }}
              >
                {t(section.label)}
              </ListSubheader>
            )}
            {section.items.map((item) => (
              <NavigationItem key={item.path} item={item} compact={compact} onNavigate={onNavigate} />
            ))}
          </Box>
        ))}
      </List>
      <Box
        sx={{
          display: compact ? 'none' : 'flex',
          px: 2.5,
          py: 2,
          borderTop: 1,
          borderColor: 'divider',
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
  const [compact, setCompact] = useState(false)
  const [finderOpen, setFinderOpen] = useState(false)
  const finderTrigger = useRef<HTMLElement | null>(null)
  function openFinder(trigger?: HTMLElement) {
    finderTrigger.current = trigger ?? (document.activeElement instanceof HTMLElement ? document.activeElement : null)
    setFinderOpen(true)
  }
  const fullBleed = location.pathname === '/admin/routing' || location.pathname.startsWith('/admin/routing/')
  const navigation = useMemo(() => visibleNavigation(variant === 'admin' ? adminNavigation : employeeNavigation, user), [variant, user])
  const current = findNavigationItem(navigation, location.pathname)
  const home = defaultRouteForUser(user)
  const otherArea = variant === 'admin' ? '/employee' : '/admin'
  const devicesPath = `/${variant}/devices`
  const canOpenDevices = findNavigationItem(navigation, devicesPath)
  const quickPath = variant === 'admin' ? '/admin/alerts' : '/employee/usage'
  const quickPage = findNavigationItem(navigation, quickPath)
  const quickLabel = variant === 'admin' ? 'Notifications' : 'Usage records'

  useEffect(() => {
    function handleShortcut(event: KeyboardEvent) {
      if (event.key.toLowerCase() !== 'k' || event.altKey || event.shiftKey || !(event.metaKey || event.ctrlKey)) return
      if (event.defaultPrevented || event.repeat || document.querySelector('[aria-modal="true"], [role="menu"]')) return
      if (event.target instanceof Element && event.target.closest('input, textarea, select, [contenteditable="true"], [role="combobox"]')) return
      event.preventDefault()
      openFinder()
    }
    window.addEventListener('keydown', handleShortcut)
    return () => window.removeEventListener('keydown', handleShortcut)
  }, [])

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
          width: compact ? 72 : drawerWidth,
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
        <SidebarContent
          variant={variant}
          home={home}
          navigation={navigation}
          compact={compact}
          onToggle={() => setCompact((value) => !value)}
          onFind={openFinder}
        />
      </Box>
      <PageFinderDialog
        navigation={navigation}
        open={finderOpen}
        onClose={(restoreFocus = true) => {
          if (!restoreFocus) finderTrigger.current = null
          setFinderOpen(false)
        }}
        onExited={() => {
          finderTrigger.current?.focus({ preventScroll: true })
          finderTrigger.current = null
        }}
      />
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
        <SidebarContent variant={variant} home={home} navigation={navigation} onNavigate={closeMobileNavigation} onFind={openFinder} />
      </Drawer>
      <Box
        sx={{
          width: { md: `calc(100% - ${compact ? 72 : drawerWidth}px)` },
          ml: { md: `${compact ? 72 : drawerWidth}px` },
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
                to={home}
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
              <Typography noWrap title={t(current?.label ?? 'Overview')} sx={{ fontSize: 13, fontWeight: 500, minWidth: 0, lineHeight: 1.35 }}>
                {t(current?.label ?? 'Overview')}
              </Typography>
            </Stack>
            <Box sx={{ flexGrow: 1 }} />
            <Box sx={{ display: { xs: 'inline-flex', md: 'none' } }}>
              <PageFinderButton iconOnly onClick={openFinder} />
            </Box>
            <Tooltip
              title={
                simulated
                  ? t('Demo realtime stream')
                  : connected
                    ? t('Live updates connected')
                    : t('Live updates reconnecting')
              }
            >
              <Stack direction="row" spacing={0.75} alignItems="center" sx={{ mr: { xs: 0, sm: 1 }, display: simulated ? { xs: 'none', sm: 'flex' } : 'flex' }}>
                <Box
                  role="img"
                  aria-label={t(simulated ? 'Demo realtime stream' : connected ? 'Live updates connected' : 'Live updates reconnecting')}
                  sx={{
                    width: 7,
                    height: 7,
                    borderRadius: '50%',
                    bgcolor: simulated || connected ? 'success.main' : 'warning.main',
                  }}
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
            {quickPage ? (
              <Tooltip title={t(quickLabel)}>
                <IconButton
                  component={Link}
                  to={quickPath}
                  aria-label={t(quickLabel)}
                  sx={{
                    display: { xs: 'none', sm: 'inline-flex' },
                    width: { xs: tokens.buttonHeightLarge, md: tokens.controlHeight },
                    height: { xs: tokens.buttonHeightLarge, md: tokens.controlHeight },
                  }}
                >
                  <NotificationsNoneOutlinedIcon fontSize="small" />
                </IconButton>
              </Tooltip>
            ) : null}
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
          {quickPage ? (
            <MenuItem component={Link} to={quickPath} onClick={() => setAnchor(null)} sx={{ display: { xs: 'flex', sm: 'none' } }}>
              {t(quickLabel)}
            </MenuItem>
          ) : null}
          {canOpenDevices ? (
            <MenuItem component={Link} to={devicesPath} onClick={() => setAnchor(null)}>
              {t(variant === 'admin' ? 'Login & devices' : 'Login devices')}
            </MenuItem>
          ) : null}
          {canAccessRoute(user, otherArea) ? (
            <MenuItem component={Link} to={otherArea} onClick={() => setAnchor(null)}>
              {t(otherArea === '/admin' ? 'Go to administration' : 'Go to my workspace')}
            </MenuItem>
          ) : null}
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
