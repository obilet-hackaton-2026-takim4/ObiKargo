import { ApiError } from '../api/client'

const GENERIC_MESSAGE = 'Bir şeyler ters gitti. Lütfen biraz sonra tekrar deneyin.'
const NETWORK_MESSAGE = 'Sunucuya ulaşılamadı. İnternet bağlantınızı kontrol edip tekrar deneyin.'

/**
 * Turns any thrown value into a message that is safe to show to the user (Turkish).
 *
 * ASSUMPTION: for 4xx responses the API's problem `detail` is a user-facing Turkish
 * sentence (e.g. a validation message), so it is shown as-is. Adjust here if the
 * backend ends up returning technical/English details.
 */
export function getErrorMessage(error: unknown): string {
  if (!(error instanceof ApiError)) return GENERIC_MESSAGE
  if (error.isNetworkError) return NETWORK_MESSAGE
  if (error.isClientError && error.problem?.detail) return error.problem.detail
  return GENERIC_MESSAGE
}

export function isNotFound(error: unknown): boolean {
  return error instanceof ApiError && error.status === 404
}
