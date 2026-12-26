/** H9 — the 1080×1920 share card (story format). Drawing is plain canvas so it works offline and in the APK. */
export const CARD_W = 1080
export const CARD_H = 1920

export interface ShareCardModel {
  appName: string
  motto: string
  userName: string
  level: number
  rank: string
  title: string | null
  /** Big line in the middle: "LEVEL UP", "NEW RECORD"... */
  headline: string
  /** Line under the headline: "Level 12", "Bench press · 100 kg". */
  detail: string
  stats: { code: string; value: number }[]
  footer: string
  accent: string
}

/** The four highest stats, so the card stays readable. */
export function topStats(stats: { code: string; total: number }[], n = 4) {
  return [...stats].sort((a, b) => b.total - a.total || a.code.localeCompare(b.code)).slice(0, n).map((s) => ({ code: s.code, value: s.total }))
}

/** Splits text into lines that fit maxWidth (measure is injected so it can be tested without a canvas). */
export function wrap(text: string, maxWidth: number, measure: (s: string) => number): string[] {
  const words = text.split(/\s+/).filter(Boolean)
  const lines: string[] = []
  let line = ''
  for (const w of words) {
    const next = line ? `${line} ${w}` : w
    if (measure(next) <= maxWidth || !line) line = next
    else { lines.push(line); line = w }
  }
  if (line) lines.push(line)
  return lines
}

/** Hexagon shield with the rank letter, matching the in-app RankEmblem. */
function drawRankEmblem(g: CanvasRenderingContext2D, cx: number, cy: number, r: number, rank: string, color: string) {
  const hex = (rr: number) => {
    g.beginPath()
    for (let i = 0; i < 6; i++) {
      const a = (Math.PI / 3) * i - Math.PI / 2
      const x = cx + rr * Math.cos(a), y = cy + rr * Math.sin(a)
      if (i === 0) g.moveTo(x, y); else g.lineTo(x, y)
    }
    g.closePath()
  }
  g.save()
  g.shadowColor = color
  g.shadowBlur = 26
  hex(r); g.fillStyle = '#050b1a'; g.fill()
  g.lineWidth = 6; g.strokeStyle = color; g.stroke()
  g.shadowBlur = 0
  hex(r * 0.8); g.lineWidth = 2; g.strokeStyle = `${color}88`; g.stroke()
  g.fillStyle = '#ffffff'
  g.textAlign = 'center'
  g.textBaseline = 'middle'
  g.font = `900 ${Math.round(r * 0.95)}px system-ui, sans-serif`
  g.fillText(rank, cx, cy + 3)
  g.restore()
}

/** Colour of the rank rays and inner frames (gold for S, the rank colour otherwise). */
export function rankRayColor(rank: string) { return rank === 'S' ? '#facc15' : ({ D: '#22c55e', C: '#3b82f6', B: '#a855f7', A: '#ef4444' } as Record<string, string>)[rank] ?? '#9ca3af' }

