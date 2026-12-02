import { useState } from 'react'
import { listCategories } from '../../api/categories.js'
import UnverifiedBanner from '../../components/UnverifiedBanner.jsx'
import DateRangePicker from '../../components/ui/DateRangePicker.jsx'
import LinkButton from '../../components/ui/LinkButton.jsx'
import { useApi } from '../../hooks/useApi.js'
import TicketList from './components/TicketList.jsx'
import { ticketColumns as c } from './components/ticketColumns.jsx'

// ID first (short id, full id on hover); both dates — when it was sent and when it last changed.
const columns = [c.id, c.title, c.category, c.status, c.priority, c.created, c.updated]

// /tickets — the customer's own tickets with the same filters as the staff lists: status (several
// at once), priority, category, sort, the Created date range, search (ticket id or words from the
// title/description), and paging. The API only ever returns this customer's tickets, whatever the
// filters.
export default function MyTicketsPage() {
  const categories = useApi(listCategories)
  const [createdFrom, setCreatedFrom] = useState('')
  const [createdTo, setCreatedTo] = useState('')

  return (
    <div>
      <UnverifiedBanner />

      <div className="mb-6 flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
        <h1 className="text-2xl font-bold tracking-tight text-slate-900">My tickets</h1>
        <LinkButton to="/tickets/new">New ticket</LinkButton>
      </div>

      <TicketList
        scope="mine"
        columns={columns}
        showPriority
        showSort
        categories={categories.data ?? []}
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
        createdFrom={createdFrom}
        createdTo={createdTo}
        empty={{
          title: 'No tickets yet',
          message: "Tell us what you need help with and we'll get back to you.",
          action: <LinkButton to="/tickets/new">Submit a ticket</LinkButton>,
        }}
      />
    </div>
  )
}
