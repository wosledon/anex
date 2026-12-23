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
// Modified for the soot and lime console redesign (2026-12-23).

export const tokens = {
  color: {
    ground: '#0F0F0F',
    groundSoft: '#121211',
    surface: '#161616',
    surfaceRaised: '#1C1C1A',
    surfaceMuted: '#191917',
    ink: '#F2F3EC',
    inkMuted: '#A2A59C',
    inkSubtle: '#868B80',
    line: '#2A2B27',
    lineStrong: '#3B3D36',
    accent: '#DAFA9C',
    accentStrong: '#C6EF7F',
    accentSoft: 'rgba(218, 250, 156, 0.11)',
    accentLine: 'rgba(218, 250, 156, 0.32)',
    accentInk: '#0F0F0F',
    success: '#B7E36B',
    warning: '#F2B35C',
    danger: '#FF6B5E',
    info: '#7CC4E8',
    white: '#FFFFFF',
    chartLime: '#DAFA9C',
    chartBlue: '#7CC4E8',
    chartAmber: '#F2B35C',
    chartSlate: '#8C9086',
    navMuted: '#8F9389',
  },
  font: {
    sans: '"IBM Plex Sans Variable", "IBM Plex Sans", "PingFang SC", "Microsoft YaHei", sans-serif',
    mono: '"IBM Plex Mono", "Cascadia Code", monospace',
  },
  radius: {
    small: 6,
    medium: 10,
    large: 14,
    xl: 18,
  },
  layout: {
    drawerWidth: 264,
    topbarHeight: 56,
    contentMaxWidth: 1600,
    gutter: 32,
  },
  shadow: {
    card: 'none',
    menu: '0 18px 48px rgba(0, 0, 0, 0.55)',
  },
  controlHeight: 40,
  controlHeightSmall: 32,
  buttonHeight: 40,
  buttonHeightLarge: 44,
} as const
