import { Glyph } from '../../system-ui/Glyph'
import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate } from 'react-router-dom'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { useSports, useTemplates } from './catalog'
import { draftFromTemplate, draftFromWorkout, newDraft, useDraftStore } from './draft'
import { trainingApi } from './trainingApi'
import { loc, type Sport, type Template } from './types'
import { EmptyState, SkeletonGrid } from '../../system-ui/states'

/** Start screen: continue a draft, pick a sport (M5), start from a template/program (B4) or repeat last (I2). */
export function TrainPage() {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const sports = useSports()
  const templates = useTemplates()
  const quick = useQuery({ queryKey: ['quick-start'], queryFn: trainingApi.quickStart, retry: false })
  const { draft, set } = useDraftStore()
  const lang = i18n.language
  const sportById = new Map((sports.data ?? []).map((s) => [s.id, s]))

  const start = (sport: Sport) => {
    if (draft && !window.confirm(t('training.replaceDraft'))) return
    set(newDraft(sport))
    navigate('/train/log')
  }
  const startTemplate = (tpl: Template) => {
    const sport = sportById.get(tpl.sportId)
    if (!sport) return
    if (draft && !window.confirm(t('training.replaceDraft'))) return
    set(draftFromTemplate(tpl, sport))
    navigate('/train/log')
  }
  const repeatLast = () => {
    const last = quick.data?.lastWorkout
    const sport = last && sportById.get(last.sportId)
    if (!last || !sport) return
    if (draft && !window.confirm(t('training.replaceDraft'))) return
    set(draftFromWorkout(last, sport))
    navigate('/train/log')
  }

  const programs = new Map<string, Template[]>()
  for (const tpl of templates.data ?? []) {
    if (!tpl.isBuiltIn || !tpl.programKey) continue
    programs.set(tpl.programKey, [...(programs.get(tpl.programKey) ?? []), tpl])
  }
  const mine = (templates.data ?? []).filter((x) => !x.isBuiltIn)
  const recent = (quick.data?.recentSportIds ?? []).map((id) => sportById.get(id)).filter(Boolean) as Sport[]

  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-5">
      {draft && sportById.get(draft.sportId) && (
        <SystemWindow variant="warning" title={t('training.draftTitle')} className="max-w-none"
          actions={<>
            <Link className="system-button" to="/train/log">{t('training.continue')}</Link>
            <button type="button" className="system-button-ghost" onClick={() => window.confirm(t('training.discardConfirm')) && set(null)}>{t('training.discard')}</button>
          </>}>
          <p className="text-center"><Glyph e={sportById.get(draft.sportId)!.icon} /> {loc(sportById.get(draft.sportId)!.name, lang)} · {new Date(draft.startedAt).toLocaleTimeString(lang, { hour: '2-digit', minute: '2-digit' })}</p>
        </SystemWindow>
      )}

      <Link to="/train/plan" className="system-card flex items-center justify-between text-sm hover:border-sky-400/60">
        <span><Glyph e="🗺" /> {t('plan.title')}</span><span className="text-slate-400">{t('plan.intro').split('.')[0]}</span>
      </Link>

      {(recent.length > 0 || quick.data?.lastWorkout) && (
        <section className="system-card">
          <h2 className="mb-3 text-sm tracking-[0.2em] text-sky-300 uppercase">{t('training.quick')}</h2>
          <div className="flex flex-wrap gap-2">
            {quick.data?.lastWorkout && sportById.get(quick.data.lastWorkout.sportId) && (
              <button type="button" className="system-button" onClick={repeatLast}>↻ {t('training.repeatLast')}</button>
            )}
            {recent.map((s) => <button key={s.id} type="button" className="system-button-ghost" onClick={() => start(s)}><Glyph e={s.icon} /> {loc(s.name, lang)}</button>)}
          </div>
        </section>
      )}

      <section>
        <h2 className="mb-3 text-sm tracking-[0.2em] text-sky-300 uppercase">{t('training.pickSport')}</h2>
        {sports.isLoading && <SkeletonGrid cells={8} className="grid grid-cols-2 gap-3 sm:grid-cols-4" />}
        <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 md:grid-cols-4">
          {(sports.data ?? []).map((s) => (
            <button key={s.id} type="button" onClick={() => start(s)}
              className="system-card flex flex-col items-center gap-1 py-4 transition hover:border-sky-300 hover:shadow-[0_0_24px_color-mix(in_srgb,var(--glow)_27%,transparent)]">
              <span className="text-3xl" aria-hidden><Glyph e={s.icon} /></span>
              <span className="text-center font-semibold">{loc(s.name, lang)}</span>
              {s.requiresPhoto && <span className="text-[11px] text-amber-300"><Glyph e="📷" /> {t('training.photoRequired')}</span>}
            </button>
          ))}
        </div>
      </section>

      {programs.size > 0 && (
        <section>
          <h2 className="mb-3 text-sm tracking-[0.2em] text-sky-300 uppercase">{t('training.programs')}</h2>
          <div className="grid grid-cols-[minmax(0,1fr)] gap-3 sm:grid-cols-2">
            {[...programs.entries()].map(([key, days]) => (
              <div key={key} className="system-card">
                <h3 className="mb-2 font-bold text-sky-100">{loc(days[0].programName, lang)}</h3>
                <ul className="space-y-1">
                  {days.sort((a, b) => a.dayOrder - b.dayOrder).map((d) => (
                    <li key={d.id} className="flex items-center justify-between gap-2">
                      <span className="min-w-0">
                        <span className="block truncate">{loc(d.name, lang)}</span>
                        <span className="block truncate text-xs text-slate-400">{loc(d.description, lang)}</span>
                      </span>
                      <button type="button" className="system-button-ghost shrink-0 px-3 py-1 text-sm" onClick={() => startTemplate(d)}>{t('training.start')}</button>
                    </li>
                  ))}
                </ul>
              </div>
            ))}
          </div>
        </section>
      )}

      {templates.data && mine.length === 0 && (
        <EmptyState icon="🗂️" title={t('empty.templates.title')} body={t('empty.templates.body')} />
      )}
      {mine.length > 0 && (
        <section className="system-card">
          <h2 className="mb-3 text-sm tracking-[0.2em] text-sky-300 uppercase">{t('training.myTemplates')}</h2>
          <ul className="space-y-1">
            {mine.map((m) => (
              <li key={m.id} className="flex items-center justify-between gap-2">
                <span><Glyph e={sportById.get(m.sportId)?.icon} /> {loc(m.name, lang)}</span>
                <span className="flex gap-2">
                  <button type="button" className="system-button-ghost px-3 py-1 text-sm" onClick={() => startTemplate(m)}>{t('training.start')}</button>
                  <button type="button" className="system-button-ghost px-3 py-1 text-sm"
                    onClick={async () => { if (window.confirm(t('training.deleteTemplateConfirm'))) { await trainingApi.deleteTemplate(m.id); void templates.refetch() } }}>{t('common.delete')}</button>
                </span>
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}
