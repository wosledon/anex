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
// Modified for models.dev supplier and model selection (2026-12-22).
// Modified for the mind-map routing hierarchy (2026-12-23).
// Modified to verify configured-only catalog entries (2026-12-23).
// Modified for organization and user CRUD and dialog coverage (2026-12-23).
// Modified to cover admin-managed identity providers (2026-12-25).
// Modified to cover delayed observability settings loading (2026-12-29).
// Modified to verify narrow-screen tab-group reachability (2026-12-29).
// Modified to cover existing-supplier model creation and admin unsaved-edit protection (2026-12-29).
// Modified to cover mobile topbar readability and detail drawer spacing (2026-12-30).
// Modified to cover audit drill-down filters from the overview and call details (2026-12-31).
// Modified to verify reviewed employee transfers and organization moves before directory writes (2026-12-31).
// Modified to verify compact sidebar groups and keyboard page search (2026-12-31).
// Modified to cover independent slow outcomes, full-result metrics and filtered export (2026-12-31).
// Modified to verify Chinese pagination and tabs on narrow screens (2026-12-31).
// Modified to check focus continuity after enabling an account (2026-12-31).
// Modified to cover all-time analysis, slow outcomes and legacy search pagination (2026-12-31).

import { readFile } from 'node:fs/promises'
import { test, expect } from '@playwright/test'
import { loginAs, mockApi } from './fixtures'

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
  await expect(page.getByRole('dialog').getByLabel('models.dev supplier')).toBeVisible()
  await expect(page.getByRole('dialog').getByRole('button', { name: 'Save supplier & model' })).toBeDisabled()
  await page.getByRole('dialog').getByLabel('Entry method').click()
  await page.getByRole('option', { name: 'Enter manually' }).click()
  await expect(page.getByRole('dialog').getByLabel('Supplier name')).toBeVisible()
  await expect(page.getByRole('dialog').getByRole('textbox', { name: 'Actual model ID' })).toBeVisible()
})

