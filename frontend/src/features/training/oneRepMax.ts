/** I4 — same formulas as the server (AwakenFit.Domain.Workouts.OneRepMax). */
export const epley = (w: number, r: number) => (w > 0 && r > 0 ? (r === 1 ? w : w * (1 + r / 30)) : 0)
export const brzycki = (w: number, r: number) => (w > 0 && r > 0 && r < 37 ? (r === 1 ? w : (w * 36) / (37 - r)) : 0)

export function estimateOneRepMax(weightKg: number, reps: number): number {
  if (!(weightKg > 0 && reps > 0)) return 0
  const v = reps > 12 ? epley(weightKg, reps) : (epley(weightKg, reps) + brzycki(weightKg, reps)) / 2
  return Math.round(v * 10) / 10
}
