import { APP_NAME, platform } from '../app/config'

/** Headers that label this device on the sessions screen (O2). */
export function deviceHeaders(): Record<string, string> {
  const p = platform()
  return {
    'X-Client-Platform': p,
    ...(p === 'android' ? { 'X-Device-Name': `${APP_NAME} Android` } : {}),
  }
}
