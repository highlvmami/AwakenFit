import { Glyph } from '../../system-ui/Glyph'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useLocation, useNavigate } from 'react-router-dom'
import { notify } from '../../system-ui/notificationStore'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { useSports } from './catalog'
import { UndoToast } from './components'
import { draftFromWorkout, newDraft, useDraftStore } from './draft'
import { refreshPending, startSyncLoop } from './sync'
import { trainingApi } from './trainingApi'
import { loc, type Sport } from './types'

/** M5 — floating "+" button: one tap to the last sports, repeat last, or continue the draft. */
export function QuickAddFab() {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const location = useLocation()
  const [open, setOpen] = useState(false)
  const { draft, set } = useDraftStore()
  const sports = useSports()
  const quick = useQuery({ queryKey: ['quick-start'], queryFn: trainingApi.quickStart, enabled: open, retry: false })
  if (location.pathname.startsWith('/train/log') || location.pathname.startsWith('/admin')) return null
  const byId = new Map((sports.data ?? []).map((s) => [s.id, s]))
  const recent = (quick.data?.recentSportIds ?? []).map((id) => byId.get(id)).filter(Boolean) as Sport[]
  const go = () => { setOpen(false); navigate('/train/log') }
  const start = (s: Sport) => { if (draft && !window.confirm(t('training.replaceDraft'))) return; set(newDraft(s)); go() }
  const last = quick.data?.lastWorkout
  const lastSport = last ? byId.get(last.sportId) : undefined

  return (
    <>
      <button type="button" aria-label={t('training.quickAdd')} onClick={() => (draft ? navigate('/train/log') : setOpen(true))}
        className="fixed right-5 bottom-5 z-30 flex h-14 w-14 items-center justify-center rounded-full border-2 border-sky-300 bg-sky-500/30 text-3xl text-sky-50 shadow-[0_0_24px_color-mix(in_srgb,var(--glow)_67%,transparent)] backdrop-blur transition hover:scale-105">
        {draft ? '▶' : '+'}
      </button>
      {open && (
        <SystemWindow modal title={t('training.quickAdd')} onClose={() => setOpen(false)}
          actions={<button type="button" className="system-button-ghost" onClick={() => { setOpen(false); navigate('/train') }}>{t('training.allOptions')}</button>}>
          {last && lastSport && (
            <button type="button" className="system-button w-full" onClick={() => { set(draftFromWorkout(last, lastSport)); go() }}>
              ↻ {t('training.repeatLast')} · <Glyph e={lastSport.icon} /> {loc(lastSport.name, i18n.language)}
            </button>
          )}
          <div className="grid grid-cols-2 gap-2 pt-2">
            {(recent.length ? recent : (sports.data ?? []).slice(0, 6)).map((s) => (
              <button key={s.id} type="button" className="system-button-ghost" onClick={() => start(s)}><Glyph e={s.icon} /> {loc(s.name, i18n.language)}</button>
            ))}
          </div>
        </SystemWindow>
      )}
    </>
  )
}

/** Mounted once in the signed-in layout: background sync of offline workouts + undo toast. */
export function TrainingBackground() {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  useEffect(() => {
    void refreshPending()
    return startSyncLoop((count) => {
      notify({ title: t('training.syncedTitle'), message: t('training.syncedBody', { count }), variant: 'success' })
      void queryClient.invalidateQueries({ queryKey: ['workouts'] })
      // Synced workouts may have levelled the user up: the cinematic follows the refreshed progress.
      void queryClient.invalidateQueries({ queryKey: ['progress'] })
    })
  }, [t, queryClient])
  return <UndoToast />
}
