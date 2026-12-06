import type { Reward } from '../quests/types'

/** "300 🪙 · 10 💎 · +6 CHA" */
export function RewardLine({ reward }: { reward: Reward }) {
  const parts: string[] = []
  if (reward.xp) parts.push(`${reward.xp} XP`)
  if (reward.gold) parts.push(`${reward.gold} 🪙`)
  if (reward.diamonds) parts.push(`${reward.diamonds} 💎`)
  for (const [k, v] of Object.entries(reward.stats ?? {})) if (v) parts.push(`+${v} ${k}`)
  return <span className="text-amber-200">{parts.join(' · ') || '—'}</span>
}
