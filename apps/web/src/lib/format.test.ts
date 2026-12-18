import { describe, expect, it } from 'vitest'
import { label, num, tone, words } from './format'

describe('format', () => {
  it('formats numbers the Australian way and shows a dash for missing values', () => {
    expect(num(2999.4)).toBe('2,999')
    expect(num(23.14, 1)).toBe('23.1')
    expect(num(null)).toBe('–')
  })

  it('turns API enum names into words people say', () => {
    expect(words('InProgress')).toBe('In progress')
    expect(words('HseChecked')).toBe('HSE checked')
    expect(label('CoalSeamGas')).toBe('Coal seam gas')
    expect(label('Esp')).toBe('ESP')
  })

  it('gives every safety-critical state an alarm colour', () => {
    expect(tone('Critical')).toBe('error')
    expect(tone('Alarm')).toBe('error')
    expect(tone('Rejected')).toBe('error')
    expect(tone('Producing')).toBe('success')
    expect(tone('SomethingNew')).toBe('info')
  })
})
