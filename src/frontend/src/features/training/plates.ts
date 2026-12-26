/** I3 — plate calculator: which plates go on EACH side of the bar for a target weight. */
export interface PlateResult {
  perSide: number[]
  /** Weight actually loaded (bar + plates). */
  achieved: number
  /** target − achieved (0 when exact). */
  remainder: number
}

export function calculatePlates(targetKg: number, barKg: number, availablePlates: number[], pairsPerPlate = 10): PlateResult {
  const plates = [...new Set(availablePlates.filter((p) => p > 0))].sort((a, b) => b - a)
  const perSide: number[] = []
  if (!(targetKg > barKg)) return { perSide, achieved: barKg, remainder: Math.max(0, round(targetKg - barKg)) }

  let remaining = round((targetKg - barKg) / 2)
  for (const p of plates) {
    let used = 0
    while (remaining + 1e-9 >= p && used < pairsPerPlate) {
      perSide.push(p)
      remaining = round(remaining - p)
      used++
    }
  }
  const achieved = round(barKg + 2 * perSide.reduce((a, b) => a + b, 0))
  return { perSide, achieved, remainder: round(targetKg - achieved) }
}

function round(v: number) {
  return Math.round(v * 1000) / 1000
}
