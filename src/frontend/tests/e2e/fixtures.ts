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
// Modified for models.dev supplier and model selection (2026-12-22).

import { expect, type Page } from '@playwright/test'
import { getMockResponse } from '../../src/shared/api/mock-data'

export async function mockApi(page: Page) {
  await page.addInitScript(() => {
    if (!localStorage.getItem('anex.locale')) localStorage.setItem('anex.locale', 'en')
  })
  await page.route('**/api/v1/**', async (route) => {
    const request = route.request()
    const url = new URL(request.url())
    const payload = getMockResponse(`${url.pathname}${url.search}`, {
      method: request.method(),
      body: request.postData() ?? undefined,
    })
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(payload) })
  })
}

export async function loginAs(page: Page, destination: 'admin' | 'employee') {
  await mockApi(page)
  await page.goto('/login')
  await page
    .getByRole('button', { name: destination === 'admin' ? 'Explore admin console' : 'Explore employee workspace' })
    .click()
  await expect(page).toHaveURL(destination === 'admin' ? /\/admin$/ : /\/employee$/)
  await expect(page.getByRole('main')).toBeVisible()
}
