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

import {
  useMutation,
  useQuery,
  useQueryClient,
  type QueryKey,
  type UseMutationOptions,
  type UseQueryOptions,
} from '@tanstack/react-query'
import { apiRequest } from './client'

export function useApiQuery<T>(
  key: QueryKey,
  path: string,
  options?: Omit<UseQueryOptions<T, Error, T, QueryKey>, 'queryKey' | 'queryFn'>,
) {
  return useQuery({
    queryKey: key,
    queryFn: () => apiRequest<T>(path),
    staleTime: 30_000,
    retry: 1,
    ...options,
  })
}

export function useApiMutation<TBody, TResponse = { ok: boolean }>(
  options: UseMutationOptions<TResponse, Error, TBody> & {
    path: string | ((body: TBody) => string)
    method?: 'POST' | 'PATCH' | 'PUT' | 'DELETE'
    invalidate?: QueryKey[]
  },
) {
  const queryClient = useQueryClient()
  const { path, method = 'POST', invalidate = [], ...mutationOptions } = options
  return useMutation({
    ...mutationOptions,
    mutationFn: async (body: TBody) => {
      const init: RequestInit = { method, headers: { 'Content-Type': 'application/json' } }
      if (method !== 'DELETE') init.body = JSON.stringify(body)
      const requestPath = typeof path === 'function' ? path(body) : path
      const result = await apiRequest<TResponse>(requestPath, init)
      await Promise.all(invalidate.map((key) => queryClient.invalidateQueries({ queryKey: key })))
      return result
    },
  })
}