test('models.dev selection auto-fills supplier and model metadata before saving', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/suppliers')
  await page.getByRole('button', { name: 'Add supplier & model' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Search suppliers').fill('OpenAI')
  await dialog.getByLabel('models.dev supplier').click()
  await page.getByRole('option', { name: /OpenAI/ }).click()
  await dialog.getByLabel('models.dev model').click()
  await page.getByRole('option', { name: /GPT-4\.1 · gpt-4\.1/ }).click()
  await expect(dialog.getByText('Catalog metadata is ready. Enter the supplier credential below, then save.')).toBeVisible()
  await dialog.getByLabel('Supplier credential').fill('test-only-credential')
  await dialog.getByRole('button', { name: 'Save supplier & model' }).click()
  await expect(page.getByText('Supplier and model created.')).toBeVisible()
  await page.getByRole('textbox', { name: 'Supplier, model, ID or capability' }).fill('OpenAI')
  await expect(page.getByRole('row', { name: /^O OpenAI/ })).toBeVisible()
  await expect(page.getByRole('row', { name: /^GPT-4\.1/ })).toBeVisible()
})

test('supplier catalog shows configured entries without bulk models.dev sync', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/suppliers')
  await expect(page.getByRole('heading', { name: 'Suppliers & models' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Sync models.dev' })).toHaveCount(0)
  await expect(page.getByText('Only configured suppliers and models appear in the catalog.')).toBeVisible()
  await expect(page.getByRole('row', { name: /^N Northstar Inference/ })).toBeVisible()
})

test('supplier catalog adds a model to an existing supplier without losing edits', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/suppliers')
  await page.getByRole('button', { name: 'Supplier actions for Northstar Inference' }).click()
  await page.getByRole('menuitem', { name: 'Add model' }).click()
  const dialog = page.getByRole('dialog', { name: 'Add model' })
  await expect(dialog).toBeVisible()
  await dialog.getByLabel('Logical model name').fill('Aurora Mini')
  await dialog.getByLabel('Actual model ID').fill('aurora-mini')

  await page.keyboard.press('Escape')
  const discardDialog = page.getByRole('dialog', { name: 'Discard unsaved changes?' })
  await expect(discardDialog).toBeVisible()
  await expect(dialog).not.toBeVisible()
  await discardDialog.getByRole('button', { name: 'Keep editing' }).click()
  await expect(dialog.getByLabel('Logical model name')).toHaveValue('Aurora Mini')
  await dialog.getByRole('button', { name: 'Save supplier & model' }).click()
  await expect(page.getByText('Model created.')).toBeVisible()
  await expect(page.getByRole('row').filter({ hasText: 'Aurora Mini' })).toBeVisible()
})

test('the compact rail opens page groups and page search navigates by keyboard', async ({ page }) => {
  await loginAs(page, 'admin')
  const rail = page.getByRole('button', { name: 'Collapse sidebar' })
  await rail.click()
  await expect(page.getByRole('complementary')).toHaveCSS('width', '72px')
  const group = page.getByRole('button', { name: 'Organizations & users' })
  await group.click()
  await page.getByRole('menuitem', { name: 'Users', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'User management', level: 1 })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Organizations & users' })).toHaveClass(/Mui-selected/)
  await page.getByRole('button', { name: 'Expand sidebar' }).click()
  await expect(page.getByRole('link', { name: 'Users', exact: true })).toHaveAttribute('aria-current', 'page')
  await page.keyboard.press('Control+k')
  const finder = page.getByRole('dialog', { name: 'Find page' })
  await expect(finder.getByRole('combobox')).toBeFocused()
  await finder.getByRole('combobox').fill('not-a-page')
  await expect(finder.getByText('No matching pages.', { exact: false })).toBeVisible()
  await finder.getByRole('combobox').fill('audit-logs')
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(/\/admin\/audit-logs$/)
  await expect(page.getByRole('main')).toBeFocused()
})

test('navigation parents expand without navigating and expose their pages as children', async ({ page }) => {
  await loginAs(page, 'admin')
  const group = page.getByRole('button', { name: 'Organizations & users' })
  await expect(group).toHaveAttribute('aria-expanded', 'false')
  await group.click()
  await expect(page).toHaveURL(/\/admin$/)
  await expect(group).toHaveAttribute('aria-expanded', 'true')
  const parentBox = await group.boundingBox()
  const childLink = page.getByRole('link', { name: 'Organizations', exact: true })
  const childBox = await childLink.boundingBox()
  expect(parentBox?.width ?? 0).toBeGreaterThan(0)
  expect(childBox?.width ?? 0).toBeCloseTo(parentBox?.width ?? 0, 0)
  await childLink.click()
  await expect(page).toHaveURL(/\/admin\/organizations$/)
  await expect(page.getByRole('heading', { name: 'Organizations & users' })).toBeVisible()
})

test('approval audit links prefill the filter and can be reset', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.getByRole('link', { name: 'View approval audit' }).click()
  await expect(page).toHaveURL(/\/admin\/audit-logs\?type=approval$/)
  await expect(page.getByRole('combobox', { name: 'Audit type' })).toHaveText('Tool approval events')
  const grid = page.getByRole('grid')
  await expect(grid.getByRole('row')).toHaveCount(4)
  await expect(grid.getByRole('gridcell', { name: 'approved', exact: true })).toBeVisible()
  await page.getByRole('combobox', { name: 'Result' }).click()
  await page.getByRole('option', { name: 'Rejected', exact: true }).click()
  await expect(grid.getByRole('row')).toHaveCount(2)
  await grid.getByRole('gridcell', { name: 'mcp.filesystem.write' }).click()
  const drawer = page.getByRole('dialog', { name: 'mcp.filesystem.write' })
  await expect(drawer).toContainText('filesystem-write · v3')
  await expect(drawer).toContainText('Outside the workspace')
  await expect(drawer).toContainText('Integrity: Reported')
  await expect(drawer).not.toContainText('verified')
  await page.keyboard.press('Escape')
  await expect(drawer).not.toBeVisible()
  const ready = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Export audit' }).click()
  const download = await ready
  const csv = await readFile((await download.path())!, 'utf8')
  expect(csv.trim().split('\n')).toHaveLength(2)
  expect(csv).toContain('"rejected"')
  expect(csv).toContain('"filesystem-write"')
  await page.setViewportSize({ width: 390, height: 844 })
  await expect(grid.getByRole('gridcell', { name: 'mcp.filesystem.write' })).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)

  await page.getByRole('button', { name: 'Reset' }).click()
  await expect(page).toHaveURL(/\/admin\/audit-logs$/)
  await expect(page.getByRole('gridcell', { name: 'Organization budget updated' })).toBeVisible()
  await expect(page.getByRole('listitem').filter({ has: page.getByText('Records', { exact: true }) }).getByText('7', { exact: true })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Reset' })).toBeDisabled()

  await page.goto('/admin/audit-logs?trace=01K8XUSE00004')
  await expect(page.getByRole('grid').filter({ has: page.getByRole('columnheader', { name: 'Tool / resource' }) }).getByRole('row')).toHaveCount(2)
  await page.getByRole('gridcell', { name: 'repository.write', exact: true }).click()
  await expect(page.getByRole('dialog')).toContainText('tool-apr-8421')
  await expect(page.getByRole('dialog')).toContainText('Reviewed change')
})

test('call analysis filters by Trace ID and opens request details', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.getByRole('link', { name: 'Call analysis' }).click()
  await expect(page.getByRole('heading', { name: 'Call analysis' })).toBeVisible()
  await page.getByLabel('Actor, trace, model or supplier').fill('01K8X0000000001')
  await expect(page.getByText('1–1 of 1')).toBeVisible()
  await page.getByRole('gridcell', { name: 'workload:revenue-ops-0', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Request metadata', level: 3 })).toBeVisible()
  const drawer = page.locator('.MuiDrawer-paper').last()
  await expect(drawer).toContainText(/Actor: workload:revenue-ops-0/)
  await expect(drawer).toContainText(/Tokens: .* · Cost: /)
  await page.getByRole('link', { name: 'Audit records' }).click()
  await expect(page.getByLabel('Actor, event, object or trace')).toHaveValue('01K8X0000000001')
  await expect(page.getByText('No audit records match these filters')).toBeVisible()
  await expect(page.getByRole('grid')).toHaveCount(0)
  await page.reload()
  await expect(page.getByLabel('Actor, event, object or trace')).toHaveValue('01K8X0000000001')
  await page.getByRole('button', { name: 'Clear filters' }).click()
  await expect(page.getByRole('gridcell', { name: 'Personal supplier credential rotated' })).toBeVisible()
})

test('call analysis separates slow outcomes and restores filtered full-result metrics', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/calls')
  const grid = page.getByRole('grid')
  await expect(page.getByText('12,400 ms', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('1–10 of 24')).toBeVisible()
  await page.getByRole('button', { name: 'Failure analysis', exact: true }).click()
  await expect(page.getByText('1–3 of 3')).toBeVisible()
  await expect(page.getByRole('combobox', { name: 'Status' })).toHaveCount(0)
  await expect(grid.getByRole('row')).toHaveCount(4)
  await expect(page).toHaveURL(/tab=failures/)
  await page.getByRole('tab', { name: 'Slow requests' }).click()
  await expect(page.getByText('1–6 of 6')).toBeVisible()
  await page.getByRole('combobox', { name: 'Outcome' }).click()
  await page.getByRole('option', { name: 'Success', exact: true }).click()
  await expect(page.getByText('1–3 of 3')).toBeVisible()
  await expect(grid.getByText('Failed', { exact: true })).toHaveCount(0)
  await page.reload()
  await expect(page.getByRole('combobox', { name: 'Outcome' })).toHaveText('Success')
  await expect(grid.getByText('Slow · 10,000 ms')).toHaveCount(3)
  await page.getByRole('button', { name: 'Reset', exact: true }).click()
  await page.getByRole('tab', { name: 'Model usage' }).click()
  await expect(grid.getByRole('row', { name: /^aurora-4\.1 View requests → 4 / })).toBeVisible()
  await page.getByRole('button', { name: 'View requests for aurora-4.1', exact: true }).click()
  await expect(page.getByRole('combobox', { name: 'Model', exact: true })).toHaveText('aurora-4.1')
  await expect(page.getByRole('combobox', { name: 'Status' })).not.toHaveText('Success')
  await expect(page.getByText('1–4 of 4')).toBeVisible()
  await expect(grid.getByText('Failed', { exact: true })).toHaveCount(1)
  await page.getByLabel('Actor, trace, model or supplier').fill('no such actor')
  await expect(page.getByText('No calls match these filters')).toBeVisible()
  await page.getByRole('button', { name: 'Clear filters' }).click()
  await expect(page.getByText('1–10 of 24')).toBeVisible()
})

test('call analysis retains legacy search on pagination and restores an explicit all-time range', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/calls?q=01K8X')
  await expect(page.getByText('1–10 of 24')).toBeVisible()
  await page.getByRole('button', { name: 'Go to next page' }).click()
  await expect(page.getByText('11–20 of 24')).toBeVisible()
  await expect(page).toHaveURL(/search=01K8X/)
  await expect(page.getByLabel('Actor, trace, model or supplier')).toHaveValue('01K8X')
  await page.getByRole('combobox', { name: 'Time range' }).click()
  await page.getByRole('option', { name: 'All time' }).click()
  await expect(page.getByText('1–10 of 25')).toBeVisible()
  await page.reload()
  await expect(page.getByRole('combobox', { name: 'Time range' })).toHaveText('All time')
  await expect(page.getByText('1–10 of 25')).toBeVisible()
})

test('slow request metrics and export share the list outcome and time filters', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/calls?tab=slow&outcome=failed')
  await expect(page.getByText('1–3 of 3')).toBeVisible()
  const requests = page.getByRole('listitem').filter({ has: page.getByText('Requests', { exact: true }) })
  await expect(requests.getByText('3', { exact: true })).toBeVisible()
  const ready = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Export results' }).click()
  const download = await ready
  const csv = await readFile((await download.path())!, 'utf8')
  expect(csv.trim().split('\n')).toHaveLength(4)
  expect(csv).not.toContain('"success"')
  await page.getByRole('combobox', { name: 'Time range' }).click()
  await page.getByRole('option', { name: 'All time' }).click()
  await expect(page.getByText('1–4 of 4')).toBeVisible()
  await expect(requests.getByText('4', { exact: true })).toBeVisible()
  await page.getByLabel('Actor, trace, model or supplier').fill('01K8XARCHIVE01')
  await expect(page.getByText('1–1 of 1')).toBeVisible()
})

