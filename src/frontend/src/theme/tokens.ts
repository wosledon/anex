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

export const tokens = {
  color: {
    ink: '#102A43',
    paper: '#F5F7FA',
    surface: '#FFFFFF',
    surfaceMuted: '#F8FAFC',
    teal: '#0F766E',
    tealBright: '#5EEAD4',
    amber: '#D97706',
    red: '#B42318',
    slate: '#475467',
    white: '#FFFFFF',
    line: '#D9E2EC',
    mist: '#EAF0F6',
    tealSoft: '#E6F4F1',
    amberSoft: '#FFF4E5',
    redSoft: '#FDECEA',
    success: '#067647',
    info: '#175CD3',
  },
  font: {
    sans: '"IBM Plex Sans Variable", "IBM Plex Sans", "Segoe UI", "PingFang SC", "Microsoft YaHei", sans-serif',
    mono: '"IBM Plex Mono", "Cascadia Code", monospace',
  },
  radius: {
    small: 7,
    medium: 12,
    large: 16,
  },
  layout: {
    drawerWidth: 248,
    topbarHeight: 64,
    contentMaxWidth: 1600,
    gutter: 24,
  },
  shadow: {
    card: '0 1px 2px rgba(16, 42, 67, 0.04)',
    menu: '0 12px 32px rgba(16, 42, 67, 0.16)',
  },
  controlHeight: 40,
  controlHeightSmall: 32,
} as const
