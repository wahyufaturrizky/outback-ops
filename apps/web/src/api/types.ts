// Shapes returned by the .NET API. The contract is docs/api/outback-api.yml; these are written by hand to match it.

export type Role = 'Viewer' | 'FieldOperator' | 'ProductionEngineer' | 'HseOfficer' | 'OperationsSupervisor' | 'Admin'

export interface User {
  id: string
  name: string
  email: string
  title: string | null
  role: Role
  roleLabel: string
  permissions: string[]
  microsoft: boolean
}

export interface Session {
  token: string
  expiresAt: string
  user: User
}

export interface AuthConfig {
  microsoftEnabled: boolean
  microsoftClientId: string | null
  microsoftTenant: string | null
}

export type WellType = 'Oil' | 'Gas' | 'CoalSeamGas'
export type LiftType = 'RodPump' | 'Esp' | 'GasLift' | 'Flowing'
export type WellStatus = 'Producing' | 'Alarm' | 'Maintenance' | 'ShutIn'
export type PumpCondition = 'Normal' | 'FluidPound' | 'GasInterference' | 'ValveLeak'
export type Priority = 'Low' | 'Medium' | 'High' | 'Critical'

export interface Field {
  id: string
  code: string
  name: string
  basin: string
  state: string
  lat: number
  lng: number
  wells: number
}

export interface WellRow {
  id: string
  code: string
  name: string
  fieldCode: string
  fieldName: string
  basin: string
  type: WellType
  lift: LiftType
  status: WellStatus
  condition: PumpCondition
  lat: number
  lng: number
  depthM: number
  strokesPerMin: number
  oilBbl: number
  gasGj: number
  waterKl: number
  waterCutPercent: number
}

export interface ProductionPoint {
  date: string
  oilBbl: number
  gasGj: number
  waterKl: number
  hoursOn: number
}

export type AlarmSeverity = 'Low' | 'Medium' | 'High' | 'Critical'

export interface Alarm {
  id: string
  wellId: string
  wellCode: string
  fieldCode: string
  severity: AlarmSeverity
  message: string
  raisedAt: string
  acknowledgedBy: string | null
  acknowledgedAt: string | null
}

export interface LinkView {
  id: string
  reference: string
  title: string
  status: string
}

export interface Diagnosis {
  condition: PumpCondition
  label: string
  explanation: string
  recommendation: string
  fillagePercent: number
  confidence: number
  suggestedPriority: Priority
}

export interface WellDetail {
  well: WellRow
  strokeLengthM: number
  spudDate: string
  production: ProductionPoint[]
  alarms: Alarm[]
  workOrders: LinkView[]
  permits: LinkView[]
  diagnosis: Diagnosis | null
}

export interface CardPoint {
  position: number
  load: number
}

export interface DynaCard {
  wellId: string
  wellCode: string
  strokeLengthM: number
  strokesPerMin: number
  surface: CardPoint[]
  pump: CardPoint[]
  diagnosis: Diagnosis
}

export interface Reading {
  wellId: string
  code: string
  at: string
  running: boolean
  spm: number
  motorLoadPct: number
  tubingKpa: number
  casingKpa: number
  flowTempC: number
  oilBpd: number
  gasGjd: number
  waterKld: number
}

export interface Kpi {
  value: number
  previous: number
}

export interface Dashboard {
  asOf: string
  oilBbl: Kpi
  gasTj: Kpi
  waterKl: Kpi
  waterCutPercent: Kpi
  uptimePercent: Kpi
  deferredBbl: number
  wellsByStatus: Record<WellStatus, number>
  openAlarms: number
  openWorkOrders: number
  activePermits: number
  daysSinceLostTime: number
  dates: string[]
  trend: { fieldCode: string; fieldName: string; oilBbl: number[]; gasTj: number[] }[]
  alarms: Alarm[]
  wells: WellRow[]
}

export interface ActionView {
  action: string
  label: string
  noteRequired: boolean
  tone: string
}

export interface HistoryItem {
  action: string
  note: string | null
  actorName: string
  at: string
}

/** How the assistant has been used. The questions themselves are never stored. */
export interface AssistantUsage {
  days: number
  runs: number
  inputTokens: number
  outputTokens: number
  medianMs: number
  slowestMs: number
  outcomes: { outcome: string; runs: number; modelCalls: number; inputTokens: number; outputTokens: number; medianMs: number; slowestMs: number }[]
  tools: { tool: string; calls: number }[]
  recent: { id: number; at: string; outcome: string; model: string | null; tools: string[]; modelCalls: number; inputTokens: number; outputTokens: number; durationMs: number }[]
}

