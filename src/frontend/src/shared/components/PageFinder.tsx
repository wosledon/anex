// Copyright 2026 Anex contributors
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

import { useEffect, useId, useLayoutEffect, useMemo, useRef, useState, type KeyboardEvent } from 'react'
import Box from '@mui/material/Box'
import IconButton from '@mui/material/IconButton'
import ListItemButton from '@mui/material/ListItemButton'
import ListItemText from '@mui/material/ListItemText'
import Typography from '@mui/material/Typography'
import SearchIcon from '@mui/icons-material/Search'
import CheckIcon from '@mui/icons-material/Check'
import { useLocation, useNavigate } from 'react-router-dom'
import { AppDialog } from '../../components/ui/AppDialog'
import { AppTextField } from '../../components/ui/AppTextField'
import { translate, useI18n } from '../i18n'
import { navigationState, type NavSection } from '../navigation'
import { tokens } from '../../theme/tokens'

const shortcut = /Mac|iPhone|iPad/.test(navigator.platform) ? '⌘ K' : 'Ctrl K'

export function PageFinderButton({ compact, iconOnly, onClick }: {
  compact?: boolean
  iconOnly?: boolean
  onClick: (trigger: HTMLElement) => void
}) {
  const { t } = useI18n()
  const label = t('Find page')
  if (iconOnly) {
    return (
      <IconButton aria-label={label} aria-keyshortcuts="Control+k Meta+k" onClick={(event) => onClick(event.currentTarget)}>
        <SearchIcon fontSize="small" />
      </IconButton>
    )
  }
  return (
    <ListItemButton
      onClick={(event) => onClick(event.currentTarget)}
      aria-label={label}
      aria-keyshortcuts="Control+k Meta+k"
      aria-haspopup="dialog"
      sx={{
        mx: 1,
        mb: 1,
        px: 1.5,
        minHeight: 40,
        gap: 1.5,
        justifyContent: compact ? 'center' : 'flex-start',
        border: 1,
        borderColor: 'divider',
        borderRadius: `${tokens.radius.small + 2}px`,
        color: 'text.secondary',
      }}
    >
      <SearchIcon sx={{ fontSize: 18 }} />
      {compact ? null : (
        <>
          <ListItemText primary={label} slotProps={{ primary: { variant: 'body2' } }} />
          <Typography component="kbd" variant="caption" sx={{ fontFamily: tokens.font.mono }}>{shortcut}</Typography>
        </>
      )}
    </ListItemButton>
  )
}

export function PageFinderDialog({ navigation, open, onClose, onExited }: {
  navigation: NavSection[]
  open: boolean
  onClose: (restoreFocus?: boolean) => void
  onExited: () => void
}) {
  const { t } = useI18n()
  const location = useLocation()
  const navigate = useNavigate()
  const listId = useId()
  const searchInput = useRef<HTMLInputElement>(null)
  const [query, setQuery] = useState('')
  const [highlight, setHighlight] = useState(0)
  const pages = useMemo(() => navigation.flatMap((section) => {
    return section.items.flatMap((item) => (item.children ?? [item]).map((page) => {
      const group = item.children ? [section.label, item.label] : [section.label]
      const labels = [...group, page.label]
      const search = [...labels, ...labels.map((label) => translate(label, 'zh-CN')), page.path].join(' ').toLowerCase()
      return { page, context: group.map((label) => t(label)).join(' / '), search }
    }))
  }), [navigation, t])
  const results = query.trim() ? pages.filter(({ search }) => search.includes(query.trim().toLowerCase())) : pages
  const activeIndex = Math.min(highlight, Math.max(0, results.length - 1))

  useLayoutEffect(() => {
    if (open) searchInput.current?.focus()
  }, [open])

  useEffect(() => {
    if (open) document.getElementById(`${listId}-${activeIndex}`)?.scrollIntoView?.({ block: 'nearest' })
  }, [open, activeIndex, listId])

  function goTo(path: string) {
    onClose(false)
    navigate(path, { state: navigationState(path, location) })
  }

  function handleKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.nativeEvent.isComposing || !results.length || event.altKey || event.ctrlKey || event.metaKey) return
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault()
      const delta = event.key === 'ArrowDown' ? 1 : -1
      setHighlight((activeIndex + delta + results.length) % results.length)
    } else if (event.key === 'Enter') {
      event.preventDefault()
      if (!event.repeat) goTo(results[activeIndex].page.path)
    }
  }

  return (
    <AppDialog
      open={open}
      onClose={() => { onClose(); setQuery(''); setHighlight(0) }}
      disableRestoreFocus
      TransitionProps={{ onExited }}
      title="Find page"
      size="sm"
    >
      <AppTextField
        autoFocus
        inputRef={searchInput}
        label="Search pages"
        placeholder="Search by page name or path"
        type="search"
        value={query}
        onChange={(event) => { setQuery(event.target.value); setHighlight(0) }}
        onKeyDown={handleKeyDown}
        inputProps={{
          role: 'combobox',
          'aria-autocomplete': 'list',
          'aria-expanded': true,
          'aria-controls': listId,
          'aria-activedescendant': results.length ? `${listId}-${activeIndex}` : undefined,
        }}
      />
      <Typography role="status" variant="caption" color="text.secondary" sx={{ display: 'block', my: 1.5 }}>
        {results.length ? t('Use ↑ and ↓ to choose a page, then press Enter.') : t('No matching pages. Try another name or path.')}
      </Typography>
      <Box id={listId} role="listbox" aria-label={t('Pages')} sx={{ maxHeight: '50dvh', overflowY: 'auto' }}>
        {results.map(({ page, context }, index) => {
          const current = page.path === location.pathname
          const Icon = page.icon
          return (
            <ListItemButton
              key={page.path}
              id={`${listId}-${index}`}
              component="button"
              type="button"
              role="option"
              tabIndex={-1}
              aria-selected={activeIndex === index}
              aria-current={current ? 'page' : undefined}
              onMouseDown={(event) => event.preventDefault()}
              onClick={() => goTo(page.path)}
              sx={{ gap: 1.5, borderRadius: 1, py: 1, '&.Mui-focusVisible': { outlineOffset: -2 } }}
            >
              {Icon ? <Icon sx={{ fontSize: 18, color: 'text.secondary' }} /> : null}
              <Box sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>
                <Typography variant="body2">{t(page.label)}</Typography>
                <Typography variant="caption" color="text.secondary">{context}</Typography>
              </Box>
              {current ? <CheckIcon aria-label={t('Current page')} sx={{ ml: 'auto', fontSize: 18, color: 'primary.main' }} /> : null}
            </ListItemButton>
          )
        })}
      </Box>
    </AppDialog>
  )
}
