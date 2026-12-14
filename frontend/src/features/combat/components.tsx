import { Glyph } from '../../system-ui/Glyph'
import { MonsterArt } from '../../design/MonsterArt'
import { RankEmblem } from '../../design/RankEmblem'
import { ShareCardButton } from '../social/ShareCard'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { playSound, setMusicMood } from '../../system-ui/sound'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { haptic } from '../progress/haptics'
import { useProgress } from '../progress/hooks'
import { rewardParts, progressText } from '../quests/logic'
import { useMetricLabel } from '../quests/QuestsPages'
import type { Reward } from '../quests/types'
import { loc } from '../training/types'
import { buildFrames, CHANCE_COLORS, chanceTone, describe, percent, stepDelay } from './logic'
import { BattleArena } from './BattleArena'
import type { Battle, Requirement, Unit } from './types'

export function RankBadge({ rank, size = 'md' }: { rank: string; size?: 'sm' | 'md' | 'lg' }) {
  return <RankEmblem rank={rank} size={size === 'lg' ? 72 : size === 'sm' ? 28 : 44} className="inline-block shrink-0 align-middle" />
}

export function Bar({ value, max, color, label, thin }: { value: number; max: number; color: string; label?: string; thin?: boolean }) {
  return (
    <div className="w-full">
      {label && <div className="flex justify-between text-[10px] text-slate-300 tabular-nums"><span>{label}</span><span>{Math.round(value)}/{Math.round(max)}</span></div>}
      <div className={`overflow-hidden rounded bg-slate-800 ${thin ? 'h-1.5' : 'h-2.5'}`} role="meter" aria-valuenow={Math.round(value)} aria-valuemin={0} aria-valuemax={Math.round(max)} aria-label={label}>
        <div className={`h-full transition-[width] duration-300 ${color}`} style={{ width: `${percent(value, max)}%` }} />
      </div>
    </div>
  )
}

export function Chance({ value }: { value: number }) {
  const { t } = useTranslation()
  return <span className={`text-xs font-semibold ${CHANCE_COLORS[chanceTone(value)]}`}>{t('combat.chance', { value: Math.round(value) })}</span>
}

export function RewardLine({ reward }: { reward: Reward | null | undefined }) {
  const { t } = useTranslation()
  const parts = rewardParts(reward, t('progress.xp'), t('progress.pointsShort'), t('quests.gold'), t('quests.diamonds'))
  const items = Object.entries(reward?.items ?? {})
  if (parts.length === 0 && items.length === 0) return null
  return (
    <p className="text-xs text-amber-200"><Glyph e="🎁" /> {[...parts, ...items.map(([k, n]) => `${t(`combat.items.${k}`, { defaultValue: k })} ×${n}`)].join(' · ')}</p>
  )
}

export function RequirementLine({ req }: { req: Requirement }) {
  const { t } = useTranslation()
  const label = useMetricLabel()
  return (
    <p className={`text-xs ${req.met ? 'text-emerald-300' : 'text-slate-300'}`}>
      <Glyph e={req.met ? '✓' : '🏋'} /> {label(req.metric, req.filter)}: {progressText(req.progress, req.target)}
      {req.days > 1 && <span className="text-slate-400"> · {t('combat.lastDays', { n: req.days })}</span>}
    </p>
  )
}

export function UnitChip({ unit, hp, defeated, enraged, active }: { unit: Unit; hp?: number; defeated?: boolean; enraged?: boolean; active?: boolean }) {
  const { i18n } = useTranslation()
  return (
    <div className={`flex min-w-24 flex-1 flex-col items-center gap-1 rounded border p-2 transition ${defeated ? 'opacity-30 grayscale' : ''} ${active ? 'combat-hit border-red-400' : unit.boss ? 'border-amber-400/70' : 'border-slate-700'} ${enraged ? 'combat-enraged' : ''}`}>
      <span aria-hidden><MonsterArt monsterKey={unit.key} rank={unit.rank} boss={unit.boss} size={unit.boss ? 84 : 64} /></span>
      <span className="text-center text-[11px] leading-tight text-slate-100">{loc(unit.name, i18n.language)}</span>
      <Bar value={hp ?? unit.maxHp} max={unit.maxHp} color={enraged ? 'bg-orange-500' : 'bg-red-500'} thin />
    </div>
  )
}

