import { Glyph } from '../../system-ui/Glyph'
import { useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate } from 'react-router-dom'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { SkeletonList } from '../../system-ui/states'
import { progressApi } from '../progress/progressApi'
import { useExercises, useSports, useTemplates } from '../training/catalog'
import { draftFromTemplate, useDraftStore } from '../training/draft'
import { loc, type Template } from '../training/types'
import { buildPlan, PROGRAM_FOR } from './logic'

const STORAGE = 'af-plan-sessions'
const readSessions = () => {
  const n = Number(localStorage.getItem(STORAGE))
  return n >= 2 && n <= 6 ? n : 4
}

/** Weekly training plan suggested from muscle fatigue and the built-in programs (rule based, no data leaves the device). */
export function PlanPage() {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const templates = useTemplates()
  const exercises = useExercises()
  const sports = useSports()
  const body = useQuery({ queryKey: ['body'], queryFn: progressApi.body })
  const { draft, set } = useDraftStore()
  const [sessions, setSessions] = useState(readSessions)

  const plan = useMemo(() => {
    if (!templates.data || !exercises.data || !body.data) return null
    return buildPlan({ templates: templates.data, exercises: exercises.data, fatigue: body.data.fatigue, halfLifeHours: body.data.halfLifeHours, sessionsPerWeek: sessions })
  }, [templates.data, exercises.data, body.data, sessions])

  const programName = (() => {
    const tpl = templates.data?.find((x) => x.programKey === PROGRAM_FOR[sessions] && x.programName)
    return tpl?.programName ? loc(tpl.programName, i18n.language) : null
  })()
  const sportById = new Map((sports.data ?? []).map((s) => [s.id, s]))
  const start = (tpl: Template) => {
    const sport = sportById.get(tpl.sportId)
    if (!sport) return
    if (draft && !window.confirm(t('training.replaceDraft'))) return
    set(draftFromTemplate(tpl, sport))
    navigate('/train/log')
  }
  const dayLabel = (offset: number) => {
    const d = new Date()
    d.setDate(d.getDate() + offset)
    return offset === 0 ? t('plan.today') : d.toLocaleDateString(i18n.language, { weekday: 'long', day: 'numeric', month: 'short' })
  }
  const pick = (n: number) => { localStorage.setItem(STORAGE, String(n)); setSessions(n) }

  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-4">
      <SystemWindow title={t('plan.title')}>
        <p className="text-sm text-slate-300">{t('plan.intro')}</p>
        <div className="mt-3 flex flex-wrap items-center gap-2" role="radiogroup" aria-label={t('plan.sessions')}>
          <span className="text-xs text-slate-400">{t('plan.sessions')}</span>
          {[2, 3, 4, 5, 6].map((n) => (
            <button key={n} type="button" role="radio" aria-checked={sessions === n} className={sessions === n ? 'system-button px-3 py-1' : 'system-button-ghost px-3 py-1'} onClick={() => pick(n)}>{n}</button>
          ))}
        </div>
        {programName && <p className="mt-2 text-sm text-sky-200">{t('plan.program', { name: programName })}</p>}
      </SystemWindow>
      {!plan && <SkeletonList rows={4} />}
      <ul className="flex flex-col gap-2">
        {plan?.map((d) => (
          <li key={d.offset} className={`system-card flex flex-wrap items-center justify-between gap-2 ${d.rest ? 'opacity-70' : ''}`}>
            <div>
              <p className="text-xs tracking-wider text-sky-300 uppercase">{dayLabel(d.offset)}</p>
              {d.template ? (
                <>
                  <p className="font-semibold">{loc(d.template.name, i18n.language)}</p>
                  <p className="text-xs text-slate-400">{t('plan.focus', { muscles: d.muscles.map((m) => t(`training.muscles.${m}`, { defaultValue: m })).join(', ') })}</p>
                </>
              ) : (
                <>
                  <p className="font-semibold"><Glyph e="😴" /> {t('plan.rest')}</p>
                  <p className="text-xs text-slate-400">{t(`plan.reason.${d.reason}`)}</p>
                </>
              )}
            </div>
            {d.template && d.offset === 0 && <button type="button" className="system-button px-3 py-1 text-sm" onClick={() => start(d.template!)}>{t('plan.start')}</button>}
          </li>
        ))}
      </ul>
      {plan?.some((d) => d.reason === 'noTemplates') && (
        <p className="text-sm text-amber-200">{t('plan.reason.noTemplates')} <Link className="underline" to="/train">{t('nav.train')}</Link></p>
      )}
    </div>
  )
}
