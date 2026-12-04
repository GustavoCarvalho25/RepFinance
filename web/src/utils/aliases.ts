/**
 * Nicknames in the old spreadsheet change over time ("Buzz", "Bus", "Gus").
 * These helpers decide which rows of the import end up as the same person, suggest likely matches
 * and catch impossible merges (two nicknames that paid rent in the same month are two people).
 */

export type AliasAction = 'New' | 'Resident' | 'House' | 'Same'

export interface AliasRow {
  name: string
  action: AliasAction
  residentId: string | null
  newName: string
  /** For action "Same": the spreadsheet name of the row this one joins. */
  sameAs: string | null
  rentMonths: string[]
}

/** "  Tetê " → "TETE": the same comparison the API uses. */
export function normalize(text: string): string {
  return text.normalize('NFD').replace(/\p{M}/gu, '').toUpperCase().trim().replace(/\s+/g, ' ')
}

export function levenshtein(a: string, b: string): number {
  const previous = Array.from({ length: b.length + 1 }, (_, i) => i)
  for (let i = 1; i <= a.length; i++) {
    let diagonal = previous[0] ?? 0
    previous[0] = i
    for (let j = 1; j <= b.length; j++) {
      const above = previous[j] ?? 0
      previous[j] = Math.min(above + 1, (previous[j - 1] ?? 0) + 1, diagonal + (a[i - 1] === b[j - 1] ? 0 : 1))
      diagonal = above
    }
  }
  return previous[b.length] ?? 0
}

/** "Bus" ~ "Buzz", "Boli" ~ "Bolivia", "Graja" ~ "Graal". Only a suggestion: the person confirms. */
export function looksAlike(a: string, b: string): boolean {
  const x = normalize(a)
  const y = normalize(b)
  if (x === y) return true
  if (Math.min(x.length, y.length) >= 3 && (x.startsWith(y) || y.startsWith(x))) return true
  const distance = levenshtein(x, y)
  return distance <= 1 || (distance <= 2 && Math.max(x.length, y.length) >= 4)
}

export function sharedMonths(a: string[], b: string[]): string[] {
  const set = new Set(a)
  return b.filter((month) => set.has(month))
}

/** Follows "Same" links to the row that decides (ignores loops and missing targets). */
export function rootOf(row: AliasRow, rows: AliasRow[]): AliasRow {
  const seen = new Set<string>()
  let current = row
  while (current.action === 'Same' && current.sameAs && !seen.has(current.name)) {
    seen.add(current.name)
    const next = rows.find((r) => r.name === current.sameAs)
    if (!next) break
    current = next
  }
  return current
}

/** Who this row becomes: one key per final person ("house" for the house account). */
export function targetKey(row: AliasRow, rows: AliasRow[]): string | null {
  const root = rootOf(row, rows)
  if (root.action === 'House') return 'house'
  if (root.action === 'Resident') return root.residentId ? `resident:${root.residentId}` : null
  if (root.action === 'New') return root.newName.trim() ? `new:${normalize(root.newName)}` : null
  return null // a "Same" chain that leads nowhere
}

export interface AliasGroup {
  key: string
  members: string[]
  /** Months in which two members of the group paid rent: they are probably different people. */
  conflicts: { first: string; second: string; months: string[] }[]
}

export function groupsOf(rows: AliasRow[]): AliasGroup[] {
  const byKey = new Map<string, AliasRow[]>()
  for (const row of rows) {
    const key = targetKey(row, rows)
    if (!key || key === 'house') continue
    byKey.set(key, [...(byKey.get(key) ?? []), row])
  }

  return [...byKey.entries()].map(([key, members]) => {
    const conflicts: AliasGroup['conflicts'] = []
    members.forEach((first, i) =>
      members.slice(i + 1).forEach((second) => {
        const months = sharedMonths(first.rentMonths, second.rentMonths)
        if (months.length) conflicts.push({ first: first.name, second: second.name, months })
      }),
    )
    return { key, members: members.map((m) => m.name), conflicts }
  })
}

/** A likely match for a row still on its own: similar name and never paid rent in the same month. */
export function suggestionFor(row: AliasRow, rows: AliasRow[]): AliasRow | null {
  if (row.action !== 'New') return null
  const key = targetKey(row, rows)
  const alone = rows.filter((r) => targetKey(r, rows) === key).length === 1
  if (!alone) return null

  return (
    rows.find(
      (other) =>
        other.name !== row.name &&
        other.action !== 'House' &&
        rootOf(other, rows).name !== row.name &&
        looksAlike(row.name, other.name) &&
        sharedMonths(row.rentMonths, other.rentMonths).length === 0,
    ) ?? null
  )
}

/** What the API receives: "Same" rows take the decision of the row they join. */
export function toMappings(rows: AliasRow[]) {
  return rows.map((row) => {
    const root = rootOf(row, rows)
    const action = root.action === 'Same' ? 'New' : root.action
    return {
      name: row.name,
      action,
      residentId: action === 'Resident' ? root.residentId : null,
      newName: action === 'New' ? (root.action === 'Same' ? row.name : root.newName.trim()) : null,
    }
  })
}
