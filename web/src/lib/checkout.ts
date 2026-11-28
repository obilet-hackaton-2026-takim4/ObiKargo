import type { CreateOrderResponse, TripSearchResult } from '../api/types'

/**
 * Data handed from one step of the purchase flow to the next via React Router
 * location state (stored in history.state, so it survives a page refresh but is
 * absent when the URL is opened directly).
 */

/** /seferler -> /odeme */
export interface CheckoutState {
  trip: TripSearchResult
  kg: number
  desi: number
}

/** /odeme -> /siparis/:trackingNumber */
export interface OrderConfirmationState {
  order: CreateOrderResponse
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

export function isCheckoutState(value: unknown): value is CheckoutState {
  return (
    isRecord(value) &&
    isRecord(value.trip) &&
    typeof value.trip.tripId === 'number' &&
    typeof value.kg === 'number' &&
    typeof value.desi === 'number'
  )
}

export function isOrderConfirmationState(value: unknown): value is OrderConfirmationState {
  return (
    isRecord(value) && isRecord(value.order) && typeof value.order.trackingNumber === 'string'
  )
}
