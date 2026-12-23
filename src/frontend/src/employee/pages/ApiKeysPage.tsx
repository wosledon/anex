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

import { PageHeader } from '../../components/ui/PageHeader'
import { ApiKeysPanel } from '../../shared/components/ApiKeysPanel'
import { useI18n } from '../../shared/i18n'

export function ApiKeysPage() {
  const { t } = useI18n()
  return (
    <>
      <PageHeader
        title={t('API keys')}
        description={t(
          'Create scoped API keys for scripts, SDKs and API clients. Interactive sign-in, CLI sessions and workload identity remain available.',
        )}
      />
      <ApiKeysPanel />
    </>
  )
}
