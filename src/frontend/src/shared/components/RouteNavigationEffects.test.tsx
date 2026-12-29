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

import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, useLocation, useNavigate } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { RouteNavigationEffects } from './RouteNavigationEffects'

function NavigationProbe() {
  const navigate = useNavigate()
  const location = useLocation()
  return (
    <>
      <button onClick={() => navigate('/employee/models')}>Models</button>
      <button onClick={() => navigate('/')}>Home</button>
      <button onClick={() => navigate('/employee?range=7d')}>Filter</button>
      <main key={location.pathname === '/' ? 'landing' : 'console'} id="main-content" tabIndex={-1} />
    </>
  )
}

function renderEffects() {
  return render(
    <MemoryRouter initialEntries={['/employee']}>
      <RouteNavigationEffects />
      <NavigationProbe />
    </MemoryRouter>,
  )
}

beforeEach(() => {
  vi.spyOn(window, 'scrollTo').mockImplementation(() => {})
})

afterEach(() => {
  vi.restoreAllMocks()
})

describe('RouteNavigationEffects', () => {
  it('resets scroll and focus across path changes and layout remounts, but not on first render', async () => {
    renderEffects()
    expect(window.scrollTo).not.toHaveBeenCalled()

    fireEvent.click(screen.getByRole('button', { name: 'Models' }))
    await waitFor(() => expect(screen.getByRole('main')).toHaveFocus())
    expect(window.scrollTo).toHaveBeenCalledWith({ top: 0, left: 0, behavior: 'auto' })

    fireEvent.click(screen.getByRole('button', { name: 'Home' }))
    await waitFor(() => expect(screen.getByRole('main')).toHaveFocus())
    expect(window.scrollTo).toHaveBeenCalledTimes(2)
  })

  it('does not reset scroll or focus for query-only changes', () => {
    renderEffects()
    const filter = screen.getByRole('button', { name: 'Filter' })
    filter.focus()

    fireEvent.click(filter)

    expect(filter).toHaveFocus()
    expect(window.scrollTo).not.toHaveBeenCalled()
  })
})
