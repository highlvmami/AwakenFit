import { api } from '../../lib/api'
import type {
  AdminConversationSummary, ChatInfo, Compare, Conversation, FeedItem, FeedPage, Friends, Invite, Message, MessagePage, ModerationConversation,
  Privacy, ProfanitySettings, ProfanityTest, PublicProfile, Report, ReportStatus, SocialDashboard, SocialSettings, UserCard,
} from './types'

const s = '/api/social'
const enc = encodeURIComponent

export const socialApi = {
  search: (q: string) => api<UserCard[]>(`${s}/search?q=${enc(q)}`),
  friends: () => api<Friends>(`${s}/friends`),
  request: (userName: string) => api<Friends>(`${s}/friends/requests`, { method: 'POST', body: { userName } }),
  accept: (id: string) => api<Friends>(`${s}/friends/requests/${id}/accept`, { method: 'POST' }),
  /** Removes a friend, declines an incoming request or cancels an outgoing one. */
  remove: (userId: string) => api<Friends>(`${s}/friends/${userId}`, { method: 'DELETE' }),
  block: (userId: string) => api<Friends>(`${s}/blocks/${userId}`, { method: 'POST' }),
  unblock: (userId: string) => api<Friends>(`${s}/blocks/${userId}`, { method: 'DELETE' }),
  profile: (userName: string) => api<PublicProfile>(`${s}/users/${enc(userName)}`),
  compare: (userName: string) => api<Compare>(`${s}/users/${enc(userName)}/compare`),
  invite: () => api<Invite>(`${s}/invite`),
  lookupInvite: (code: string) => api<{ code: string; userName: string }>(`/api/invites/${enc(code)}`, { noRefresh: true }),
  privacy: () => api<Privacy>(`${s}/privacy`),
  savePrivacy: (p: Omit<Privacy, 'visibility'>) => api<Privacy>(`${s}/privacy`, { method: 'PUT', body: p }),
}

const c = '/api/chat'
export const chatApi = {
  info: () => api<ChatInfo>(`${c}/info`),
  conversations: () => api<Conversation[]>(`${c}/conversations`),
  open: (userName: string) => api<Conversation>(`${c}/conversations`, { method: 'POST', body: { userName } }),
  get: (id: string) => api<Conversation>(`${c}/conversations/${id}`),
  messages: (id: string, before?: string) => api<MessagePage>(`${c}/conversations/${id}/messages${before ? `?before=${enc(before)}` : ''}`),
  send: (id: string, text: string) => api<Message>(`${c}/conversations/${id}/messages`, { method: 'POST', body: { text } }),
  read: (id: string) => api<void>(`${c}/conversations/${id}/read`, { method: 'POST' }),
  report: (messageId: string, reason: string, note: string | null) =>
    api<void>(`${c}/messages/${messageId}/report`, { method: 'POST', body: { reason, note } }),
}

export const feedApi = {
  page: (before?: string, user?: string) => {
    const q = new URLSearchParams()
    if (before) q.set('before', before)
    if (user) q.set('user', user)
    const qs = q.toString()
    return api<FeedPage>(`/api/feed${qs ? `?${qs}` : ''}`)
  },
  react: (id: string, reaction: string | null) => api<FeedItem>(`/api/feed/${id}/reaction`, { method: 'PUT', body: { reaction } }),
  sharePhoto: (id: string, share: boolean) => api<FeedItem>(`/api/feed/${id}/photo`, { method: 'PUT', body: { share } }),
}

const m = '/api/admin/moderation'
export const adminSocialApi = {
  reports: (status?: ReportStatus) => api<Report[]>(`${m}/reports${status ? `?status=${status}` : ''}`),
  resolve: (id: string, status: ReportStatus, resolution: string | null, removeMessage: boolean) =>
    api<Report>(`${m}/reports/${id}/resolve`, { method: 'POST', body: { status, resolution, removeMessage } }),
  conversation: (id: string, reason: string, before?: string) =>
    api<ModerationConversation>(`${m}/conversations/${id}?reason=${enc(reason)}${before ? `&before=${enc(before)}` : ''}`),
  userConversations: (userId: string) => api<AdminConversationSummary[]>(`${m}/users/${userId}/conversations`),
  removeMessage: (id: string) => api<void>(`${m}/messages/${id}`, { method: 'DELETE' }),
  profanity: () => api<ProfanitySettings>(`${m}/profanity`),
  saveProfanity: (p: ProfanitySettings) => api<ProfanitySettings>(`${m}/profanity`, { method: 'PUT', body: p }),
  testProfanity: (text: string) => api<ProfanityTest>(`${m}/profanity/test`, { method: 'POST', body: { text } }),
  dashboard: () => api<SocialDashboard>('/api/admin/social/dashboard'),
  settings: () => api<SocialSettings>('/api/admin/social/settings'),
  factory: () => api<SocialSettings>('/api/admin/social/settings/defaults'),
  saveSettings: (v: SocialSettings) => api<SocialSettings>('/api/admin/social/settings', { method: 'PUT', body: v }),
}
