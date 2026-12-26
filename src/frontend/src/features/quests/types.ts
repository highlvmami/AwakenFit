import type { Localized } from '../training/types'

export const QUEST_METRICS = [
  'Workouts', 'Minutes', 'Reps', 'Sets', 'VolumeKg', 'DistanceKm', 'DistinctSports', 'Routines', 'Xp', 'DawnWorkouts', 'NightWorkouts',
  'Records', 'BestSetReps', 'BestDistanceKm', 'BestWeightKg', 'ActiveDays', 'CurrentStreak', 'LongestStreak', 'Level', 'PenaltiesCleared',
  'QuestsCompleted', 'CombosDone',
] as const
export type QuestMetric = (typeof QUEST_METRICS)[number]

/** Metrics a personal goal (F5) may use: things that add up over the goal's window. */
export const GOAL_METRICS: QuestMetric[] = ['Workouts', 'Minutes', 'Reps', 'Sets', 'VolumeKg', 'DistanceKm', 'ActiveDays', 'BestSetReps', 'BestDistanceKm', 'BestWeightKg']

export interface MetricFilter { sportId: string | null; exerciseId: string | null; muscle: string | null; category: string | null }
export interface Reward { xp: number; gold: number; diamonds: number; stats: Record<string, number>; bonusPoints: number; items?: Record<string, number> }

export type QuestStatus = 'Active' | 'Completed' | 'Failed'
export interface Quest {
  id: string; kind: 'Daily' | 'Weekly' | 'Penalty' | 'Goal'; name: Localized; description: Localized; icon: string; metric: QuestMetric
  filter: MetricFilter; target: number; progress: number; status: QuestStatus; reward: Reward; periodStart: string; periodEnd: string; goalId: string | null
}
export interface HiddenQuest { id: string; done: boolean; name: Localized | null; description: Localized | null; hint: Localized | null; icon: string; reward: Reward | null }
export interface DailyBonus { available: boolean; nextDay: number; claimedDay: number; calendar: Reward[]; lastClaim: string | null }
export interface Streak {
  current: number; longest: number; xpMultiplier: number; protectChance: number; trainedToday: boolean; restToday: boolean
  restDaysLeft: number; nextMilestone: number | null
}
export interface Effect { key: string; kind: 'Buff' | 'Debuff'; xpMultiplier: number; statMultiplier: number; damageMultiplier: number; expiresAt: string | null }
export interface FeatureLock { feature: string; name: Localized; minLevel: number; unlocked: boolean }
export interface Today {
  date: string; level: number; difficulty: number; gold: number; diamonds: number; message: Localized | null; bonus: DailyBonus; streak: Streak
  daily: Quest[]; weekly: Quest[]; penalty: Quest | null; goalQuests: Quest[]; hidden: HiddenQuest[]; effects: Effect[]; locks: FeatureLock[]
  sleepHours: number | null
}
export interface ClaimBonusResult { day: number; reward: Reward; today: Today }

export interface AchievementTier { tier: 'Bronze' | 'Silver' | 'Gold'; threshold: number; reward: Reward; unlocked: boolean; unlockedAt: string | null }
export interface Achievement {
  id: string; key: string; name: Localized; description: Localized; icon: string; category: string; metric: QuestMetric; filter: MetricFilter
  value: number; secret: boolean; tiers: AchievementTier[]
}
export interface ChainStep { name: Localized; metric: QuestMetric; filter: MetricFilter; target: number; value: number; reward: Reward; done: boolean }
export interface Chain {
  id: string; key: string; name: Localized; description: Localized; icon: string; minLevel: number; locked: boolean; currentStep: number; steps: ChainStep[]
}
export interface Goal {
  id: string; title: string; metric: QuestMetric; filter: MetricFilter; target: number; progress: number; startDay: string; deadline: string
  status: 'Active' | 'Completed' | 'Failed' | 'Cancelled'; completedAt: string | null
}
export interface CreateGoal { title: string; metric: QuestMetric; filter: Partial<MetricFilter> | null; target: number; deadline: string }

export interface WeekNumbers { workouts: number; minutes: number; volumeKg: number; distanceKm: number; xp: number; activeDays: number; questsCompleted: number }
export interface WeeklyReport {
  weekStart: string; weekEnd: string; this: WeekNumbers; previous: WeekNumbers; statGains: Record<string, number>; topMuscle: string | null
  sports: Record<string, number>; streakAtEnd: number; records: number
}
export interface CalendarDay { date: string; workouts: number; minutes: number; xp: number; level: number }
export interface ActivityCalendar { from: string; to: string; days: CalendarDay[]; restDays: string[] }

/** Shown after a workout save: quests, achievements, combos… earned by it. */
export interface Earned { kind: string; name: Localized; icon: string; detail: string | null; reward: Reward }

// Admin
export const CONTENT_TYPES = ['quest', 'achievement', 'chain', 'combo', 'message', 'lock', 'part', 'item', 'set', 'offer', 'monster', 'gate', 'boss', 'class', 'skill', 'title', 'event'] as const
export type ContentType = (typeof CONTENT_TYPES)[number]
export interface ContentItem { id: string; type: ContentType; key: string; spec: Record<string, unknown>; isActive: boolean; sortOrder: number; updatedAt: string }
export interface SaveContent { key: string; spec: Record<string, unknown>; isActive: boolean; sortOrder: number }
export interface AdminMotivation {
  userId: string; difficulty: number; rerolls: number; gold: number; diamonds: number; openQuests: Quest[]; goals: Goal[]; achievements: number
  streak: number; longestStreak: number
}
export type MotivationBalance = Record<string, unknown>
