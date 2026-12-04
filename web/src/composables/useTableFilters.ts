import { ref } from 'vue'

/** Filter state for a DataTable with filterDisplay="row": one "contains" filter per field. */
export function useTableFilters(...fields: string[]) {
  return ref(Object.fromEntries(fields.map((field) => [field, { value: null as string | null, matchMode: 'contains' }])))
}
