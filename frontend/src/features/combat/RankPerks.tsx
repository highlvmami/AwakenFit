import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { RankBadge } from './components'
import { boostRemaining, perkLines, rankColor } from './logic'
import type { RankPerk, RankPerksInfo } from './types'

const SUFFIX: Record<string, string> = { entries: '' }

function Lines({ p }: { p: RankPerk }) {
  const { t } = useTranslation()
  const rows = perkLines(p)
  if (rows.length === 0) return <span className="text-slate-500">—</span>
  return (
    <ul className="flex flex-wrap gap-x-3 gap-y-0.5">
      {rows.map((r) => (
        <li key={r.key}><span className="text-slate-400">{t(`combat.perks.${r.key}`)}</span> <span className="font-semibold text-emerald-300">+{r.value}{SUFFIX[r.key] ?? '%'}</span></li>
      ))}
    </ul>
  )
}

/** Permanent bonuses of the hunter's rank, the running exam boost and what the next rank adds. */
export function RankPerksCard({ rank, perks, boostHours }: { rank: string; perks: RankPerksInfo; boostHours?: number }) {
  const { t } = useTranslation()
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    if (!perks.boostEndsAt) return
    const id = window.setInterval(() => setNow(Date.now()), 30000)
    return () => window.clearInterval(id)
  }, [perks.boostEndsAt])
  const left = boostRemaining(perks.boostEndsAt, now)
  const kindName = (k: string) => t(k === 'gold' ? 'combat.perks.boostGold' : 'combat.perks.boostXp')
  return (
    <section className="system-card space-y-3" aria-label={t('combat.perks.title')} style={{ borderColor: `${rankColor(rank)}77` }}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('combat.perks.title')}</h2>
      {left && perks.boostKind && (
        <p className="rounded border border-amber-400/60 bg-amber-400/10 p-2 text-sm text-amber-100" role="status">
          {t('combat.perks.boostLeft', { factor: perks.boostFactor, kind: kindName(perks.boostKind), left })}
        </p>
      )}
      <div className="flex flex-wrap items-center gap-3 text-sm">
        <RankBadge rank={rank} />
        <div className="min-w-0 flex-1">
          <p className="text-xs text-slate-400">{t('combat.perks.current')}</p>
          {rank === 'E' ? <p className="text-slate-300">{t('combat.perks.none')}</p> : <Lines p={perks.current} />}
        </div>
      </div>
      {perks.next && (
        <div className="flex flex-wrap items-center gap-3 rounded bg-slate-900/60 p-2 text-sm">
          <RankBadge rank={perks.next.rank} size="sm" />
          <div className="min-w-0 flex-1 space-y-1">
            <p className="text-xs text-slate-400">{t('combat.perks.next', { rank: perks.next.rank })}</p>
            <Lines p={perks.next} />
            <p className="text-xs text-slate-300">{t('combat.perks.boostInfo', { factor: perks.boostFactor, hours: boostHours ?? 24, kind: kindName(perks.next.boostKind) })}</p>
          </div>
        </div>
      )}
      <details className="text-xs">
        <summary className="cursor-pointer text-sky-300">{t('combat.perks.all')}</summary>
        <ul className="mt-2 space-y-1">
          {perks.all.map((p) => (
            <li key={p.rank} className={`flex items-center gap-2 rounded p-1 ${p.rank === rank ? 'bg-sky-400/10' : ''}`}>
              <RankBadge rank={p.rank} size="sm" /><Lines p={p} />
            </li>
          ))}
        </ul>
      </details>
    </section>
  )
}
