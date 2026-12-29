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
// Modified for the soot and lime console redesign (2026-12-23).
// Modified to keep interactive targets touch-sized on narrow screens (2026-12-29).
// Modified to extend touch sizing to form fields and labeled controls (2026-12-29).

import { createTheme } from '@mui/material/styles'
import { tokens } from './tokens'

const theme = createTheme({
  palette: {
    mode: 'dark',
    primary: {
      main: tokens.color.accent,
      dark: tokens.color.accentStrong,
      light: '#E9FFC7',
      contrastText: tokens.color.accentInk,
    },
    secondary: {
      main: tokens.color.surfaceRaised,
      dark: tokens.color.surface,
      light: tokens.color.lineStrong,
      contrastText: tokens.color.ink,
    },
    background: {
      default: tokens.color.ground,
      paper: tokens.color.surface,
    },
    text: {
      primary: tokens.color.ink,
      secondary: tokens.color.inkMuted,
      disabled: tokens.color.inkSubtle,
    },
    divider: tokens.color.line,
    error: { main: tokens.color.danger, contrastText: tokens.color.ground },
    warning: { main: tokens.color.warning, contrastText: tokens.color.ground },
    success: { main: tokens.color.success, contrastText: tokens.color.ground },
    info: { main: tokens.color.info, contrastText: tokens.color.ground },
    action: {
      hover: tokens.color.accentSoft,
      selected: tokens.color.accentLine,
      disabled: tokens.color.inkSubtle,
      disabledBackground: tokens.color.surfaceMuted,
    },
  },
  typography: {
    fontFamily: tokens.font.sans,
    fontSize: 14,
    h1: {
      fontSize: 'clamp(32px, 2.4vw, 40px)',
      lineHeight: 1.08,
      fontWeight: 500,
      letterSpacing: '-0.04em',
      textWrap: 'balance',
    },
    h2: {
      fontSize: 'clamp(24px, 2vw, 30px)',
      lineHeight: 1.14,
      fontWeight: 500,
      letterSpacing: '-0.032em',
      textWrap: 'balance',
    },
    h3: {
      fontSize: 17,
      lineHeight: 1.35,
      fontWeight: 600,
      letterSpacing: '-0.012em',
      textWrap: 'balance',
    },
    h4: { fontSize: 14.5, lineHeight: 1.45, fontWeight: 600, letterSpacing: '-0.005em' },
    h5: { fontSize: 20, lineHeight: 1.2, fontWeight: 500, letterSpacing: '-0.025em' },
    body1: { fontSize: 14.5, lineHeight: 1.62, textWrap: 'pretty' },
    body2: { fontSize: 13.5, lineHeight: 1.55, textWrap: 'pretty' },
    button: { textTransform: 'none', fontWeight: 500, letterSpacing: '-0.005em' },
    caption: { fontSize: 12, lineHeight: 1.45 },
    overline: {
      fontSize: 11,
      lineHeight: 1.4,
      fontWeight: 500,
      letterSpacing: '0.01em',
      textTransform: 'none',
    },
  },
  shape: { borderRadius: tokens.radius.medium },
  spacing: 8,
  components: {
    MuiCssBaseline: {
      styleOverrides: {
        ':root': { colorScheme: 'dark' },
        html: {
          minWidth: 320,
          background: tokens.color.ground,
          scrollBehavior: 'auto',
        },
        body: {
          margin: 0,
          minWidth: 320,
          minHeight: '100vh',
          backgroundColor: tokens.color.ground,
          color: tokens.color.ink,
          fontFamily: tokens.font.sans,
          WebkitFontSmoothing: 'antialiased',
          textRendering: 'optimizeLegibility',
        },
        '#root': { minHeight: '100vh' },
        '*, *::before, *::after': { boxSizing: 'border-box' },
        '*': { scrollbarColor: `${tokens.color.lineStrong} transparent` },
        '*:focus-visible': {
          outline: `2px solid ${tokens.color.accent}`,
          outlineOffset: 2,
        },
        '::selection': {
          backgroundColor: tokens.color.accent,
          color: tokens.color.accentInk,
        },
        '@keyframes anex-rise': {
          from: { opacity: 0, transform: 'translateY(14px)' },
          to: { opacity: 1, transform: 'translateY(0)' },
        },
        '@keyframes anex-trace-x': {
          '0%': { opacity: 0, transform: 'translateX(-10%)' },
          '12%': { opacity: 1 },
          '82%': { opacity: 1 },
          '100%': { opacity: 0, transform: 'translateX(420%)' },
        },
        '@keyframes anex-trace-y': {
          '0%': { opacity: 0, transform: 'translateY(-10%)' },
          '12%': { opacity: 1 },
          '82%': { opacity: 1 },
          '100%': { opacity: 0, transform: 'translateY(260%)' },
        },
        '@keyframes anex-breathe': {
          '0%, 100%': { opacity: 0.45 },
          '50%': { opacity: 1 },
        },
        '@media (prefers-reduced-motion: reduce)': {
          '*, *::before, *::after': {
            scrollBehavior: 'auto !important',
            animationDuration: '0.01ms !important',
            animationIterationCount: '1 !important',
            transitionDuration: '0.01ms !important',
          },
        },
      },
    },
    MuiButton: {
      defaultProps: { disableElevation: true },
      styleOverrides: {
        root: {
          minHeight: tokens.buttonHeight,
          borderRadius: tokens.radius.small + 2,
          paddingInline: 16,
          boxShadow: 'none',
          touchAction: 'manipulation',
          '@media (max-width: 899.95px)': { minHeight: tokens.buttonHeightLarge },
          transition: 'background-color 150ms ease, border-color 150ms ease, color 150ms ease, transform 120ms ease',
          '@media (hover: hover) and (pointer: fine)': {
            '&:hover': { transform: 'translateY(-1px)' },
          },
          '&:active': { transform: 'translateY(1px) scale(0.985)' },
          '&.Mui-focusVisible': {
            boxShadow: `0 0 0 2px ${tokens.color.accent}`,
          },
        },
        sizeSmall: {
          minHeight: 32,
          paddingInline: 12,
          fontSize: 13,
          '@media (max-width: 899.95px)': { minHeight: tokens.buttonHeightLarge },
        },
        sizeLarge: { minHeight: tokens.buttonHeightLarge, paddingInline: 20, fontSize: 15 },
        contained: {
          '&:hover': { boxShadow: 'none' },
          '&.MuiButton-containedPrimary': {
            backgroundColor: tokens.color.accent,
            color: tokens.color.accentInk,
            '&:hover': { backgroundColor: tokens.color.accentStrong },
          },
          '&.MuiButton-containedSecondary': {
            backgroundColor: tokens.color.surfaceRaised,
            color: tokens.color.ink,
            border: `1px solid ${tokens.color.line}`,
            '&:hover': { backgroundColor: tokens.color.surfaceMuted, borderColor: tokens.color.lineStrong },
          },
        },
        outlined: {
          borderColor: tokens.color.lineStrong,
          color: tokens.color.ink,
          '&:hover': {
            borderColor: tokens.color.accent,
            backgroundColor: tokens.color.accentSoft,
          },
        },
        text: {
          color: tokens.color.ink,
          '&:hover': { backgroundColor: tokens.color.accentSoft },
        },
      },
    },
    MuiIconButton: {
      styleOverrides: {
        root: {
          borderRadius: tokens.radius.small + 2,
          color: tokens.color.inkMuted,
          touchAction: 'manipulation',
          '&:hover': { color: tokens.color.ink, backgroundColor: tokens.color.accentSoft },
        },
        sizeSmall: {
          '@media (max-width: 899.95px)': { width: tokens.buttonHeightLarge, height: tokens.buttonHeightLarge },
        },
        sizeMedium: {
          '@media (max-width: 899.95px)': { width: tokens.buttonHeightLarge, height: tokens.buttonHeightLarge },
        },
      },
    },
    MuiPaper: {
      styleOverrides: {
        root: { backgroundImage: 'none', backgroundColor: tokens.color.surface },
        outlined: { borderColor: tokens.color.line },
      },
    },
    MuiCard: {
      defaultProps: { variant: 'outlined' },
      styleOverrides: {
        root: {
          borderColor: tokens.color.line,
          boxShadow: tokens.shadow.card,
          borderRadius: tokens.radius.large,
          backgroundColor: tokens.color.surface,
        },
      },
    },
    MuiTextField: {
      defaultProps: { size: 'small', fullWidth: true },
      styleOverrides: {
        root: {
          '& .MuiOutlinedInput-root': {
            borderRadius: tokens.radius.small + 2,
            backgroundColor: tokens.color.groundSoft,
            '@media (max-width: 899.95px)': { minHeight: tokens.buttonHeightLarge },
            '& fieldset': { borderColor: tokens.color.line },
            '&:hover fieldset': { borderColor: tokens.color.lineStrong },
            '&.Mui-focused fieldset': {
              borderColor: tokens.color.accent,
              borderWidth: 2,
            },
            '&.Mui-error fieldset': { borderColor: tokens.color.danger },
            '&.Mui-disabled': { backgroundColor: tokens.color.surfaceMuted },
          },
          '& .MuiInputBase-input': { color: tokens.color.ink, fontSize: 14 },
          '& .MuiInputBase-input::placeholder': { color: tokens.color.inkSubtle, opacity: 1 },
          '& .MuiInputLabel-root': { color: tokens.color.inkMuted, fontSize: 14 },
          '& .MuiInputLabel-root.Mui-focused': { color: tokens.color.accent },
          '& .MuiFormHelperText-root': {
            marginLeft: 0,
            color: tokens.color.inkMuted,
          },
          '& .MuiFormHelperText-root.Mui-error': { color: tokens.color.danger },
        },
      },
    },
    MuiSelect: {
      styleOverrides: {
        select: {
          boxSizing: 'border-box',
          height: tokens.controlHeight,
          minHeight: tokens.controlHeight,
          borderRadius: tokens.radius.small + 2,
          '@media (max-width: 899.95px)': {
            height: tokens.buttonHeightLarge,
            minHeight: tokens.buttonHeightLarge,
          },
        },
        icon: { color: tokens.color.inkMuted },
      },
    },
    MuiFormControlLabel: {
      styleOverrides: {
        root: {
          '@media (max-width: 899.95px)': { minHeight: tokens.buttonHeightLarge },
        },
      },
    },
    MuiSwitch: {
      defaultProps: { size: 'small' },
      styleOverrides: {
        root: { width: 42, height: 24 },
        switchBase: {
          padding: 2,
          color: tokens.color.inkMuted,
          '&.Mui-checked': {
            color: tokens.color.accentInk,
            '& + .MuiSwitch-track': { backgroundColor: tokens.color.accent, opacity: 1 },
          },
        },
        thumb: { width: 20, height: 20 },
        track: { borderRadius: 12, opacity: 1, backgroundColor: tokens.color.lineStrong },
      },
    },
    MuiCheckbox: {
      defaultProps: { size: 'small' },
      styleOverrides: {
        root: {
          color: tokens.color.inkMuted,
          '&.Mui-checked': { color: tokens.color.accent },
        },
      },
    },
    MuiRadio: {
      defaultProps: { size: 'small' },
      styleOverrides: {
        root: {
          color: tokens.color.inkMuted,
          '&.Mui-checked': { color: tokens.color.accent },
        },
      },
    },
    MuiDialog: {
      styleOverrides: {
        paper: {
          borderRadius: tokens.radius.xl,
          border: `1px solid ${tokens.color.line}`,
          backgroundColor: tokens.color.surface,
          boxShadow: tokens.shadow.menu,
          overscrollBehavior: 'contain',
        },
      },
    },
    MuiDrawer: {
      styleOverrides: {
        paper: {
          backgroundColor: tokens.color.ground,
          borderColor: tokens.color.line,
          boxShadow: tokens.shadow.menu,
          overscrollBehavior: 'contain',
        },
      },
    },
    MuiAlert: {
      styleOverrides: {
        root: { borderRadius: tokens.radius.medium, fontSize: 13.5, alignItems: 'center' },
        standardSuccess: {
          backgroundColor: 'rgba(183, 227, 107, 0.1)',
          color: tokens.color.success,
          border: '1px solid rgba(183, 227, 107, 0.28)',
        },
        standardError: {
          backgroundColor: 'rgba(255, 107, 94, 0.1)',
          color: tokens.color.danger,
          border: '1px solid rgba(255, 107, 94, 0.28)',
        },
        standardWarning: {
          backgroundColor: 'rgba(242, 179, 92, 0.1)',
          color: tokens.color.warning,
          border: '1px solid rgba(242, 179, 92, 0.28)',
        },
        standardInfo: {
          backgroundColor: 'rgba(124, 196, 232, 0.1)',
          color: tokens.color.info,
          border: '1px solid rgba(124, 196, 232, 0.28)',
        },
      },
    },
    MuiChip: {
      styleOverrides: {
        root: {
          borderRadius: tokens.radius.small,
          fontWeight: 500,
          borderColor: tokens.color.line,
        },
        sizeSmall: { height: 24 },
      },
    },
    MuiTooltip: {
      defaultProps: { arrow: true },
      styleOverrides: {
        tooltip: {
          backgroundColor: tokens.color.ink,
          color: tokens.color.ground,
          fontSize: 12,
          borderRadius: tokens.radius.small,
          padding: '6px 10px',
        },
        arrow: { color: tokens.color.ink },
      },
    },
    MuiMenu: {
      styleOverrides: {
        paper: {
          border: `1px solid ${tokens.color.line}`,
          boxShadow: tokens.shadow.menu,
          borderRadius: tokens.radius.medium,
          backgroundColor: tokens.color.surface,
        },
        list: { padding: 4 },
      },
    },
    MuiMenuItem: {
      styleOverrides: {
        root: {
          minHeight: 32,
          fontSize: 13.5,
          borderRadius: tokens.radius.small,
          marginInline: 4,
          '@media (max-width: 899.95px)': { minHeight: tokens.buttonHeightLarge },
          '&:hover': { backgroundColor: tokens.color.accentSoft },
          '&.Mui-selected': { backgroundColor: tokens.color.accentSoft, color: tokens.color.accent },
        },
      },
    },
    MuiListItemButton: {
      styleOverrides: {
        root: {
          touchAction: 'manipulation',
          '@media (max-width: 899.95px)': { minHeight: tokens.buttonHeightLarge },
          '&.Mui-focusVisible': { outlineOffset: -2 },
        },
      },
    },
    MuiLinearProgress: {
      styleOverrides: {
        root: { height: 4, borderRadius: 999, backgroundColor: tokens.color.surfaceRaised },
        bar: { borderRadius: 999, backgroundColor: tokens.color.accent },
      },
    },
    MuiTabs: {
      styleOverrides: {
        root: { minHeight: 40, borderBottom: `1px solid ${tokens.color.line}` },
        indicator: { backgroundColor: tokens.color.accent, height: 2 },
        flexContainer: { gap: 4 },
      },
    },
    MuiTab: {
      styleOverrides: {
        root: {
          minHeight: 40,
          paddingInline: 16,
          '@media (max-width: 899.95px)': { minHeight: tokens.buttonHeightLarge },
          textTransform: 'none',
          fontSize: 13.5,
          fontWeight: 500,
          color: tokens.color.inkMuted,
          '&.Mui-selected': { color: tokens.color.accent },
          '&:hover': { color: tokens.color.ink },
        },
      },
    },
    MuiAccordion: {
      styleOverrides: {
        root: {
          backgroundColor: tokens.color.surface,
          border: `1px solid ${tokens.color.line}`,
          borderRadius: `${tokens.radius.medium}px !important`,
          '&::before': { display: 'none' },
          '&.Mui-expanded': { margin: 0 },
        },
      },
    },
    MuiAccordionSummary: {
      styleOverrides: {
        root: { minHeight: 48, '&.Mui-expanded': { minHeight: 48 } },
        content: { fontSize: 13.5, fontWeight: 500, color: tokens.color.ink },
        expandIconWrapper: { color: tokens.color.inkMuted },
      },
    },
    MuiAccordionDetails: {
      styleOverrides: {
        root: { color: tokens.color.inkMuted, fontSize: 13.5, lineHeight: 1.65 },
      },
    },
  },
})

export default theme
