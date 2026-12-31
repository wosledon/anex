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
// Modified to cover route focus reset, clipboard failure, and localized help (2026-12-29).
// Modified to cover validated key creation and protected one-time secrets (2026-12-29).
// Modified to cover unsaved supplier and personal route discard protection (2026-12-29).
// Modified to verify the underlying editor is hidden during discard confirmation (2026-12-29).
// Modified to cover mobile filter geometry, detail spacing, help tab panels and DAG re-layout (2026-12-30).
// Modified to cover keyboard navigation between usage details and the originating cell (2026-12-31).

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

test('employee route navigation resets scroll and keyboard focus', async ({ page }) => {
  await loginAs(page, 'employee')
  await expect(page.getByRole('heading', { name: 'Recent activity' })).toBeVisible()
  await page.evaluate(() => window.scrollTo(0, document.body.scrollHeight))
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBeGreaterThan(0)

  await page.getByRole('link', { name: 'Model center', exact: true }).click()

  await expect(page.getByRole('heading', { name: 'Model center', level: 1 })).toBeVisible()
  await expect(page.getByRole('main')).toBeFocused()
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(0)

  await page.getByRole('link', { name: 'Anex home' }).click()
  await expect(page).toHaveURL(/\/employee$/)
  await expect(page.getByRole('main')).toBeFocused()
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(0)
})

