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

import { createTheme } from '@mui/material/styles'
import { tokens } from './tokens'

const theme = createTheme({
  palette: {
    mode: 'light',
    primary: { main: tokens.color.teal, dark: '#0B5D56', contrastText: tokens.color.white },
    secondary: { main: tokens.color.ink, contrastText: tokens.color.white },
    background: { default: tokens.color.paper, paper: tokens.color.white },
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
    h1: { fontSize: 30, lineHeight: 1.2, fontWeight: 600, letterSpacing: '-0.025em' },
    h2: { fontSize: 22, lineHeight: 1.25, fontWeight: 600, letterSpacing: '-0.018em' },
    h3: { fontSize: 17, lineHeight: 1.35, fontWeight: 600 },
    h4: { fontSize: 15, lineHeight: 1.4, fontWeight: 600 },
    body1: { fontSize: 14, lineHeight: 1.6 },
    body2: { fontSize: 13, lineHeight: 1.55 },
    button: { textTransform: 'none', fontWeight: 600, letterSpacing: 0 },
    caption: { fontSize: 12, lineHeight: 1.45 },
    overline: { fontSize: 12, lineHeight: 1.4, fontWeight: 500, letterSpacing: '0.02em' },
  },
  shape: { borderRadius: tokens.radius.medium },
  spacing: 8,
  components: {
    MuiCssBaseline: {
      styleOverrides: {
        ':root': { colorScheme: 'light' },
        body: {
          margin: 0,
          backgroundColor: tokens.color.paper,
          color: tokens.color.ink,
          fontFamily: tokens.font.sans,
        },
        '*:focus-visible': {
          outline: `3px solid ${tokens.color.teal}`,
          outlineOffset: 2,
        },
        '::selection': { backgroundColor: tokens.color.tealSoft, color: tokens.color.ink },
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
        },
        contained: { '&:hover': { boxShadow: 'none' } },
      },
    },
    MuiIconButton: {
      styleOverrides: {
        root: { borderRadius: tokens.radius.small },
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
        root: { borderColor: tokens.color.line, boxShadow: 'none', borderRadius: tokens.radius.medium },
      },
    },
    MuiTextField: {
      defaultProps: { size: 'small', fullWidth: true },
      styleOverrides: {
        root: {
          '& .MuiOutlinedInput-root': {
            borderRadius: tokens.radius.small,
            backgroundColor: tokens.color.white,
            '& fieldset': { borderColor: tokens.color.line },
            '&:hover fieldset': { borderColor: tokens.color.slate },
            '&.Mui-focused fieldset': { borderColor: tokens.color.teal, borderWidth: 2 },
            '&.Mui-error fieldset': { borderColor: tokens.color.red },
            '&.Mui-disabled': { backgroundColor: tokens.color.paper },
          },
          '& .MuiInputBase-input': { color: tokens.color.ink, fontSize: 14 },
          '& .MuiInputLabel-root': { color: tokens.color.slate, fontSize: 14 },
          '& .MuiInputLabel-root.Mui-focused': { color: tokens.color.teal },
          '& .MuiFormHelperText-root': { marginLeft: 0, color: tokens.color.slate },
          '& .MuiFormHelperText-root.Mui-error': { color: tokens.color.red },
        },
      },
    },
    MuiSelect: {
      styleOverrides: {
        select: { minHeight: tokens.controlHeight, borderRadius: tokens.radius.small },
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
        paper: { borderRadius: tokens.radius.large, border: `1px solid ${tokens.color.line}` },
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
  },
})

export default theme
