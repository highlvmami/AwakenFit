import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { AuthImage } from '../training/components'
import { CountUp, useProgress } from './hooks'
import { heat, levelPercent, radarMax, radarPoints } from './logic'
import { STAT_CODES } from './types'

export const STAT_ICONS: Record<string, string> = {
  STR: '💪', END: '🛡️', AGI: '⚡', PRE: '🎯', FLX: '🧘', INT: '🧠', WIL: '🔥', CHA: '😎', LUK: '🍀',
}

/** Horizontal bar with a glowing fill. */
export function Bar({ value, max, color = 'sky', label, height = 'h-2.5' }: { value: number; max: number; color?: 'sky' | 'red' | 'blue' | 'amber'; label: string; height?: string }) {
  const pct = max > 0 ? Math.min(100, (value / max) * 100) : 0
  const colors = { sky: 'from-sky-500 to-cyan-300 shadow-[0_0_10px_var(--glow)]', red: 'from-rose-600 to-red-400 shadow-[0_0_8px_#f43f5e]',
    blue: 'from-indigo-600 to-blue-400 shadow-[0_0_8px_#6366f1]', amber: 'from-amber-500 to-yellow-300 shadow-[0_0_8px_#f59e0b]' }
  return (
    <div className={`w-full overflow-hidden rounded-full bg-slate-800/80 ${height}`} role="progressbar" aria-label={label}
      aria-valuenow={Math.round(value)} aria-valuemin={0} aria-valuemax={Math.round(max)}>
      <div className={`h-full rounded-full bg-gradient-to-r transition-[width] duration-700 ${colors[color]}`} style={{ width: `${pct}%` }} />
    </div>
  )
}

/** Small level badge + XP bar for the header; opens the profile. */
export function LevelBadge() {
  const { t } = useTranslation()
  const { data } = useProgress()
  if (!data) return null
  return (
    <Link to="/profile" className="flex min-w-28 items-center gap-2 rounded border border-sky-400/30 px-2 py-1 hover:border-sky-300" aria-label={t('progress.openProfile')}>
      <span className="text-xs text-slate-400">{t('progress.lvShort')}</span>
      <span className="text-lg font-bold text-sky-200 drop-shadow-[0_0_6px_var(--glow)]"><CountUp value={data.level} /></span>
      <span className="flex w-16 flex-col gap-0.5">
        <Bar value={levelPercent(data)} max={100} label={t('progress.xp')} height="h-1.5" />
        {data.freePoints > 0 && <span className="text-[10px] text-amber-300">+{data.freePoints} {t('progress.pointsShort')}</span>}
      </span>
    </Link>
  )
}

/** H1 — spider chart of the nine stats, optionally against 30 days ago. */
export function RadarChart({ values, previous, size = 260 }: { values: Record<string, number>; previous?: Record<string, number> | null; size?: number }) {
  const { t } = useTranslation()
  const now = STAT_CODES.map((c) => values[c] ?? 0)
  const then = previous ? STAT_CODES.map((c) => previous[c] ?? 0) : null
  const max = radarMax(now, then ?? [])
  const c = size / 2, r = size / 2 - 34
  const poly = (pts: [number, number][]) => pts.map((p) => p.join(',')).join(' ')
  const rings = [0.25, 0.5, 0.75, 1]
  const axis = radarPoints(STAT_CODES.map(() => max), max, r, c, c)
  const labels = radarPoints(STAT_CODES.map(() => max), max, r + 18, c, c)
  return (
    <svg viewBox={`0 0 ${size} ${size}`} className="mx-auto w-full max-w-xs" role="img"
      aria-label={t('progress.radarLabel', { list: STAT_CODES.map((code, i) => `${code} ${now[i]}`).join(', ') })}>
      {rings.map((k) => <polygon key={k} points={poly(radarPoints(STAT_CODES.map(() => max * k), max, r, c, c))} fill="none" stroke="#1e3a5f" />)}
      {axis.map(([x, y], i) => <line key={i} x1={c} y1={c} x2={x} y2={y} stroke="#1e3a5f" />)}
      {then && <polygon points={poly(radarPoints(then, max, r, c, c))} fill="#64748b33" stroke="#94a3b8" strokeDasharray="4 3" />}
      <polygon points={poly(radarPoints(now, max, r, c, c))} strokeWidth={2} style={{ fill: 'color-mix(in srgb, var(--glow) 20%, transparent)', stroke: 'var(--glow)', filter: 'drop-shadow(0 0 6px var(--glow))' }} />
      {labels.map(([x, y], i) => (
        <text key={i} x={x} y={y + 4} textAnchor="middle" className="fill-sky-200 text-[11px] font-semibold">{STAT_CODES[i]}</text>
      ))}
      <text x={c + 4} y={c - r * 1 + 10} className="fill-slate-500 text-[9px]">{max}</text>
    </svg>
  )
}

