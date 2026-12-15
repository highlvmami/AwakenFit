import type { MetricFilter, QuestMetric, Reward } from '../quests/types'
import type { Localized } from '../training/types'

/** Mirrors AwakenFit.Domain.Combat / Application.Combat (stage 8). */
export const RANKS = ['E', 'D', 'C', 'B', 'A', 'S'] as const
export type Rank = (typeof RANKS)[number]
export const SKILL_KINDS = ['Active', 'Passive'] as const
export const SKILL_EFFECTS = ['Damage', 'Heal', 'Drain'] as const
export const TITLE_UNLOCKS = ['Achievement', 'Rank', 'Level', 'Boss', 'Codex'] as const
export type SkillKind = (typeof SKILL_KINDS)[number]
export type SkillEffect = (typeof SKILL_EFFECTS)[number]
export type TitleUnlock = (typeof TITLE_UNLOCKS)[number]
export type CombatAction = 'Attack' | 'Skill' | 'Heal' | 'Potion' | 'Miss' | 'Defeat' | 'Wave' | 'Enrage' | 'Regen'

export interface Unit {
  id: string; key: string; name: Localized; icon: string; rank: string | null; maxHp: number; maxMp: number; damage: number; defense: number
  hitRate: number; dodgeRate: number; critChance: number; attackSpeed: number; boss: boolean
}

export interface CombatEvent {
  turn: number; wave: number; action: CombatAction; actor: string; target: string; amount: number; crit: boolean; skill: string | null
  heroHp: number; heroMp: number; targetHp: number
}

export interface Battle {
  id: string; kind: 'gate' | 'boss' | 'exam'; sourceKey: string; name: Localized; icon: string; won: boolean; turns: number; createdAt: string
  hero: Unit; waves: Unit[][]; log: CombatEvent[]; hpPotionsUsed: number; mpPotionsUsed: number; reward: Reward | null; rankUp: string | null
  skills: Record<string, { name: Localized; icon: string }>
}

export interface BattleSummary { id: string; kind: string; sourceKey: string; name: Localized; icon: string; won: boolean; turns: number; createdAt: string; rewarded: boolean }

export interface Requirement { metric: QuestMetric; filter: MetricFilter; target: number; days: number; progress: number; met: boolean }

export interface Gate {
  key: string; name: Localized; description: Localized; icon: string; rank: string; minLevel: number; requirement: Requirement; waves: Unit[][]
  reward: Reward; dailyClears: number; clearsToday: number; attemptsToday: number; maxAttempts: number; blocked: string | null; winChance: number
  rankEntriesLeft: number; rankEntriesMax: number
}

export interface Boss {
  key: string; name: Localized; description: Localized; icon: string; rank: string; minLevel: number; unit: Unit; minions: Unit[]; reward: Reward
  week: string; weekEnds: string; attemptsToday: number; attemptsPerDay: number; wonThisWeek: boolean; workoutThisWeek: boolean
  blocked: string | null; winChance: number
}

export interface Exam {
  rank: string; minLevel: number; requirement: Requirement; boss: Unit; reward: Reward; attemptsToday: number; attemptsPerDay: number
  blocked: string | null; winChance: number
}

export interface CombatSkill { key: string; name: Localized; icon: string; effect: SkillEffect; level: number; mpCost: number; amount: number; cooldown: number }

export interface Hero {
  unit: Unit; hpRegen: number; mpRegen: number; skills: CombatSkill[]; hpPotions: number; hpPotionAmount: number; mpPotions: number
  mpPotionAmount: number; maxPotions: number
}

export interface CombatEventInfo {
  id: string; key: string; name: Localized; description: Localized; icon: string; startsAt: string; endsAt: string; xpMultiplier: number
  requirement: Requirement; reward: Reward; status: 'upcoming' | 'active' | 'completed' | 'missed'; seen: boolean
}

export interface CombatOverview {
  rank: string; nextRank: string | null; level: number; classKey: string | null; className: Localized | null; classIcon: string | null
  classColor: string | null; canAwaken: boolean; awakeningLevel: number; title: string | null; titleName: Localized | null; titleIcon: string | null
  skillPoints: number; bossWins: number; hero: Hero; gates: Gate[]; boss: Boss | null; exam: Exam | null; event: CombatEventInfo | null
  recent: BattleSummary[]
  perks?: RankPerksInfo | null
}

