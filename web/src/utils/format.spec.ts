import { describe, expect, it } from 'vitest'
import { currentMonth, formatCurrency, formatDate, formatMonth, nextMonth, parseAmount, previousMonth, shortMonth } from './format'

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

describe('previousMonth', () => {
  it('rolls back to December of the previous year', () => {
    expect(previousMonth('2027-01')).toBe('2026-12')
  })
})

describe('formatDate', () => {
  it('shows day and month without shifting the time zone', () => {
    expect(formatDate('2026-12-05')).toBe('05/12')
  })
})

describe('shortMonth', () => {
  it('abbreviates for chart axes', () => {
    expect(shortMonth('2026-09')).toBe('set/26')
  })
})
