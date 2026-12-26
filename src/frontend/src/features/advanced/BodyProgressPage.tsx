import { Glyph } from '../../system-ui/Glyph'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api, apiBlob } from '../../lib/api'
import { EmptyState } from '../../system-ui/states'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { ErrorText } from '../admin/shared'
import { compressImage } from '../training/photo'

const FIELDS = ['weightKg', 'bodyFatPercent', 'neckCm', 'chestCm', 'waistCm', 'hipsCm', 'armCm', 'thighCm', 'calfCm'] as const
type Field = (typeof FIELDS)[number]
export type Measurement = { measuredOn: string; note: string | null; updatedAt: string } & Record<Field, number | null>
interface Measurements { items: Measurement[]; first: Measurement | null; latest: Measurement | null }
type Pose = 'Front' | 'Side' | 'Back' | 'Other'
interface ProgressPhoto { id: string; takenOn: string; pose: Pose; note: string | null; width: number; height: number; createdAt: string }

const bodyApi = {
  measurements: () => api<Measurements>('/api/body/measurements'),
  save: (day: string, m: Partial<Record<Field, number | null>> & { note: string | null }) => api<Measurement>(`/api/body/measurements/${day}`, { method: 'PUT', body: m }),
  remove: (day: string) => api<void>(`/api/body/measurements/${day}`, { method: 'DELETE' }),
  photos: () => api<ProgressPhoto[]>('/api/body/photos'),
  upload: (form: FormData) => api<ProgressPhoto>('/api/body/photos', { method: 'POST', body: form }),
  photo: (id: string) => apiBlob(`/api/body/photos/${id}`),
  deletePhoto: (id: string) => api<void>(`/api/body/photos/${id}`, { method: 'DELETE' }),
}

const today = () => new Date().toISOString().slice(0, 10)

/** F2 — body measurements over time and private progress photos (only ever shown to their owner). */
export function BodyProgressPage() {
  const { t } = useTranslation()
  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4">
      <MeasurementsSection />
      <PhotosSection />
      <p className="text-center text-xs text-slate-500"><Glyph e="🔒" /> {t('body.privacy')}</p>
    </div>
  )
}

const UNITS: Record<Field, string> = { weightKg: 'kg', bodyFatPercent: '%', neckCm: 'cm', chestCm: 'cm', waistCm: 'cm', hipsCm: 'cm', armCm: 'cm', thighCm: 'cm', calfCm: 'cm' }

function points(items: Measurement[], field: Field) {
  return items.filter((m) => m[field] != null).map((m) => ({ d: new Date(m.measuredOn).getTime(), v: m[field]!, day: m.measuredOn }))
}

/** One measurement over time: axes, grid, a dot for every entry and the first/last values. */
function Trend({ items, field, lang }: { items: Measurement[]; field: Field; lang: string }) {
  const pts = points(items, field)
  if (pts.length < 2) return null
  const w = 560, h = 220, l = 44, r = 14, tp = 14, b = 28
  const minD = pts[0].d, maxD = pts[pts.length - 1].d
  const lo = Math.min(...pts.map((p) => p.v)), hi = Math.max(...pts.map((p) => p.v))
  const pad = Math.max((hi - lo) * 0.15, 0.5)
  const minV = lo - pad, maxV = hi + pad
  const x = (d: number) => l + ((d - minD) / Math.max(1, maxD - minD)) * (w - l - r)
  const y = (v: number) => h - b - ((v - minV) / (maxV - minV)) * (h - b - tp)
  const ticks = [0, 0.25, 0.5, 0.75, 1].map((k) => minV + (maxV - minV) * k)
  const fmtDay = (d: number) => new Date(d).toLocaleDateString(lang, { day: 'numeric', month: 'short' })
  const line = pts.map((p) => `${x(p.d)},${y(p.v)}`).join(' ')
  return (
    <svg viewBox={`0 0 ${w} ${h}`} className="w-full" role="img" aria-label={field}>
      {ticks.map((v) => (
        <g key={v}>
          <line x1={l} x2={w - r} y1={y(v)} y2={y(v)} stroke="#334155" strokeWidth={1} strokeDasharray="3 4" />
          <text x={l - 6} y={y(v) + 3} textAnchor="end" fontSize={10} fill="#94a3b8">{v.toFixed(1)}</text>
        </g>
      ))}
      <polygon fill="var(--glow, #38bdf8)" opacity={0.12} points={`${x(pts[0].d)},${h - b} ${line} ${x(pts[pts.length - 1].d)},${h - b}`} />
      <polyline fill="none" stroke="var(--glow, #38bdf8)" strokeWidth={2.5} strokeLinejoin="round" points={line} />
      {pts.map((p) => (
        <circle key={p.day} cx={x(p.d)} cy={y(p.v)} r={3.5} fill="#0f172a" stroke="var(--glow, #38bdf8)" strokeWidth={2}><title>{`${fmtDay(p.d)}: ${p.v} ${UNITS[field]}`}</title></circle>
      ))}
      <text x={l} y={h - 8} fontSize={10} fill="#94a3b8">{fmtDay(minD)}</text>
      <text x={w - r} y={h - 8} fontSize={10} fill="#94a3b8" textAnchor="end">{fmtDay(maxD)}</text>
      <text x={x(pts[0].d) + 4} y={y(pts[0].v) - 8} fontSize={11} fill="#e2e8f0">{pts[0].v}</text>
      <text x={x(pts[pts.length - 1].d) - 4} y={y(pts[pts.length - 1].v) - 8} fontSize={11} fill="#e2e8f0" textAnchor="end">{pts[pts.length - 1].v}</text>
    </svg>
  )
}

