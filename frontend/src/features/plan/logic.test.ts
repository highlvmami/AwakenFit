import { describe, expect, it } from 'vitest'
import type { Exercise, Template } from '../training/types'
import { buildPlan, freshness, templateMuscles } from './logic'

const ex = (id: string, primary: string[], secondary: string[] = []) => ({ id, primaryMuscles: primary, secondaryMuscles: secondary }) as unknown as Exercise
const tpl = (id: string, items: [string, number][], dayOrder = 0) => ({
  id, isActive: true, isBuiltIn: true, sportId: 's', dayOrder,
  items: items.map(([exerciseId, targetSets]) => ({ exerciseId, targetSets })),
}) as unknown as Template

const exercises = [ex('bench', ['chest'], ['triceps']), ex('row', ['back'], ['biceps']), ex('squat', ['quads', 'glutes'])]
const templates = [tpl('push', [['bench', 4]]), tpl('pull', [['row', 4]]), tpl('legs', [['squat', 4]])]

describe('plan logic', () => {
  it('weights primary muscles fully and secondary at half', () => {
    const w = templateMuscles(templates[0], new Map(exercises.map((e) => [e.id, e])))
    expect(w).toEqual({ chest: 4, triceps: 2 })
  })

  it('scores a rested template higher than a tired one', () => {
    expect(freshness({ chest: 4 }, { chest: 90 })).toBeLessThan(freshness({ chest: 4 }, { chest: 10 }))
  })

  it('puts the requested number of sessions on spread-out days', () => {
    const plan = buildPlan({ templates, exercises, fatigue: {}, halfLifeHours: 48, sessionsPerWeek: 3 })
    expect(plan).toHaveLength(7)
    expect(plan.filter((d) => !d.rest).map((d) => d.offset)).toEqual([0, 2, 4])
  })

  it('avoids the tired muscles', () => {
    const plan = buildPlan({ templates, exercises, fatigue: { chest: 95, triceps: 80 }, halfLifeHours: 48, sessionsPerWeek: 3 })
    expect(plan[0].template?.id).not.toBe('push')
  })

  it('rotates templates instead of repeating the same one', () => {
    const plan = buildPlan({ templates, exercises, fatigue: {}, halfLifeHours: 48, sessionsPerWeek: 3 })
    const ids = plan.filter((d) => d.template).map((d) => d.template!.id)
    expect(new Set(ids).size).toBe(3)
  })

  it('rests today when most muscles are exhausted', () => {
    const tiredAll = { chest: 90, back: 90, quads: 90, glutes: 80, triceps: 70 }
    const plan = buildPlan({ templates, exercises, fatigue: tiredAll, halfLifeHours: 48, sessionsPerWeek: 3 })
    expect(plan[0].rest).toBe(true)
    expect(plan[0].reason).toBe('recovery')
  })

  it('explains an empty template list', () => {
    const plan = buildPlan({ templates: [], exercises, fatigue: {}, halfLifeHours: 48, sessionsPerWeek: 3 })
    expect(plan.some((d) => d.reason === 'noTemplates')).toBe(true)
  })
})
