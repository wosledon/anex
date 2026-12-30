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
// Modified to assert that mock mode hides external identity providers (2026-12-24).
// Modified to verify compact mobile login layout (2026-12-30).
// Modified to cover pre-sign-in language switching and compact mobile spacing (2026-12-30).

import { test, expect } from '@playwright/test'
import { mockApi } from './fixtures'

test('mock sign-in page exposes demo entry points without external providers', async ({ page }) => {
  await mockApi(page)
  await page.goto('/login')
  await expect(page.getByRole('heading', { name: 'Sign in to Anex' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Explore employee workspace' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Explore admin console' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Continue with company SSO' })).toHaveCount(0)
  await expect(page.getByText('model:invoke')).toBeVisible()
  await expect(page.getByText('mcp:report')).toBeVisible()
})

test('mobile login keeps sign-in choices within the first screen', async ({ page }) => {
  await mockApi(page)
  await page.setViewportSize({ width: 390, height: 844 })
  await page.goto('/login')

  const heading = page.getByRole('heading', { name: 'Sign in to Anex' })
  await expect(heading).toBeInViewport()
  const headingBox = await heading.boundingBox()
  expect(headingBox?.y ?? Infinity).toBeLessThan(200)
  await expect(page.getByRole('button', { name: 'Explore employee workspace' })).toBeInViewport()
  await expect(page.getByRole('button', { name: 'Explore admin console' })).toBeInViewport()
  await expect(page.getByText('Enterprise AI gateway')).not.toBeVisible()
})

test('login language can be switched before signing in', async ({ page }) => {
  await mockApi(page)
  await page.setViewportSize({ width: 390, height: 844 })
  await page.goto('/login')
  await page.getByRole('button', { name: 'Switch to 简体中文' }).click()
  await expect(page.getByRole('heading', { name: '登录 Anex' })).toBeVisible()
  await expect(page.getByRole('button', { name: '预览员工工作区' })).toBeInViewport()
  await expect(page.getByRole('button', { name: '预览管理控制台' })).toBeInViewport()
})

test('language switch localizes navigation and persists across reloads', async ({ page }) => {
  await mockApi(page)
  await page.goto('/login')
  await page.getByRole('button', { name: 'Explore admin console' }).click()
  await page.getByRole('button', { name: 'Switch to 简体中文' }).click()
  await expect(page.getByRole('heading', { name: '运营总览' })).toBeVisible()
  await expect(page.getByRole('link', { name: '调用分析' })).toBeVisible()
  await expect(page.getByText('监控授权组织内的流量、可靠性与费用。')).toBeVisible()
  await expect(page.getByText('99.2% 成功')).toBeVisible()
  await expect(page.getByText('34.8% 缓存命中率')).toBeVisible()
  await expect(page.getByText('健康').first()).toBeVisible()
  await expect(page.getByText('Monitor traffic, reliability and spend across your authorized organizations.')).toHaveCount(0)
  await page.reload()
  await expect(page.getByRole('heading', { name: '运营总览' })).toBeVisible()
})

test('employee demo enters a privacy-scoped workspace without admin navigation', async ({ page }) => {
  await mockApi(page)
  await page.goto('/login')
  await page.getByRole('button', { name: 'Explore employee workspace' }).click()
  await expect(page).toHaveURL(/\/employee$/)
  await expect(page.getByRole('heading', { name: /Good afternoon/ })).toBeVisible()
  await expect(page.getByRole('navigation', { name: 'Employee workspace navigation' })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Call analysis' })).toHaveCount(0)
  await expect(page.getByText(/Only workspace ID, name and hashes are reported/)).toBeVisible()
})