test('call analysis keeps Chinese tabs and pagination readable on a narrow phone', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 740 })
  await loginAs(page, 'admin', 'zh-CN')
  await page.goto('/admin/calls')
  await expect(page.getByText('1–10 / 共 24 条')).toBeVisible()
  await page.getByRole('button', { name: '下一页' }).click()
  await expect(page.getByText('11–20 / 共 24 条')).toBeVisible()
  await page.getByRole('button', { name: '上一页' }).click()
  await expect(page.getByText('1–10 / 共 24 条')).toBeVisible()
  await page.getByRole('tab', { name: '模型用量' }).click()
  await expect(page.getByRole('grid').getByRole('row')).toHaveCount(7)
  await expect(page.getByText('1–6 / 共 6 条')).toBeVisible()

  await page.goto('/admin/calls?status=slow')
  await expect(page.getByRole('tab', { name: '慢请求' })).toHaveAttribute('aria-selected', 'true')
  await page.getByRole('tab', { name: '请求详情' }).click()
  await expect(page.getByRole('combobox', { name: '状态' })).toHaveText('慢请求（≥10 秒）')
  await expect(page.getByRole('grid').getByRole('row')).toHaveCount(7)
})

test('call analysis exports every filtered request instead of just the visible page', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/calls?status=failed')
  await expect(page.getByText('1–3 of 3')).toBeVisible()
  const ready = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Export results' }).click()
  const download = await ready
  expect(download.suggestedFilename()).toBe('anex-calls.csv')
  const csv = await readFile((await download.path())!, 'utf8')
  expect(csv.trim().split('\n')).toHaveLength(4)
  expect(csv).toContain('"failure"')
  expect(csv).not.toContain('"success"')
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

test('route editor saves added nodes and reliability settings', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/routing')
  await page.getByRole('button', { name: 'Add node' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Node type').click()
  await page.getByRole('option', { name: 'Strategy / condition' }).click()
  await dialog.getByLabel('Routing strategy').click()
  await page.getByRole('option', { name: 'lowest-cost' }).click()
  await dialog.getByLabel('Node label').fill('Cost policy')
  await dialog.getByRole('button', { name: 'Add node' }).click()
  await expect(page.getByText('Cost policy').first()).toBeVisible()

  await page.getByLabel('Retries').click()
  await page.getByRole('option', { name: '3', exact: true }).click()
  await page.getByRole('button', { name: 'Save draft' }).click()
  await expect(page.getByText('Route draft saved and validated.')).toBeVisible()
  await expect(page.getByText('Cost policy').first()).toBeVisible()
})

test('route editor builds the gateway mind map and rejects duplicate public model names', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/routing')
  await expect(page.getByRole('button', { name: /Public model aurora-4\.1/ })).toBeVisible()
  await expect(page.getByRole('button', { name: /Routing Priority \+ failover/ }).first()).toBeVisible()
  await expect(page.getByRole('button', { name: /Supplier \+ model Northstar Inference · aurora-4\.1, Aurora 4\.1/ })).toHaveCount(1)

  await page.getByRole('button', { name: 'Add node' }).click()
  let dialog = page.getByRole('dialog')
  await dialog.getByLabel('Model source').click()
  await page.getByRole('option', { name: 'Custom model name' }).click()
  await dialog.getByLabel('Public model name').fill('team-summary')
  await dialog.getByLabel('Base configured model').click()
  await page.getByRole('option', { name: 'Aurora 4.1 (aurora-4.1)' }).click()
  await dialog.getByRole('button', { name: 'Add node' }).click()
  await expect(page.getByRole('button', { name: /Public model team-summary/ })).toBeVisible()

  await page.getByRole('button', { name: 'Add node' }).click()
  dialog = page.getByRole('dialog')
  await dialog.getByLabel('Model source').click()
  await page.getByRole('option', { name: 'Custom model name' }).click()
  await dialog.getByLabel('Public model name').fill('Team-Summary')
  await dialog.getByLabel('Base configured model').click()
  await page.getByRole('option', { name: 'Aurora 4.1 (aurora-4.1)' }).click()
  await dialog.getByRole('button', { name: 'Add node' }).click()
  await expect(page.getByText('A public model with this name already exists.')).toBeVisible()
  await dialog.getByRole('button', { name: 'Cancel' }).click()

  await page.getByRole('button', { name: /Public model team-summary/ }).click()
  await page.getByRole('button', { name: 'Add child node' }).click()
  dialog = page.getByRole('dialog')
  await dialog.getByLabel('Routing strategy').click()
  await page.getByRole('option', { name: 'lowest-cost' }).click()
  await dialog.getByLabel('Node label').fill('Team fallback')
  await dialog.getByRole('button', { name: 'Add node' }).click()
  await expect(page.getByRole('button', { name: /Routing Team fallback/ })).toBeVisible()

  await page.getByRole('button', { name: /Routing Team fallback/ }).click()
  await page.getByRole('button', { name: 'Add child node' }).click()
  dialog = page.getByRole('dialog')
  await dialog.getByLabel('Supplier', { exact: true }).click()
  await page.getByRole('option', { name: 'Northstar Inference' }).click()
  await dialog.getByLabel('Upstream model', { exact: true }).click()
  await page.getByRole('option', { name: 'Aurora 4.1 (aurora-4.1)' }).click()
  await dialog.getByRole('button', { name: 'Add node' }).click()
  await expect(page.getByRole('button', { name: /Supplier \+ model Northstar Inference · aurora-4\.1, Aurora 4\.1/ })).toHaveCount(2)

  await page.getByRole('button', { name: 'Save draft' }).click()
  await expect(page.getByText('Route draft saved and validated.')).toBeVisible()
  await expect(page.getByRole('button', { name: /Public model team-summary/ })).toBeVisible()
  await expect(page.getByRole('button', { name: /Supplier \+ model Northstar Inference · aurora-4\.1, Aurora 4\.1/ })).toHaveCount(2)
})

test('retention policy saves edited values instead of the loaded values', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/retention')
  await page.getByLabel('Prompt and response retention').click()
  await page.getByRole('option', { name: 'Security events only' }).click()
  await page.getByLabel('Security context retention (days)').fill('45')
  await page.getByLabel('Audit retention (days)').fill('400')
  await page.getByRole('button', { name: 'Save policy' }).click()
  await expect(page.getByText('Retention policy saved.')).toBeVisible()
  await expect(page.getByLabel('Security context retention (days)')).toHaveValue('45')
  await expect(page.getByLabel('Audit retention (days)')).toHaveValue('400')
})