/** Step chart for a stat's value over time (§4.5). */
export function StatHistoryChart({ points }: { points: { date: string; value: number }[] }) {
  const { t, i18n } = useTranslation()
  if (points.length < 2) return <p className="text-sm text-slate-500">{t('progress.historyEmpty')}</p>
  const W = 320, H = 130, P = 26
  const min = Math.min(...points.map((p) => p.value)), max = Math.max(...points.map((p) => p.value))
  const span = max - min || 1
  const t0 = new Date(points[0].date).getTime(), t1 = new Date(points[points.length - 1].date).getTime()
  const x = (d: string) => P + ((new Date(d).getTime() - t0) / (t1 - t0 || 1)) * (W - 2 * P)
  const y = (v: number) => H - P - ((v - min) / span) * (H - 2 * P)
  const path = points.map((p, i) => (i === 0 ? `M${x(p.date)},${y(p.value)}` : `H${x(p.date)} V${y(p.value)}`)).join(' ')
  const fmt = (d: string) => new Date(d).toLocaleDateString(i18n.language, { day: 'numeric', month: 'short' })
  return (
    <svg viewBox={`0 0 ${W} ${H}`} className="w-full" role="img" aria-label={t('progress.historyLabel', { from: min, to: max })}>
      <line x1={P} y1={H - P} x2={W - P} y2={H - P} stroke="#334155" />
      <text x={4} y={y(max) + 4} className="fill-slate-400 text-[10px]">{max}</text>
      <text x={4} y={y(min) + 4} className="fill-slate-400 text-[10px]">{min}</text>
      <path d={path} fill="none" strokeWidth={2} style={{ stroke: 'var(--glow)', filter: 'drop-shadow(0 0 4px var(--glow))' }} />
      <text x={P} y={H - 8} className="fill-slate-500 text-[10px]">{fmt(points[0].date)}</text>
      <text x={W - P} y={H - 8} textAnchor="end" className="fill-slate-500 text-[10px]">{fmt(points[points.length - 1].date)}</text>
    </svg>
  )
}

/** Profile picture or initial. */
export function Avatar({ userId, hasAvatar, name, size = 'h-16 w-16', version = 0 }: { userId: string; hasAvatar: boolean; name: string; size?: string; version?: number }) {
  if (hasAvatar) {
    return <AuthImage key={version} path={`/api/users/${userId}/avatar?v=${version}`} alt={name}
      className={`${size} rounded-full border-2 border-sky-400/60 object-cover shadow-[0_0_12px_var(--glow)]`} />
  }
  return (
    <span className={`${size} flex items-center justify-center rounded-full border-2 border-sky-400/60 bg-slate-900 text-2xl font-bold text-sky-200 shadow-[0_0_12px_var(--glow)]`} aria-hidden>
      {name.slice(0, 1).toUpperCase()}
    </span>
  )
}

/** Stage 6 brings the 3D character; until then a glowing silhouette holds its place. */
export function CharacterPlaceholder({ level }: { level: number }) {
  const { t } = useTranslation()
  const glow = Math.min(18, 4 + level)
  return (
    <div className="system-card relative flex h-full min-h-56 lg:min-h-72 flex-col items-center justify-center overflow-hidden">
      <div className="absolute inset-0 bg-[radial-gradient(circle_at_50%_55%,#0ea5e933,transparent_60%)]" aria-hidden />
      <svg viewBox="0 0 120 220" className="relative h-44 lg:h-64" aria-hidden style={{ filter: `drop-shadow(0 0 ${glow}px var(--glow))` }}>
        <circle cx="60" cy="26" r="16" fill="#0f172a" style={{ stroke: 'var(--glow)' }} strokeWidth="2" />
        <path d="M34 50 Q60 40 86 50 L94 110 L82 112 L78 76 L76 130 L84 206 L68 206 L60 140 L52 206 L36 206 L44 130 L42 76 L38 112 L26 110 Z"
          fill="#0f172a" style={{ stroke: 'var(--glow)' }} strokeWidth="2" strokeLinejoin="round" />
      </svg>
      <p className="relative mt-2 text-center text-xs tracking-widest text-sky-300/80 uppercase">{t('progress.characterSoon')}</p>
    </div>
  )
}

type MuscleShape = { id: string; d?: string; ellipse?: [number, number, number, number]; rect?: [number, number, number, number] }

