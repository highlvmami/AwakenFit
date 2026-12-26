import { describe, expect, it } from 'vitest'
import { calendarGrid, compareWeeks, daysLeft, defaultDeadline, progressText, questPercent, rewardParts, weekChange, weekStart } from './logic'
import { CONTENT_TEMPLATES } from '../admin/AdminMotivation'
import { CONTENT_TYPES } from './types'

describe('quest progress', () => {
  it('caps at 100 and treats completed quests as full', () => {
    expect(questPercent({ progress: 5, target: 10, status: 'Active' })).toBe(50)
    expect(questPercent({ progress: 30, target: 10, status: 'Active' })).toBe(100)
    expect(questPercent({ progress: 0, target: 10, status: 'Completed' })).toBe(100)
    expect(questPercent({ progress: 3, target: 0, status: 'Active' })).toBe(0)
  })
  it('shows progress capped at the target with short decimals', () => {
    expect(progressText(30, 9)).toBe('9 / 9')
    expect(progressText(2.345, 5)).toBe('2.3 / 5')
  })
})

describe('reward text', () => {
  it('lists only the non-zero parts', () => {
    expect(rewardParts({ xp: 45, gold: 30, diamonds: 0, stats: { STR: 1, END: 0 }, bonusPoints: 0 })).toEqual(['+45 XP', '30 gold', 'STR +1'])
    expect(rewardParts({ xp: 0, gold: 0, diamonds: 2, stats: { LUK: 1.5 }, bonusPoints: 1 }, 'XP', 'pt')).toEqual(['2 gems', 'LUK +1.5', '+1 pt'])
    expect(rewardParts(null)).toEqual([])
  })
})

describe('weekly report (F3)', () => {
  it('computes the change vs last week', () => {
    expect(weekChange(12, 10)).toBe(20)
    expect(weekChange(5, 10)).toBe(-50)
    expect(weekChange(3, 0)).toBeNull()
    expect(weekChange(0, 0)).toBe(0)
    const c = compareWeeks(
      { workouts: 3, minutes: 90, volumeKg: 0, distanceKm: 5, xp: 300, activeDays: 3, questsCompleted: 2 },
      { workouts: 2, minutes: 90, volumeKg: 0, distanceKm: 0, xp: 400, activeDays: 2, questsCompleted: 0 })
    expect(c).toEqual({ workouts: 50, minutes: 0, volumeKg: 0, distanceKm: null, xp: -25 })
  })
  it('finds the Monday of a week', () => {
    expect(weekStart('2026-12-05')).toBe('2026-11-30') // Saturday
    expect(weekStart('2026-11-30')).toBe('2026-11-30') // Monday
    expect(weekStart('2026-12-06', -1)).toBe('2026-11-23') // Sunday, previous week
  })
})

describe('activity calendar (H7)', () => {
  it('builds Monday-first weeks with intensity levels and rest days', () => {
    const grid = calendarGrid('2026-12-02', '2026-12-08', [
      { date: '2026-12-02', workouts: 1, minutes: 30, xp: 100, level: 0 },
      { date: '2026-12-03', workouts: 2, minutes: 90, xp: 400, level: 0 },
    ], ['2026-12-04'])
    expect(grid).toHaveLength(2)
    expect(grid[0][0].date).toBe('2026-11-30')
    expect(grid[0][0].inRange).toBe(false)
    const wed = grid[0][2], thu = grid[0][3], fri = grid[0][4]
    expect(wed.level).toBe(1)
    expect(thu.level).toBe(4)
    expect(fri.rest).toBe(true)
    expect(fri.level).toBe(0)
    expect(grid[1][1].date).toBe('2026-12-08')
  })
})

describe('goals (F5)', () => {
  it('defaults the deadline to four weeks and counts days left', () => {
    expect(defaultDeadline('2026-12-05')).toBe('2027-01-02')
    expect(daysLeft('2026-12-05', '2026-12-12')).toBe(7)
    expect(daysLeft('2026-12-05', '2026-12-05')).toBe(0)
  })
})

describe('admin content templates', () => {
  it('has a template for every content type', () => {
    for (const type of CONTENT_TYPES) expect(CONTENT_TEMPLATES[type]).toBeTruthy()
  })
})
