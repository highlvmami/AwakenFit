import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from '@microsoft/signalr'
import type { QueryClient } from '@tanstack/react-query'
import { create } from 'zustand'
import { API_BASE } from '../../app/config'
import { refreshSession } from '../../lib/api'
import { useAuthStore } from '../auth/authStore'
import { mergeMessages } from './logic'
import type { Conversation, Message, MessagePage, Presence } from './types'

/** Live presence (L8) and "typing…" marks pushed by the hub. */
interface LiveState {
  presence: Record<string, Presence>
  typing: Record<string, number>
  connected: boolean
  setPresence: (userId: string, p: Presence) => void
  setTyping: (conversationId: string, userId: string) => void
  setConnected: (c: boolean) => void
}

export const useLive = create<LiveState>((set) => ({
  presence: {},
  typing: {},
  connected: false,
  setPresence: (userId, p) => set((s) => ({ presence: { ...s.presence, [userId]: p } })),
  setTyping: (conversationId, userId) => set((s) => ({ typing: { ...s.typing, [`${conversationId}|${userId}`]: Date.now() } })),
  setConnected: (connected) => set({ connected }),
}))

export const TYPING_MS = 4000
export const isTyping = (typing: Record<string, number>, conversationId: string, userId: string, now = Date.now()) =>
  now - (typing[`${conversationId}|${userId}`] ?? 0) < TYPING_MS

export const CHAT_KEY = ['chat'] as const
export const SOCIAL_KEY = ['social'] as const
export const NOTIFICATIONS_KEY = ['notifications'] as const

let connection: HubConnection | null = null
let wantTraining = false
/** Conversation open on screen; incoming messages there are not toasted. */
export const activeChat = { id: null as string | null }

type Listener = (n: { type: string; title: string; body: string; link: string | null }) => void
const notificationListeners = new Set<Listener>()
export const onLiveNotification = (l: Listener) => { notificationListeners.add(l); return () => { notificationListeners.delete(l) } }

/** Starts the one SignalR connection of the app (spec §1) and routes its events into the query cache. */
export async function startRealtime(qc: QueryClient) {
  if (connection) return
  const conn = new HubConnectionBuilder()
    .withUrl(`${API_BASE}/hubs/app`, {
      accessTokenFactory: async () => {
        // The hub only sees the token at connect time; refresh first if it is about to expire.
        if (!useAuthStore.getState().accessToken) await refreshSession()
        return useAuthStore.getState().accessToken ?? ''
      },
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000, 60000])
    .configureLogging(LogLevel.None)
    .build()
  connection = conn

  conn.on('message', (m: Message) => {
    qc.setQueryData<{ pages: MessagePage[]; pageParams: unknown[] }>([...CHAT_KEY, 'messages', m.conversationId], (d) => {
      if (!d) return d
      const [first, ...rest] = d.pages
      return { ...d, pages: [{ ...first, items: mergeMessages(first.items, [m]) }, ...rest] }
    })
    void qc.invalidateQueries({ queryKey: [...CHAT_KEY, 'conversations'] })
    void qc.invalidateQueries({ queryKey: [...CHAT_KEY, 'info'] })
  })
  conn.on('read', (e: { conversationId: string; userId: string; at: string }) => {
    qc.setQueryData<Conversation>([...CHAT_KEY, 'conversation', e.conversationId], (c) => (c ? { ...c, otherReadAt: e.at } : c))
  })
  conn.on('typing', (e: { conversationId: string; userId: string }) => useLive.getState().setTyping(e.conversationId, e.userId))
  conn.on('presence', (e: { userId: string; status: Presence['status']; lastSeen: string | null }) =>
    useLive.getState().setPresence(e.userId, { status: e.status, lastSeen: e.lastSeen }))
  conn.on('notification', (n: { type: string; title: string; body: string; link: string | null }) => {
    void qc.invalidateQueries({ queryKey: NOTIFICATIONS_KEY })
    if (n.type === 'friend-request' || n.type === 'friend-accepted') void qc.invalidateQueries({ queryKey: SOCIAL_KEY })
    if (n.type === 'reaction') void qc.invalidateQueries({ queryKey: ['feed'] })
    if (n.type === 'message' && n.link === `/chat/${activeChat.id}`) return
    notificationListeners.forEach((l) => l(n))
  })
  conn.on('friends', () => {
    void qc.invalidateQueries({ queryKey: SOCIAL_KEY })
    void qc.invalidateQueries({ queryKey: [...CHAT_KEY, 'conversations'] })
  })
  conn.onreconnected(() => {
    useLive.getState().setConnected(true)
    if (wantTraining) void conn.invoke('SetTraining', true).catch(() => undefined)
    void qc.invalidateQueries({ queryKey: CHAT_KEY })
    void qc.invalidateQueries({ queryKey: NOTIFICATIONS_KEY })
  })
  conn.onreconnecting(() => useLive.getState().setConnected(false))
  conn.onclose(() => useLive.getState().setConnected(false))

  try {
    await conn.start()
    useLive.getState().setConnected(true)
    if (wantTraining) await conn.invoke('SetTraining', true)
  } catch {
    // Offline or the server is asleep: the REST screens still work; try again on the next mount.
    connection = null
  }
}

export async function stopRealtime() {
  const conn = connection
  connection = null
  useLive.setState({ connected: false, presence: {}, typing: {} })
  if (conn && conn.state !== HubConnectionState.Disconnected) await conn.stop().catch(() => undefined)
}

/** L8 — "training now" while the workout logger is open. */
export function setTrainingPresence(training: boolean) {
  wantTraining = training
  if (connection?.state === HubConnectionState.Connected) void connection.invoke('SetTraining', training).catch(() => undefined)
}

let lastTyping = 0
export function sendTyping(conversationId: string) {
  if (Date.now() - lastTyping < 2500) return
  lastTyping = Date.now()
  if (connection?.state === HubConnectionState.Connected) void connection.invoke('Typing', conversationId).catch(() => undefined)
}
