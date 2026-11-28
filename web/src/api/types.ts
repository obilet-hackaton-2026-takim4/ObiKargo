/**
 * Wire-format types of the public API, taken from the generated OpenAPI schema.
 *
 * `schema.d.ts` is generated: never edit it. After the backend changes a controller or DTO, run
 * `scripts/export-openapi.sh` at the repo root (or `npm run gen:api` here once docs/api/openapi.json is updated).
 * Add an alias below when you need another schema; do not hand-write wire types.
 * UI-only types do not belong in this file.
 */
import type { components, operations } from './schema'

type Schemas = components['schemas']

export type City = Schemas['CityDto']
export type District = Schemas['DistrictDto']
export type Station = Schemas['StationDto']

export type StopInfo = Schemas['StopInfo']

/** Query of GET /api/public/trips/search. `date` is YYYY-MM-DD. */
export type TripSearchParams = Required<NonNullable<operations['Search_Search']['parameters']['query']>>
export type TripSearchResult = Schemas['TripSearchResult']

export type CreateOrderRequest = Schemas['CreateOrderRequest']
export type CreateOrderResponse = Schemas['OrderConfirmation']

/** Insurance a customer can add at checkout (GET /api/public/insurance-options). */
export type InsuranceOption = Schemas['InsuranceOptionDto']
/** Insurance bought with an order, as the confirmation and tracking responses carry it. */
export type OrderInsurance = Schemas['OrderInsuranceLine']

export type TrackingEvent = Schemas['TrackingEvent']
export type TrackingResult = Schemas['TrackingResult']

/** The schema types `role` as string (it is validated by a pattern); narrow it for the UI. */
export type ChatMessage = Omit<Schemas['ChatMessage'], 'role'> & { role: 'user' | 'assistant' }
export type SupportChatRequest = Omit<Schemas['ChatRequest'], 'messages'> & { messages: ChatMessage[] }
export type SupportChatResponse = Schemas['ChatResponse']

export type CreateTicketRequest = Schemas['CreateTicketRequest']
export type CreateTicketResponse = Schemas['TicketCreated']

export type ProblemDetails = Schemas['ProblemDetails']
