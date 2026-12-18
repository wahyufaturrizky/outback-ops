const au = 'en-AU'

export const num = (v: number | null | undefined, digits = 0) =>
  v == null ? '–' : v.toLocaleString(au, { minimumFractionDigits: digits, maximumFractionDigits: digits })

export const compact = (v: number) => v.toLocaleString(au, { notation: 'compact', maximumFractionDigits: 1 })

export const date = (iso: string | null | undefined) =>
  iso ? new Date(iso).toLocaleDateString(au, { day: 'numeric', month: 'short', year: 'numeric' }) : '–'

export const dateTime = (iso: string | null | undefined) =>
  iso ? new Date(iso).toLocaleString(au, { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }) : '–'

export const shortDate = (iso: string) => new Date(iso).toLocaleDateString(au, { day: 'numeric', month: 'short' })
export const monthLabel = (iso: string) => new Date(iso).toLocaleDateString(au, { month: 'short', year: '2-digit' })

export function ago(iso: string) {
  const minutes = Math.round((Date.now() - new Date(iso).getTime()) / 60_000)
  if (minutes < 1) return 'just now'
  if (minutes < 60) return `${minutes} min ago`
  const hours = Math.round(minutes / 60)
  if (hours < 24) return `${hours} h ago`
  return `${Math.round(hours / 24)} d ago`
}

/** "InProgress" → "In progress", "HseChecked" → "HSE checked". */
export const words = (pascal: string) =>
  pascal
    .replace(/([a-z])([A-Z])/g, '$1 $2')
    .toLowerCase()
    .replace(/^hse/, 'HSE')
    .replace(/\besp\b/, 'ESP')
    .replace(/^./, (c) => c.toUpperCase())

export const labels: Record<string, string> = {
  CoalSeamGas: 'Coal seam gas',
  RodPump: 'Rod pump',
  Esp: 'ESP',
  GasLift: 'Gas lift',
  ShutIn: 'Shut in',
  VehicleWildlife: 'Vehicle / wildlife',
  NearMiss: 'Near miss',
  GasRelease: 'Gas release',
  PropertyDamage: 'Property damage',
  HotWork: 'Hot work',
  ColdWork: 'Cold work',
  ConfinedSpace: 'Confined space',
  ElectricalIsolation: 'Electrical isolation',
  WorkingAtHeight: 'Working at height',
  HseChecked: 'HSE checked',
}
export const label = (v: string) => labels[v] ?? words(v)

/** One colour per state, used for chips, map markers and chart series alike. */
export function tone(status: string): string {
  switch (status) {
    case 'Producing':
    case 'Completed':
    case 'Closed':
    case 'Active':
    case 'Approved':
    case 'Low':
      return 'success'
    case 'Alarm':
    case 'Rejected':
    case 'Critical':
      return 'error'
    case 'High':
    case 'InProgress':
    case 'Investigating':
      return 'secondary'
    case 'Maintenance':
    case 'Medium':
    case 'Moderate':
    case 'Reviewed':
    case 'HseChecked':
      return 'warning'
    case 'ShutIn':
      return 'grey'
    default:
      return 'info'
  }
}

/** Fixed colours for the four fields, so a field looks the same on the map and in every chart. */
export const fieldColours: Record<string, string> = {
  GDG: '#f26b1d',
  BRG: '#2a6f97',
  SPX: '#d99a2b',
  MLG: '#2e7d5b',
}
