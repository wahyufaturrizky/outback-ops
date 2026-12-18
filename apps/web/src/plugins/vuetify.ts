import 'vuetify/styles'
import { createVuetify, type ThemeDefinition } from 'vuetify'
import { aliases, mdi } from 'vuetify/iconsets/mdi-svg'

/** Petrol blue for structure, safety orange for action, spinifex gold and eucalyptus green for state. */
const outback: ThemeDefinition = {
  dark: false,
  colors: {
    background: '#f4f0e8',
    surface: '#ffffff',
    'surface-variant': '#e9e2d6',
    'on-surface-variant': '#3b4a52',
    primary: '#0e3b4f',
    secondary: '#f26b1d',
    accent: '#d99a2b',
    error: '#c0392b',
    warning: '#d68a00',
    info: '#2a6f97',
    success: '#2e7d5b',
    ochre: '#b4572a',
  },
  variables: {
    'border-color': '#0e3b4f',
    'border-opacity': 0.12,
  },
}

const outbackNight: ThemeDefinition = {
  dark: true,
  colors: {
    background: '#0a161e',
    surface: '#10222d',
    'surface-variant': '#1b3341',
    'on-surface-variant': '#c8d6dc',
    primary: '#7cc4d6',
    secondary: '#ff8a3d',
    accent: '#e8b04a',
    error: '#ef6b5b',
    warning: '#f2b33d',
    info: '#6fb3d9',
    success: '#5fbf8f',
    ochre: '#e07b4a',
  },
}

export function preferredTheme() {
  return localStorage.getItem('theme') ?? (matchMedia('(prefers-color-scheme: dark)').matches ? 'outbackNight' : 'outback')
}

export default createVuetify({
  icons: { defaultSet: 'mdi', aliases, sets: { mdi } },
  theme: { defaultTheme: preferredTheme(), themes: { outback, outbackNight } },
  defaults: {
    VCard: { rounded: 'lg', elevation: 0, border: true },
    VBtn: { rounded: 'lg', style: 'text-transform: none; letter-spacing: 0;' },
    VTextField: { variant: 'outlined', density: 'comfortable', color: 'primary' },
    VTextarea: { variant: 'outlined', density: 'comfortable', color: 'primary', rows: 3, autoGrow: true },
    VSelect: { variant: 'outlined', density: 'comfortable', color: 'primary' },
    VAutocomplete: { variant: 'outlined', density: 'comfortable', color: 'primary' },
    VCheckbox: { color: 'secondary', density: 'comfortable', hideDetails: 'auto' },
    VChip: { rounded: 'md' },
    VDataTable: { hover: true, density: 'comfortable' },
  },
})