export interface RankPerk {
  rank: string; xpPct: number; goldPct: number; luckPct: number; damagePct: number; hpPct: number; extraEntries: number
  boostKind: 'xp' | 'gold'; chest: string; bonus: Reward
}
export interface RankPerksInfo {
  current: RankPerk; next: RankPerk | null; all: RankPerk[]; boostKind: 'xp' | 'gold' | null; boostEndsAt: string | null; boostFactor: number
}

export interface ClassInfo {
  key: string; name: Localized; description: Localized; icon: string; color: string; primary: string[]; stats: Record<string, number>
  bonuses: Record<string, number>; score: number; recommended: boolean
}
export interface Classes { current: string | null; canChoose: boolean; awakeningLevel: number; level: number; changeCost: number; diamonds: number; classes: ClassInfo[] }

export interface Skill {
  key: string; name: Localized; description: Localized; icon: string; class: string | null; kind: SkillKind; tier: number; requires: string | null
  maxLevel: number; minLevel: number; effect: SkillEffect; mpCost: number; cooldown: number; level: number; amount: number; nextAmount: number
  stats: Record<string, number>; bonuses: Record<string, number>; blocked: string | null; equipped: boolean
}
export interface SkillTree {
  classKey: string | null; earned: number; spent: number; free: number; sources: { level: number; rank: number; boss: number }
  maxEquipped: number; equipped: string[]; skills: Skill[]
}

export interface Title {
  key: string; name: Localized; description: Localized; icon: string; unlock: TitleUnlock; value: string; tier: string | null
  stats: Record<string, number>; bonuses: Record<string, number>; unlocked: boolean; active: boolean
}
export interface Titles { active: string | null; titles: Title[] }

export interface CodexEntry { key: string; name: Localized; icon: string; grade: string | null; found: boolean; foundAt: string | null }
export interface CodexCategory { kind: 'monster' | 'item' | 'gate' | 'boss'; found: number; total: number; percent: number; milestones: number[]; reached: number[]; entries: CodexEntry[] }
export interface Codex { categories: CodexCategory[]; milestoneReward: Reward }

// ------------------------------------------------------------------------------------------------ admin

export interface CombatRules { maxTurns: number; minHit: number; maxHit: number; defenseFactor: number; rollMin: number; rollMax: number; potionBelow: number }
export interface RankExam { rank: string; minLevel: number; requirement: { metric: QuestMetric; filter: MetricFilter; target: number; days: number }; boss: string; reward: Reward }
export interface CombatBalance {
  rules: CombatRules; maxPotionsPerBattle: number; bossAttemptsPerDay: number; bossNeedsWorkoutThisWeek: boolean; examAttemptsPerDay: number
  gateExtraAttempts: number; awakeningLevel: number; classChangeDiamonds: number; levelsPerSkillPoint: number; skillPointsPerRank: number
  skillPointsPerBossWin: number; maxEquippedSkills: number; eventChancePerDay: number; eventFromHour: number; eventUntilHour: number
  codexMilestones: number[]; codexReward: Reward; exams: RankExam[]
  rankPerks: RankPerk[]; rankBoostHours: number; rankBoostFactor: number
}
export interface CombatDashboard {
  fights: number; wins: number; sources: { kind: string; key: string; fights: number; wins: number; winRate: number }[]
  ranks: Record<string, number>; classes: Record<string, number>; events: number; eventsCompleted: number
}
export interface AdminCombat {
  userId: string; rank: string; classKey: string | null; title: string | null; skills: Record<string, number>; equipped: string[]; skillPoints: number
  wins: number; losses: number; codexFound: number; battles: BattleSummary[]
}
export interface AdminCombatUpdate { rank?: string | null; classKey?: string | null; clearClass?: boolean; title?: string | null; clearTitle?: boolean; resetSkills?: boolean; reason?: string }
export interface SimulateRequest { kind: string; key: string; userId?: string | null; level?: number; stat?: number; runs?: number; potions?: number }
export interface Simulation { winRate: number; runs: number; averageTurns: number; averageHpLeft: number; hero: Unit; waves: Unit[][] }
