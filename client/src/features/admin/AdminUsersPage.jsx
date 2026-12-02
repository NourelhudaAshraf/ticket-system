import { useEffect, useState } from 'react'
import { useSearchParams } from 'react-router'
import { listCategories } from '../../api/categories.js'
import { listUsers } from '../../api/users.js'
import Badge from '../../components/ui/Badge.jsx'
import Button from '../../components/ui/Button.jsx'
import EmptyState from '../../components/ui/EmptyState.jsx'
import Input from '../../components/ui/Input.jsx'
import Pagination from '../../components/ui/Pagination.jsx'
import Skeleton from '../../components/ui/Skeleton.jsx'
import Table from '../../components/ui/Table.jsx'
import { useToast } from '../../components/ui/useToast.js'
import { useApi } from '../../hooks/useApi.js'
import { roleBadge } from '../../utils/roles.js'
import UserFormModal from './components/UserFormModal.jsx'

const PAGE_SIZE = 20

// One tab per role. `invite` is the button text on that tab (customers sign up themselves, so they
// have none); `empty` is the message when the tab has no users yet.
const TABS = [
  // No role: the API returns every user. A Role column tells them apart.
  { key: 'all', label: 'All users', role: undefined, empty: 'No users yet.' },
  { key: 'customers', label: 'Customers', role: 'Customer', empty: 'Customers appear here when they register.' },
  { key: 'agents', label: 'Agents', role: 'Agent', invite: 'Invite agent', empty: 'Invite an agent to get started.' },
  { key: 'admins', label: 'Admins', role: 'Admin', invite: 'Invite admin', empty: 'Invite an admin to share the work.' },
]

