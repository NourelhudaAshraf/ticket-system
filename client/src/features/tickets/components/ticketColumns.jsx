import PriorityBadge from '../../../components/PriorityBadge.jsx'
import StatusBadge from '../../../components/StatusBadge.jsx'
import OneLine from '../../../components/ui/OneLine.jsx'
import { formatDateTime } from '../../../utils/format.js'

// Table columns shared by the ticket lists; each page picks the ones it needs. Text columns stay on
// one line and end in "…" when too long (full text on hover), so every row is one line tall.
export const ticketColumns = {
  // The last 6 characters of the id (the full id is 24 characters, too wide for a column); hover
  // shows the full id, which is what the search box accepts.
  id: {
    key: 'id',
    header: 'ID',
    render: (t) => (
      <span title={t.id} className="font-mono text-xs whitespace-nowrap text-slate-500">
        #{t.id.slice(-6)}
      </span>
    ),
  },
  title: {
    key: 'title',
    header: 'Title',
    render: (t) => <OneLine text={t.title} width="max-w-[13rem] xl:max-w-[16rem]" className="font-medium text-slate-900" />,
  },
  customer: { key: 'customerName', header: 'Customer', render: (t) => <OneLine text={t.customerName} width="max-w-[9rem]" /> },
  category: { key: 'categoryName', header: 'Category', render: (t) => <OneLine text={t.categoryName} width="max-w-[10rem]" /> },
  assignedTo: {
    key: 'assignedAgentName',
    header: 'Assigned to',
    render: (t) => <OneLine text={t.assignedAgentName} width="max-w-[9rem]" />,
  },
  status: { key: 'status', header: 'Status', render: (t) => <StatusBadge status={t.status} /> },
  priority: { key: 'priority', header: 'Priority', render: (t) => <PriorityBadge priority={t.priority} /> },
  // nowrap: the date and time stay on one line.
  created: { key: 'createdAt', header: 'Created', render: (t) => <span className="whitespace-nowrap">{formatDateTime(t.createdAt)}</span> },
  updated: { key: 'updatedAt', header: 'Updated', render: (t) => <span className="whitespace-nowrap">{formatDateTime(t.updatedAt)}</span> },
}
