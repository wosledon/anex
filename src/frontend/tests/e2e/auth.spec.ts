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

import { test, expect } from '@playwright/test'
import { mockApi } from './fixtures'

test('company sign-in page exposes SSO and scoped demo entry points', async ({ page }) => {
  await mockApi(page)
  await page.goto('/login')
  await expect(page.getByRole('heading', { name: 'Sign in to Anex' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Continue with company SSO' })).toBeVisible()
  await expect(page.getByText('model:invoke')).toBeVisible()
  await expect(page.getByText('mcp:report')).toBeVisible()
})

test('language switch localizes navigation and persists across reloads', async ({ page }) => {
  await mockApi(page)
  await page.goto('/login')
  await page.getByRole('button', { name: 'Explore admin console' }).click()
  await page.getByRole('button', { name: 'Switch to 简体中文' }).click()
  await expect(page.getByRole('heading', { name: '运营总览' })).toBeVisible()
  await expect(page.getByRole('link', { name: '调用分析' })).toBeVisible()
  await page.reload()
  await expect(page.getByRole('heading', { name: '运营总览' })).toBeVisible()
})

test('employee demo enters a privacy-scoped workspace without admin navigation', async ({ page }) => {
  await mockApi(page)
  await page.goto('/login')
  await page.getByRole('button', { name: 'Explore employee workspace' }).click()
  await expect(page).toHaveURL(/\/employee$/)
  await expect(page.getByRole('heading', { name: /Good afternoon/ })).toBeVisible()
  await expect(page.getByRole('navigation', { name: 'Employee workspace' })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Call analysis' })).toHaveCount(0)
  await expect(page.getByText(/Company routing, upstream mappings and company costs stay private/)).toBeVisible()
})
