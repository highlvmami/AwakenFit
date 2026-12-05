/** M9 — pure gesture maths, shared by the components and the tests. */

/** Pull distance shown on screen: follows the finger with growing resistance. */
export function pullDistance(dy: number, max = 120): number {
  if (dy <= 0) return 0
  return Math.min(max, max * (1 - Math.exp(-dy / max)))
}

export const PULL_TRIGGER = 64

/** Horizontal drag of a swipe row: left only, capped, and ignored while the gesture is mostly vertical. */
export function swipeOffset(dx: number, dy: number, max = 120): number {
  if (Math.abs(dy) > Math.abs(dx)) return 0
  return Math.max(-max, Math.min(0, dx))
}

export const SWIPE_TRIGGER = 90
