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

export const tokens = {
  color: {
    ink: '#16282C',
    paper: '#F3F6F5',
    surface: '#FFFFFF',
    surfaceMuted: '#F7F9F8',
    teal: '#087F73',
    tealDark: '#06665D',
    tealBright: '#67D8C5',
    amber: '#B76612',
    red: '#B83A36',
    slate: '#5D6D70',
    white: '#FFFFFF',
    line: '#DDE5E2',
    mist: '#E8EFEC',
    tealSoft: '#E3F2EE',
    amberSoft: '#FFF3E3',
    redSoft: '#FCECEA',
    success: '#24734D',
    info: '#356FA2',
    chartBlue: '#477FA5',
    chartAmber: '#D69A4A',
    navMuted: '#9BAEAE',
  },
  font: {
    sans: '"IBM Plex Sans Variable", "IBM Plex Sans", "Segoe UI", "PingFang SC", "Microsoft YaHei", sans-serif',
    mono: '"IBM Plex Mono", "Cascadia Code", monospace',
  },
  radius: {
    small: 6,
    medium: 10,
    large: 14,
  },
  layout: {
    drawerWidth: 264,
    topbarHeight: 68,
    contentMaxWidth: 1680,
    gutter: 32,
  },
  shadow: {
    card: 'none',
    menu: '0 16px 40px rgba(22, 40, 44, 0.14)',
  },
  controlHeight: 40,
  controlHeightSmall: 32,
} as const
