// What each scene shows, worked out from the data. No Three.js here, so it is tested without WebGL.
import type { Facility, IncidentType, Kpi, PermitRow, PermitStatus, PermitType, RoleOption, UserRow, WellRow, WorkOrderStatus } from '@/api/types'

/** How many of `slots` models stand for `part` of `all`. A part that exists never shows as none. */
export function share(slots: number, part: number, all: number) {
  if (part <= 0 || all <= 0) return 0
  return Math.min(slots, Math.max(1, Math.round((slots * part) / all)))
}

/** How full the oil tanks are drawn: 0.7 is an average day, and full is half as much again. */
export const tankLevel = ({ value, previous }: Kpi) => (previous > 0 ? Math.min(1, Math.max(0.04, (0.7 * value) / previous)) : value > 0 ? 0.7 : 0.04)

export interface OperationsState {
  oil: number
  producing: number
  wells: number
  alarms: number
  workOrders: number
  permits: number
}

export interface WellSpot {
  id: string
  field: string
  pumpjack: boolean
  status: WellRow['status']
  /** 0 when it stands still. */
  spm: number
  shown: boolean
}
export const PLOT = { width: 9.6, depth: 8.4, columns: 3 }

/** One plot per field, side by side, or two by two on a phone. Wells stand in rows of three. */
export function wellPlots(wells: Pick<WellSpot, 'id' | 'field'>[], narrow: boolean) {
  const fields = [...new Set(wells.map((w) => w.field))].sort()
  const across = narrow ? 2 : Math.max(1, fields.length)
  const down = Math.ceil(fields.length / across)
  const plots = fields.map((field, i) => ({
    field,
    x: ((i % across) - (across - 1) / 2) * (PLOT.width + 0.7),
    z: (Math.floor(i / across) - (down - 1) / 2) * (PLOT.depth + 1.2),
  }))
  const spots = new Map<string, { x: number; z: number }>()
  for (const plot of plots) {
    const list = wells.filter((w) => w.field === plot.field)
    const rows = Math.ceil(list.length / PLOT.columns)
    list.forEach((w, i) => spots.set(w.id, {
      x: plot.x + ((i % PLOT.columns) - 1) * 2.95,
      z: plot.z + (Math.floor(i / PLOT.columns) - (rows - 1) / 2) * Math.min(2.5, 7.2 / rows),
    }))
  }
  return { plots, spots, width: across * (PLOT.width + 0.7) }
}

export const STAGES = ['Raised', 'Reviewed', 'Approved', 'InProgress', 'Completed'] as const satisfies readonly WorkOrderStatus[]
export type StageName = (typeof STAGES)[number]
export const stageX = (stage: StageName) => (STAGES.indexOf(stage) - 2) * 5.4

/** The ute waits where the open work order stands, and otherwise where most open work is. */
export function uteStage(counts: Record<string, number>, selected?: WorkOrderStatus): StageName {
  const known = STAGES.find((s) => s === selected)
  if (known) return known
  return STAGES.slice(0, 4).reduce((best, s) => ((counts[s] ?? 0) > (counts[best] ?? 0) ? s : best), STAGES[0] as StageName)
}

/** Where each kind of permitted work happens on the drawn site. */
export const WORKPLACES: Record<PermitType, { x: number; z: number }> = {
  HotWork: { x: 2.6, z: 1.5 },
  ColdWork: { x: 5.4, z: 1.9 },
  ConfinedSpace: { x: 11, z: -0.4 },
  ElectricalIsolation: { x: 8.2, z: 2 },
  WorkingAtHeight: { x: 2.8, z: -2 },
  Excavation: { x: 11, z: 2.6 },
}
export interface PermitPerson {
  id: string
  status: PermitStatus
  x: number
  z: number
}
/** People of open permits: waiting in front of the gate, or at their work when the permit is active. */
export function permitPeople(permits: Pick<PermitRow, 'id' | 'type' | 'status'>[]): PermitPerson[] {
  const people: PermitPerson[] = []
  const line = (status: PermitStatus, startX: number) =>
    permits.filter((p) => p.status === status).slice(0, 8)
      .forEach((p, i) => people.push({ id: p.id, status, x: startX - Math.floor(i / 2) * 0.95, z: i % 2 ? 0.75 : -0.45 }))
  line('Requested', -8.4)
  line('HseChecked', -4.9)
  line('Approved', -1.5)
  const busy: Partial<Record<PermitType, number>> = {}
  for (const p of permits.filter((x) => x.status === 'Active')) {
    const n = (busy[p.type] = (busy[p.type] ?? 0) + 1)
    if (n > 4) continue
    const { x, z } = WORKPLACES[p.type]
    people.push({ id: p.id, status: 'Active', x: x + (n - 1) * 0.6, z: z + 0.95 })
  }
  return people
}

export const INCIDENTS = ['NearMiss', 'VehicleWildlife', 'Spill', 'GasRelease', 'Injury', 'Environmental', 'PropertyDamage'] as const satisfies readonly IncidentType[]
/** Plinth heights. The most common type is highest, and a type without reports is flat. */
export function plinths(byType: Partial<Record<IncidentType, number>>) {
  const most = Math.max(1, ...INCIDENTS.map((t) => byType[t] ?? 0))
  return INCIDENTS.map((type) => ({ type, count: byType[type] ?? 0, height: 0.15 + (1.75 * (byType[type] ?? 0)) / most }))
}

export interface FacilityState {
  code: string
  level: number
  baseline: number | null
  over: boolean
  leaks: number
}
/** Every tube has the same scale, so the facilities can be compared. */
export function facilityLevels(facilities: Facility[]): FacilityState[] {
  const top = Math.max(1, ...facilities.map((f) => Math.max(f.last12MonthsT, f.covered ? f.baselineT : 0))) * 1.08
  return facilities.map((f) => ({
    code: f.code,
    level: f.last12MonthsT / top,
    baseline: f.covered ? f.baselineT / top : null,
    over: f.covered && f.headroomT < 0,
    leaks: Math.max(0, f.leaksFound - f.leaksRepaired),
  }))
}

export interface PodiumState {
  role: string
  height: number
  /** Null when this person may not see who has which role. */
  people: number | null
}
/** One podium per role: as high as its permissions, with its people on top. */
export function podiums(roles: RoleOption[], users: Pick<UserRow, 'role'>[] | undefined): PodiumState[] {
  const most = Math.max(1, ...roles.map((r) => r.permissions.length))
  return roles.map((r) => ({
    role: r.role,
    height: 0.25 + (1.5 * r.permissions.length) / most,
    people: users ? users.filter((u) => u.role === r.role).length : null,
  }))
}