test('access policy form submits the selected role and model access', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/permissions')
  await page.getByRole('button', { name: 'Create access policy' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Policy name').fill('Review readers')
  await dialog.getByLabel('Role').click()
  await page.getByRole('option', { name: 'Organization admin' }).click()
  await dialog.getByLabel('Model access').click()
  await page.getByRole('option', { name: 'Invoke authorized' }).click()
  await dialog.getByRole('button', { name: 'Save policy' }).click()
  await expect(page.getByText('Access role created.')).toBeVisible()
})

test('system settings save runtime notification and secret options', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/settings')
  await page.getByLabel('Internal gateway address').fill('https://gateway.example')
  await page.getByRole('checkbox', { name: 'Debug mode' }).check()
  await page.getByRole('tab', { name: 'Notifications' }).click()
  await page.getByLabel('Default recipient employee IDs').fill('emp-001, emp-002')
  await page.getByRole('tab', { name: 'Secret management' }).click()
  await page.getByRole('checkbox', { name: 'Use external Vault / KMS adapter' }).check()
  await page.getByLabel('Credential reference prefix').fill('anex://review')
  await page.getByRole('button', { name: 'Save changes' }).click()
  await expect(page.getByText('System settings saved.')).toBeVisible()
})

test('administrators manage identity providers without exposing secrets', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/settings')
  await page.getByRole('tab', { name: 'Authentication providers' }).click()
  await expect(page.getByText('Company SSO')).toBeVisible()
  await page.getByRole('button', { name: 'Add provider' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Provider ID').fill('feishu')
  await dialog.getByLabel('Display name', { exact: true }).fill('Feishu Login')
  await dialog.getByLabel('Kind').click()
  await page.getByRole('option', { name: 'Feishu' }).click()
  await dialog.getByLabel('Client ID').fill('feishu-app-id')
  await dialog.getByLabel('Client secret').fill('feishu-app-secret')
  await dialog.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByText('Identity provider saved.')).toBeVisible()
  const row = page.getByRole('row').filter({ hasText: 'Feishu Login' })
  await expect(row).toBeVisible()
  await expect(page.getByText('feishu-app-secret')).toHaveCount(0)
  await row.getByRole('button', { name: 'Test' }).click()
  await expect(page.getByText(/reachable/)).toBeVisible()
})

