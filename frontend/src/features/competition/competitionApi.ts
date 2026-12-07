import { api } from '../../lib/api'
import type { Battle } from '../combat/types'
import type { Reward } from '../quests/types'
import type { Message, UserCard } from '../social/types'
import type { Localized } from '../training/types'

// ------------------------------------------------------------------------------------------------ guilds (D2, L4, D5)

export type GuildRole = 'Member' | 'Officer' | 'Leader'
export type GuildJoinPolicy = 'Open' | 'Request'
export type BossFightStatus = 'Active' | 'Defeated' | 'Expired'

export interface GuildSummary {
  id: string; name: string; tag: string; icon: string; description: string | null; joinPolicy: GuildJoinPolicy; minLevel: number; level: number
  totalXp: number; members: number; memberLimit: number; leaderName: string | null
}
export interface GuildMember { user: UserCard; role: GuildRole; joinedAt: string; contributedXp: number; weekXp: number }
export interface GuildRequest { id: string; user: UserCard; createdAt: string }
export interface GuildQuest {
  key: string; name: Localized; icon: string; metric: 'Workouts' | 'Minutes' | 'Xp' | 'DistanceKm'; target: number; progress: number; completed: boolean
  reward: Reward; contributed: boolean; rewarded: boolean
}
export interface RaidContributor { user: UserCard; damage: number; workouts: number }
export interface GuildRaid {
  id: string; bossKey: string; name: Localized; icon: string; maxHp: number; hp: number; damage: number; startsAt: string; endsAt: string
  status: BossFightStatus; reward: Reward; contributors: RaidContributor[]; myDamage: number
}
export interface RaidBossOption { key: string; name: Localized; icon: string; minGuildLevel: number; hp: number; durationHours: number; reward: Reward; unlocked: boolean }
export interface GuildDetail {
  guild: GuildSummary; xpIntoLevel: number; xpForNext: number; myRole: GuildRole | null; members: GuildMember[]; requests: GuildRequest[]
  quests: GuildQuest[]; week: string; raid: GuildRaid | null; pastRaids: GuildRaid[]; raidBosses: RaidBossOption[]; nextRaidAt: string | null
  conversationId: string | null; requestPending: boolean; createdAt: string
}
export interface MyGuild {
  guild: GuildDetail | null; minLevelToCreate: number; createCostGold: number; myLevel: number; myGold: number; pendingRequestGuildIds: string[]
  canJoinAt: string | null
}
export interface SaveGuild { name: string; tag: string; description: string | null; icon: string | null; joinPolicy: GuildJoinPolicy; minLevel: number }
export interface GuildChat {
  conversationId: string; pinned: Message | null; items: Message[]; hasMore: boolean; names: Record<string, string>; canPin: boolean; maxLength: number
}

// ------------------------------------------------------------------------------------------------ leaderboards and leagues (D3, L6)

export type BoardCategory = 'Xp' | 'DistanceKm' | 'PushUps' | 'Pvp'
export type BoardPeriod = 'Week' | 'Month' | 'AllTime'
export type BoardScope = 'Global' | 'Friends' | 'Guild' | 'School' | 'City'
export interface BoardRow { rank: number; user: UserCard; value: number; tierKey: string | null }
export interface Leaderboard {
  category: BoardCategory; period: BoardPeriod; scope: BoardScope; leagueId: string | null; leagueName: string | null; from: string | null; to: string | null
  rows: BoardRow[]; me: BoardRow | null; participants: number
}
export interface League { id: string; kind: 'School' | 'City'; name: string; cityId: string | null; isActive: boolean }
export interface Affiliation { school: League | null; city: League | null }
export interface LeagueOptions { schools: League[]; cities: League[]; mine: Affiliation }

// ------------------------------------------------------------------------------------------------ PvP (D4)

export interface PvpTier { key: string; name: Localized; icon: string; minRating: number }
export interface PvpProfile {
  rating: number; peakRating: number; wins: number; losses: number; draws: number; tier: PvpTier; nextTier: PvpTier | null; attacksLeft: number
  rewardedWinsLeft: number; minLevel: number; eligible: boolean; ladderRank: number | null
}
export interface PvpOpponent { user: UserCard; rating: number; tier: PvpTier; attackedToday: boolean }
export interface PvpMatch {
  id: string; battleId: string; attacking: boolean; opponent: UserCard; result: 'Win' | 'Loss' | 'Draw'; delta: number; ratingAfter: number; rewarded: boolean; at: string
}
export interface PvpOverview { me: PvpProfile; suggestions: PvpOpponent[]; history: PvpMatch[]; tiers: PvpTier[]; winReward: Reward }
export interface DuelResult { battle: Battle; match: PvpMatch; me: PvpProfile }