test('employee model filters remain within a narrow viewport', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 })
  await loginAs(page, 'employee')
  await page.getByRole('button', { name: 'Open navigation' }).click()
  await page.getByRole('link', { name: 'Model center', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Model center' })).toBeVisible()
  await expect(page.getByText('5 company models')).toBeVisible()
  await expect(page.getByText('2 active personal routes')).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Aurora 4.1', exact: true, level: 2 })).toBeVisible()
  await expect(page.getByLabel('Category', { exact: true })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Reset' })).toBeDisabled()
  const searchBox = await page.getByLabel('Model, capability or use case').boundingBox()
  const categoryBox = await page.getByLabel('Category', { exact: true }).boundingBox()
  const resetBox = await page.getByRole('button', { name: 'Reset' }).boundingBox()
  const cardHeadingBox = await page.getByRole('heading', { name: 'Aurora 4.1', exact: true, level: 2 }).boundingBox()
  expect(searchBox && categoryBox && resetBox && cardHeadingBox).toBeTruthy()
  expect(searchBox!.y + searchBox!.height).toBeLessThanOrEqual(categoryBox!.y + 1)
  expect(categoryBox!.y + categoryBox!.height).toBeLessThanOrEqual(resetBox!.y + 1)
  expect(resetBox!.y + resetBox!.height).toBeLessThanOrEqual(cardHeadingBox!.y + 1)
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
  await expect(page.getByRole('heading', { name: 'Daily coding', level: 2 })).toBeVisible()
  await page.getByRole('button', { name: 'Zoom in' }).click()
  await expect(page.getByText('110%', { exact: true })).toBeVisible()
  await page.getByRole('button', { name: 'Re-layout' }).click()
  await expect(page.getByText('100%', { exact: true })).toBeVisible()
  expect(await page.locator('body').textContent()).not.toContain('undefined')
  await page.getByRole('button', { name: 'New personal route' }).click()
  const dialog = page.getByRole('dialog', { name: 'Create personal route' })
  await dialog.getByLabel('Route name').fill('Review workflow')
  await page.keyboard.press('Escape')
  const discardDialog = page.getByRole('dialog', { name: 'Discard unsaved changes?' })
  await expect(discardDialog).toBeVisible()
  await expect(dialog).not.toBeVisible()
  await discardDialog.getByRole('button', { name: 'Keep editing' }).click()
  await expect(dialog.getByLabel('Route name')).toHaveValue('Review workflow')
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

test('employee confirms before discarding unsaved supplier credentials', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.getByRole('link', { name: 'Suppliers', exact: true }).click()
  await page.getByRole('button', { name: 'Add personal supplier' }).click()
  const dialog = page.getByRole('dialog', { name: 'Add personal supplier' })
  await dialog.getByLabel('Supplier name').fill('Unsaved supplier')
  await dialog.getByLabel('Endpoint').fill('https://unsaved.example/v1')
  await dialog.getByLabel('Supplier credential').fill('unsaved-secret')

  await page.keyboard.press('Escape')
  const discardDialog = page.getByRole('dialog', { name: 'Discard unsaved changes?' })
  await expect(discardDialog).toBeVisible()
  await expect(dialog).not.toBeVisible()
  await discardDialog.getByRole('button', { name: 'Keep editing' }).click()
  await expect(dialog.getByLabel('Supplier name')).toHaveValue('Unsaved supplier')
  await expect(dialog.getByLabel('Supplier credential')).toHaveValue('unsaved-secret')

  await dialog.getByRole('button', { name: 'Cancel' }).click()
  await discardDialog.getByRole('button', { name: 'Discard changes' }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await expect(page.getByText('unsaved-secret')).toHaveCount(0)
})

test('employee creates and revokes a scoped API key', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.getByRole('link', { name: 'API keys' }).click()
  await expect(page.getByRole('heading', { name: 'API keys', level: 1 })).toBeVisible()
  await page.getByRole('button', { name: 'Create API key' }).click()
  const createDialog = page.getByRole('dialog')
  await createDialog.getByLabel('Key name').fill('Employee E2E key')
  await createDialog.getByLabel('Key name').press('Enter')
  const secretDialog = page.getByRole('dialog', { name: 'API key created' })
  await expect(secretDialog.getByText(/anx_sk_/)).toBeVisible()
  await expect(secretDialog.getByRole('button', { name: 'Close' })).toBeDisabled()
  await page.keyboard.press('Escape')
  await expect(secretDialog).toBeVisible()
  await page.mouse.click(5, 5)
  await expect(secretDialog).toBeVisible()
  await secretDialog.getByRole('button', { name: 'Done' }).click()
  const row = page.getByRole('row').filter({ hasText: 'Employee E2E key' })
  await expect(row).toBeVisible()
  await row.getByRole('button', { name: 'Revoke' }).click()
  await page.getByRole('dialog', { name: 'Revoke API key?' }).getByRole('button', { name: 'Revoke' }).click()
  await expect(row).toContainText('disabled')
})

test('employee API key creation validates expiry before sending the request', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.getByRole('link', { name: 'API keys' }).click()
  await page.getByRole('button', { name: 'Create API key' }).click()
  const dialog = page.getByRole('dialog', { name: 'Create API key' })
  await dialog.getByLabel('Key name').fill('Invalid expiry key')
  await dialog.getByLabel('Expires on').fill('2000-01-01')
  await dialog.getByRole('button', { name: 'Create API key' }).click()

  await expect(dialog.getByText('Choose an expiration date within the next 365 days.')).toBeVisible()
  await expect(dialog.getByLabel('Expires on')).toHaveAttribute('aria-invalid', 'true')
  await expect(page.getByRole('dialog', { name: 'API key created' })).toHaveCount(0)
})

test('employee API key creation focuses and describes the missing-scope error', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.getByRole('link', { name: 'API keys' }).click()
  await page.getByRole('button', { name: 'Create API key' }).click()
  const dialog = page.getByRole('dialog', { name: 'Create API key' })
  await dialog.getByLabel('Key name').fill('Missing scopes key')
  await dialog.getByRole('checkbox', { name: /Invoke models/ }).uncheck()
  await dialog.getByRole('checkbox', { name: /Read model catalog/ }).uncheck()
  await dialog.getByRole('button', { name: 'Create API key' }).click()

  const scopes = dialog.getByRole('group', { name: 'Scopes' })
  await expect(scopes).toBeFocused()
  await expect(scopes).toHaveAttribute('aria-invalid', 'true')
  await expect(scopes).toHaveAccessibleDescription('Select at least one scope.')
  await expect(page.getByRole('dialog', { name: 'API key created' })).toHaveCount(0)
})

