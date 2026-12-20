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

import { describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen } from '@testing-library/react'
import { AppButton } from './AppButton'
import { AppTextField } from './AppTextField'
import { AppSelect } from './AppSelect'
import { AppSwitch } from './AppSwitch'

describe('base UI controls', () => {
  it('renders a labeled text field with error and helper text', () => {
    render(<AppTextField label="Supplier name" error helperText="Enter a supplier name." />)
    expect(screen.getByLabelText('Supplier name')).toBeInTheDocument()
    expect(screen.getByText('Enter a supplier name.')).toBeInTheDocument()
  })

  it('renders select options through the base control', () => {
    render(<AppSelect label="Protocol" value="openai" options={[{ value: 'openai', label: 'OpenAI compatible' }, { value: 'anthropic', label: 'Anthropic Messages' }]} />)
    expect(screen.getByLabelText('Protocol')).toBeInTheDocument()
    expect(screen.getByRole('combobox')).toHaveTextContent('OpenAI compatible')
  })

  it('reports switch changes as booleans', () => {
    const onChange = vi.fn()
    render(<AppSwitch checked={false} onChange={onChange} label="Enable route" />)
    fireEvent.click(screen.getByRole('checkbox'))
    expect(onChange).toHaveBeenCalledWith(true)
  })

  it('shows loading state and disables a button', () => {
    render(<AppButton loading loadingLabel="Saving">Save</AppButton>)
    expect(screen.getByRole('button', { name: 'Saving' })).toBeDisabled()
    expect(screen.queryByText('Save')).not.toBeInTheDocument()
  })
})
