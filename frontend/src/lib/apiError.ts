import i18n from '../i18n'

/** Error thrown by the API client. `code` is the stable server code, translated via i18n "errors.<code>". */
export class ApiError extends Error {
  readonly status: number
  readonly code: string

  constructor(status: number, code: string, message: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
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