/** Every measurement at a glance: last value, change since the first entry and a tiny line. */
function Overview({ items, onPick, active }: { items: Measurement[]; onPick: (f: Field) => void; active: Field }) {
  const { t } = useTranslation()
  return (
    <ul className="grid grid-cols-2 gap-2 sm:grid-cols-3">
      {FIELDS.map((f) => {
        const pts = points(items, f)
        if (pts.length === 0) return null
        const first = pts[0].v, last = pts[pts.length - 1].v, d = last - first
        const lo = Math.min(...pts.map((p) => p.v)), hi = Math.max(...pts.map((p) => p.v))
        const spark = pts.length > 1
          ? pts.map((p, i) => `${(i / (pts.length - 1)) * 100},${20 - ((p.v - lo) / Math.max(1e-9, hi - lo)) * 18 - 1}`).join(' ')
          : null
        return (
          <li key={f}>
            <button type="button" onClick={() => onPick(f)} aria-pressed={active === f}
              className={`w-full rounded border p-2 text-left transition ${active === f ? 'border-sky-400 bg-sky-400/10' : 'border-slate-700 hover:border-slate-500'}`}>
              <span className="block text-[11px] text-slate-400">{t(`body.fields.${f}`)}</span>
              <span className="text-lg font-bold text-slate-100">{last}<span className="ml-0.5 text-xs font-normal text-slate-400">{UNITS[f]}</span></span>
              {pts.length > 1 && <span className={`ml-2 text-xs ${d === 0 ? 'text-slate-500' : 'text-sky-300'}`}>{d > 0 ? '+' : ''}{d.toFixed(1)}</span>}
              {spark && <svg viewBox="0 0 100 20" className="mt-1 h-5 w-full" preserveAspectRatio="none" aria-hidden><polyline fill="none" stroke="var(--glow, #38bdf8)" strokeWidth={1.5} vectorEffect="non-scaling-stroke" points={spark} /></svg>}
            </button>
          </li>
        )
      })}
    </ul>
  )
}

