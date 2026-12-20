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

import { test, expect } from '@playwright/test'
import { loginAs } from './fixtures'

test('admin overview shows live operations metrics and scoped governance signals', async ({ page }) => {
  await loginAs(page, 'admin')
  await expect(page.getByRole('heading', { name: 'Operations overview' })).toBeVisible()
  await expect(page.getByText('Requests', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('Upstream distribution')).toBeVisible()
  await expect(page.getByText('Approval outcomes')).toBeVisible()
  await expect(page.getByRole('link', { name: 'Manage suppliers' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Gateway performance' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Response latency' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Recent alerts' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Organization activity' })).toBeVisible()

  const mainBox = await page.getByRole('main').boundingBox()
  const viewportWidth = page.viewportSize()?.width ?? 1280
  const sidebarWidth = viewportWidth >= 900 ? 264 : 0
  expect((mainBox?.width ?? 0) + sidebarWidth).toBeGreaterThan(viewportWidth * 0.9)
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)

  const requestLabel = page.getByText('14 Dec', { exact: true }).first()
  await expect(requestLabel).toBeVisible()
  const requestPath = page.locator('path.MuiAreaElement-series-requests')
  await expect(requestPath.first()).toBeVisible()
  await expect(page.locator('.MuiPieArc-root')).toHaveCount(4)
  await expect(page.getByRole('progressbar', { name: /Active employees/ })).toHaveCount(5)
  await expect(page.getByRole('progressbar', { name: /Active employees/ }).first()).toHaveAttribute('aria-valuenow', /\d+/)

  const viewportHeight = page.viewportSize()?.height ?? 0
  const asideBox = await page.locator('aside').boundingBox()
  expect(asideBox).not.toBeNull()
  expect(Math.abs((asideBox?.y ?? 0) + (asideBox?.height ?? 0) - viewportHeight)).toBeLessThanOrEqual(2)

  const rangeBox = await page.getByRole('combobox', { name: /Time range/ }).boundingBox()
  const exportBox = await page.getByRole('button', { name: 'Export report' }).boundingBox()
  expect(rangeBox).not.toBeNull()
  expect(exportBox).not.toBeNull()
  expect(
    Math.abs((rangeBox?.y ?? 0) + (rangeBox?.height ?? 0) / 2 - ((exportBox?.y ?? 0) + (exportBox?.height ?? 0) / 2)),
  ).toBeLessThanOrEqual(2)
})

test('select menus fit their options without empty space', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' })
  await loginAs(page, 'admin')
  await page.getByRole('button', { name: 'Switch to 简体中文' }).click()
  await expect(page.getByRole('heading', { name: '运营总览' })).toBeVisible()
  const combobox = page.getByRole('combobox', { name: /时间范围/ })
  const selectBox = await combobox.boundingBox()
  expect(selectBox?.height).toBeGreaterThanOrEqual(38)
  expect(selectBox?.height).toBeLessThanOrEqual(40)
  await combobox.click()

  const dimensions = await page.getByRole('listbox').evaluate((element) => {
    const paper = element.closest('.MuiMenu-paper')
    const options = [...element.querySelectorAll('[role="option"]')]
    return {
      paperHeight: paper?.getBoundingClientRect().height ?? 0,
      optionHeights: options.map((option) => option.getBoundingClientRect().height),
    }
  })
  const optionsHeight = dimensions.optionHeights.reduce((total, height) => total + height, 0)
  expect(dimensions.optionHeights).toHaveLength(3)
  expect(dimensions.optionHeights.every((height) => height <= 36)).toBe(true)
  expect(dimensions.paperHeight - optionsHeight).toBeLessThanOrEqual(12)
})

test('supplier catalog groups models and opens the combined configuration flow', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.getByRole('link', { name: 'Suppliers & models' }).click()
  await expect(page.getByRole('heading', { name: 'Suppliers & models' })).toBeVisible()
  await expect(page.getByRole('row').filter({ hasText: 'Northstar Inference' })).toBeVisible()
  await expect(page.getByRole('row').filter({ hasText: 'Aurora 4.1' }).first()).toBeVisible()
  await expect(page.getByRole('link', { name: 'Models', exact: true })).toHaveCount(0)

  await page.getByRole('button', { name: 'Unified list' }).click()
  await expect(page.getByRole('columnheader', { name: 'Supplier / model' })).toBeVisible()

  const catalogRow = await page.locator('.MuiDataGrid-row').first().evaluate((row) => ({
    rowHeight: row.getBoundingClientRect().height,
    contentHeight: row.querySelector('.MuiDataGrid-cell .MuiStack-root')?.getBoundingClientRect().height ?? 0,
  }))
  expect(catalogRow.contentHeight).toBeLessThan(catalogRow.rowHeight)
  expect(await page.locator('body').textContent()).not.toContain('Kk')
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)

  await page.getByRole('button', { name: 'Add supplier & model' }).click()
  await expect(page.getByRole('dialog')).toBeVisible()
  await expect(page.getByRole('dialog').getByLabel('Supplier name')).toBeVisible()
  await expect(page.getByRole('dialog').getByRole('textbox', { name: 'Actual model ID' })).toBeVisible()
})

test('navigation parents expand without navigating and expose their pages as children', async ({ page }) => {
  await loginAs(page, 'admin')
  const group = page.getByRole('button', { name: 'Organizations & users' })
  await expect(group).toHaveAttribute('aria-expanded', 'false')
  await group.click()
  await expect(page).toHaveURL(/\/admin$/)
  await expect(group).toHaveAttribute('aria-expanded', 'true')
  await page.getByRole('link', { name: 'Organizations', exact: true }).click()
  await expect(page).toHaveURL(/\/admin\/organizations$/)
  await expect(page.getByRole('heading', { name: 'Organizations & users' })).toBeVisible()
})

test('call analysis filters by Trace ID and opens request details', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.getByRole('link', { name: 'Call analysis' }).click()
  await expect(page.getByRole('heading', { name: 'Call analysis' })).toBeVisible()
  await page.getByLabel('Actor, trace, model or supplier').fill('01K8X0000000001')
  await expect(page.getByText('workload:revenue-ops-0')).toBeVisible()
  await page.getByRole('row').filter({ hasText: 'workload:revenue-ops-0' }).first().click()
  await expect(page.getByRole('heading', { name: 'Request metadata' })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Audit records' })).toBeVisible()
})

test('routing DAG validates and simulates a request without an upstream call', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.getByRole('link', { name: 'Routing & reliability' }).click()
  await expect(page.getByRole('group', { name: 'Enterprise route DAG editor' })).toBeVisible()
  await expect(page.getByText('Healthy upstreams')).toBeVisible()
  await page.getByRole('button', { name: 'Simulate request' }).click()
  await expect(page.getByRole('dialog')).toBeVisible()
  await page.getByRole('button', { name: 'Run simulation' }).click()
  await expect(page.getByRole('heading', { name: 'Matched path' })).toBeVisible()
  await expect(page.getByText(/Final upstream:/)).toBeVisible()
})

test('mobile navigation opens, routes and avoids horizontal page overflow', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 })
  await loginAs(page, 'admin')
  await expect(page.getByRole('button', { name: 'Open navigation' })).toBeVisible()
  await page.getByRole('button', { name: 'Open navigation' }).click()
  await expect(page.getByRole('navigation', { name: 'Administration navigation' })).toBeVisible()
  await page.getByRole('link', { name: 'Call analysis' }).click()
  await expect(page.getByRole('heading', { name: 'Call analysis' })).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)
})
