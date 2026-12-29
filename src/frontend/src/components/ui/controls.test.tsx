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
// Modified for the responsive dialog system (2026-12-23).
// Modified to verify pending confirmations cannot be dismissed accidentally (2026-12-29).

import { describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { AppButton } from './AppButton'
import { AppTextField } from './AppTextField'
import { AppSelect } from './AppSelect'
import { AppSwitch } from './AppSwitch'
import { AppCheckboxGroup } from './AppCheckboxGroup'
import { AppDialog } from './AppDialog'
import { StatusChip } from './StatusChip'
import { LocaleProvider, useI18n } from '../../shared/i18n'
import { SnackbarProvider } from './SnackbarProvider'
import { ConfirmDialog } from '../../shared/components/ConfirmDialog'

function StatusLocaleProbe() {
  const { locale, setLocale } = useI18n()
  return (
    <>
      <button onClick={() => setLocale(locale === 'en' ? 'zh-CN' : 'en')}>switch</button>
      <StatusChip label="Status" />
    </>
  )
}

describe('base UI controls', () => {
  it('renders a labeled text field with error and helper text', () => {
    render(<AppTextField label="Supplier name" error helperText="Enter a supplier name." />)
    expect(screen.getByLabelText('Supplier name')).toBeInTheDocument()
    expect(screen.getByText('Enter a supplier name.')).toBeInTheDocument()
  })

  it('renders select options through the base control', () => {
    render(
      <AppSelect
        label="Protocol"
        value="openai"
        options={[
          { value: 'openai', label: 'OpenAI compatible' },
          { value: 'anthropic', label: 'Anthropic Messages' },
        ]}
      />,
    )
    expect(screen.getByLabelText('Protocol')).toBeInTheDocument()
    expect(screen.getByRole('combobox')).toHaveTextContent('OpenAI compatible')
  })

  it('reports switch changes as booleans', () => {
    const onChange = vi.fn()
    render(<AppSwitch checked={false} onChange={onChange} label="Enable route" />)
    fireEvent.click(screen.getByRole('checkbox'))
    expect(onChange).toHaveBeenCalledWith(true)
  })

  it('associates checkbox group errors and supports invalid-field focus', () => {
    render(
      <AppCheckboxGroup
        label="Scopes"
        helperText="Select at least one scope."
        error
        value={[]}
        onChange={vi.fn()}
        options={[{ value: 'model:invoke', label: 'Invoke models' }]}
      />,
    )

    const group = screen.getByRole('group', { name: 'Scopes' })
    expect(group).toHaveAttribute('aria-invalid', 'true')
    expect(group).toHaveAttribute('tabindex', '-1')
    expect(group).toHaveAccessibleDescription('Select at least one scope.')
    expect(screen.getByRole('checkbox', { name: 'Invoke models' })).toHaveAttribute('aria-invalid', 'true')
  })

  it('shows loading state and disables a button', () => {
    render(
      <AppButton loading loadingLabel="Saving">
        Save
      </AppButton>,
    )
    expect(screen.getByRole('button', { name: 'Saving' })).toBeDisabled()
    expect(screen.queryByText('Save')).not.toBeInTheDocument()
  })

  it('shows a snackbar when an asynchronous button action fails', async () => {
    render(
      <SnackbarProvider>
        <AppButton onClick={async () => Promise.reject(new Error('Save failed.'))}>Save</AppButton>
      </SnackbarProvider>,
    )
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(screen.getByText('Save failed.')).toBeInTheDocument())
  })

  it('renders a dialog with a separate accessible title, description and actions', () => {
    const onClose = vi.fn()
    render(
      <AppDialog
        open
        size="lg"
        title="Edit user"
        description="Update profile and access."
        onClose={onClose}
        actions={<button type="button">Save changes</button>}
      >
        <div>Dialog body</div>
      </AppDialog>,
    )
    const dialog = screen.getByRole('dialog', { name: 'Edit user' })
    expect(dialog).toHaveAccessibleDescription('Update profile and access.')
    expect(screen.getByText('Dialog body')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save changes' })).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Close' }))
    expect(onClose).toHaveBeenCalledTimes(1)
  })

  it('keeps confirmation dialogs open while the confirmed action is pending', () => {
    const onClose = vi.fn()
    render(
      <ConfirmDialog
        open
        loading
        title="Revoke API key?"
        description="This cannot be undone."
        confirmLabel="Revoke"
        onConfirm={vi.fn()}
        onClose={onClose}
      />,
    )

    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Close' })).toBeDisabled()
    fireEvent.click(screen.getByRole('button', { name: 'Close' }))
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape', code: 'Escape' })
    expect(onClose).not.toHaveBeenCalled()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('localizes status chips with the selected locale', () => {
    vi.stubGlobal('localStorage', {
      getItem: () => 'en',
      setItem: vi.fn(),
    } as unknown as Storage)
    render(
      <LocaleProvider>
        <StatusLocaleProbe />
      </LocaleProvider>,
    )
    expect(screen.getByText('Status')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'switch' }))
    expect(screen.getByText('状态')).toBeInTheDocument()
  })
})
