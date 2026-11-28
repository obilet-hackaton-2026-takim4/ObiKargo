import { useQuery } from '@tanstack/react-query'
import { api } from '../api/client'
import type { Company } from '../api/types'
import { useAuth } from '../auth/useAuth'

/** Site administrators' company list; disabled (never fetched) for company users. */
export function useCompanies() {
  const { user } = useAuth()
  return useQuery({
    queryKey: ['admin', 'companies'],
    queryFn: ({ signal }) => api.get<Company[]>('/api/admin/companies', { signal }),
    enabled: user?.isSiteAdmin === true,
    staleTime: 5 * 60_000,
  })
}
