import type { Earned } from '../quests/types'
export const STAT_CODES = ['STR', 'END', 'AGI', 'PRE', 'FLX', 'INT', 'WIL', 'CHA', 'LUK'] as const
export type StatCode = (typeof STAT_CODES)[number]

export interface Stat {
  code: StatCode; total: number; training: number; allocated: number; equipment: number; title: number; class: number; companion: number
  progressInto: number; costForNext: number
}
export interface DerivedPart { source: string; amount: number }
export interface DerivedValue { key: string; value: number; unit: string; cap: number | null; capped: boolean; parts: DerivedPart[] }
export interface StatEffect { key: string; delta: number }

export interface Progress {
  userId: string; level: number; totalXp: number; xpIntoLevel: number; xpForNext: number; isMaxLevel: boolean
  freePoints: number; pointsPerLevel: number; acknowledgedLevel: number; xpToday: number; dailyXpCap: number
  heldXp: number; heldWorkouts: number; stats: Stat[]; statsMonthAgo: Record<string, number>; derived: DerivedValue[]
  pointEffects: Record<string, StatEffect[]>; resetAt: string | null
  gold?: number; diamonds?: number; statMultiplier?: number
}

export interface RecordHit { kind: string; sourceId: string; type: string; value: number; previous: number }

export interface RewardSummary {
  counted: boolean; heldReason: string | null; points: number; xp: number; xpBeforeCap: number; fatigueMultiplier: number
  recoveryMultiplier: number; bonusXp: number; statProgress: Record<string, number>; records: RecordHit[]
  levelBefore: number; levelAfter: number; statGains: Record<string, number>; freePoints: number
  streakMultiplier?: number; effectMultiplier?: number; earned?: Earned[]
}

export interface StatSource { kind: string; sourceId: string | null; amount: number }
export interface StatDetail {
  stat: Stat; effectPerPoint: StatEffect[]; topSources: StatSource[]; history: { date: string; value: number }[]; totalProgress: number
}

export interface PersonalRecord { kind: string; sourceId: string; type: string; value: number; achievedAt: string; workoutId: string }

export interface BodyStatus {
  fatigue: Record<string, number>; weeklyLoad: Record<string, number>; weeklySets: Record<string, number>; halfLifeHours: number
}

export type ProfileVisibility = 'Public' | 'Friends' | 'Private'
export interface Profile {
  userId: string; userName: string; joinedAt: string; bio: string | null; favoriteSportIds: string[]; visibility: ProfileVisibility
  hasAvatar: boolean
  highlights: { totalWorkouts: number; totalMinutes: number; currentStreak: number; longestStreak: number; activeDays: number }
}

/** Admin: every balance section is a flat object of numbers. */
export type GameBalance = Record<string, Record<string, number>>
