import i18n from '../i18n'

/** Error thrown by the API client. `code` is the stable server code, translated via i18n "errors.<code>". */
export class ApiError extends Error {
  readonly status: number
  readonly code: string
  /** Extra values some errors carry (e.g. a suspension's end and reason). */
  readonly details?: Record<string, unknown>

  constructor(status: number, code: string, message: string, details?: Record<string, unknown>) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.details = details
  }
}

/** Translates an error for display; unknown codes fall back to a generic message. */
export function translateError(error: unknown): string {
  if (error instanceof ApiError) {
    const key = `errors.${error.code}`
    if (i18n.exists(key)) return i18n.t(key, { message: error.message })
  }
  return i18n.t('errors.generic')
}
