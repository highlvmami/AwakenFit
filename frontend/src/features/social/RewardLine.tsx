import { useTranslation } from 'react-i18next'
import type { Reward } from '../quests/types'

/** "300 Gold · 10 Diamonds · +6 CHA" */
export function RewardLine({ reward }: { reward: Reward }) {
  const { t } = useTranslation()
  const parts: string[] = []
  if (reward.xp) parts.push(`${reward.xp} XP`)
  if (reward.gold) parts.push(`${reward.gold} ${t('quests.gold')}`)
  if (reward.diamonds) parts.push(`${reward.diamonds} ${t('quests.diamonds')}`)
  for (const [k, v] of Object.entries(reward.stats ?? {})) if (v) parts.push(`+${v} ${k}`)
  return <span className="text-amber-200">{parts.join(' · ') || '—'}</span>
}
