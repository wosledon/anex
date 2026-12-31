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
// Modified to cover device revocation, mobile session details and metric wrapping (2026-12-31).

import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import { loginAs } from './fixtures'

test('employee session sign-out is scoped and confirmed, with recoverable filters', async ({ page }) => {
  const errors: string[] = []
  page.on('pageerror', (error) => errors.push(error.message))
  page.on('console', (message) => { if (message.type() === 'error') errors.push(message.text()) })
  await loginAs(page, 'employee')
  await page.goto('/employee/devices')
  const grid = page.getByRole('grid')
  const current = page.getByRole('row').filter({ hasText: 'dev-1' })
  await expect(current).toBeVisible()
  await expect(grid.getByRole('row')).toHaveCount(4)
  await expect(current).toContainText('Current session')
  await expect(current.getByRole('button', { name: /Sign out/ })).toHaveCount(0)
  await expect(page.getByRole('row').filter({ hasText: 'dev-6' })).toHaveCount(0)
  await page.getByRole('button', { name: 'Sign out session dev-7' }).click()
  let dialog = page.getByRole('dialog')
  await expect(dialog).toContainText('Only the selected session will end.')
  await dialog.getByRole('button', { name: 'Cancel' }).click()
  await expect(dialog).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Sign out session dev-7' })).toBeVisible()
  await page.getByRole('button', { name: 'Sign out session dev-7' }).click()
  await dialog.getByRole('button', { name: 'Sign out', exact: true }).click()
  await expect(page.getByText('Device session revoked.')).toBeVisible()
  await expect(grid.getByRole('row')).toHaveCount(3)
  await expect(page.getByRole('row').filter({ hasText: 'dev-5' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Sign out session dev-7' })).toHaveCount(0)
  await expect(current).toBeVisible()

  const others = page.getByRole('button', { name: 'Sign out other devices' })
  await others.click()
  dialog = page.getByRole('dialog')
  await expect(dialog).toContainText('1 active session will be revoked.')
  await dialog.getByRole('button', { name: 'Sign out other devices' }).click()
  await expect(page.getByText('Signed out one other session.')).toBeVisible()
  await expect(others).toBeDisabled()
  await expect(page).toHaveURL(/\/employee\/devices$/)
  await expect(grid.getByRole('row')).toHaveCount(2)
  await page.getByRole('combobox', { name: 'Status', exact: true }).click()
  await page.getByRole('option', { name: 'Revoked (2)' }).click()
  await page.getByLabel('Device, client or session ID').fill('device-5')
  await expect(grid.getByRole('row')).toHaveCount(3)
  await page.reload()
  await expect(page.getByLabel('Device, client or session ID')).toHaveValue('device-5')
  await page.getByRole('button', { name: 'Reset' }).click()
  await expect(current).toBeVisible()
  await page.setViewportSize({ width: 390, height: 844 })
  await page.getByRole('button', { name: 'Switch to 简体中文' }).click()
  await expect(page.getByRole('heading', { name: '登录设备' })).toBeVisible()
  await page.setViewportSize({ width: 320, height: 844 })
  await expect.poll(() => page.locator('main [role="listitem"]').evaluateAll((items) =>
    items.filter((item) => item.scrollWidth > item.clientWidth + 1).map((item) => item.textContent),
  )).toEqual([])
  await current.getByText('WORK-24 · Windows 11', { exact: true }).click()
  const details = page.getByRole('dialog', { name: '会话详情' })
  await expect(details).toContainText('pwd')
  await expect(details).toContainText('model:invoke')
  await expect(details).not.toContainText('Organization')
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)
  expect(await details.evaluate((element) => element.scrollWidth <= element.clientWidth)).toBe(true)
  await page.keyboard.press('Escape')
  await expect(details).toHaveCount(0)
  expect(errors).toEqual([])
})

test('administrator device review protects the current device and exports filtered sessions', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/devices')
  const current = page.getByRole('row').filter({ hasText: 'dev-1' })
  await expect(current).toContainText('Current session')
  await expect(current.getByRole('button', { name: /Revoke/ })).toHaveCount(0)
  await page.getByRole('button', { name: 'Revoke device dev-5' }).click()
  const dialog = page.getByRole('dialog', { name: 'Revoke this device?' })
  await expect(dialog).toContainText('2 active sessions will be revoked.')
  await expect(dialog).toContainText('device-5')
  await dialog.getByRole('button', { name: 'Cancel' }).click()
  await expect(dialog).toHaveCount(0)
  await page.getByLabel('Employee, device or organization').fill('Chen Yu')
  await page.reload()
  await expect(page.getByLabel('Employee, device or organization')).toHaveValue('Chen Yu')
  await page.getByRole('button', { name: 'Revoke device dev-2' }).click()
  await expect(dialog).toContainText('1 active session will be revoked.')
  await dialog.getByRole('button', { name: 'Revoke device' }).click()
  await expect(page.getByText('No matching sessions')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Export sessions' })).toBeDisabled()
  await page.getByRole('combobox', { name: 'Status', exact: true }).click()
  await page.getByRole('option', { name: /Revoked \(/ }).click()
  await expect(page.getByRole('row').filter({ hasText: 'Chen Yu' })).toContainText('Revoked')
  const downloadReady = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Export sessions' }).click()
  const download = await downloadReady
  const csv = await readFile((await download.path())!, 'utf8')
  expect(csv).toContain('device-2')
  expect(csv).toContain('dev-2')
  expect(csv).not.toContain('device-1')
})
