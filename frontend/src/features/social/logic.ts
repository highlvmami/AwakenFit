import type { Message, Presence, PresenceStatus } from './types'

/** Adds or replaces messages by id and keeps them oldest → newest. */
export function mergeMessages(current: Message[], incoming: Message[]): Message[] {
  const byId = new Map(current.map((m) => [m.id, m]))
  for (const m of incoming) byId.set(m.id, m)
  return [...byId.values()].sort((a, b) => a.sentAt.localeCompare(b.sentAt) || a.id.localeCompare(b.id))
}

/** The last of my messages the other side has read (for the "Seen" mark under it). */
export function lastSeenMessageId(messages: Message[], myId: string, otherReadAt: string | null): string | null {
  if (!otherReadAt) return null
  const read = Date.parse(otherReadAt)
  for (let i = messages.length - 1; i >= 0; i--) {
    const m = messages[i]
    if (m.senderId === myId && Date.parse(m.sentAt) <= read) return m.id
  }
  return null
}

/** True when two messages sit far enough apart (or on different days) to show a time divider between them. */
export function needsDivider(prev: Message | undefined, next: Message, gapMinutes = 30): boolean {
  if (!prev) return true
  const a = new Date(prev.sentAt)
  const b = new Date(next.sentAt)
  return a.toDateString() !== b.toDateString() || b.getTime() - a.getTime() > gapMinutes * 60_000
}

/** Realtime presence wins over the value the list was loaded with. */
export function effectivePresence(loaded: Presence | null, live: Presence | undefined): Presence | null {
  return live ?? loaded
}

export const PRESENCE_DOT: Record<PresenceStatus, string> = {
  Online: 'bg-emerald-400 shadow-[0_0_6px_#34d399]',
  Training: 'bg-amber-400 shadow-[0_0_6px_#fbbf24] animate-pulse',
  Offline: 'bg-slate-600',
}

/** "5 min" / "3 h" / "2 d" style age, for "last seen". Returns [key, value] for i18n. */
export function ago(iso: string, now = Date.now()): [string, number] {
  const mins = Math.max(0, Math.round((now - Date.parse(iso)) / 60_000))
  if (mins < 1) return ['social.ago.now', 0]
  if (mins < 60) return ['social.ago.minutes', mins]
  const hours = Math.round(mins / 60)
  if (hours < 24) return ['social.ago.hours', hours]
  return ['social.ago.days', Math.round(hours / 24)]
}

/** L7 — the link a friend opens to join with my code. */
export function inviteUrl(code: string, origin = typeof window !== 'undefined' ? window.location.origin : ''): string {
  return `${origin}/join/${code}`
}

/** Profile link (D1) shown as text and QR. */
export function profileUrl(userName: string, origin = typeof window !== 'undefined' ? window.location.origin : ''): string {
  return `${origin}/u/${encodeURIComponent(userName)}`
}

/** Reads what a scanned QR points to: one of our profile or invite links, or a bare invite code. */
export function parseScanned(text: string): { kind: 'profile'; userName: string } | { kind: 'invite'; code: string } | null {
  const raw = text.trim()
  const m = /\/(u|join)\/([^/?#\s]+)/.exec(raw)
  if (m) return m[1] === 'u' ? { kind: 'profile', userName: decodeURIComponent(m[2]) } : { kind: 'invite', code: m[2].toUpperCase() }
  const code = raw.toUpperCase().replace(/[^A-Z0-9]/g, '')
  return /^[A-HJ-NP-Z2-9]{8}$/.test(code) ? { kind: 'invite', code } : null
}

/** Reaction emoji. Keys come from the server settings; unknown keys fall back to a star. */
export const REACTION_ICONS: Record<string, string> = { congrats: '🎉', fire: '🔥', strong: '💪', clap: '👏', heart: '❤️', star: '⭐' }
export const reactionIcon = (key: string) => REACTION_ICONS[key] ?? '⭐'

/** Counts after toggling my reaction (optimistic update; the server answer replaces it). */
export function toggleReaction(counts: Record<string, number>, mine: string | null, pick: string): { counts: Record<string, number>; mine: string | null } {
  const next = { ...counts }
  if (mine) next[mine] = Math.max(0, (next[mine] ?? 0) - 1)
  if (mine === pick) return { counts: prune(next), mine: null }
  next[pick] = (next[pick] ?? 0) + 1
  return { counts: prune(next), mine: pick }
}

const prune = (c: Record<string, number>) => Object.fromEntries(Object.entries(c).filter(([, v]) => v > 0))
