import { useState } from 'react'
import { listCategories } from '../../api/categories.js'
import { useAuth } from '../../auth/useAuth.js'
import Badge from '../../components/ui/Badge.jsx'
import DateRangePicker from '../../components/ui/DateRangePicker.jsx'
import EmptyState from '../../components/ui/EmptyState.jsx'
import Skeleton from '../../components/ui/Skeleton.jsx'
import { useApi } from '../../hooks/useApi.js'
import TicketList from '../tickets/components/TicketList.jsx'
import { ticketColumns as c } from '../tickets/components/ticketColumns.jsx'

// /categories — every ticket in the agent's category (the one category they work in, FR-146), whoever it is
// assigned to. Tickets assigned to someone else are read-only for this agent (they can open and read
// them, not reply or change them), so they get a "Read-only" badge. An agent without a category
// (theirs was deleted) sees a message instead (FR-147).
export default function CategoryTicketsPage() {
  const { user } = useAuth()
  const categories = useApi(listCategories)
  // The Created date filter (both empty = any date).
  const [createdFrom, setCreatedFrom] = useState('')
  const [createdTo, setCreatedTo] = useState('')

  // Their category; a deleted category is not in the list, so it counts as none.
  const myCategory = categories.data?.find((cat) => cat.id === user.categoryId)

  // ID first (short id, full id on hover); both dates — when it came in and when it last changed.
  const columns = [
    c.id,
    c.title,
    {
      key: 'assignedAgentName',
      header: 'Assigned to',
      render: (t) =>
        t.assignedAgentId === user.id ? (
          <span className="font-medium text-indigo-700">You</span>
        ) : (
          <span className="inline-flex flex-wrap items-center justify-end gap-2 md:justify-start">
            {t.assignedAgentName}
            <Badge>Read-only</Badge>
          </span>
        ),
    },
    c.status,
    c.priority,
    c.created,
    c.updated,
  ]

  if (categories.loading && !categories.data) {
    return <Skeleton className="h-9 w-64" />
  }

  if (!user.categoryId || (categories.data && !myCategory)) {
    return (
      <div>
        <h1 className="mb-6 text-2xl font-bold tracking-tight text-slate-900">My category tickets</h1>
        <EmptyState
          title="You are not in a category yet"
          message="Ask an admin to add you to one. Tickets assigned to you are still in My queue."
        />
      </div>
    )
  }

  return (
    <div>
      <h1 className="mb-6 text-2xl font-bold tracking-tight text-slate-900">
        {myCategory ? `${myCategory.name} tickets` : 'My category tickets'}
      </h1>

      <TicketList
        scope="category"
        columns={columns}
        showPriority
        showSort
        // The Created date range sits first, on the same line as the search box (like the admin list).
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
        createdFrom={createdFrom}
        createdTo={createdTo}
        empty={{ title: 'No tickets here', message: 'Tickets in your category will show up here.' }}
      />
    </div>
  )
}
