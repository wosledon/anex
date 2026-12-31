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
// Modified to preserve sub-cent usage costs and provide a CSV download target (2026-12-31).
// Modified to keep formula-like text inert in audit CSV exports (2026-12-31).

import { getLocale, localeTag } from './i18n'

export function number(value: number, locale = getLocale()) {
  return new Intl.NumberFormat(localeTag(locale)).format(value)
}

export function compact(value: number, locale = getLocale()) {
  return new Intl.NumberFormat(localeTag(locale), { notation: 'compact', maximumFractionDigits: 1 }).format(value)
}

export function money(value: number, currencyCode = 'CNY', locale = getLocale()) {
  return new Intl.NumberFormat(localeTag(locale), {
    style: 'currency',
    currency: currencyCode,
    minimumFractionDigits: Math.abs(value) > 0 && Math.abs(value) < 0.01 ? 2 : undefined,
    maximumFractionDigits: Math.abs(value) > 0 && Math.abs(value) < 0.01 ? 8 : 2,
  }).format(value)
}

// Preserve the existing currency.format(value) API for localized table cells.
export const currency = Object.assign(
  (value: number, currencyCode = 'CNY', locale = getLocale()) => money(value, currencyCode, locale),
  { format: (value: number, currencyCode = 'CNY', locale = getLocale()) => money(value, currencyCode, locale) },
)

export function percent(value: number, digits = 1, locale = getLocale()) {
  return new Intl.NumberFormat(localeTag(locale), {
    style: 'percent',
    minimumFractionDigits: digits,
    maximumFractionDigits: digits,
  }).format(value / 100)
}

export function formatDate(value: string, locale = getLocale()) {
  if (!value || value === '—') return value
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return value
  return new Intl.DateTimeFormat(localeTag(locale), {
    month: 'short',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(date)
}

export function formatDateOnly(value: string, locale = getLocale()) {
  if (!value || value === '—') return value
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return value
  return new Intl.DateTimeFormat(localeTag(locale), {
    year: 'numeric',
    month: 'short',
    day: '2-digit',
  }).format(date)
}

export function csvLine(values: unknown[]) {
  return values.map((value) => {
    const text = String(value ?? '')
    const safe = typeof value === 'string' && /^[=+\-@]/.test(text.trimStart()) ? `'${text}` : text
    return `"${safe.replaceAll('"', '""')}"`
  }).join(',')
}

export function downloadCsv(filename: string, rows: Record<string, unknown>[]) {
  if (rows.length === 0) return
  const headers = Object.keys(rows[0])
  const csv = [csvLine(headers), ...rows.map((row) => csvLine(headers.map((header) => row[header])))].join('\n')
  downloadFile(filename, csv)
}

export function downloadFile(filename: string, csv: string) {
  const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8;' }))
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = filename
  anchor.click()
  URL.revokeObjectURL(url)
}
