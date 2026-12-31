import { describe, expect, it } from 'vitest'
import type { Facility, PermitRow, RoleOption } from '@/api/types'
import { facilityLevels, permitPeople, plinths, podiums, share, stageX, tankLevel, uteStage, wellPlots } from './state'

const facility = (over: Partial<Facility>) => ({ code: 'GDG', last12MonthsT: 100, baselineT: 200, covered: true, headroomT: 100, leaksFound: 5, leaksRepaired: 3, ...over }) as Facility
const permit = (id: string, status: PermitRow['status'], type: PermitRow['type'] = 'ColdWork') => ({ id, status, type })

describe('operations', () => {
  it('shows a small part as at least one model, and nothing as none', () => {
    expect(share(4, 1, 30)).toBe(1)
    expect(share(4, 0, 30)).toBe(0)
    expect(share(4, 30, 30)).toBe(4)
    expect(share(4, 0, 0)).toBe(0)
  })
  it('fills the tanks by oil against the average, and never past the top', () => {
    expect(tankLevel({ value: 100, previous: 100 })).toBeCloseTo(0.7)
    expect(tankLevel({ value: 50, previous: 100 })).toBeCloseTo(0.35)
    expect(tankLevel({ value: 900, previous: 100 })).toBe(1)
    expect(tankLevel({ value: 0, previous: 0 })).toBeLessThan(0.1)
  })
})

describe('wells', () => {
  const wells = Array.from({ length: 30 }, (_, i) => ({ id: `${i}`, field: ['A', 'B', 'C', 'D'][i % 4]! }))
  it.each([false, true])('gives every well its own place (narrow: %s)', (narrow) => {
    const { plots, spots } = wellPlots(wells, narrow)
    expect(plots).toHaveLength(4)
    const places = [...spots.values()].map(({ x, z }) => `${x.toFixed(2)},${z.toFixed(2)}`)
    expect(new Set(places).size).toBe(30)
  })
  it('works without wells', () => expect(wellPlots([], false).plots).toEqual([]))
})

describe('work orders', () => {
  it('parks the ute where most open work waits, not at completed', () => {
    expect(uteStage({ Raised: 1, Reviewed: 4, Completed: 90 })).toBe('Reviewed')
    expect(uteStage({})).toBe('Raised')
  })
  it('follows the work order that is open, except a rejected one', () => {
    expect(uteStage({ Raised: 5 }, 'Completed')).toBe('Completed')
    expect(uteStage({ Raised: 5 }, 'Rejected')).toBe('Raised')
  })
  it('puts the steps from left to right', () => expect(stageX('Raised')).toBeLessThan(stageX('Completed')))
})

describe('permits', () => {
  it('lets only active permits past the gate', () => {
    const people = permitPeople([permit('a', 'Requested'), permit('b', 'HseChecked'), permit('c', 'Approved'), permit('d', 'Active'), permit('e', 'Active'), permit('f', 'Closed'), permit('g', 'Rejected')])
    expect(people.filter((p) => p.x > 0).map((p) => p.id)).toEqual(['d', 'e'])
    expect(people.map((p) => p.id)).not.toContain('f')
    expect(people.map((p) => p.id)).not.toContain('g')
    const [d, e] = people.filter((p) => p.status === 'Active')
    expect(d!.x).not.toBe(e!.x)
  })
})

describe('HSE, emissions and roles', () => {
  it('makes the most common incident type the highest', () => {
    const tops = plinths({ NearMiss: 8, Spill: 2 })
    const height = (type: string) => tops.find((p) => p.type === type)!.height
    expect(height('NearMiss')).toBeGreaterThan(height('Spill'))
    expect(height('Spill')).toBeGreaterThan(height('Injury'))
  })
  it('draws every facility at one scale, inside its tube', () => {
    const [a, b, c] = facilityLevels([facility({}), facility({ last12MonthsT: 250, headroomT: -50 }), facility({ covered: false })])
    expect(a!.level).toBeLessThan(a!.baseline!)
    expect(b!.level).toBeGreaterThan(b!.baseline!)
    expect(b!.over).toBe(true)
    expect(b!.level).toBeLessThanOrEqual(1)
    expect(c!.baseline).toBeNull()
    expect(a!.leaks).toBe(2)
  })
  it('does not invent people for somebody who may not see them', () => {
    const roles = [{ role: 'Viewer', label: 'Viewer', permissions: [] }, { role: 'Admin', label: 'Admin', permissions: ['a', 'b'] }] as RoleOption[]
    expect(podiums(roles, undefined).map((p) => p.people)).toEqual([null, null])
    expect(podiums(roles, [{ role: 'Admin' }]).map((p) => p.people)).toEqual([0, 1])
    expect(podiums(roles, undefined)[1]!.height).toBeGreaterThan(podiums(roles, undefined)[0]!.height)
  })
})
