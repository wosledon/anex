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
// Modified for built-in role localization coverage (2026-12-23).

import { beforeEach, describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen } from '@testing-library/react'
import { LocaleProvider, useI18n } from './i18n'

function Probe() {
  const { locale, setLocale, t } = useI18n()
  return (
    <div>
      <span data-testid="locale">{locale}</span>
      <span data-testid="title">{t('Operations overview')}</span>
      <span data-testid="interpolated">{t('Hello {name}', { name: 'Lin' })}</span>
      <span data-testid="roles">
        {['PlatformAdmin', 'OrganizationAdmin', 'NodeAdmin', 'SecurityAuditor', 'WorkloadOwner', 'Finance', 'ReadOnlyAuditor', 'Employee']
          .map((role) => t(role))
          .join(',')}
      </span>
      <button onClick={() => setLocale(locale === 'en' ? 'zh-CN' : 'en')}>switch</button>
    </div>
  )
}

describe('localization', () => {
  beforeEach(() => {
    const values = new Map<string, string>()
    vi.stubGlobal('localStorage', {
      get length() {
        return values.size
      },
      clear: () => values.clear(),
      getItem: (key: string) => values.get(key) ?? null,
      key: (index: number) => [...values.keys()][index] ?? null,
      removeItem: (key: string) => {
        values.delete(key)
      },
      setItem: (key: string, value: string) => {
        values.set(key, value)
      },
    } satisfies Storage)
    document.documentElement.lang = 'en'
  })

  it('switches copy and persists the selected locale', () => {
    const first = render(
      <LocaleProvider>
        <Probe />
      </LocaleProvider>,
    )
    expect(screen.getByTestId('title')).toHaveTextContent('Operations overview')
    fireEvent.click(screen.getByRole('button', { name: 'switch' }))
    expect(screen.getByTestId('locale')).toHaveTextContent('zh-CN')
    expect(screen.getByTestId('title')).toHaveTextContent('运营总览')
    expect(screen.getByTestId('roles')).toHaveTextContent(
      '平台管理员,组织管理员,节点管理员,安全审计员,工作负载所有者,财务,只读审计员,员工',
    )
    expect(localStorage.getItem('anex.locale')).toBe('zh-CN')
    expect(document.documentElement.lang).toBe('zh-CN')
    first.unmount()

    render(
      <LocaleProvider>
        <Probe />
      </LocaleProvider>,
    )
    expect(screen.getByTestId('locale')).toHaveTextContent('zh-CN')
    expect(screen.getByTestId('title')).toHaveTextContent('运营总览')
  })

  it('interpolates variables and preserves technical fallback strings', () => {
    render(
      <LocaleProvider>
        <Probe />
      </LocaleProvider>,
    )
    expect(screen.getByTestId('interpolated')).toHaveTextContent('Hello Lin')
  })
})