export function drawShareCard(canvas: HTMLCanvasElement, m: ShareCardModel) {
  canvas.width = CARD_W
  canvas.height = CARD_H
  const g = canvas.getContext('2d')
  if (!g) return
  const bg = g.createLinearGradient(0, 0, 0, CARD_H)
  bg.addColorStop(0, '#020617')
  bg.addColorStop(0.55, '#0b1a33')
  bg.addColorStop(1, '#020617')
  g.fillStyle = bg
  g.fillRect(0, 0, CARD_W, CARD_H)

  // Glow behind the headline.
  const glow = g.createRadialGradient(CARD_W / 2, 820, 40, CARD_W / 2, 820, 620)
  glow.addColorStop(0, `${m.accent}66`)
  glow.addColorStop(1, '#00000000')
  g.fillStyle = glow
  g.fillRect(0, 200, CARD_W, 1300)

  // Rank frame: rays for A and S, extra inner frames from C upwards.
  const tier = Math.max(0, ['E', 'D', 'C', 'B', 'A', 'S'].indexOf(m.rank))
  if (tier >= 4) {
    g.save()
    g.translate(CARD_W / 2, 820)
    g.fillStyle = `${rankRayColor(m.rank)}22`
    for (let i = 0; i < 18; i++) {
      g.rotate((Math.PI * 2) / 18)
      g.beginPath(); g.moveTo(0, 0); g.lineTo(-90, -1100); g.lineTo(90, -1100); g.closePath(); g.fill()
    }
    g.restore()
  }

  // Window frame.
  g.strokeStyle = `${m.accent}cc`
  g.lineWidth = 4
  g.shadowColor = m.accent
  g.shadowBlur = 24
  g.strokeRect(70, 170, CARD_W - 140, CARD_H - 330)
  g.shadowBlur = 0
  for (let i = 1; i <= Math.min(3, Math.max(0, tier - 1)); i++) {
    g.lineWidth = 2
    g.strokeStyle = `${rankRayColor(m.rank)}${i === 1 ? '88' : '55'}`
    g.strokeRect(70 + i * 14, 170 + i * 14, CARD_W - 140 - i * 28, CARD_H - 330 - i * 28)
  }

  g.textAlign = 'center'
  g.fillStyle = '#e0f2fe'
  g.font = 'bold 64px system-ui, sans-serif'
  g.fillText(m.appName.toUpperCase().split('').join(' '), CARD_W / 2, 120)

  g.fillStyle = m.accent
  g.font = '600 34px system-ui, sans-serif'
  g.fillText('[ SYSTEM ]', CARD_W / 2, 260)

  drawRankEmblem(g, CARD_W - 190, 300, 70, m.rank, m.accent)

  g.fillStyle = '#ffffff'
  g.shadowColor = m.accent
  g.shadowBlur = 30
  let size = 132
  g.font = `900 ${size}px system-ui, sans-serif`
  while (g.measureText(m.headline).width > CARD_W - 200 && size > 60) { size -= 6; g.font = `900 ${size}px system-ui, sans-serif` }
  g.fillText(m.headline, CARD_W / 2, 560)
  g.shadowBlur = 0

  g.fillStyle = '#bae6fd'
  g.font = '600 52px system-ui, sans-serif'
  wrap(m.detail, CARD_W - 240, (s) => g.measureText(s).width).slice(0, 3)
    .forEach((line, i) => g.fillText(line, CARD_W / 2, 680 + i * 66))

  // Hunter line.
  g.fillStyle = '#f8fafc'
  g.font = 'bold 72px system-ui, sans-serif'
  g.fillText(m.userName, CARD_W / 2, 1000)
  g.fillStyle = '#94a3b8'
  g.font = '500 40px system-ui, sans-serif'
  g.fillText([`LV ${m.level}`, `RANK ${m.rank}`, m.title].filter(Boolean).join('  ·  '), CARD_W / 2, 1070)

  // Stats.
  const colW = (CARD_W - 240) / Math.max(1, m.stats.length)
  m.stats.forEach((s, i) => {
    const x = 120 + colW * i + colW / 2
    g.fillStyle = m.accent
    g.font = 'bold 40px system-ui, sans-serif'
    g.fillText(s.code, x, 1230)
    g.fillStyle = '#ffffff'
    g.font = '900 84px system-ui, sans-serif'
    g.fillText(String(s.value), x, 1330)
  })

  g.fillStyle = '#e2e8f0'
  g.font = 'italic 600 44px system-ui, sans-serif'
  wrap(`“${m.motto}”`, CARD_W - 240, (s) => g.measureText(s).width).slice(0, 2)
    .forEach((line, i) => g.fillText(line, CARD_W / 2, 1540 + i * 56))
  g.fillStyle = '#64748b'
  g.font = '500 32px system-ui, sans-serif'
  g.fillText(m.footer, CARD_W / 2, 1855)
}

/** Shares the image with the system share sheet when possible, otherwise downloads it. */
export async function shareCanvas(canvas: HTMLCanvasElement, fileName: string, title: string): Promise<'shared' | 'downloaded'> {
  const blob = await new Promise<Blob | null>((r) => canvas.toBlob(r, 'image/png'))
  if (!blob) throw new Error('Canvas is empty')
  const file = new File([blob], fileName, { type: 'image/png' })
  if (navigator.canShare?.({ files: [file] })) {
    try { await navigator.share({ files: [file], title }); return 'shared' } catch { /* cancelled: fall back to download */ }
  }
  const a = document.createElement('a')
  a.href = URL.createObjectURL(blob)
  a.download = fileName
  a.click()
  window.setTimeout(() => URL.revokeObjectURL(a.href), 5000)
  return 'downloaded'
}