function MeasurementsSection() {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const data = useQuery({ queryKey: ['body', 'measurements'], queryFn: bodyApi.measurements })
  const [day, setDay] = useState(today())
  const [form, setForm] = useState<Partial<Record<Field, string>>>({})
  const [note, setNote] = useState('')
  const [trend, setTrend] = useState<Field>('weightKg')
  const refresh = () => qc.invalidateQueries({ queryKey: ['body', 'measurements'] })
  const save = useMutation({
    mutationFn: () => bodyApi.save(day, {
      ...Object.fromEntries(FIELDS.map((f) => [f, form[f] ? Number(form[f]!.replace(',', '.')) : null])), note: note.trim() || null,
    }),
    onSuccess: () => { setForm({}); setNote(''); void refresh() },
  })
  const remove = useMutation({ mutationFn: bodyApi.remove, onSuccess: () => void refresh() })
  const d = data.data
  const diff = (f: Field) => (d?.first?.[f] != null && d.latest?.[f] != null ? d.latest[f]! - d.first[f]! : null)
  return (
    <SystemWindow title={t('body.measurements.title')}>
      <form className="grid grid-cols-2 gap-2 text-sm sm:grid-cols-5" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
        <label className="col-span-2 flex flex-col gap-1 sm:col-span-1">{t('body.measurements.date')}
          <input type="date" className="system-input" max={today()} value={day} onChange={(e) => setDay(e.target.value)} /></label>
        {FIELDS.map((f) => (
          <label key={f} className="flex flex-col gap-1">{t(`body.fields.${f}`)}
            <input inputMode="decimal" className="system-input" value={form[f] ?? ''} onChange={(e) => setForm({ ...form, [f]: e.target.value })} /></label>
        ))}
        <label className="col-span-2 flex flex-col gap-1 sm:col-span-5">{t('body.measurements.note')}
          <input className="system-input" maxLength={300} value={note} onChange={(e) => setNote(e.target.value)} /></label>
        <div className="col-span-2 sm:col-span-5"><ErrorText error={save.error ?? remove.error ?? data.error} /></div>
        <button type="submit" className="system-button col-span-2 sm:col-span-1" disabled={save.isPending}>{t('common.save')}</button>
      </form>
      {d && d.items.length > 0 ? (
        <div className="mt-4 flex flex-col gap-3 text-sm">
          {d.first && d.latest && d.first.measuredOn !== d.latest.measuredOn && (
            <p className="text-sky-200">{t('body.measurements.since', { date: new Date(d.first.measuredOn).toLocaleDateString(i18n.language) })}{' '}
              {FIELDS.filter((f) => diff(f) != null && diff(f) !== 0).map((f) => `${t(`body.fields.${f}`)} ${diff(f)! > 0 ? '+' : ''}${diff(f)!.toFixed(1)}`).join(' · ')}</p>
          )}
          <label className="flex items-center gap-2">{t('body.measurements.trend')}
            <select className="system-input w-auto" value={trend} onChange={(e) => setTrend(e.target.value as Field)}>
              {FIELDS.map((f) => <option key={f} value={f}>{t(`body.fields.${f}`)}</option>)}
            </select></label>
          <Overview items={d.items} onPick={setTrend} active={trend} />
          <Trend items={d.items} field={trend} lang={i18n.language} />
          <ul className="divide-y divide-slate-700/50">
            {[...d.items].reverse().slice(0, 30).map((m) => (
              <li key={m.measuredOn} className="flex items-center gap-2 py-1">
                <span className="w-24 shrink-0 text-slate-400">{new Date(m.measuredOn).toLocaleDateString(i18n.language)}</span>
                <span className="flex-1">{FIELDS.filter((f) => m[f] != null).map((f) => `${t(`body.fields.${f}`)} ${m[f]}`).join(' · ')}{m.note ? ` — ${m.note}` : ''}</span>
                <button type="button" aria-label={t('common.delete')} className="text-slate-400 hover:text-red-300" onClick={() => remove.mutate(m.measuredOn)}><Glyph e="✕" /></button>
              </li>
            ))}
          </ul>
        </div>
      ) : <p className="mt-3 text-sm text-slate-400">{t('body.measurements.empty')}</p>}
    </SystemWindow>
  )
}

function PhotoImage({ id, alt }: { id: string; alt: string }) {
  const [url, setUrl] = useState<string | null>(null)
  useEffect(() => {
    let revoked: string | null = null
    void bodyApi.photo(id).then((b) => { revoked = URL.createObjectURL(b); setUrl(revoked) })
    return () => { if (revoked) URL.revokeObjectURL(revoked) }
  }, [id])
  return url ? <img src={url} alt={alt} className="aspect-[3/4] w-full rounded-sm object-cover" /> : <div className="aspect-[3/4] w-full animate-pulse rounded-sm bg-slate-800" />
}

