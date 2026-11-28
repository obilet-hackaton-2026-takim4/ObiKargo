/**
 * Wire-format types of the admin API, taken from the generated OpenAPI schema.
 *
 * `schema.d.ts` is generated: never edit it. After the backend changes a controller or DTO, run
 * `scripts/export-openapi.sh` at the repo root (or `npm run gen:api` here once docs/api/openapi.json is updated).
 * Add an alias below when you need another schema; do not hand-write wire types.
 */
import type { components } from './schema'

type Schemas = components['schemas']

/** Current user, returned by GET /api/admin/auth/me and inside the login response. */
export type Me = Schemas['MeResponse']
export type LoginRequest = Schemas['LoginRequest']
export type LoginResponse = Schemas['LoginResponse']

/** Envelope of every paged list endpoint. */
export interface Paged<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
}

export type DashboardSummary = Schemas['DashboardSummary']

export type TripListItem = Schemas['TripListItem']
export type RouteTemplate = Schemas['RouteTemplate']
export type TripStopInput = Schemas['TripStopInput']
export type TripDetail = Schemas['TripDetail']
export type CreateTripRequest = Schemas['CreateTripRequest']

export type BusModel = Schemas['BusModelDto']
export type Bus = Schemas['BusDto']
export type SaveBusRequest = Schemas['SaveBusRequest']
export type SetBusActiveRequest = Schemas['SetBusActiveRequest']

export type Tariff = Schemas['TariffDto']
export type SaveTariffRequest = Schemas['SaveTariffRequest']

export type ShipmentListItem = Schemas['ShipmentListItem']
export type ShipmentDetail = Schemas['ShipmentDetail']
export type MeasureRequest = Schemas['MeasureRequest']
export type Settlement = 'None' | 'ExtraCharge' | 'Refund'
/** The schema types `settlement` as string; narrow it for the UI. */
export type MeasureResponse = Omit<Schemas['MeasureResponse'], 'settlement'> & { settlement: Settlement }
export type UpdateShipmentStatusRequest = Schemas['UpdateShipmentStatusRequest']

export type DailyReportRow = Schemas['DailyReportRow']

export type Station = Schemas['StationDto']

export type Company = Schemas['CompanyDto']
export type SaveCompanyRequest = Schemas['SaveCompanyRequest']

export type AdminUser = Schemas['AdminUserDto']
export type Role = Schemas['RoleDto']
export type CreateAdminUserRequest = Schemas['CreateAdminUserRequest']
export type SetUserActiveRequest = Schemas['SetUserActiveRequest']
export type SetUserRolesRequest = Schemas['SetUserRolesRequest']
export type SetUserPasswordRequest = Schemas['SetUserPasswordRequest']

export type Ticket = Schemas['TicketDto']
export type UpdateTicketRequest = Schemas['UpdateTicketRequest']

/** RFC 7807 problem details, the error body of every failed API call. */
export type ProblemDetails = Schemas['ProblemDetails'] & {
  /** Field-level validation errors (ASP.NET Core ValidationProblemDetails). */
  errors?: Record<string, string[]>
  [extension: string]: unknown
}
