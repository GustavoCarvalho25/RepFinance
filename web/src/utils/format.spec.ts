import { describe, expect, it } from 'vitest'
import { currentMonth, formatCurrency, formatMonth, nextMonth, parseAmount } from './format'

describe('formatMonth', () => {
  it('shows the month name and year', () => {
    expect(formatMonth('2026-09')).toBe('Setembro/2026')
  })
})

describe('nextMonth', () => {
  it('moves to the next month', () => {
    expect(nextMonth('2026-09')).toBe('2026-10')
  })

  it('rolls over to January of the next year', () => {
    expect(nextMonth('2026-12')).toBe('2027-01')
  })
})

describe('currentMonth', () => {
  it('uses yyyy-MM with two-digit month', () => {
    expect(currentMonth(new Date(2026, 2, 15))).toBe('2026-03')
  })
})

describe('formatCurrency', () => {
  it('uses the Brazilian format', () => {
    // Intl puts a non-breaking space after "R$"; normalize it for the comparison.
    expect(formatCurrency(6475.16).replace(/\s/g, ' ')).toBe('R$ 6.475,16')
  })
})

describe('parseAmount', () => {
  it('accepts comma as decimal separator', () => {
    expect(parseAmount('12,50')).toBe(12.5)
  })

  it('returns NaN for text', () => {
    expect(parseAmount('abc')).toBeNaN()
  })
})