// ------------------------------------------------------------------------------------------------ challenges (D7), world boss (J7), tags

export type ChallengeMetric = 'Xp' | 'Workouts' | 'Minutes' | 'DistanceKm' | 'ExerciseReps'
export type ChallengeStatus = 'Pending' | 'Active' | 'Declined' | 'Cancelled' | 'Expired' | 'Completed'
export interface Challenge {
  id: string; challenger: UserCard; opponent: UserCard; metric: ChallengeMetric; exerciseId: string | null; exerciseName: Localized | null
  durationDays: number; message: string | null; status: ChallengeStatus; createdAt: string; startsAt: string | null; endsAt: string | null
  myScore: number; theirScore: number; winnerId: string | null; sentByMe: boolean
}
export interface Challenges {
  incoming: Challenge[]; outgoing: Challenge[]; active: Challenge[]; finished: Challenge[]; durations: number[]; winReward: Reward; tieReward: Reward
  maxActive: number
}
export interface CreateChallenge { userName: string; metric: ChallengeMetric; exerciseId: string | null; durationDays: number; message: string | null }

export interface WorldBoss {
  id: string; name: Localized; description: Localized; icon: string; maxHp: number; hp: number; damage: number; startsAt: string; endsAt: string
  status: BossFightStatus; participants: number; myDamage: number; myRank: number | null; top: RaidContributor[]; participationReward: Reward
  topReward: Reward; victoryReward: Reward; topCount: number
}

export type TagStatus = 'Pending' | 'Accepted' | 'Declined' | 'Expired'
export interface WorkoutTags { workoutId: string; canTag: boolean; tags: { user: UserCard; status: TagStatus }[]; maxTags: number; teamReward: Reward }
export interface IncomingTag {
  id: string; owner: UserCard; workoutId: string; sportId: string; startedAt: string; durationSeconds: number; intensity: string | null
  photoId: string | null; status: TagStatus; createdAt: string
}

// ------------------------------------------------------------------------------------------------ admin

export interface CompetitionDashboard {
  guilds: number; guildMembers: number; activeRaids: number; raidsWon: number; pvpPlayers: number; pvpMatchesToday: number; activeChallenges: number
  pendingTags: number; partnerBonusesWeek: number; worldBoss: WorldBoss | null
}
export interface AdminGuild { guild: GuildSummary; createdAt: string; raidRunning: boolean }
export interface AdminPvp { userId: string; userName: string; rating: number; wins: number; losses: number; draws: number; tier: string }
export interface CreateWorldBoss {
  name: Localized; description: Localized | null; icon: string | null; maxHp: number; startsAt: string | null; endsAt: string; damagePerXp: number | null
}

