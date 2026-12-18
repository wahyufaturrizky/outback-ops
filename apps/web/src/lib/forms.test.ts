import { describe, expect, it } from 'vitest'
import { z } from 'zod'
import { zodSchema } from './forms'

const permit = zodSchema(
  z.object({
    workDescription: z.string().min(10, 'Describe the job in a sentence'),
    hours: z.number().max(12, 'A permit lasts 12 hours at most'),
    gas: z.object({ lel: z.number().lt(10, 'Must read below 10% LEL') }),
  }),
)

describe('zodSchema (Zod 4 adapter for VeeValidate)', () => {
  it('returns the parsed value when the form is valid', async () => {
    const result = await permit.parse({ workDescription: 'Replace stuffing box packing', hours: 8, gas: { lel: 2 } })
    expect(result.errors).toEqual([])
    expect(result.value).toEqual({ workDescription: 'Replace stuffing box packing', hours: 8, gas: { lel: 2 } })
  })

  it('maps each issue to its field path, nested ones with dots', async () => {
    const result = await permit.parse({ workDescription: 'Fix', hours: 14, gas: { lel: 12 } })
    expect(result.value).toBeUndefined()
    expect(result.errors).toEqual([
      { path: 'workDescription', errors: ['Describe the job in a sentence'] },
      { path: 'hours', errors: ['A permit lasts 12 hours at most'] },
      { path: 'gas.lel', errors: ['Must read below 10% LEL'] },
    ])
  })
})
