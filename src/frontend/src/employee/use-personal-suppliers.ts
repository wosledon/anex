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
// Modified to share supplier summaries and load fresh configurations only for writes (2026-12-31).

import { useCallback } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { apiRequest } from '../shared/api/client'
import { useApiQuery } from '../shared/api/hooks'
import { queryKeys } from '../shared/api/queryKeys'
import type { PersonalSupplierView, QueryPage } from '../shared/api/view-models'

export function usePersonalSuppliers() {
  return useApiQuery<QueryPage<PersonalSupplierView>>(queryKeys.employee('suppliers'), '/api/v1/me/suppliers?pageSize=500')
}

export function usePersonalSupplierConfiguration() {
  const client = useQueryClient()
  return useCallback((id: string) => client.fetchQuery({
    queryKey: queryKeys.employee('supplier-detail', id),
    queryFn: () => apiRequest<PersonalSupplierView>(`/api/v1/me/suppliers/${encodeURIComponent(id)}`),
    staleTime: 0,
    gcTime: 0,
    retry: false,
  }), [client])
}