function PhotosSection() {
  const { t, i18n } = useTranslation()
  const qc = useQueryClient()
  const photos = useQuery({ queryKey: ['body', 'photos'], queryFn: bodyApi.photos })
  const [file, setFile] = useState<File | null>(null)
  const [pose, setPose] = useState<Pose>('Front')
  const [takenOn, setTakenOn] = useState(today())
  const [compare, setCompare] = useState<Pose>('Front')
  const upload = useMutation({
    mutationFn: async () => {
      const form = new FormData()
      form.append('file', await compressImage(file!), 'progress.jpg')
      form.append('pose', pose)
      form.append('takenOn', takenOn)
      return bodyApi.upload(form)
    },
    onSuccess: () => { setFile(null); void qc.invalidateQueries({ queryKey: ['body', 'photos'] }) },
  })
  const remove = useMutation({ mutationFn: bodyApi.deletePhoto, onSuccess: () => void qc.invalidateQueries({ queryKey: ['body', 'photos'] }) })
  const list = photos.data ?? []
  const ofPose = list.filter((p) => p.pose === compare).sort((a, b) => a.takenOn.localeCompare(b.takenOn))
  const pair = ofPose.length >= 2 ? [ofPose[0], ofPose[ofPose.length - 1]] : null
  return (
    <SystemWindow title={t('body.photos.title')}>
      <form className="flex flex-wrap items-end gap-2 text-sm" onSubmit={(e) => { e.preventDefault(); if (file) upload.mutate() }}>
        <input type="file" accept="image/*" capture="environment" onChange={(e) => setFile(e.target.files?.[0] ?? null)} aria-label={t('body.photos.file')} />
        <select className="system-input w-auto" value={pose} onChange={(e) => setPose(e.target.value as Pose)} aria-label={t('body.photos.pose')}>
          {(['Front', 'Side', 'Back', 'Other'] as const).map((p) => <option key={p} value={p}>{t(`body.poses.${p}`)}</option>)}
        </select>
        <input type="date" className="system-input w-auto" max={today()} value={takenOn} onChange={(e) => setTakenOn(e.target.value)} aria-label={t('body.measurements.date')} />
        <button type="submit" className="system-button" disabled={!file || upload.isPending}>{t('body.photos.upload')}</button>
      </form>
      <ErrorText error={upload.error ?? remove.error ?? photos.error} />
      {list.length === 0 ? <div className="mt-3"><EmptyState icon="📸" title={t('body.photos.empty')} body={t('body.photos.emptyHelp')} /></div> : (
        <>
          <div className="mt-4 flex items-center gap-2 text-sm">{t('body.photos.compare')}
            <select className="system-input w-auto" value={compare} onChange={(e) => setCompare(e.target.value as Pose)}>
              {(['Front', 'Side', 'Back', 'Other'] as const).map((p) => <option key={p} value={p}>{t(`body.poses.${p}`)}</option>)}
            </select></div>
          {pair && (
            <div className="mt-2 grid grid-cols-2 gap-2 text-center text-xs text-slate-400">
              {pair.map((p) => <figure key={p.id}><PhotoImage id={p.id} alt={t(`body.poses.${p.pose}`)} /><figcaption>{new Date(p.takenOn).toLocaleDateString(i18n.language)}</figcaption></figure>)}
            </div>
          )}
          <ul className="mt-4 grid grid-cols-3 gap-2 sm:grid-cols-4">
            {[...list].sort((a, b) => b.takenOn.localeCompare(a.takenOn)).map((p) => (
              <li key={p.id} className="relative text-xs text-slate-400">
                <PhotoImage id={p.id} alt={t(`body.poses.${p.pose}`)} />
                <span>{new Date(p.takenOn).toLocaleDateString(i18n.language)} · {t(`body.poses.${p.pose}`)}</span>
                <button type="button" aria-label={t('common.delete')} className="absolute top-1 right-1 rounded-full bg-slate-900/80 px-1.5 text-red-300"
                  onClick={() => window.confirm(t('body.photos.confirmDelete')) && remove.mutate(p.id)}><Glyph e="✕" /></button>
              </li>
            ))}
          </ul>
        </>
      )}
    </SystemWindow>
  )
}
