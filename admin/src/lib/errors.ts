import { ApiError, getErrorMessage } from '../api/client'

/** Field errors of a 400 joined into one sentence, else the generic Turkish message. */
export function mutationErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    const fieldMessages = Object.values(error.problem?.errors ?? {}).flat()
    if (fieldMessages.length > 0) return [...new Set(fieldMessages)].join(' ')
  }
  return getErrorMessage(error)
}
