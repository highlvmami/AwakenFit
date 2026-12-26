import { describe, expect, it } from 'vitest'
import { urlBase64ToUint8Array } from '../notifications/push'
import { ago, inviteUrl, lastSeenMessageId, mergeMessages, needsDivider, parseScanned, profileUrl, reactionIcon, toggleReaction } from './logic'
import { isTyping, TYPING_MS } from './realtime'
import { topStats, wrap } from './shareCard'
import type { Message } from './types'

const msg = (id: string, sentAt: string, senderId = 'me'): Message => ({ id, conversationId: 'c', senderId, text: id, sentAt, removed: false })

describe('chat logic', () => {
  it('merges messages without duplicates, oldest first', () => {
    const a = [msg('2', '2026-01-01T10:01:00Z'), msg('1', '2026-01-01T10:00:00Z')]
    const merged = mergeMessages(a, [msg('3', '2026-01-01T10:02:00Z'), { ...msg('1', '2026-01-01T10:00:00Z'), removed: true }])
    expect(merged.map((m) => m.id)).toEqual(['1', '2', '3'])
    expect(merged[0].removed).toBe(true)
  })

  it('marks the last of my messages the other side has read', () => {
    const list = [msg('1', '2026-01-01T10:00:00Z'), msg('2', '2026-01-01T10:01:00Z', 'other'), msg('3', '2026-01-01T10:02:00Z'), msg('4', '2026-01-01T10:05:00Z')]
    expect(lastSeenMessageId(list, 'me', '2026-01-01T10:03:00Z')).toBe('3')
    expect(lastSeenMessageId(list, 'me', null)).toBeNull()
    expect(lastSeenMessageId(list, 'me', '2026-01-01T09:00:00Z')).toBeNull()
  })

  it('puts a time divider after a long gap', () => {
    expect(needsDivider(undefined, msg('1', '2026-01-01T10:00:00Z'))).toBe(true)
    expect(needsDivider(msg('1', '2026-01-01T10:00:00Z'), msg('2', '2026-01-01T10:10:00Z'))).toBe(false)
    expect(needsDivider(msg('1', '2026-01-01T10:00:00Z'), msg('2', '2026-01-01T11:00:00Z'))).toBe(true)
  })

  it('typing marks expire', () => {
    const now = 1_000_000
    expect(isTyping({ 'c|u': now - 100 }, 'c', 'u', now)).toBe(true)
    expect(isTyping({ 'c|u': now - TYPING_MS - 1 }, 'c', 'u', now)).toBe(false)
    expect(isTyping({}, 'c', 'u', now)).toBe(false)
  })
})

describe('social links and QR', () => {
  it('builds profile and invite links', () => {
    expect(profileUrl('Shadow Hunter', 'https://x.app')).toBe('https://x.app/u/Shadow%20Hunter')
    expect(inviteUrl('ABCD2345', 'https://x.app')).toBe('https://x.app/join/ABCD2345')
  })

  it('reads scanned codes', () => {
    expect(parseScanned('https://x.app/u/Shadow%20Hunter')).toEqual({ kind: 'profile', userName: 'Shadow Hunter' })
    expect(parseScanned('https://x.app/join/abcd2345')).toEqual({ kind: 'invite', code: 'ABCD2345' })
    expect(parseScanned(' abcd-2345 ')).toEqual({ kind: 'invite', code: 'ABCD2345' })
    expect(parseScanned('hello world')).toBeNull()
    expect(parseScanned('ABCD1234')).toBeNull() // 1 is not in the code alphabet
  })

  it('formats ages', () => {
    const now = Date.parse('2026-01-02T12:00:00Z')
    expect(ago('2026-01-02T11:59:50Z', now)).toEqual(['social.ago.now', 0])
    expect(ago('2026-01-02T11:30:00Z', now)).toEqual(['social.ago.minutes', 30])
    expect(ago('2026-01-02T07:00:00Z', now)).toEqual(['social.ago.hours', 5])
    expect(ago('2025-12-30T12:00:00Z', now)).toEqual(['social.ago.days', 3])
  })
})

describe('feed reactions', () => {
  it('adds, switches and removes my reaction', () => {
    const add = toggleReaction({ fire: 2 }, null, 'clap')
    expect(add).toEqual({ counts: { fire: 2, clap: 1 }, mine: 'clap' })
    const swap = toggleReaction(add.counts, 'clap', 'fire')
    expect(swap).toEqual({ counts: { fire: 3 }, mine: 'fire' })
    expect(toggleReaction(swap.counts, 'fire', 'fire')).toEqual({ counts: { fire: 2 }, mine: null })
    expect(reactionIcon('unknown')).toBe('⭐')
  })
})

describe('share card', () => {
  it('keeps the highest stats', () => {
    const s = topStats([{ code: 'STR', total: 5 }, { code: 'END', total: 9 }, { code: 'AGI', total: 5 }, { code: 'LUK', total: 1 }, { code: 'INT', total: 7 }])
    expect(s.map((x) => x.code)).toEqual(['END', 'INT', 'AGI', 'STR'])
  })

  it('wraps text by width', () => {
    expect(wrap('one two three four', 9, (s) => s.length)).toEqual(['one two', 'three', 'four'])
    expect(wrap('averyveryverylongword x', 5, (s) => s.length)).toEqual(['averyveryverylongword', 'x'])
  })
})

describe('web push', () => {
  it('decodes VAPID keys', () => {
    expect([...urlBase64ToUint8Array('AQID_w')]).toEqual([1, 2, 3, 255])
  })
})
