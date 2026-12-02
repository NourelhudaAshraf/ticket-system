import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router'
import { listTickets } from '../../../api/tickets.js'
import Button from '../../../components/ui/Button.jsx'
import EmptyState from '../../../components/ui/EmptyState.jsx'
import Input from '../../../components/ui/Input.jsx'
import MultiSelect from '../../../components/ui/MultiSelect.jsx'
import Pagination from '../../../components/ui/Pagination.jsx'
import Select from '../../../components/ui/Select.jsx'
import Skeleton from '../../../components/ui/Skeleton.jsx'
import Table from '../../../components/ui/Table.jsx'
import { useToast } from '../../../components/ui/useToast.js'
import { useApi } from '../../../hooks/useApi.js'

const PAGE_SIZE = 20

// Several can be ticked at once (the API takes status=Open&status=Reopened); none ticked = all.
const STATUSES = [
  { value: 'Open', label: 'Open' },
  { value: 'InProgress', label: 'In Progress' },
  { value: 'Resolved', label: 'Resolved' },
  { value: 'Closed', label: 'Closed' },
  { value: 'Reopened', label: 'Re-opened' },
]

const PRIORITIES = [
  { value: '', label: 'All priorities' },
  { value: 'Urgent', label: 'Urgent' },
  { value: 'High', label: 'High' },
  { value: 'Medium', label: 'Medium' },
  { value: 'Low', label: 'Low' },
]

// Each choice is one { sort, dir } pair the API understands.
const SORTS = [
  { value: 'updatedAt:desc', label: 'Recently updated' },
  { value: 'createdAt:desc', label: 'Newest first' },
  { value: 'createdAt:asc', label: 'Oldest first' },
  { value: 'priority:desc', label: 'Priority: high to low' },
  { value: 'priority:asc', label: 'Priority: low to high' },
]

// A searchable, filterable, paged ticket list used by My tickets, My queue, Category tickets, and
// All tickets (admin).
// `scope` / `categoryId` choose which tickets (the API checks the role may use that scope).
// `columns` are Table columns; `showPriority` / `showSort` add those filters; `empty` is the
// { title, message, action } shown when there are no tickets at all (not just no matches).
// Admin page extras: `categories` ([{ id, name }]) adds a Category filter; `initial` ({ status: [],
// priority, categoryId }) sets the starting filters; `createdFrom` / `createdTo` limit by date.
// Layout: the search box on its own row (with `besideSearch`, e.g. the admin's Created date range,
// first on the same line from lg up), the filters in a row underneath.
export default function TicketList({
  scope,
  categoryId,
  columns,
  showPriority = false,
  showSort = false,
  empty,
  categories,
  initial = {},
  createdFrom,
  createdTo,
  besideSearch,
  rowClassName,
}) {
  const navigate = useNavigate()
  const toast = useToast()
  const [status, setStatus] = useState(initial.status ?? []) // ticked statuses; [] = all
  const [priority, setPriority] = useState(initial.priority ?? '')
  const [category, setCategory] = useState(initial.categoryId ?? '')
  const [sortChoice, setSortChoice] = useState(SORTS[0].value)
  const [searchText, setSearchText] = useState('') // what is typed
  const [q, setQ] = useState('') // what was searched (on submit)
  const [page, setPage] = useState(1)

  const [sort, dir] = sortChoice.split(':')
  // The Category filter (admin) wins over the categoryId prop (agent category tabs).
  const effectiveCategoryId = categories ? category || undefined : categoryId

  const { data, loading, error } = useApi(
    () =>
      listTickets({
        scope,
        categoryId: effectiveCategoryId,
        status,
        priority: priority ? [priority] : [],
        createdFrom: createdFrom || undefined,
        createdTo: createdTo || undefined,
        q: q || undefined,
        sort,
        dir,
        page,
        pageSize: PAGE_SIZE,
      }),
    [scope, effectiveCategoryId, status, priority, createdFrom, createdTo, sort, dir, q, page],
  )

  // A date change from the parent page also starts again from page 1.
  const [lastDates, setLastDates] = useState(`${createdFrom}|${createdTo}`)
  if (lastDates !== `${createdFrom}|${createdTo}`) {
    setLastDates(`${createdFrom}|${createdTo}`)
    setPage(1)
  }

  useEffect(() => {
    if (error) toast.error(error.message)
  }, [error, toast])

  // Any filter change starts again from page 1.
  const onFilter = (setter) => (event) => {
    setter(event.target.value)
    setPage(1)
  }

  // true from clicking Search until the results arrive; the button then says "Searching…".
  const [searching, setSearching] = useState(false)
  const [wasLoading, setWasLoading] = useState(loading)
  if (wasLoading !== loading) {
    setWasLoading(loading)
    if (!loading) setSearching(false) // the request finished (with results or an error)
  }

  function search(event) {
    event.preventDefault()
    const term = searchText.trim()
    if (term !== q || page !== 1) setSearching(true) // same term on page 1 = nothing to load
    setQ(term)
    setPage(1)
  }

  const filtered = status.length > 0 || priority !== '' || category !== '' || q !== '' || !!createdFrom || !!createdTo

  return (
    <div>
      <div className="mb-3 grid gap-3 md:grid-cols-2 lg:grid-cols-4">
        <MultiSelect
          label="Status"
          allLabel="All statuses"
          options={STATUSES}
          value={status}
          onChange={(next) => {
            setStatus(next)
            setPage(1)
          }}
        />

        {showPriority && (
          <Select label="Priority" value={priority} onChange={onFilter(setPriority)}>
            {PRIORITIES.map((p) => (
              <option key={p.value} value={p.value}>
                {p.label}
              </option>
            ))}
          </Select>
        )}

        {categories && (
          <Select label="Category" value={category} onChange={onFilter(setCategory)}>
            <option value="">All categories</option>
            {categories.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </Select>
        )}

        {showSort && (
          <Select label="Sort by" value={sortChoice} onChange={onFilter(setSortChoice)}>
            {SORTS.map((s) => (
              <option key={s.value} value={s.value}>
                {s.label}
              </option>
            ))}
          </Select>
        )}
      </div>

      <div className="mb-4 flex flex-col gap-3 lg:flex-row lg:items-end">
        {besideSearch}
        <form onSubmit={search} role="search" className="flex flex-1 flex-col gap-3 md:flex-row md:items-end">
          <Input
            label="Search"
            type="search"
            placeholder="Ticket id or words from the title"
            maxLength={100}
            value={searchText}
            onChange={(event) => setSearchText(event.target.value)}
            className="flex-1"
          />
          <Button type="submit" variant="secondary" loading={searching}>
            {searching ? 'Searching…' : 'Search'}
          </Button>
        </form>
      </div>

      {/* Skeleton on every load (filter, search, page), not only the first, so old rows never show
          under new filters. */}
      {loading ? (
        <div className="space-y-3 rounded-2xl border border-slate-200 bg-white p-5">
          {Array.from({ length: 5 }, (_, i) => (
            <Skeleton key={i} className="h-6 w-full" />
          ))}
        </div>
      ) : data?.items.length ? (
        <>
          <Table columns={columns} rows={data.items} rowClassName={rowClassName} onRowClick={(t) => navigate(`/tickets/${t.id}`)} />
          <Pagination page={data.page} pageSize={data.pageSize} totalCount={data.totalCount} onPageChange={setPage} />
        </>
      ) : data && filtered ? (
        <EmptyState title="No matching tickets" message="Try other filters or another search." />
      ) : data ? (
        <EmptyState {...empty} />
      ) : null}
    </div>
  )
}
