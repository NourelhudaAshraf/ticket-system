import { useState } from 'react'
import DateRangePicker from '../../components/ui/DateRangePicker.jsx'
import TicketList from '../tickets/components/TicketList.jsx'
import { ticketColumns as c } from '../tickets/components/ticketColumns.jsx'

// ID first (short id, full id on hover); both dates — when it came in and when it last changed.
const columns = [c.id, c.title, c.customer, c.category, c.status, c.priority, c.created, c.updated]

// /queue — the agent's start page: tickets assigned to them (from any category), with status,
// priority and Created-date filters, sorting, search, and paging.
export default function AgentQueuePage() {
  const [createdFrom, setCreatedFrom] = useState('')
  const [createdTo, setCreatedTo] = useState('')

  return (
    <div>
      <h1 className="mb-6 text-2xl font-bold tracking-tight text-slate-900">My queue</h1>
      <TicketList
        scope="assigned"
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
        empty={{ title: 'Your queue is empty', message: 'New tickets assigned to you will show up here.' }}
      />
    </div>
  )
}