export type WorkOrderStatus = 'Raised' | 'Reviewed' | 'Approved' | 'InProgress' | 'Completed' | 'Rejected'
export type WorkOrderType = 'Corrective' | 'Preventive' | 'Predictive'

export interface WorkOrderRow {
  id: string
  reference: string
  title: string
  wellId: string
  wellCode: string
  fieldCode: string
  priority: Priority
  type: WorkOrderType
  status: WorkOrderStatus
  raisedBy: string
  dueDate: string | null
  createdAt: string
  updatedAt: string
}

export interface WorkOrderDetail {
  workOrder: WorkOrderRow
  description: string
  estimatedHours: number | null
  history: HistoryItem[]
  actions: ActionView[]
}

export type PermitType = 'HotWork' | 'ColdWork' | 'ConfinedSpace' | 'ElectricalIsolation' | 'WorkingAtHeight' | 'Excavation'
export type PermitStatus = 'Requested' | 'HseChecked' | 'Approved' | 'Active' | 'Closed' | 'Rejected'

export interface PermitRow {
  id: string
  reference: string
  type: PermitType
  status: PermitStatus
  wellId: string
  wellCode: string
  fieldCode: string
  workOrderReference: string | null
  requestedBy: string
  validFrom: string
  validTo: string
  updatedAt: string
}

export interface PermitDetail {
  permit: PermitRow
  description: string
  hazards: string
  controls: string
  gasTestRequired: boolean
  gasTestLelPercent: number | null
  workOrderId: string | null
  history: HistoryItem[]
  actions: ActionView[]
}

export type IncidentType = 'Injury' | 'NearMiss' | 'Spill' | 'GasRelease' | 'VehicleWildlife' | 'Environmental' | 'PropertyDamage'
export type IncidentSeverity = 'Low' | 'Moderate' | 'High' | 'Critical'
export type IncidentStatus = 'Reported' | 'Investigating' | 'Closed'

export interface IncidentRow {
  id: string
  reference: string
  title: string
  type: IncidentType
  severity: IncidentSeverity
  status: IncidentStatus
  fieldCode: string
  wellCode: string | null
  occurredAt: string
  lostTime: boolean
  recordable: boolean
  reportedBy: string
  investigator: string | null
}

export interface IncidentDetail {
  incident: IncidentRow
  description: string
  spillVolumeKl: number | null
  rootCause: string | null
  actions: string | null
  history: HistoryItem[]
  actionsAllowed: ActionView[]
}

export interface HseSummary {
  daysSinceLostTime: number
  trifr: number
  ltifr: number
  openIncidents: number
  nearMisses12m: number
  spilledKl12m: number
  byType: Record<IncidentType, number>
  months: { month: string; incidents: number; nearMisses: number; recordables: number }[]
}

export interface EmissionPoint {
  month: string
  combustionT: number
  flaringT: number
  ventingT: number
  fugitiveT: number
  totalT: number
  productionTj: number
  intensityKgPerGj: number
}

export interface Facility {
  fieldId: string
  code: string
  name: string
  state: string
  last12MonthsT: number
  baselineT: number
  covered: boolean
  headroomT: number
  intensityKgPerGj: number
  methaneSharePercent: number
  leaksFound: number
  leaksRepaired: number
}

export interface Emissions {
  last12MonthsT: number
  previous12MonthsT: number
  intensityKgPerGj: number
  previousIntensityKgPerGj: number
  methaneSharePercent: number
  openLeaks: number
  thresholdT: number
  baselineDeclinePercent: number
  months: EmissionPoint[]
  facilities: Facility[]
}

export interface UserRow {
  id: string
  name: string
  email: string
  title: string | null
  role: Role
  roleLabel: string
  microsoft: boolean
  createdAt: string
  lastSignInAt: string | null
}

export interface RoleOption {
  role: Role
  label: string
  permissions: string[]
}

export interface AuditRow {
  id: number
  entityType: string
  entityId: string
  action: string
  note: string | null
  actorName: string
  at: string
}

/** RFC 9457 problem details, as every API error is returned. */
export interface Problem {
  status: number
  title: string
  detail?: string
}

export interface ActionInput {
  note?: string
  gasTestLelPercent?: number
  rootCause?: string
  actions?: string
}

export type AssistantOutcome = 'Model' | 'Lookup' | 'ReadOnly' | 'NotFound'

export interface AssistantStatus {
  /** Null when answers come from guides and lookups only. */
  model: string | null
  suggestions: string[]
}

export interface AssistantAnswer {
  text: string
  outcome: AssistantOutcome
  model: string | null
  sources: { guide: string; section: string; text: string }[]
  lookedUp: string[]
}
