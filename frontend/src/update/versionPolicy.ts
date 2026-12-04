/**
 * Version rules for the update flow (spec §3). Mirrors backend Domain/Versioning/UpdatePolicy.cs
 * so client and server agree; both sides have unit tests for the same cases.
 */
export type NativeRequirement = 'none' | 'optional' | 'required'

export function parseVersion(value: string | null | undefined): [number, number, number] | null {
  if (!value) return null
  let core = value.trim().replace(/^[vV]/, '')
  const cut = core.search(/[-+]/)
  if (cut >= 0) core = core.slice(0, cut)
  const parts = core.split('.')
  if (parts.length < 1 || parts.length > 3) return null
  const nums = [0, 0, 0] as [number, number, number]
  for (let i = 0; i < parts.length; i++) {
    if (!/^\d+$/.test(parts[i])) return null
    nums[i] = Number(parts[i])
  }
  return nums
}

export function compareVersions(a: string, b: string): number {
  const x = parseVersion(a)
  const y = parseVersion(b)
  if (!x || !y) throw new Error(`Invalid version: ${!x ? a : b}`)
  for (let i = 0; i < 3; i++) if (x[i] !== y[i]) return x[i] < y[i] ? -1 : 1
  return 0
}

export function isWebUpdateAvailable(clientVersion: string, serverVersion: string): boolean {
  if (!parseVersion(serverVersion)) return false
  if (!parseVersion(clientVersion)) return true
  return compareVersions(serverVersion, clientVersion) > 0
}

export function evaluateNative(installed: string, minimum: string, latest: string): NativeRequirement {
  if (!parseVersion(installed)) return 'none'
  if (parseVersion(minimum) && compareVersions(installed, minimum) < 0) return 'required'
  if (parseVersion(latest) && compareVersions(installed, latest) < 0) return 'optional'
  return 'none'
}
