import { describe, expect, it } from 'vitest'
import { groupsOf, looksAlike, suggestionFor, toMappings, type AliasRow } from './aliases'

const row = (name: string, rentMonths: string[] = [], extra: Partial<AliasRow> = {}): AliasRow => ({
  name,
  action: 'New',
  residentId: null,
  newName: name,
  sameAs: null,
  rentMonths,
  ...extra,
})

describe('looksAlike', () => {
  it('matches nicknames written differently', () => {
    expect(looksAlike('Bus', 'Buzz')).toBe(true)
    expect(looksAlike('Boli', 'Bolivia')).toBe(true)
    expect(looksAlike('Tete', 'Tetê')).toBe(true)
  })

  it('does not match unrelated names', () => {
    expect(looksAlike('Gus', 'Buzz')).toBe(false)
    expect(looksAlike('Oscar', 'Noiva')).toBe(false)
  })
})

describe('groups', () => {
  it('joins rows with the same new name and rows marked as the same person', () => {
    const rows = [row('Buzz'), row('Bus', [], { newName: 'buzz' }), row('Gus', [], { action: 'Same', sameAs: 'Bus' }), row('Ana')]

    const groups = groupsOf(rows)

    expect(groups.find((g) => g.members.includes('Buzz'))?.members).toEqual(['Buzz', 'Bus', 'Gus'])
    expect(toMappings(rows).find((m) => m.name === 'Gus')).toEqual({ name: 'Gus', action: 'New', residentId: null, newName: 'buzz' })
  })

  it('flags two nicknames that paid rent in the same month', () => {
    const rows = [row('Ana', ['2024-01', '2024-02']), row('Analu', ['2024-02'], { action: 'Same', sameAs: 'Ana' })]

    expect(groupsOf(rows)[0]?.conflicts).toEqual([{ first: 'Ana', second: 'Analu', months: ['2024-02'] }])
  })
})

describe('suggestionFor', () => {
  it('suggests a similar name that never paid in the same month', () => {
    const rows = [row('Buzz', ['2024-01']), row('Bus', ['2023-05'])]
    expect(suggestionFor(rows[1]!, rows)?.name).toBe('Buzz')
  })

  it('does not suggest when both paid in the same month', () => {
    const rows = [row('Buzz', ['2024-01']), row('Bus', ['2024-01'])]
    expect(suggestionFor(rows[1]!, rows)).toBeNull()
  })
})
