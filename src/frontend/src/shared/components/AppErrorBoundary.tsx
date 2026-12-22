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

import { Component, type ErrorInfo, type ReactNode } from 'react'
import { ErrorState } from '../../components/ui/StatePanels'

export class AppErrorBoundary extends Component<{ children: ReactNode }, { failed: boolean }> {
  state = { failed: false }

  static getDerivedStateFromError() {
    return { failed: true }
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    console.error('Anex view failed to render.', error, info.componentStack)
  }

  render() {
    if (this.state.failed) {
      return (
        <ErrorState
          title="This view could not be loaded"
          detail="Reload the page to recover. If the problem continues, contact your administrator."
          onRetry={() => window.location.reload()}
        />
      )
    }
    return this.props.children
  }
}
