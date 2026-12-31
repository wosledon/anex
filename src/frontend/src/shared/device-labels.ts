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

import type { DeviceView } from './api/view-models'

const clientLabels: Record<string, string> = {
  web: 'Web', anexWeb: 'Web', 'anex-web': 'Web', anexCli: 'Anex CLI', 'anex-cli': 'Anex CLI',
  anexDesktop: 'Anex Desktop', 'anex-desktop': 'Anex Desktop', codeCli: 'Code CLI',
  desktopAgent: 'Desktop agent', idePlugin: 'IDE plugin', zCode: 'ZCode', service: 'Service',
}

export function sessionClientLabel(client: string) {
  return Object.hasOwn(clientLabels, client) ? clientLabels[client] : client
}

export function deviceLabel(row: Pick<DeviceView, 'device' | 'client'>, t: (key: string) => string) {
  return row.device || t(sessionClientLabel(row.client) === 'Web' ? 'Web browser' : 'Unnamed device')
}