test('employee help documents the session connector credential without identity privileges', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.getByRole('link', { name: 'Connect & help' }).click()
  await page.getByRole('tab', { name: 'ZCode' }).click()
  await expect(page.getByRole('tabpanel', { name: 'ZCode' })).toBeVisible()
  await expect(page.getByText(/random per-session connector credential/)).toBeVisible()
  await expect(page.getByText(/X-Anex-Connector-Key/)).toBeVisible()
  await expect(page.getByText(/no upstream Anex identity privileges/)).toBeVisible()
  await expect(page.getByText('anex-local')).toHaveCount(0)
})

test('employee help reports clipboard failure without a false success or page error', async ({ page }) => {
  const pageErrors: string[] = []
  page.on('pageerror', (error) => pageErrors.push(error.message))
  await loginAs(page, 'employee')
  await page.getByRole('link', { name: 'Connect & help' }).click()
  await page.evaluate(() => {
    Object.defineProperty(navigator, 'clipboard', {
      configurable: true,
      value: { writeText: () => Promise.reject(new DOMException('denied', 'NotAllowedError')) },
    })
    Object.defineProperty(document, 'execCommand', { configurable: true, value: () => false })
  })

  await page.getByRole('button', { name: 'Copy instructions' }).click()

  await expect(page.getByRole('alert')).toContainText('Unable to copy. Select the text and copy it manually.')
  await expect(page.getByText('Setup instructions copied.')).toHaveCount(0)
  expect(pageErrors).toEqual([])
})

test('employee help localizes setup steps and common questions', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.getByRole('button', { name: 'Switch to 简体中文' }).click()
  await page.getByRole('link', { name: '接入与帮助' }).click()

  await expect(page.getByRole('heading', { name: '接入与帮助', level: 1 })).toBeVisible()
  await expect(page.getByText('安装并打开 Anex 桌面端。')).toBeVisible()
  await expect(page.getByText('使用公司账户登录并完成 MFA。')).toBeVisible()
  await page.getByRole('button', { name: '我需要 API 密钥吗？' }).click()
  await expect(page.getByText(/交互式工具和 Anex CLI 不需要/)).toBeVisible()
  await page.getByRole('tab', { name: 'IDE 插件' }).click()
  await expect(page.getByText('安装 Anex IDE 插件。')).toBeVisible()
  await page.getByRole('tab', { name: 'ZCode' }).click()
  await expect(page.getByText(/每个会话随机生成的连接器凭据/)).toBeVisible()
})

test('keyboard users can inspect consecutive usage records and return to the same cell', async ({ page }) => {
  await loginAs(page, 'employee')
  await page.goto('/employee/usage')
  const cell = page.getByRole('gridcell', { name: 'Code review assistant' }).first()
  await cell.focus()
  await page.keyboard.press('Enter')
  const drawer = page.getByRole('dialog', { name: 'Code review assistant' })
  await expect(drawer).toBeVisible()
  await expect(drawer).toHaveAccessibleDescription('01K8XUSE00002')
  await page.keyboard.press('Escape')
  await expect(drawer).toBeHidden()
  await expect(cell).toBeFocused()

  await page.keyboard.press('ArrowDown')
  await page.keyboard.press('Space')
  const nextDrawer = page.getByRole('dialog', { name: 'Internal knowledge MCP' })
  await expect(nextDrawer).toBeVisible()
  await nextDrawer.getByRole('button', { name: 'Close' }).click()
  await expect(page.getByRole('gridcell', { name: 'Internal knowledge MCP' }).first()).toBeFocused()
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
  await page.getByRole('row').filter({ hasText: 'Code review assistant' }).first().click()
  const drawer = page.locator('.MuiDrawer-paper').last()
  await expect(drawer).toContainText(/Resource ID: \S/)
  await expect(drawer).toContainText(/Tokens: .* · Cost: /)
})
