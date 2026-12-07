import type { GpsPoint } from '../training/types'

/** Great-circle distance in metres (the server recomputes it; this is only the live number while recording). */
export function haversine(a: { lat: number; lng: number }, b: { lat: number; lng: number }): number {
  const R = 6371000
  const rad = Math.PI / 180
  const dLat = (b.lat - a.lat) * rad
  const dLng = (b.lng - a.lng) * rad
  const h = Math.sin(dLat / 2) ** 2 + Math.cos(a.lat * rad) * Math.cos(b.lat * rad) * Math.sin(dLng / 2) ** 2
  return 2 * R * Math.asin(Math.min(1, Math.sqrt(h)))
}

/** Total distance, skipping fixes worse than <paramref name="maxAccuracy"/> metres. */
export function routeDistance(points: GpsPoint[], maxAccuracy = 50): number {
  let total = 0
  let prev: GpsPoint | null = null
  for (const p of points) {
    if (p.acc != null && p.acc > maxAccuracy) continue
    if (prev) total += haversine(prev, p)
    prev = p
  }
  return total
}

/** Keeps a new fix only when it moved enough or enough time passed (keeps the route under the server's point limit). */
export function shouldKeep(prev: GpsPoint | undefined, next: GpsPoint, minMeters = 5, minMs = 5000): boolean {
  if (!prev) return true
  return haversine(prev, next) >= minMeters || next.t - prev.t >= minMs
}

/**
 * B2 — counts repetitions from a motion signal (one value per video frame: how much the picture changed). A rep is one
 * rise above the upper threshold followed by a fall below the lower one (hysteresis), with a minimum gap between reps so
 * shaking does not count twice. Thresholds adapt to the signal so lighting and distance matter less.
 */
export function countReps(signal: number[], fps = 15, minRepSeconds = 0.6): number {
  if (signal.length < fps) return 0
  const sorted = [...signal].sort((a, b) => a - b)
  const low = sorted[Math.floor(sorted.length * 0.3)]
  const high = sorted[Math.floor(sorted.length * 0.85)]
  if (high - low < 1e-6) return 0
  const up = low + (high - low) * 0.6
  const down = low + (high - low) * 0.3
  const minGap = Math.round(fps * minRepSeconds)
  let reps = 0
  let armed = true
  let last = -minGap
  for (let i = 0; i < signal.length; i++) {
    if (armed && signal[i] >= up && i - last >= minGap) {
      armed = false
      reps++
      last = i
    } else if (!armed && signal[i] <= down) {
      armed = true
    }
  }
  // Every rep moves twice (down and up), so two motion bursts make one repetition.
  return Math.round(reps / 2)
}

/** "SVG path" of a route projected into a box (equirectangular is fine at workout scale). */
export function routePath(points: { lat: number; lng: number }[], width: number, height: number, pad = 8): string {
  if (points.length < 2) return ''
  const lats = points.map((p) => p.lat)
  const lngs = points.map((p) => p.lng)
  const minLat = Math.min(...lats), maxLat = Math.max(...lats), minLng = Math.min(...lngs), maxLng = Math.max(...lngs)
  const k = Math.cos(((minLat + maxLat) / 2) * (Math.PI / 180))
  const spanX = Math.max(1e-9, (maxLng - minLng) * k)
  const spanY = Math.max(1e-9, maxLat - minLat)
  const scale = Math.min((width - 2 * pad) / spanX, (height - 2 * pad) / spanY)
  return points.map((p, i) => {
    const x = pad + (p.lng - minLng) * k * scale
    const y = height - pad - (p.lat - minLat) * scale
    return `${i === 0 ? 'M' : 'L'}${x.toFixed(1)},${y.toFixed(1)}`
  }).join(' ')
}