/** Playback speeds and the player level that unlocks each. */
const SPEED_UNLOCKS: ReadonlyArray<readonly [number, number]> = [[1, 1], [2, 5], [4, 20]]

/** Spec §7 — the replay of a server-computed battle, line by line, with skip and speed controls. */
export function BattlePlayer({ battle, onClose }: { battle: Battle; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  const frames = useMemo(() => buildFrames(battle), [battle])
  const [at, setAt] = useState(0)
  const [speed, setSpeed] = useState(1)
  const [ready, setReady] = useState(false)
  const level = useProgress().data?.level ?? 1
  const done = at >= frames.length - 1
  const frame = frames[at]
  const logRef = useRef<HTMLOListElement>(null)

  useEffect(() => {
    if (done) {
      playSound(battle.won ? 'victory' : 'defeat')
      void haptic(battle.won ? 'quest' : 'tap')
      return
    }
    const next = frames[at + 1]?.event ?? null
    // Dungeons: stop before the boss wave until the hunter says they are ready.
    if (battle.kind === 'gate' && !ready && next?.action === 'Wave' && next.wave === battle.waves.length && battle.waves.length >= 3 && battle.waves[battle.waves.length - 1].some((u) => u.boss)) return
    const id = window.setTimeout(() => {
      setAt((x) => x + 1)
      if (next?.action === 'Attack') playSound(next.crit ? 'hit' : 'slash')
      else if (next?.action === 'Skill') playSound(next.crit ? 'hit' : 'magic')
      else if (next?.action === 'Wave') playSound('gate')
    }, stepDelay(next, speed))
    return () => window.clearTimeout(id)
  }, [at, done, frames, speed, battle.won, ready, battle.kind, battle.waves])

  useEffect(() => { setMusicMood('battle'); return () => setMusicMood('calm') }, [])

  useEffect(() => { logRef.current?.scrollTo({ top: logRef.current.scrollHeight }) }, [at])

  const nextEv = frames[at + 1]?.event ?? null
  const bossGate = battle.kind === 'gate' && battle.waves.length >= 3 && (battle.waves[battle.waves.length - 1] ?? []).some((u) => u.boss)
  const waitingBoss = bossGate && !ready && !done && nextEv?.action === 'Wave' && nextEv.wave === battle.waves.length
  const wave = battle.waves[Math.max(0, frame.wave - 1)] ?? []
  const lines = battle.log.slice(0, at).filter((e) => e.action !== 'Regen')
  const isLoot = (e: (typeof lines)[number]) => e.action === 'Wave' || e.action === 'Defeat'
  const loot = lines.filter(isLoot)
  const damage = lines.filter((e) => !isLoot(e))
  const last = frame.event
  const struck = last && last.actor === 'hero' ? last.target : null
  const heroHit = last && last.target === 'hero' && last.action === 'Attack'

  return (
    <SystemWindow modal title={`${loc(battle.name, i18n.language)}`} onClose={onClose} className="max-w-2xl!"
      actions={
        <div className="flex w-full flex-wrap items-center justify-between gap-2">
          <div className="flex gap-1" role="group" aria-label={t('combat.speed')}>
            {SPEED_UNLOCKS.map(([s, need]) => (
              <button key={s} type="button" disabled={level < need} title={level < need ? t('combat.speedLocked', { level: need }) : undefined}
                className={`px-2 py-1 text-xs ${speed === s ? 'system-button' : 'system-button-ghost'}`} onClick={() => setSpeed(s)}>
                ×{s}{level < need && <span className="ml-1 text-[10px] text-slate-500">Lv{need}</span>}
              </button>
            ))}
          </div>
          <div className="flex gap-2">
            {!done && <button type="button" className="system-button-ghost" onClick={() => { setReady(true); setAt(frames.length - 1) }}>{t('combat.skip')}</button>}
            <button type="button" className="system-button" onClick={onClose}>{t('common.close')}</button>
          </div>
        </div>
      }>
      <div className="space-y-3">
        <p className="text-center text-xs tracking-widest text-sky-300 uppercase">{t('combat.waveOf', { wave: frame.wave, total: battle.waves.length })}</p>
        <BattleArena units={wave} defeated={frame.defeated} enraged={frame.enraged} event={frame.event} tick={frame.index} />
        <div className="flex flex-wrap justify-center gap-2">
          {wave.map((u) => <UnitChip key={u.id} unit={u} hp={frame.hp[u.id]} defeated={frame.defeated.includes(u.id)} enraged={frame.enraged.includes(u.id)} active={struck === u.id} />)}
        </div>
        <div className={`system-card space-y-1 ${heroHit ? 'combat-hit' : ''}`}>
          <div className="flex items-center gap-2">
            <span className="text-2xl" aria-hidden><Glyph e="🗡" /></span>
            <span className="font-semibold text-sky-100">{t('combat.you')}</span>
            {battle.hero.rank && <RankBadge rank={battle.hero.rank} size="sm" />}
          </div>
          <Bar value={frame.heroHp} max={battle.hero.maxHp} color="bg-emerald-500" label={t('combat.hp')} />
          {battle.hero.maxMp > 0 && <Bar value={frame.heroMp} max={battle.hero.maxMp} color="bg-sky-500" label={t('combat.mp')} thin />}
        </div>
        {waitingBoss && (
          <div className="rounded border-2 border-amber-400 bg-amber-400/10 p-3 text-center" role="alert">
            <p className="text-lg font-black tracking-widest text-amber-200 uppercase">{t('combat.ready')}</p>
            <p className="text-xs text-slate-300">{t('combat.readyText')}</p>
            <button type="button" className="system-button mt-2" onClick={() => setReady(true)}>{t('combat.readyGo')}</button>
          </div>
        )}
        <div className="grid grid-cols-2 gap-2">
          <div>
            <h3 className="mb-1 text-[10px] tracking-widest text-amber-300 uppercase">{t('combat.logLoot')}</h3>
            <ol className="h-36 space-y-0.5 overflow-y-auto rounded border border-slate-800 bg-slate-950/60 p-2 font-mono text-[11px]">
              {loot.map((e, i) => (
                <li key={i} className={e.action === 'Wave' ? 'text-sky-300' : 'text-emerald-300'}>{describe(e, battle, i18n.language, (k, o) => t(k, o ?? {}))}</li>
              ))}
              {done && battle.won && battle.reward && <li className="text-amber-200"><RewardLine reward={battle.reward} /></li>}
            </ol>
          </div>
          <div>
            <h3 className="mb-1 text-[10px] tracking-widest text-red-300 uppercase">{t('combat.logDamage')}</h3>
            <ol ref={logRef} className="h-36 space-y-0.5 overflow-y-auto rounded border border-slate-800 bg-slate-950/60 p-2 font-mono text-[11px]" aria-live="polite">
              {damage.map((e, i) => (
                <li key={i} className={e.crit ? 'text-amber-300' : e.action === 'Enrage' ? 'text-orange-400' : e.target === 'hero' ? 'text-red-300' : 'text-slate-300'}>
                  {describe(e, battle, i18n.language, (k, o) => t(k, o ?? {}))}
                </li>
              ))}
            </ol>
          </div>
        </div>
        {done && (
          <div className={`rounded border-2 p-3 text-center ${battle.won ? 'border-emerald-400 bg-emerald-500/10' : 'border-red-500 bg-red-500/10'}`} role="status">
            <p className={`text-2xl font-black tracking-widest ${battle.won ? 'text-emerald-300' : 'text-red-300'}`}>{battle.won ? t('combat.victory') : t('combat.defeat')}</p>
            <p className="text-xs text-slate-300">{t('combat.turns', { n: battle.turns })}{battle.hpPotionsUsed + battle.mpPotionsUsed > 0 && ` · ${t('combat.potions')} ${battle.hpPotionsUsed + battle.mpPotionsUsed}`}</p>
            {battle.rankUp && <p className="mt-2 flex items-center gap-2 text-lg font-bold text-amber-200">{t('combat.rankUp', { rank: battle.rankUp })} <ShareCardButton kind="rank" className="system-button-ghost px-2 py-0.5 text-xs" /></p>}
            {battle.won && battle.reward && (
              <div className="mt-2 rounded border border-amber-400/60 bg-amber-400/5 p-2">
                {battle.kind === 'gate' && <p className="mb-1 text-[10px] tracking-widest text-amber-300 uppercase">{t('combat.chest')}</p>}
                <RewardLine reward={battle.reward} />
              </div>
            )}
            {battle.won && !battle.reward && <p className="mt-1 text-xs text-slate-400">{t('combat.noReward')}</p>}
            {!battle.won && <p className="mt-1 text-xs text-slate-300">{t('combat.defeatHint')}</p>}
          </div>
        )}
      </div>
    </SystemWindow>
  )
}