const FRONT: MuscleShape[] = [
  { id: 'neck', rect: [54, 32, 12, 8] },
  { id: 'shoulders', ellipse: [37, 50, 10, 8] }, { id: 'shoulders', ellipse: [83, 50, 10, 8] },
  { id: 'chest', ellipse: [50, 58, 11, 8] }, { id: 'chest', ellipse: [70, 58, 11, 8] },
  { id: 'biceps', ellipse: [29, 74, 6, 12] }, { id: 'biceps', ellipse: [91, 74, 6, 12] },
  { id: 'forearms', ellipse: [25, 100, 5, 13] }, { id: 'forearms', ellipse: [95, 100, 5, 13] },
  { id: 'abs', rect: [51, 68, 18, 36] },
  { id: 'obliques', ellipse: [45, 88, 4, 13] }, { id: 'obliques', ellipse: [75, 88, 4, 13] },
  { id: 'quads', ellipse: [49, 146, 9, 25] }, { id: 'quads', ellipse: [71, 146, 9, 25] },
  { id: 'adductors', ellipse: [57, 132, 3, 12] }, { id: 'adductors', ellipse: [63, 132, 3, 12] },
  { id: 'calves', ellipse: [49, 200, 6, 17] }, { id: 'calves', ellipse: [71, 200, 6, 17] },
]

const BACK: MuscleShape[] = [
  { id: 'neck', rect: [54, 32, 12, 8] },
  { id: 'upper-back', ellipse: [60, 52, 17, 10] },
  { id: 'shoulders', ellipse: [37, 50, 10, 8] }, { id: 'shoulders', ellipse: [83, 50, 10, 8] },
  { id: 'lats', ellipse: [47, 78, 9, 15] }, { id: 'lats', ellipse: [73, 78, 9, 15] },
  { id: 'triceps', ellipse: [29, 74, 6, 12] }, { id: 'triceps', ellipse: [91, 74, 6, 12] },
  { id: 'forearms', ellipse: [25, 100, 5, 13] }, { id: 'forearms', ellipse: [95, 100, 5, 13] },
  { id: 'lower-back', rect: [52, 92, 16, 14] },
  { id: 'glutes', ellipse: [51, 119, 10, 9] }, { id: 'glutes', ellipse: [69, 119, 10, 9] },
  { id: 'hamstrings', ellipse: [49, 152, 8, 21] }, { id: 'hamstrings', ellipse: [71, 152, 8, 21] },
  { id: 'calves', ellipse: [49, 197, 7, 16] }, { id: 'calves', ellipse: [71, 197, 7, 16] },
]

const SILHOUETTE = 'M60 6 a14 14 0 1 1 -0.1 0 Z M40 42 Q60 34 80 42 L98 56 L104 112 L94 114 L88 78 L84 128 L86 222 L66 222 L60 150 L54 222 L34 222 L36 128 L32 78 L26 114 L16 112 L22 56 Z'

function color(h: number, mode: 'fatigue' | 'week') {
  if (h <= 0) return '#1e293b'
  return mode === 'fatigue' ? `hsl(${45 - 45 * h} 90% ${55 - 10 * h}%)` : `hsl(${200 - 20 * h} 90% ${35 + 25 * h}%)`
}

/** I8 — front/back body heat map: this week's load or current fatigue (B6). */
export function MuscleMap({ values, mode }: { values: Record<string, number>; mode: 'fatigue' | 'week' }) {
  const { t } = useTranslation()
  const h = heat(values, mode)
  const draw = (shapes: MuscleShape[], side: string) => (
    <figure className="flex flex-col items-center">
      <svg viewBox="0 0 120 230" className="h-72" role="img" aria-label={t(`progress.body.${side}`)}>
        <path d={SILHOUETTE} fill="#0b1220" style={{ stroke: 'color-mix(in srgb, var(--glow) 33%, transparent)' }} />
        {shapes.map((s, i) => {
          const fill = color(h[s.id] ?? 0, mode)
          const title = <title>{`${t(`training.muscles.${s.id}`)}: ${Math.round(values[s.id] ?? 0)}`}</title>
          return s.ellipse
            ? <ellipse key={i} cx={s.ellipse[0]} cy={s.ellipse[1]} rx={s.ellipse[2]} ry={s.ellipse[3]} fill={fill} stroke="#0f172a">{title}</ellipse>
            : <rect key={i} x={s.rect![0]} y={s.rect![1]} width={s.rect![2]} height={s.rect![3]} rx={3} fill={fill} stroke="#0f172a">{title}</rect>
        })}
      </svg>
      <figcaption className="text-xs tracking-widest text-slate-400 uppercase">{t(`progress.body.${side}`)}</figcaption>
    </figure>
  )
  return <div className="flex justify-center gap-6">{draw(FRONT, 'front')}{draw(BACK, 'back')}</div>
}
