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
// Modified for the cross-surface Anex console redesign (2026-12-20).

import { createTheme } from '@mui/material/styles'
import { tokens } from './tokens'

const theme = createTheme({
  palette: {
    mode: 'light',
    primary: {
      main: tokens.color.teal,
      dark: tokens.color.tealDark,
      contrastText: tokens.color.white,
    },
    secondary: { main: tokens.color.ink, contrastText: tokens.color.white },
    background: { default: tokens.color.paper, paper: tokens.color.surface },
    text: { primary: tokens.color.ink, secondary: tokens.color.slate },
    divider: tokens.color.line,
    error: { main: tokens.color.red, contrastText: tokens.color.white },
    warning: { main: tokens.color.amber, contrastText: tokens.color.white },
    success: { main: tokens.color.success, contrastText: tokens.color.white },
    info: { main: tokens.color.info, contrastText: tokens.color.white },
  },
  typography: {
    fontFamily: tokens.font.sans,
    fontSize: 14,
    h1: {
      fontSize: 32,
      lineHeight: 1.2,
      fontWeight: 620,
      letterSpacing: '-0.035em',
      textWrap: 'balance',
    },
    h2: {
      fontSize: 26,
      lineHeight: 1.25,
      fontWeight: 600,
      letterSpacing: '-0.025em',
      textWrap: 'balance',
    },
    h3: {
      fontSize: 16,
      lineHeight: 1.4,
      fontWeight: 620,
      letterSpacing: '-0.008em',
      textWrap: 'balance',
    },
    h4: { fontSize: 14, lineHeight: 1.45, fontWeight: 620 },
    h5: { fontSize: 20, lineHeight: 1.25, fontWeight: 600 },
    body1: { fontSize: 14, lineHeight: 1.6, textWrap: 'pretty' },
    body2: { fontSize: 13, lineHeight: 1.55, textWrap: 'pretty' },
    button: { textTransform: 'none', fontWeight: 600, letterSpacing: 0 },
    caption: { fontSize: 12, lineHeight: 1.45 },
    overline: {
      fontSize: 11,
      lineHeight: 1.4,
      fontWeight: 600,
      letterSpacing: '0.04em',
    },
  },
  shape: { borderRadius: tokens.radius.medium },
  spacing: 8,
  components: {
    MuiCssBaseline: {
      styleOverrides: {
        ':root': { colorScheme: 'light' },
        html: {
          minWidth: 320,
          background: tokens.color.paper,
          scrollBehavior: 'smooth',
        },
        body: {
          margin: 0,
          minWidth: 320,
          minHeight: '100vh',
          backgroundColor: tokens.color.paper,
          color: tokens.color.ink,
          fontFamily: tokens.font.sans,
          WebkitFontSmoothing: 'antialiased',
          textRendering: 'optimizeLegibility',
        },
        '#root': { minHeight: '100vh' },
        '*, *::before, *::after': { boxSizing: 'border-box' },
        '*:focus-visible': {
          outline: `3px solid ${tokens.color.teal}`,
          outlineOffset: 2,
        },
        '::selection': {
          backgroundColor: tokens.color.tealSoft,
          color: tokens.color.ink,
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
          minHeight: tokens.controlHeight,
          borderRadius: tokens.radius.small,
          paddingInline: 16,
          boxShadow: 'none',
          touchAction: 'manipulation',
          transition: 'background-color 140ms ease, border-color 140ms ease, transform 100ms ease',
          '&:active': { transform: 'translateY(1px)' },
          '&.Mui-focusVisible': {
            boxShadow: `0 0 0 3px ${tokens.color.tealSoft}`,
          },
        },
        contained: {
          '&:hover': { boxShadow: 'none', backgroundColor: tokens.color.teal },
          '&.MuiButton-containedPrimary:hover': { backgroundColor: tokens.color.tealDark },
        },
        text: { '&:hover': { backgroundColor: tokens.color.tealSoft } },
      },
    },
    MuiIconButton: {
      styleOverrides: {
        root: {
          borderRadius: tokens.radius.small,
          touchAction: 'manipulation',
        },
      },
    },
    MuiPaper: {
      styleOverrides: {
        root: { backgroundImage: 'none' },
        outlined: { borderColor: tokens.color.line },
      },
    },
    MuiCard: {
      defaultProps: { variant: 'outlined' },
      styleOverrides: {
        root: {
          borderColor: tokens.color.line,
          boxShadow: tokens.shadow.card,
          borderRadius: tokens.radius.medium,
        },
      },
    },
    MuiTextField: {
      defaultProps: { size: 'small', fullWidth: true },
      styleOverrides: {
        root: {
          '& .MuiOutlinedInput-root': {
            borderRadius: tokens.radius.small,
            backgroundColor: tokens.color.surface,
            '& fieldset': { borderColor: tokens.color.line },
            '&:hover fieldset': { borderColor: tokens.color.slate },
            '&.Mui-focused fieldset': {
              borderColor: tokens.color.teal,
              borderWidth: 2,
            },
            '&.Mui-error fieldset': { borderColor: tokens.color.red },
            '&.Mui-disabled': { backgroundColor: tokens.color.paper },
          },
          '& .MuiInputBase-input': { color: tokens.color.ink, fontSize: 14 },
          '& .MuiInputLabel-root': { color: tokens.color.slate, fontSize: 14 },
          '& .MuiInputLabel-root.Mui-focused': { color: tokens.color.teal },
          '& .MuiFormHelperText-root': {
            marginLeft: 0,
            color: tokens.color.slate,
          },
          '& .MuiFormHelperText-root.Mui-error': { color: tokens.color.red },
        },
      },
    },
    MuiSelect: {
      styleOverrides: {
        select: {
          boxSizing: 'border-box',
          height: tokens.controlHeight,
          minHeight: tokens.controlHeight,
          borderRadius: tokens.radius.small,
        },
      },
    },
    MuiSwitch: {
      defaultProps: { size: 'small' },
      styleOverrides: {
        root: { width: 42, height: 24 },
        switchBase: { padding: 2 },
        thumb: { width: 20, height: 20 },
        track: { borderRadius: 12, opacity: 1 },
      },
    },
    MuiCheckbox: { defaultProps: { size: 'small' } },
    MuiRadio: { defaultProps: { size: 'small' } },
    MuiDialog: {
      styleOverrides: {
        paper: {
          borderRadius: tokens.radius.large,
          border: `1px solid ${tokens.color.line}`,
          boxShadow: tokens.shadow.menu,
          overscrollBehavior: 'contain',
        },
      },
    },
    MuiDrawer: {
      styleOverrides: {
        paper: {
          borderColor: tokens.color.line,
          boxShadow: tokens.shadow.menu,
          overscrollBehavior: 'contain',
        },
      },
    },
    MuiAlert: {
      styleOverrides: {
        root: { borderRadius: tokens.radius.small },
      },
    },
    MuiChip: {
      styleOverrides: {
        root: { borderRadius: tokens.radius.small, fontWeight: 500 },
        sizeSmall: { height: 24 },
      },
    },
    MuiTooltip: {
      defaultProps: { arrow: true },
      styleOverrides: {
        tooltip: {
          backgroundColor: tokens.color.ink,
          fontSize: 12,
          borderRadius: tokens.radius.small,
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
        },
      },
    },
    MuiListItemButton: {
      styleOverrides: {
        root: {
          touchAction: 'manipulation',
          '&.Mui-focusVisible': { outlineOffset: -2 },
        },
      },
    },
  },
})

export default theme
