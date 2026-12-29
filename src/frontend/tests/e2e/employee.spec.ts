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
// Modified for buyer acceptance and live journey hardening (2026-12-22).
// Modified for the cross-surface Anex console redesign (2026-12-20).
// Modified to cover narrow filter layout and mobile navigation dismissal (2026-12-29).

import { test, expect } from '@playwright/test'
import { loginAs } from './fixtures'

test('employee overview prioritizes models, personal context and scoped usage', async ({ page }) => {
  await loginAs(page, 'employee')
  await expect(page.getByRole('heading', { name: 'Start with a model' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Workspace connected' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Personal usage' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Connection & security' })).toBeVisible()
  await expect(page.getByRole('link', { name: 'View model center' })).toBeVisible()
  await expect(page.getByText('Northstar Inference')).toHaveCount(0)
})

test('employee overview remains usable on a narrow screen', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 })
  await loginAs(page, 'employee')
  await expect(page.getByRole('button', { name: 'Open navigation' })).toBeVisible()
  await expect(page.getByRole('link', { name: 'View model center' })).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)
  await page.getByRole('button', { name: 'Open navigation' }).click()
  await expect(page.getByRole('navigation', { name: 'Employee workspace navigation' })).toBeVisible()
  await page.getByRole('button', { name: 'Close navigation' }).click()
  await expect(page.getByRole('button', { name: 'Open navigation' })).toHaveAttribute('aria-expanded', 'false')
})

test('employee model filters remain within a narrow viewport', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 })
  await loginAs(page, 'employee')
  await page.getByRole('button', { name: 'Open navigation' }).click()
  await page.getByRole('link', { name: 'Model center', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Model center' })).toBeVisible()
  await expect(page.getByLabel('Category', { exact: true })).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)
})

test('employee model center filters authorized models without exposing upstream mappings', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.getByRole('link', { name: 'Model center', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Model center' })).toBeVisible()
  await page.getByLabel('Model, capability or use case').fill('code')
  await expect(page.getByRole('heading', { name: 'Atlas Code 70B' })).toBeVisible()
  await expect(
    page.getByText(
      /Company route mappings, upstream suppliers, company call volume and company costs are intentionally hidden/,
    ),
  ).toBeVisible()
  await expect(page.getByText('Northstar Inference')).toHaveCount(0)
})

test('employee creates a personal model → strategy → supplier route', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.getByRole('link', { name: 'Personal routes' }).click()
  await expect(page.getByRole('group', { name: 'Personal route DAG' })).toBeVisible()
  expect(await page.locator('body').textContent()).not.toContain('undefined')
  await page.getByRole('button', { name: 'New personal route' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Route name').fill('Review workflow')
  await dialog.getByRole('combobox', { name: 'Model', exact: true }).click()
  await page.getByRole('option', { name: 'Atlas Code 70B' }).click()
  await dialog.getByRole('combobox', { name: 'Primary upstream model' }).click()
  await page.getByRole('option', { name: 'atlas-code-70b' }).click()
  await dialog.getByRole('button', { name: 'Save route' }).click()
  await expect(page.getByText('Personal route created.')).toBeVisible()
})

test('employee adds a write-only personal supplier credential', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.getByRole('link', { name: 'Suppliers', exact: true }).click()
  await expect(page.getByText('Enterprise default supplier')).toBeVisible()
  await expect(page.getByText(/Endpoint and credentials are not exposed/)).toBeVisible()
  await page.getByRole('button', { name: 'Add personal supplier' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Supplier name').fill('Private review pool')
  await dialog.getByLabel('Endpoint').fill('https://private.example/v1')
  await dialog.getByLabel('Supplier credential').fill('write-only-secret')
  await dialog.getByLabel('Model ID').fill('review-model')
  await dialog.getByRole('checkbox', { name: /I confirm the supplier data-use/ }).check()
  await dialog.getByRole('button', { name: 'Save supplier' }).click()
  await expect(page.getByText('Personal supplier created.')).toBeVisible()
  await expect(page.getByText('write-only-secret')).toHaveCount(0)
})

test('employee creates and revokes a scoped API key', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.getByRole('link', { name: 'API keys' }).click()
  await expect(page.getByRole('heading', { name: 'API keys', level: 1 })).toBeVisible()
  await page.getByRole('button', { name: 'Create API key' }).click()
  const createDialog = page.getByRole('dialog')
  await createDialog.getByLabel('Key name').fill('Employee E2E key')
  await createDialog.getByRole('button', { name: 'Create API key' }).click()
  const secretDialog = page.getByRole('dialog', { name: 'API key created' })
  await expect(secretDialog.getByText(/anx_sk_/)).toBeVisible()
  await secretDialog.getByRole('button', { name: 'Done' }).click()
  const row = page.getByRole('row').filter({ hasText: 'Employee E2E key' })
  await expect(row).toBeVisible()
  await row.getByRole('button', { name: 'Revoke' }).click()
  await page.getByRole('dialog', { name: 'Revoke API key?' }).getByRole('button', { name: 'Revoke' }).click()
  await expect(row).toContainText('disabled')
})

test('employee help documents the session connector credential without identity privileges', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.getByRole('link', { name: 'Connect & help' }).click()
  await page.getByRole('tab', { name: 'ZCode' }).click()
  await expect(page.getByText(/random per-session connector credential/)).toBeVisible()
  await expect(page.getByText(/X-Anex-Connector-Key/)).toBeVisible()
  await expect(page.getByText(/no upstream Anex identity privileges/)).toBeVisible()
  await expect(page.getByText('anex-local')).toHaveCount(0)
})

test('employee usage records remain personal and filterable', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.getByRole('button', { name: 'Usage & approvals' }).click()
  await page.getByRole('link', { name: 'Usage records' }).click()
  await expect(page.getByRole('heading', { name: 'Usage records' })).toBeVisible()
  await expect(page.getByText('Recorded calls', { exact: true })).toBeVisible()
  await expect(page.getByText('Calls today', { exact: true })).toHaveCount(0)
  await expect(page.getByText('29%', { exact: true })).toHaveCount(0)
  await page.getByLabel('Resource or Trace ID').fill('Code review assistant')
  await expect(page.getByText('Code review assistant').first()).toBeVisible()
  await expect(page.getByText(/Anex records metadata and hashes, not raw prompts or responses/)).toBeVisible()
})
