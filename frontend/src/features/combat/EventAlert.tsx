import { Glyph } from '../../system-ui/Glyph'
import { useEffect } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { playSound } from '../../system-ui/sound'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { loc } from '../training/types'
import { combatApi } from './combatApi'
import { RequirementLine, RewardLine } from './components'
import { useCombatEvent, useCombatMutation } from './hooks'

/** J2 — a random event: a system window the first time it is seen, then a card on the home screen while it runs. */
export function EventAlert() {
  const { t, i18n } = useTranslation()
  const q = useCombatEvent()
  const seen = useCombatMutation(() => combatApi.eventSeen())
  const e = q.data
  const fresh = !!e && !e.seen && (e.status === 'active' || e.status === 'completed')
  useEffect(() => { if (fresh) playSound('warning') }, [fresh])
  if (!e || (e.status !== 'active' && e.status !== 'completed')) return null
  const ends = new Date(e.endsAt).toLocaleTimeString(i18n.language, { hour: '2-digit', minute: '2-digit' })

  return (
    <>
      <Link to="/combat" className={`system-card block space-y-1 border-red-500/70 hover:border-red-400 ${e.status === 'active' ? 'event-pulse' : ''}`}>
        <span className="block text-xs tracking-widest text-red-300 uppercase">{t('combat.event')} · {t(`combat.eventStatus.${e.status}`)}</span>
        <span className="block text-sm text-slate-100"><Glyph e={e.icon} /> {loc(e.name, i18n.language)}</span>
        {e.status === 'active' && <span className="block text-xs text-slate-300">{e.xpMultiplier > 1 && `XP ×${e.xpMultiplier} · `}{t('combat.eventEnds', { time: ends })}</span>}
      </Link>
      {fresh && (
        <SystemWindow modal variant="danger" title={`[${t('combat.system')}] ${loc(e.name, i18n.language)}`} onClose={() => seen.mutate(undefined)}
          actions={<button type="button" className="system-button" onClick={() => seen.mutate(undefined)}>{t('combat.accept')}</button>}>
          <div className="space-y-2 text-center">
            <p className="text-4xl" aria-hidden><Glyph e={e.icon} /></p>
            <p className="text-sm text-slate-100">{loc(e.description, i18n.language)}</p>
            <RequirementLine req={e.requirement} />
            {e.xpMultiplier > 1 && <p className="text-sm font-semibold text-amber-300">XP ×{e.xpMultiplier}</p>}
            <RewardLine reward={e.reward} />
            <p className="text-xs text-slate-400">{t('combat.eventEnds', { time: ends })}</p>
          </div>
        </SystemWindow>
      )}
    </>
  )
}
