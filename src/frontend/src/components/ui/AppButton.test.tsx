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

import { act, fireEvent, render, screen } from '@testing-library/react'
import { expect, it, vi } from 'vitest'
import { AppButton } from './AppButton'
import { SnackbarProvider } from './SnackbarProvider'

it('blocks a repeated submission until the action settles and recovers after rejection', async () => {
  let finish!: (reason: Error) => void
  const save = vi.fn(() => new Promise<void>((_resolve, reject) => { finish = reject }))
  render(<SnackbarProvider><AppButton onClick={save}>Save</AppButton></SnackbarProvider>)
  const button = screen.getByRole('button', { name: 'Save' })
  fireEvent.click(button)
  fireEvent.click(button)
  expect(save).toHaveBeenCalledTimes(1)
  expect(button).toBeDisabled()
  await act(async () => finish(new Error('Try again')))
  expect(screen.getByRole('alert')).toHaveTextContent('Try again')
  expect(button).toBeEnabled()
})

it('can preserve keyboard focus without accepting activation while loading', () => {
  const toggle = vi.fn()
  const action = (loading: boolean) => (
    <AppButton disableRipple preserveFocusWhileLoading loading={loading} onClick={toggle}>
      {loading ? 'Enable' : 'Disable'}
    </AppButton>
  )
  const { rerender } = render(action(false))
  const button = screen.getByRole('button')
  act(() => button.focus())
  rerender(action(true))
  expect(button).toHaveFocus()
  expect(button).toHaveAttribute('aria-disabled', 'true')
  fireEvent.click(button)
  expect(toggle).not.toHaveBeenCalled()
  rerender(action(false))
  fireEvent.click(button)
  expect(toggle).toHaveBeenCalledOnce()
})

it('does not temporarily disable synchronous navigation actions', () => {
  const navigate = vi.fn()
  render(<AppButton onClick={navigate}>Next</AppButton>)
  fireEvent.click(screen.getByRole('button', { name: 'Next' }))
  expect(navigate).toHaveBeenCalledOnce()
  expect(screen.getByRole('button', { name: 'Next' })).toBeEnabled()
})
