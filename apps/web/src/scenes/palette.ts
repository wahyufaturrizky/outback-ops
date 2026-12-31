import { Color } from 'three'

/** Red earth, eucalyptus and petrol blue: the app's own colours, with a darker land for the night theme. */
const day = {
  earth: '#c4774c', earthDeep: '#8f4a2b', earthLight: '#dd9d70', road: '#e2b48c', rock: '#a85a38',
  steel: '#2f444f', steelDark: '#1d2930', steelLight: '#aebbc1', white: '#f3efe8', black: '#20262a',
  orange: '#f26b1d', petrol: '#1b5a75', gold: '#e0a93a', wood: '#b98a55', skin: '#c98d66', roo: '#9a5a33', rooLight: '#d09a6c',
  trunk: '#d8cbb8', leafDeep: '#4d6b4a', leaf: '#6f8f5c', leafLight: '#9bb277', spinifex: '#cbb057', glass: '#9fd0dc',
  success: '#2e9d6b', warning: '#e8a100', error: '#d9402f', grey: '#8a949a', sun: '#fff0d6',
}
const night: Partial<typeof day> = {
  earth: '#8a4d31', earthDeep: '#552a1a', earthLight: '#a7694a', road: '#a97e60', rock: '#74402a',
  steel: '#4a6472', steelDark: '#33454f', leafDeep: '#36503c', leaf: '#4d6d4c', leafLight: '#6f8a5d', spinifex: '#93803f', trunk: '#a59a8a',
  success: '#48c78d', sun: '#cfe0ff',
}
export type Palette = Record<keyof typeof day, Color>

export const palette = (dark: boolean) =>
  Object.fromEntries(Object.entries(dark ? { ...day, ...night } : day).map(([name, hex]) => [name, new Color(hex)])) as Palette
