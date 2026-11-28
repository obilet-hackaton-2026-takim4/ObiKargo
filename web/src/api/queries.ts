import { useMutation, useQuery } from '@tanstack/react-query'
import { apiGet, apiPost } from './client'
import type {
  City,
  CreateOrderRequest,
  CreateOrderResponse,
  CreateTicketRequest,
  CreateTicketResponse,
  InsuranceOption,
  SupportChatRequest,
  SupportChatResponse,
  TrackingResult,
  TripSearchParams,
  TripSearchResult,
} from './types'

/** Central query key factory, so invalidation and caching stay consistent. */
export const queryKeys = {
  cities: ['cities'] as const,
  insuranceOptions: ['insurance-options'] as const,
  tripSearch: (params: TripSearchParams) => ['trips', 'search', params] as const,
  tracking: (trackingNumber: string) => ['tracking', trackingNumber] as const,
}

export function useCities() {
  return useQuery({
    queryKey: queryKeys.cities,
    queryFn: ({ signal }) => apiGet<City[]>('/api/public/cities', { signal }),
    // The city list practically never changes during a session.
    staleTime: Infinity,
  })
}

/** Insurance offered at checkout; a fixed list, so it is fetched once per session. */
export function useInsuranceOptions() {
  return useQuery({
    queryKey: queryKeys.insuranceOptions,
    queryFn: ({ signal }) => apiGet<InsuranceOption[]>('/api/public/insurance-options', { signal }),
    staleTime: Infinity,
  })
}

/** Pass `null` while the search parameters are missing or invalid; the query stays idle. */
export function useTripSearch(params: TripSearchParams | null) {
  return useQuery({
    queryKey: params ? queryKeys.tripSearch(params) : ['trips', 'search', 'idle'],
    queryFn: ({ signal }) =>
      apiGet<TripSearchResult[]>('/api/public/trips/search', { params: { ...params }, signal }),
    enabled: params !== null,
  })
}

/** Pass `undefined` when there is no tracking number yet; the query stays idle. */
export function useTracking(trackingNumber: string | undefined) {
  return useQuery({
    queryKey: queryKeys.tracking(trackingNumber ?? ''),
    queryFn: ({ signal }) =>
      apiGet<TrackingResult>(`/api/public/tracking/${encodeURIComponent(trackingNumber ?? '')}`, {
        signal,
      }),
    enabled: Boolean(trackingNumber),
  })
}

export function useCreateOrder() {
  return useMutation({
    mutationFn: (body: CreateOrderRequest) =>
      apiPost<CreateOrderResponse, CreateOrderRequest>('/api/public/orders', body),
  })
}

export function useCreateTicket() {
  return useMutation({
    mutationFn: (body: CreateTicketRequest) =>
      apiPost<CreateTicketResponse, CreateTicketRequest>('/api/public/support/tickets', body),
  })
}

export function useSupportChat() {
  return useMutation({
    mutationFn: (body: SupportChatRequest) =>
      apiPost<SupportChatResponse, SupportChatRequest>('/api/public/support/chat', body),
  })
}
