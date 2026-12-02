import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { listCategories } from '../../api/categories.js'
import DateRangePicker from '../../components/ui/DateRangePicker.jsx'
import { useApi } from '../../hooks/useApi.js'
import TicketList from '../tickets/components/TicketList.jsx'
import { ticketColumns as c } from '../tickets/components/ticketColumns.jsx'

// The Category cell: a red "· deleted" badge when the ticket's category was deleted, else the name.
function categoryColumn(deletedIds) {
  return {
    ...c.category,
    render: (t) =>
      deletedIds.has(t.categoryId) ? (
        <span title="This category was deleted — reassign the ticket to an active one" className="inline-flex rounded-full bg-red-100 px-2.5 py-0.5 text-xs font-semibold whitespace-nowrap text-red-700">
          {t.categoryName} · deleted
        </span>
      ) : (
        c.category.render(t)
      ),
  }
}

// /admin/tickets — every ticket (scope=all) with status, priority, category, and date filters,
// search, sorting, and paging. The starting filters come from the query string, so the dashboard
// cards can link here, e.g. /admin/tickets?priority=High&createdFrom=2026-11-01 or
// /admin/tickets?status=Open&status=InProgress&status=Reopened.
// The Category filter also offers deleted categories, after the active ones and marked "(deleted)",
// so tickets left in a deleted category can be found and reassigned (FR-155). Those tickets are
// highlighted in red in the list: a red row tint and a red "· deleted" category badge.
export default function AdminTicketsPage() {
  const [searchParams] = useSearchParams()
  const [createdFrom, setCreatedFrom] = useState(searchParams.get('createdFrom') ?? '')
  const [createdTo, setCreatedTo] = useState(searchParams.get('createdTo') ?? '')
  const categories = useApi(() => listCategories({ includeDeleted: true }))
  const categoryOptions = [
    ...(categories.data ?? []).filter((cat) => !cat.isDeleted),
    ...(categories.data ?? []).filter((cat) => cat.isDeleted).map((cat) => ({ ...cat, name: cat.name + ' (deleted)' })),
  ]

  // Tickets whose category was deleted are highlighted, so the admin sees they need reassigning.
  const deletedIds = new Set((categories.data ?? []).filter((cat) => cat.isDeleted).map((cat) => cat.id))
  // Created (not Updated), to match the page's Created date filter.
  const columns = [c.id, c.title, c.customer, categoryColumn(deletedIds), c.assignedTo, c.status, c.priority, c.created]
  const rowClassName = (t) => (deletedIds.has(t.categoryId) ? 'bg-red-50 hover:bg-red-100/70' : '')

  const initial = {
    // Repeated keys (?status=Open&status=Reopened) tick several statuses, e.g. the dashboard's
    // "Active tickets" link.
    status: searchParams.getAll('status'),
    priority: searchParams.get('priority') ?? '',
    categoryId: searchParams.get('categoryId') ?? '',
  }

  return (
    <div>
      <h1 className="mb-6 text-2xl font-bold tracking-tight text-slate-900">All tickets</h1>

      <TicketList
        // The Created date range sits first, on the same line as the search box.
        besideSearch={
          <DateRangePicker
            label="Created"
            from={createdFrom}
            to={createdTo}
            onChange={({ from, to }) => {
              setCreatedFrom(from)
              setCreatedTo(to)
            }}
            className="lg:w-80"
          />
        }
        scope="all"
        columns={columns}
        rowClassName={rowClassName}
        showPriority
        showSort
        categories={categoryOptions}
        initial={initial}
        createdFrom={createdFrom}
        createdTo={createdTo}
        empty={{ title: 'No tickets yet', message: 'Tickets appear here when customers submit them.' }}
      />
    </div>
  )
}
