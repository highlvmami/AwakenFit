import type { DerivedValue, ProfileVisibility, Stat } from '../progress/types'
import type { Reward } from '../quests/types'
import type { Localized } from '../training/types'

export type Relation = 'self' | 'none' | 'friend' | 'outgoing' | 'incoming' | 'blocked'
export type PresenceStatus = 'Offline' | 'Online' | 'Training'
export interface Presence { status: PresenceStatus; lastSeen: string | null }

export interface UserCard {
  id: string; userName: string; level: number; rank: string; classKey: string | null; titleKey: string | null; title: Localized | null
  hasAvatar: boolean; relation: Relation; presence: Presence | null
}
export interface FriendRequest { id: string; user: UserCard; createdAt: string }
export interface Friend { user: UserCard; since: string }
export interface Friends { friends: Friend[]; incoming: FriendRequest[]; outgoing: FriendRequest[]; blocked: UserCard[]; maxFriends: number }

export interface Highlights { totalWorkouts: number; totalMinutes: number; currentStreak: number; longestStreak: number; activeDays: number }
export interface PublicProfile {
  user: UserCard; visible: boolean; visibility: ProfileVisibility; bio: string | null; favoriteSportIds: string[]; joinedAt: string
  highlights: Highlights | null; stats: Stat[] | null; records: number; canMessage: boolean; friendRequestId: string | null
}
export interface CompareSide { user: UserCard; stats: Stat[]; derived: DerivedValue[]; highlights: Highlights }
export interface CompareRecord { kind: string; sourceId: string; type: string; mine: number | null; theirs: number | null }
export interface Compare { me: CompareSide; them: CompareSide; records: CompareRecord[] }

export interface InvitedUser { userName: string; level: number; rewarded: boolean; joinedAt: string }
export interface Invite {
  code: string; invited: InvitedUser[]; rewardLevel: number; inviterReward: Reward; inviteeReward: Reward; maxRewarded: number
  rewardedCount: number; invitedBy: string | null
}
export interface FeedSharing { workouts: boolean; levelUps: boolean; records: boolean; achievements: boolean; combat: boolean; photos: boolean }
export interface Privacy { visibility: ProfileVisibility; showOnline: boolean; sharing: FeedSharing }

export interface Message { id: string; conversationId: string; senderId: string; text: string | null; sentAt: string; removed: boolean }
export interface Conversation {
  id: string; other: UserCard; lastMessage: Message | null; unread: number; lastMessageAt: string; otherReadAt: string | null; canSend: boolean
}
export interface MessagePage { items: Message[]; hasMore: boolean; otherReadAt: string | null }
export interface ChatInfo { unread: number; maxLength: number; reportReasons: string[] }

export interface FeedItem {
  id: string; user: UserCard; kind: string; data: Record<string, string>; createdAt: string; reactions: Record<string, number>
  myReaction: string | null; photoId: string | null; photoShared: boolean; canSharePhoto: boolean
}
export interface FeedPage { items: FeedItem[]; hasMore: boolean; reactions: string[] }

// ---- admin ----
export type ReportStatus = 'Open' | 'Actioned' | 'Dismissed'
export interface Report {
  id: string; reason: string; note: string | null; status: ReportStatus; createdAt: string; conversationId: string; messageId: string
  reporterId: string; reporter: string; reportedUserId: string; reportedUser: string; reportsAgainstUser: number
  resolution: string | null; resolvedAt: string | null
}
export interface ModerationMessage { id: string; senderId: string; sender: string; text: string | null; sentAt: string; removed: boolean; reported: boolean }
export interface ModerationConversation { id: string; members: string[]; messages: ModerationMessage[]; hasMore: boolean }
export interface AdminConversationSummary { id: string; other: string; messages: number; lastMessageAt: string }
export interface NotificationStats { last24h: number; unread: number; pushPending: number; pushSent24h: number; subscriptions: number; byType: Record<string, number> }
export interface SocialDashboard {
  users: number; friendships: number; pendingRequests: number; blocks: number; messages24h: number; conversations: number; openReports: number
  onlineNow: number; feedItems24h: number; reactions24h: number; invited: number; invitesRewarded: number; notifications: NotificationStats
}
export interface ProfanitySettings { enabled: boolean; words: string[] }
export interface ProfanityTest { masked: string; contains: boolean; offensiveName: boolean; normalized: string }
export type SocialSettings = Record<string, unknown>