test('identity provider editor confirms before discarding a newly entered secret', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/settings')
  await page.getByRole('tab', { name: 'Authentication providers' }).click()
  await page.getByRole('button', { name: 'Add provider' }).click()
  const dialog = page.getByRole('dialog', { name: 'Add identity provider' })
  await dialog.getByLabel('Provider ID').fill('unsaved-provider')
  await dialog.getByLabel('Display name', { exact: true }).fill('Unsaved provider')
  await dialog.getByLabel('Client secret').fill('unsaved-client-secret')
  await page.keyboard.press('Escape')
  const discardDialog = page.getByRole('dialog', { name: 'Discard unsaved changes?' })
  await expect(discardDialog).toBeVisible()
  await expect(dialog).not.toBeVisible()
  await discardDialog.getByRole('button', { name: 'Keep editing' }).click()
  await expect(dialog.getByLabel('Client secret')).toHaveValue('unsaved-client-secret')
  await dialog.getByRole('button', { name: 'Cancel' }).click()
  await discardDialog.getByRole('button', { name: 'Discard changes' }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await expect(page.getByText('unsaved-client-secret')).toHaveCount(0)
})

test('diagnostics persist the external telemetry selection', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/diagnostics')
  await page.getByRole('checkbox', { name: 'Enable external OpenTelemetry export' }).check()
  await page.getByLabel('OTLP endpoint').fill('https://collector.example:4317')
  await page.getByRole('button', { name: 'Save telemetry settings' }).click()
  await expect(page.getByText('Observability settings saved.')).toBeVisible()
})

test('diagnostics waits for settings before enabling telemetry edits', async ({ page }) => {
  await loginAs(page, 'admin')
  let releaseSettings!: () => void
  const settingsGate = new Promise<void>((resolve) => {
    releaseSettings = resolve
  })
  await page.route('**/api/v1/admin/settings', async (route) => {
    await settingsGate
    await route.fallback()
  })
  try {
    await page.goto('/admin/diagnostics')
    const telemetry = page.getByRole('checkbox', { name: 'Enable external OpenTelemetry export' })
    await expect(telemetry).toBeDisabled()
    await expect(page.getByLabel('OTLP endpoint')).toBeDisabled()
    releaseSettings()
    await expect(telemetry).toBeEnabled()
    await telemetry.check()
    await expect(page.getByLabel('OTLP endpoint')).toBeEnabled()
  } finally {
    releaseSettings()
  }
})

test('developer portal tester follows the selected native protocol', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/developer-portal')
  await page.getByRole('tab', { name: 'Request tester' }).click()
  await page.getByLabel('Protocol').click()
  await page.getByRole('option', { name: 'Anthropic Messages' }).click()
  await page.getByRole('button', { name: 'Send test request' }).click()
  await expect(page.getByText(/"type": "message"/)).toBeVisible()
})

test('developer portal creates and revokes scoped API keys', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/developer-portal')
  await page.getByRole('tab', { name: 'API keys' }).click()
  await expect(page.getByRole('heading', { name: 'API keys' })).toBeVisible()
  await page.getByRole('button', { name: 'Create API key' }).click()
  const createDialog = page.getByRole('dialog')
  await createDialog.getByLabel('Key name').fill('Developer E2E key')
  await createDialog.getByRole('button', { name: 'Create API key' }).click()
  const secretDialog = page.getByRole('dialog', { name: 'API key created' })
  await expect(secretDialog).toBeVisible()
  await expect(secretDialog.getByText(/anx_sk_/)).toBeVisible()
  await secretDialog.getByRole('button', { name: 'Done' }).click()
  const row = page.getByRole('row').filter({ hasText: 'Developer E2E key' })
  await expect(row).toBeVisible()
  await row.getByRole('button', { name: 'Revoke' }).click()
  const revokeDialog = page.getByRole('dialog', { name: 'Revoke API key?' })
  await revokeDialog.getByRole('button', { name: 'Revoke' }).click()
  await expect(row).toContainText('disabled')
})