const g = '/api/guilds'
export const competitionApi = {
  myGuild: () => api<MyGuild>(`${g}/mine`),
  searchGuilds: (q: string) => api<GuildSummary[]>(`${g}?q=${encodeURIComponent(q)}`),
  guild: (id: string) => api<GuildDetail>(`${g}/${id}`),
  createGuild: (r: SaveGuild) => api<GuildDetail>(g, { method: 'POST', body: r }),
  updateGuild: (id: string, r: SaveGuild) => api<GuildDetail>(`${g}/${id}`, { method: 'PUT', body: r }),
  disband: (id: string) => api<MyGuild>(`${g}/${id}`, { method: 'DELETE' }),
  join: (id: string) => api<MyGuild>(`${g}/${id}/join`, { method: 'POST' }),
  cancelRequest: (id: string) => api<MyGuild>(`${g}/${id}/request`, { method: 'DELETE' }),
  decide: (id: string, requestId: string, accept: boolean) =>
    api<GuildDetail>(`${g}/${id}/requests/${requestId}/${accept ? 'accept' : 'decline'}`, { method: 'POST' }),
  leave: () => api<MyGuild>(`${g}/leave`, { method: 'POST' }),
  kick: (id: string, userId: string) => api<GuildDetail>(`${g}/${id}/members/${userId}`, { method: 'DELETE' }),
  setRole: (id: string, userId: string, role: GuildRole) => api<GuildDetail>(`${g}/${id}/members/${userId}/role`, { method: 'PUT', body: { role } }),
  startRaid: (id: string, bossKey: string) => api<GuildDetail>(`${g}/${id}/raids`, { method: 'POST', body: { bossKey } }),
  chat: (id: string, before?: string) => api<GuildChat>(`${g}/${id}/chat${before ? `?before=${encodeURIComponent(before)}` : ''}`),
  send: (id: string, text: string) => api<Message>(`${g}/${id}/chat`, { method: 'POST', body: { text } }),
  pin: (id: string, messageId: string | null) => api<GuildChat>(`${g}/${id}/chat/pin`, { method: 'PUT', body: { messageId } }),

  board: (q: { category: BoardCategory; period: BoardPeriod; scope: BoardScope; leagueId?: string | null }) =>
    api<Leaderboard>(`/api/leaderboards?category=${q.category}&period=${q.period}&scope=${q.scope}${q.leagueId ? `&leagueId=${q.leagueId}` : ''}`),
  guildBoard: () => api<{ rank: number; guild: GuildSummary }[]>('/api/leaderboards/guilds'),
  leagues: () => api<LeagueOptions>('/api/leagues'),
  setLeagues: (schoolId: string | null, cityId: string | null) => api<Affiliation>('/api/leagues/mine', { method: 'PUT', body: { schoolId, cityId } }),

  pvp: () => api<PvpOverview>('/api/pvp'),
  duel: (r: { userId?: string; userName?: string }) => api<DuelResult>('/api/pvp/duel', { method: 'POST', body: r }),

  challenges: () => api<Challenges>('/api/challenges'),
  createChallenge: (r: CreateChallenge) => api<Challenge>('/api/challenges', { method: 'POST', body: r }),
  acceptChallenge: (id: string) => api<Challenge>(`/api/challenges/${id}/accept`, { method: 'POST' }),
  declineChallenge: (id: string) => api<Challenges>(`/api/challenges/${id}/decline`, { method: 'POST' }),

  worldBoss: () => api<WorldBoss | null>('/api/world-boss'),

  workoutTags: (workoutId: string) => api<WorkoutTags>(`/api/workouts/${workoutId}/tags`),
  tag: (workoutId: string, userIds: string[]) => api<WorkoutTags>(`/api/workouts/${workoutId}/tags`, { method: 'POST', body: { userIds } }),
  incomingTags: () => api<IncomingTag[]>('/api/tags/incoming'),
  acceptTag: (id: string) => api<IncomingTag>(`/api/tags/${id}/accept`, { method: 'POST' }),
  declineTag: (id: string) => api<void>(`/api/tags/${id}/decline`, { method: 'POST' }),
}

const a = '/api/admin/competition'
export const adminCompetitionApi = {
  dashboard: () => api<CompetitionDashboard>(`${a}/dashboard`),
  settings: () => api<Record<string, unknown>>(`${a}/settings`),
  defaults: () => api<Record<string, unknown>>(`${a}/settings/defaults`),
  save: (s: Record<string, unknown>) => api<Record<string, unknown>>(`${a}/settings`, { method: 'PUT', body: s }),
  guilds: (q: string) => api<AdminGuild[]>(`${a}/guilds?q=${encodeURIComponent(q)}`),
  updateGuild: (id: string, r: { name: string; tag: string; description: string | null; icon: string | null }) =>
    api<AdminGuild>(`${a}/guilds/${id}`, { method: 'PUT', body: r }),
  disbandGuild: (id: string) => api<void>(`${a}/guilds/${id}`, { method: 'DELETE' }),
  leagues: () => api<League[]>(`${a}/leagues`),
  saveLeague: (id: string | null, r: { kind: 'School' | 'City'; name: string; cityId: string | null; isActive: boolean }) =>
    api<League>(id ? `${a}/leagues/${id}` : `${a}/leagues`, { method: id ? 'PUT' : 'POST', body: r }),
  worldBosses: () => api<WorldBoss[]>(`${a}/world-bosses`),
  createWorldBoss: (r: CreateWorldBoss) => api<WorldBoss>(`${a}/world-bosses`, { method: 'POST', body: r }),
  cancelWorldBoss: (id: string) => api<WorldBoss>(`${a}/world-bosses/${id}/cancel`, { method: 'POST' }),
  pvp: (userId: string) => api<AdminPvp>(`${a}/pvp/${userId}`),
  setPvp: (userId: string, rating: number) => api<AdminPvp>(`${a}/pvp/${userId}`, { method: 'PUT', body: { rating } }),
}
