import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate } from 'react-router-dom'
import type { TFunction } from 'i18next'
import { notify } from '../../system-ui/notificationStore'
import { haptic } from './haptics'
import { playSound } from '../../system-ui/sound'
import { PROGRESS_KEY, useProgress, useCountUp } from './hooks'
import { progressApi } from './progressApi'
import type { RewardSummary } from './types'
import i18n from '../../i18n'
import { rewardParts } from '../quests/logic'
import type { Earned } from '../quests/types'
import { loc } from '../training/types'
import { ShareCardButton } from '../social/ShareCard'

/**
 * H3 — level-up cinematic: the screen darkens, a burst of light, "LEVEL UP", the new level counting up and the gained points.
 * Driven by the server (level > acknowledgedLevel), so it also plays after an offline workout syncs later.
 */
export function LevelUpCinematic() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const qc = useQueryClient()
  const { data } = useProgress()
  const [phase, setPhase] = useState<'idle' | 'play'>('idle')
  const pending = data && data.level > data.acknowledgedLevel ? data : null
  const shownLevel = useCountUp(phase === 'play' && pending ? pending.level : pending?.acknowledgedLevel ?? 1, 1400)

  const ack = useMutation({
    mutationFn: (level: number) => progressApi.acknowledgeLevel(level),
    onSuccess: (p) => qc.setQueryData(PROGRESS_KEY, p),
  })

  useEffect(() => {
    if (!pending) return
    void haptic('levelUp')
    playSound('levelUp')
    const id = window.setTimeout(() => setPhase('play'), 50)
    return () => window.clearTimeout(id)
  }, [pending?.level]) // eslint-disable-line react-hooks/exhaustive-deps

  if (!pending) return null
  const gained = (pending.level - pending.acknowledgedLevel) * pending.pointsPerLevel
  const close = (goProfile: boolean) => {
    ack.mutate(pending.level)
    setPhase('idle')
    if (goProfile) navigate('/profile')
  }

  return (
    <div className="fixed inset-0 z-[70] flex items-center justify-center bg-black/90 animate-levelup-dim" role="dialog" aria-modal="true" aria-labelledby="levelup-title">
      <div className="pointer-events-none absolute h-[140vmax] w-[140vmax] rounded-full bg-[radial-gradient(circle,#e0f2fe_0%,var(--glow)_12%,#0ea5e900_45%)] animate-levelup-burst" aria-hidden />
      <div className="relative flex flex-col items-center gap-3 px-6 text-center">
        <p className="text-sm tracking-[0.4em] text-sky-300 uppercase animate-levelup-text">[{t('progress.levelUp.system')}]</p>
        <h2 id="levelup-title" lang="en" className="text-5xl font-black tracking-[0.25em] text-white drop-shadow-[0_0_24px_var(--glow)] animate-levelup-text sm:text-7xl">LEVEL UP</h2>
        <p className="text-7xl font-black text-sky-200 drop-shadow-[0_0_18px_var(--glow)]" aria-live="polite">{Math.round(shownLevel)}</p>
        <div className="system-card mt-2 flex flex-col gap-1 text-sm animate-system-open">
          <p>{t('progress.levelUp.points', { count: gained })}</p>
          <p className="text-slate-400">{t('progress.levelUp.restored')}</p>
        </div>
        <div className="mt-3 flex gap-2">
          <button type="button" className="system-button" onClick={() => close(true)} autoFocus>{t('progress.levelUp.distribute')}</button>
          <ShareCardButton kind="level" className="system-button-ghost" onClick={() => close(false)} />
          <button type="button" className="system-button-ghost" onClick={() => close(false)}>{t('common.close')}</button>
        </div>
      </div>
    </div>
  )
}

/** System notifications for what a saved workout earned (XP, stat points, B5 records, B7 hold). */
export function announceReward(reward: RewardSummary | null | undefined, t: TFunction, name: (kind: string, id: string) => string) {
  if (!reward) return
  if (!reward.counted) {
    notify({ variant: 'warning', title: t('progress.reward.heldTitle'), message: t(`progress.reward.held.${reward.heldReason ?? 'pending-review'}`, { xp: reward.xp }), duration: 7000 })
    return
  }
  const gains = Object.entries(reward.statGains).map(([k, v]) => `${k} +${v}`).join(' · ')
  const capped = reward.xp < reward.xpBeforeCap
  notify({
    variant: 'success',
    title: t('progress.reward.title', { xp: reward.xp }),
    message: [gains, capped ? t('progress.reward.capped') : null, reward.fatigueMultiplier < 0.99 ? t('progress.reward.fatigue', { pct: Math.round((1 - reward.fatigueMultiplier) * 100) }) : null,
      reward.recoveryMultiplier > 1 ? t('progress.reward.recovery') : null].filter(Boolean).join('\n') || undefined,
    duration: 6000,
  })
  for (const r of reward.records) {
    void haptic('record')
    notify({ variant: 'success', title: t('progress.reward.recordTitle'), message: t('progress.reward.record', { name: name(r.kind, r.sourceId), type: t(`progress.records.types.${r.type}`) }), duration: 7000 }, 'record')
  }
  if (reward.records.length === 0) void haptic('quest')
  announceEarned(reward.earned, t)
}

/** A1/A10/H6/H8/J1 — one System window per quest, badge, chain step or combo the workout earned. */
export function announceEarned(earned: Earned[] | null | undefined, t: TFunction) {
  if (!earned?.length) return
  const lang = i18n.language
  earned.forEach((e, i) => {
    const parts = rewardParts(e.reward, t('progress.xp'), t('progress.pointsShort'), t('quests.gold'), t('quests.diamonds'))
    window.setTimeout(() => {
      void haptic(e.kind === 'achievement' ? 'chest' : 'quest')
      notify({
        variant: 'success',
        title: `${t(`quests.earned.${e.kind}`, { defaultValue: t('quests.earned.quest') })}`,
        message: [e.kind === 'streak' ? t('quests.earned.streakDays', { n: e.detail }) : loc(e.name, lang),
          e.kind === 'achievement' && e.detail ? t(`quests.tiers.${e.detail}`) : null, parts.join(' · ')].filter(Boolean).join('\n'),
        duration: 7000,
      }, 'quest')
    }, 600 * (i + 1))
  })
}