test('read-only auditors can view suppliers and routes without write controls', async ({ page }) => {
  await mockApi(page)
  await page.addInitScript(() => {
    localStorage.setItem('anex.session', JSON.stringify({
      id: 'auditor-1',
      name: 'Read Only Auditor',
      email: 'auditor@anex.example',
      organization: 'Platform Engineering',
      roles: ['read-only'],
      permissions: ['admin:access', 'overview:read', 'calls:read', 'suppliers:read', 'routing:read', 'costs:read', 'security:read', 'audit:read', 'developer:access', 'diagnostics:read'],
      scopes: [],
    }))
  })
  await page.goto('/admin/suppliers')
  await expect(page.getByRole('heading', { name: 'Suppliers & models' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Add supplier & model' })).toHaveCount(0)

  await page.goto('/admin/routing')
  await expect(page.getByRole('heading', { name: 'Routing & reliability' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Add node' })).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Simulate request' })).toBeVisible()
})

test('permissions and diagnostics pages render their data grids', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/permissions')
  await expect(page.getByRole('heading', { name: 'Permissions & access control' })).toBeVisible()
  await expect(page.getByRole('grid')).toHaveCount(3)

  await page.goto('/admin/diagnostics')
  await expect(page.getByRole('heading', { name: 'System diagnostics' })).toBeVisible()
  await expect(page.getByRole('grid')).toHaveCount(1)
})

test('organization and user filters restore the linked directory entry after reload', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/users?organization=org-platform')
  await expect(page.getByRole('row').filter({ hasText: 'Lin Wei' })).toBeVisible()
  await expect(page.getByRole('row').filter({ hasText: 'Morgan Lee' })).toHaveCount(0)
  await page.reload()
  await expect(page.getByRole('combobox', { name: 'Organization', exact: true })).toContainText('Platform Engineering')
  await page.goto('/admin/organizations?organization=org-platform')
  await page.reload()
  await expect(page.getByRole('treeitem', { name: /Platform Engineering/ })).toHaveAttribute('aria-selected', 'true')
  await page.getByRole('link', { name: 'Move', exact: true }).click()
  await page.goBack()
  await expect(page.getByRole('treeitem', { name: /Platform Engineering/ })).toHaveAttribute('aria-selected', 'true')
})

test('organization tree creates, edits, previews a move, returns and deletes nodes', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/organizations')
  await expect(page.getByRole('heading', { name: 'Organizations & users' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Delete', exact: true })).toBeDisabled()

  await page.getByRole('button', { name: 'Add organization' }).click()
  const createDialog = page.getByRole('dialog', { name: 'Add organization' })
  await expect(createDialog).toBeVisible()
  await expect.poll(async () => (await createDialog.boundingBox())?.width ?? 0).toBeGreaterThan(700)
  const suffix = crypto.randomUUID().slice(0, 8)
  const name = `AI Platform ${suffix}`
  const editedName = `${name} Core`
  await createDialog.getByLabel('Organization name').fill(name)
  await createDialog.getByLabel('Organization code').fill(`AIPLAT-${suffix}`)
  await createDialog.getByRole('button', { name: 'Create organization' }).click()
  await expect(page.getByText('Organization created.').first()).toBeVisible()
  const node = page.getByRole('treeitem', { name: new RegExp(name) })
  await expect(node).toBeVisible()

  await node.click()
  await page.getByRole('button', { name: 'Edit', exact: true }).click()
  const editDialog = page.getByRole('dialog', { name: 'Edit organization' })
  await editDialog.getByLabel('Organization name').fill(editedName)
  await editDialog.getByRole('button', { name: 'Save changes' }).click()
  await expect(page.getByText('Organization updated.').first()).toBeVisible()
  await expect(editDialog).not.toBeVisible()
  await expect(page).toHaveURL(/\/admin\/organizations\?organization=org-/)
  await expect(node).toContainText(editedName)
  await expect(node).toHaveAttribute('aria-selected', 'true')
  await page.getByRole('link', { name: 'Move', exact: true }).click()
  await expect(page).toHaveURL(/\/admin\/migration\?organization=org-/)
  await expect(page.getByRole('combobox', { name: 'Organization to move' })).toContainText(editedName)
  await page.getByRole('combobox', { name: 'New parent organization' }).click()
  await expect(page.getByRole('option', { name: '— Platform Engineering' })).toBeVisible()
  await expect(page.getByRole('option', { name: 'Anex Industries' })).toHaveCount(0)
  await expect(page.getByRole('option', { name: editedName })).toHaveCount(0)
  await page.getByRole('option', { name: '— Platform Engineering' }).click()
  await page.getByLabel('Sort order').fill('7')
  await page.getByRole('button', { name: 'Review migration' }).click()
  const confirmation = page.getByRole('dialog', { name: 'Confirm organization move' })
  await expect(confirmation).toContainText(editedName)
  await expect(confirmation).toContainText('Platform Engineering')
  await confirmation.getByRole('button', { name: 'Back to review' }).click()
  await expect(confirmation).not.toBeVisible()
  await page.getByRole('button', { name: 'Review migration' }).click()
  await confirmation.getByRole('button', { name: 'Confirm organization move' }).click()
  await page.getByRole('link', { name: 'View organization' }).click()
  await expect(node).toHaveAttribute('aria-level', '3')

  await page.getByRole('button', { name: 'Delete', exact: true }).click()
  const deleteDialog = page.getByRole('dialog', { name: 'Delete organization?' })
  await deleteDialog.getByRole('button', { name: 'Delete organization' }).click()
  await expect(page.getByText('Organization deleted.').first()).toBeVisible()
  await expect(node).toHaveCount(0)
})

test('organization editor protects unsaved changes and preview cancellation leaves the branch in place', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/organizations')
  await page.getByRole('treeitem', { name: /Platform Engineering/ }).click()
  await page.getByRole('button', { name: 'Edit', exact: true }).click()
  const editDialog = page.getByRole('dialog', { name: 'Edit organization' })
  await editDialog.getByLabel('Organization name').fill('Unsaved organization')
  await page.keyboard.press('Escape')
  const discardDialog = page.getByRole('dialog', { name: 'Discard unsaved changes?' })
  await expect(discardDialog).toBeVisible()
  await expect(editDialog).not.toBeVisible()
  await discardDialog.getByRole('button', { name: 'Keep editing' }).click()
  await expect(editDialog.getByLabel('Organization name')).toHaveValue('Unsaved organization')
  await editDialog.getByRole('button', { name: 'Cancel' }).click()
  await discardDialog.getByRole('button', { name: 'Discard changes' }).click()

  await expect(editDialog).not.toBeVisible()
  await expect(discardDialog).not.toBeVisible()
  await page.getByRole('link', { name: 'Move', exact: true }).click()
  await page.getByRole('combobox', { name: 'New parent organization' }).click()
  await page.getByRole('option', { name: 'Data Intelligence' }).click()
  await page.getByLabel('Sort order').fill('42')
  await page.getByRole('button', { name: 'Review migration' }).click()
  await page.getByRole('dialog', { name: 'Confirm organization move' }).getByRole('button', { name: 'Back to review' }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await page.getByRole('link', { name: 'Organizations & users' }).click()
  await page.getByRole('treeitem', { name: /Platform Engineering/ }).click()
  await expect(page.getByText('Child of Anex Industries').first()).toBeVisible()
  await page.getByRole('button', { name: 'Edit', exact: true }).click()
  await expect(page.getByLabel('Sort order')).toHaveValue('10')
})

test('user management creates, edits, disables and deletes users', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/users')
  await expect(page.getByRole('heading', { name: 'User management' })).toBeVisible()

  await page.getByRole('button', { name: 'Add user' }).click()
  const createDialog = page.getByRole('dialog', { name: 'Create user' })
  await expect(createDialog).toBeVisible()
  await expect.poll(async () => (await createDialog.boundingBox())?.width ?? 0).toBeGreaterThan(800)
  const suffix = crypto.randomUUID().slice(0, 8)
  const updatedName = `Ada Byron ${suffix}`
  const row = page.getByRole('row').filter({ hasText: updatedName })
  await createDialog.getByLabel('Display name').fill(`Ada Lovelace ${suffix}`)
  await createDialog.getByLabel('Email').fill(`ada-${suffix}@anex.example`)
  await createDialog.getByRole('combobox', { name: /Organization/ }).click()
  await page.getByRole('option', { name: /Platform Engineering/ }).click()
  await createDialog.getByRole('button', { name: 'Create user' }).click()
  await expect(page.getByText('User created.').first()).toBeVisible()
  await page.getByRole('row').filter({ hasText: `Ada Lovelace ${suffix}` }).getByRole('button', { name: 'Edit' }).click()
  const editDialog = page.getByRole('dialog', { name: 'Edit user' })
  await editDialog.getByLabel('Display name').fill(updatedName)
  await editDialog.getByLabel('Email').fill(`ada.byron-${suffix}@anex.example`)
  await editDialog.getByRole('button', { name: 'Save changes' }).click()
  await expect(page.getByText('User updated.').first()).toBeVisible()
  await expect(row).toBeVisible()
  await row.getByRole('link', { name: 'Move', exact: true }).click()
  await expect(page).toHaveURL(/\/admin\/migration\?user=u-/)
  await expect(page.getByRole('combobox', { name: 'Employee', exact: true })).toContainText(updatedName)
  await expect(page.getByRole('button', { name: 'Review migration' })).toBeDisabled()
  await page.getByRole('combobox', { name: 'Destination organization' }).click()
  await expect(page.getByRole('option', { name: 'Data Intelligence' })).toBeVisible()
  await expect(page.getByRole('option', { name: 'Platform Engineering' })).toHaveCount(0)
  await page.getByRole('option', { name: 'Applied Research' }).click()
  await page.getByRole('button', { name: 'Review migration' }).click()
  const transfer = page.getByRole('dialog', { name: 'Confirm employee transfer' })
  await expect(transfer).toContainText('Platform Engineering')
  await expect(transfer).toContainText('Applied Research')
  await expect(transfer).toContainText(updatedName)
  await transfer.getByRole('button', { name: 'Confirm employee transfer' }).click()
  await page.getByRole('link', { name: 'View destination users' }).click()
  await expect(row).toContainText('Applied Research')
  await expect(page).toHaveURL(/\/admin\/users\?organization=org-research/)
  await expect(page.getByRole('combobox', { name: 'Organization', exact: true })).toContainText('Applied Research')
  await page.getByRole('combobox', { name: 'Organization', exact: true }).click()
  await page.getByRole('option', { name: /Platform Engineering/ }).click()
  await expect(page).toHaveURL(/\/admin\/users\?organization=org-platform/)
  await expect(row).toHaveCount(0)
  await page.getByRole('button', { name: 'Reset' }).click()
  await expect(page).toHaveURL(/\/admin\/users$/)
  await row.getByRole('button', { name: 'Edit', exact: true }).click()
  await expect(editDialog.getByRole('combobox', { name: /Organization/ })).toBeDisabled()
  await editDialog.getByLabel('Account enabled').click()
  await editDialog.getByLabel('Email').press('Enter')
  await expect(page.getByRole('dialog', { name: 'Disable account?' })).toContainText(updatedName)
  await page.getByRole('dialog').getByRole('button', { name: 'Disable account' }).click()
  await expect(page.getByText('User updated.').first()).toBeVisible()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await expect(row).toContainText('disabled')

  await row.click()
  const drawer = page.getByRole('dialog', { name: updatedName })
  await expect(drawer).toContainText('disabled')
  await drawer.getByRole('button', { name: 'Enable account', exact: true }).press('Enter')
  await expect(drawer).toContainText('active')
  await expect(drawer.getByRole('button', { name: 'Disable account', exact: true })).toBeFocused()
  await page.keyboard.press('Escape')
  await expect(drawer).not.toBeVisible()
  await expect(row).toContainText('active')
  await row.click()
  await page.getByRole('button', { name: 'Disable account', exact: true }).click()
  const disableDialog = page.getByRole('dialog', { name: 'Disable account?' })
  await disableDialog.getByRole('button', { name: 'Disable account' }).click()
  await expect(page.getByText('Account disabled.').first()).toBeVisible()

  await page.getByRole('button', { name: 'Delete user', exact: true }).click()
  const deleteDialog = page.getByRole('dialog', { name: 'Delete user?' })
  await deleteDialog.getByRole('button', { name: 'Delete user' }).click()
  await expect(page.getByText('User deleted.').first()).toBeVisible()
  await expect(row).toHaveCount(0)
})

test('user management confirms before discarding unsaved role and profile edits', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/users')
  await page.getByRole('row').filter({ hasText: 'Lin Wei' }).getByRole('button', { name: 'Edit' }).click()
  const dialog = page.getByRole('dialog', { name: 'Edit user' })
  await dialog.getByLabel('Display name').fill('Lin Wei Updated')
  await page.keyboard.press('Escape')
  const discardDialog = page.getByRole('dialog', { name: 'Discard unsaved changes?' })
  await expect(discardDialog).toBeVisible()
  await expect(dialog).not.toBeVisible()
  await discardDialog.getByRole('button', { name: 'Keep editing' }).click()
  await expect(dialog.getByLabel('Display name')).toHaveValue('Lin Wei Updated')
  await dialog.getByRole('button', { name: 'Cancel' }).click()
  await discardDialog.getByRole('button', { name: 'Discard changes' }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await expect(page.getByRole('row').filter({ hasText: 'Lin Wei' })).toBeVisible()
})

test('tab groups remain reachable at the narrow mobile breakpoint', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 844 })
  await loginAs(page, 'admin')
  const cases = [
    ['/admin/calls', 'Model usage'],
    ['/admin/developer-portal', 'My workload calls'],
    ['/admin/settings', 'Authentication providers'],
  ] as const
  for (const [path, name] of cases) {
    await page.goto(path)
    const tab = page.getByRole('tab', { name, exact: true })
    await tab.click()
    await expect(tab).toHaveAttribute('aria-selected', 'true')
    await expect
      .poll(async () => {
        const box = await tab.boundingBox()
        return box ? box.x >= 0 && box.x + box.width <= 320 : false
      })
      .toBe(true)
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)
  }
})

