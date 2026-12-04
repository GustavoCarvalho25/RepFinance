/**
 * On a phone every DataTable becomes a list of cards (see "phone tables" in main.css).
 * A card shows "Column: value" lines, so each cell needs to know its column title:
 * this copies the header text to a data-label attribute on every cell, for every table on the page,
 * also when rows are added, filtered or re-rendered.
 * Tables marked with the class "keep-table" (wide grids that only make sense as a grid) are left alone.
 */
export function labelTableCells(root: HTMLElement = document.body) {
  let scheduled = false

  const label = () => {
    scheduled = false
    root.querySelectorAll<HTMLTableElement>('.p-datatable:not(.keep-table) table').forEach((table) => {
      const headerRow = table.tHead?.rows[0]
      if (!headerRow) return
      const titles = Array.from(headerRow.cells).map(
        (th) => (th.querySelector('.p-datatable-column-title')?.textContent ?? '').trim(),
      )
      table.querySelectorAll<HTMLTableRowElement>('tbody > tr').forEach((row) => {
        Array.from(row.cells).forEach((cell, index) => {
          const title = cell.colSpan > 1 ? '' : (titles[index] ?? '')
          if (cell.dataset.label !== title) cell.dataset.label = title
        })
      })
    })
  }

  const schedule = () => {
    if (scheduled) return
    scheduled = true
    requestAnimationFrame(label)
  }

  // Only element insertions/removals are watched; setting data-label does not trigger the observer again.
  new MutationObserver(schedule).observe(root, { childList: true, subtree: true })
  schedule()
}