// /admin/users — all users, or one role at a time: All users, Customers, Agents, Admins (the tab is
// kept in the URL: ?tab=agents). Search by name or email, paging, "Invite agent" / "Invite admin",
// and an Edit dialog for name, role, and category (one per agent). There is no delete or
// deactivate (FR-025).
export default function AdminUsersPage() {
  const toast = useToast()
  const [searchParams, setSearchParams] = useSearchParams()
  const tab = TABS.find((t) => t.key === searchParams.get('tab')) ?? TABS[0]

  const [searchText, setSearchText] = useState('')
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [dialog, setDialog] = useState(null) // null | { user: null, role } (invite) | { user } (edit)

  const users = useApi(() => listUsers({ role: tab.role, q: q || undefined, page, pageSize: PAGE_SIZE }), [tab.role, q, page])
  const categories = useApi(listCategories)
  const categoryNames = Object.fromEntries((categories.data ?? []).map((c) => [c.id, c.name]))

  useEffect(() => {
    if (users.error) toast.error(users.error.message)
  }, [users.error, toast])

  function switchTab(key) {
    setSearchParams({ tab: key })
    setSearchText('')
    setQ('')
    setPage(1)
  }

  // true from clicking Search until the results arrive; the button then says "Searching…".
  const [searching, setSearching] = useState(false)
  const [wasLoading, setWasLoading] = useState(users.loading)
  if (wasLoading !== users.loading) {
    setWasLoading(users.loading)
    if (!users.loading) setSearching(false) // the request finished (with results or an error)
  }

  function search(event) {
    event.preventDefault()
    const term = searchText.trim()
    if (term !== q || page !== 1) setSearching(true) // same term on page 1 = nothing to load
    setQ(term)
    setPage(1)
  }

  // -my-2 on wide screens: the button is taller than a line of text, so without it its label sits
  // lower than the text in the other cells of the row (cells are top-aligned).
  const editButton = (u) => (
    <Button variant="ghost" onClick={() => setDialog({ user: u })} className="md:-my-2 md:min-h-9 md:px-3">
      Edit
    </Button>
  )

  // Columns depend on the tab: Role only in "All users", Category wherever agents can appear.
  const showRole = !tab.role
  const showCategory = !tab.role || tab.role === 'Agent'
  const columns = [
    { key: 'name', header: 'Name', render: (u) => <span className="font-medium text-slate-900">{u.name}</span> },
    { key: 'email', header: 'Email', render: (u) => <span className="break-all">{u.email}</span> },
    showRole && { key: 'role', header: 'Role', render: roleTag },
    showCategory && { key: 'category', header: 'Category', render: (u) => categoryTag(u, categoryNames) },
    { key: 'status', header: 'Status', render: statusBadge },
    { key: 'actions', header: '', render: editButton },
  ].filter(Boolean)

  const tabClass = (active) =>
    `inline-flex min-h-11 items-center rounded-xl px-4 text-sm font-medium transition-colors ${
      active ? 'bg-white text-indigo-700 shadow-sm ring ring-slate-200' : 'text-slate-600 hover:bg-white/60 hover:text-slate-900'
    }`

  return (
    <div>
      <div className="mb-4 flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
        <h1 className="text-2xl font-bold tracking-tight text-slate-900">Users</h1>
        {tab.invite && <Button onClick={() => setDialog({ user: null, role: tab.role })}>{tab.invite}</Button>}
      </div>

      <div role="tablist" aria-label="User type" className="mb-6 inline-flex gap-1 rounded-2xl bg-slate-100 p-1">
        {TABS.map((t) => (
          <button key={t.key} type="button" role="tab" aria-selected={t.key === tab.key} onClick={() => switchTab(t.key)} className={tabClass(t.key === tab.key)}>
            {t.label}
          </button>
        ))}
      </div>

      <form onSubmit={search} role="search" className="mb-4 flex flex-col gap-3 md:flex-row md:items-end">
        <Input
          key={tab.key}
          label="Search"
          type="search"
          placeholder="Name or email"
          maxLength={100}
          value={searchText}
          onChange={(event) => setSearchText(event.target.value)}
          className="flex-1"
        />
        <Button type="submit" variant="secondary" loading={searching}>
          {searching ? 'Searching…' : 'Search'}
        </Button>
      </form>

      {/* Skeleton on every load (tab, search, page), not only the first, so old rows never show. */}
      {users.loading ? (
        <div className="space-y-3 rounded-2xl border border-slate-200 bg-white p-5">
          {Array.from({ length: 5 }, (_, i) => (
            <Skeleton key={i} className="h-6 w-full" />
          ))}
        </div>
      ) : users.data?.items.length ? (
        <>
          <Table columns={columns} rows={users.data.items} />
          <Pagination page={users.data.page} pageSize={users.data.pageSize} totalCount={users.data.totalCount} onPageChange={setPage} />
        </>
      ) : users.data ? (
        <EmptyState
          title={q ? 'No matching users' : `No ${tab.label.toLowerCase()} yet`}
          message={q ? 'Try another name or email.' : tab.empty}
        />
      ) : null}

      <UserFormModal
        open={dialog !== null}
        user={dialog?.user ?? null}
        inviteRole={dialog?.role ?? 'Agent'}
        categories={categories.data ?? []}
        onClose={() => setDialog(null)}
        onSaved={() => {
          setDialog(null)
          users.reload()
        }}
      />
    </div>
  )
}

// The role in the same colors as the top bar and the conversation (utils/roles.js).
function roleTag(u) {
  return <span className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-medium ${roleBadge[u.role] ?? ''}`}>{u.role}</span>
}

// Agents show their category; a deleted one is not in categoryNames, so it shows as "No category".
// Other roles have no category ("—").
function categoryTag(u, categoryNames) {
  if (u.role !== 'Agent') return <span className="text-slate-400">—</span>
  return categoryNames[u.categoryId] ? <Badge tone="blue">{categoryNames[u.categoryId]}</Badge> : <Badge tone="orange">No category</Badge>
}

function statusBadge(u) {
  // Pending = an invited user who hasn't set a password yet, or a customer who hasn't verified their email.
  return u.emailVerified ? <Badge tone="green">Active</Badge> : <Badge tone="yellow">Pending</Badge>
}