test('mobile form fields and labels provide touch-sized targets', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 844 })
  await loginAs(page, 'admin')
  await page.goto('/admin/settings')
  const fieldHeight = await page.getByLabel('Internal gateway address').evaluate((element) =>
    element.closest('.MuiInputBase-root')?.getBoundingClientRect().height ?? 0,
  )
  const switchHeight = await page.getByRole('checkbox', { name: 'Debug mode' }).evaluate((element) =>
    element.closest('label')?.getBoundingClientRect().height ?? 0,
  )
  expect(fieldHeight).toBeGreaterThanOrEqual(44)
  expect(switchHeight).toBeGreaterThanOrEqual(44)
})

test('edit dialogs are wide on desktop and fit mobile viewports', async ({ page }) => {
  await loginAs(page, 'admin')
  await page.goto('/admin/users')
  await page.getByRole('button', { name: 'Add user' }).click()
  const dialog = page.getByRole('dialog', { name: 'Create user' })
  await expect.poll(async () => (await dialog.boundingBox())?.width ?? 0).toBeGreaterThan(800)
  await dialog.getByRole('button', { name: 'Cancel' }).click()

  await page.setViewportSize({ width: 390, height: 844 })
  await page.getByRole('button', { name: 'Add user' }).click()
  const mobileDialog = page.getByRole('dialog', { name: 'Create user' })
  await expect(mobileDialog).toBeVisible()
  await expect
    .poll(async () => {
      const box = await mobileDialog.boundingBox()
      return box ? box.x >= 0 && box.x + box.width <= 390 : false
    })
    .toBe(true)
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)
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

test('mobile topbar keeps the active page and language control readable', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 844 })
  await loginAs(page, 'admin')
  await page.goto('/admin/alerts')
  const banner = page.getByRole('banner')
  await expect(banner.getByText('Alert center', { exact: true })).toBeVisible()
  const language = page.getByRole('button', { name: 'Switch to 简体中文' })
  const box = await language.boundingBox()
  expect(box?.height).toBeLessThanOrEqual(46)
  expect(box?.width).toBeGreaterThanOrEqual(44)
  expect(await language.evaluate((element) => element.scrollHeight <= element.clientHeight + 1)).toBe(true)
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)

  await page.setViewportSize({ width: 390, height: 844 })
  await page.goto('/admin/calls')
  await expect(banner.getByText('Call analysis', { exact: true })).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)
})
