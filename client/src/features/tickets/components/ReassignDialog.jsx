import { useState } from 'react'
import { listAgents } from '../../../api/agents.js'
import { listCategories } from '../../../api/categories.js'
import { assignTicket } from '../../../api/tickets.js'
import Button from '../../../components/ui/Button.jsx'
import Modal from '../../../components/ui/Modal.jsx'
import Select from '../../../components/ui/Select.jsx'
import Spinner from '../../../components/ui/Spinner.jsx'
import { useToast } from '../../../components/ui/useToast.js'
import { useApi } from '../../../hooks/useApi.js'

// Hand the ticket to another agent (FR-150), in two steps: pick a category, then one of its agents
// (loaded for that category only: GET /agents?categoryId=…). Each agent works in one category, so
// the ticket's category becomes the chosen agent's. It starts on the ticket's own category.
export default function ReassignDialog({ open, ticket, onClose, onReassigned }) {
  const toast = useToast()
  const [categoryId, setCategoryId] = useState(ticket.categoryId)
  const [agentId, setAgentId] = useState('')
  const [fieldError, setFieldError] = useState(null)
  const [saving, setSaving] = useState(false)

  const categories = useApi(() => (open ? listCategories() : Promise.resolve(null)), [open])
  const agents = useApi(() => (open && categoryId ? listAgents(categoryId) : Promise.resolve(null)), [open, categoryId])

  const categoryList = categories.data ?? []
  const agentList = agents.data ?? []
  const agent = agentList.find((a) => a.id === agentId)
  const category = categoryList.find((c) => c.id === categoryId)

  function close() {
    setCategoryId(ticket.categoryId)
    setAgentId('')
    setFieldError(null)
    onClose()
  }

  async function save() {
    setSaving(true)
    setFieldError(null)
    try {
      const updated = await assignTicket(ticket.id, { agentId })
      toast.success(`Ticket reassigned to ${agent.name}.`)
      setAgentId('')
      onReassigned(updated)
    } catch (error) {
      // e.g. the agent lost their category meanwhile: show it in the dialog.
      if (error.code === 'agent_not_eligible') setFieldError(error.message)
      else toast.error(error.message)
    } finally {
      setSaving(false)
    }
  }

  let agentPlaceholder = 'Choose an agent'
  if (agents.loading) agentPlaceholder = 'Loading agents…'
  else if (agentList.length === 0) agentPlaceholder = 'No agents in this category'

  return (
    <Modal
      open={open}
      onClose={close}
      title="Reassign ticket"
      footer={
        <>
          <Button variant="secondary" onClick={close}>
            Cancel
          </Button>
          <Button loading={saving} disabled={!agentId} onClick={save}>
            Reassign
          </Button>
        </>
      }
    >
      {categories.loading && !categories.data ? (
        <div className="flex justify-center py-8 text-indigo-600">
          <Spinner className="size-8" />
        </div>
      ) : (
        <div className="space-y-4">
          <p className="text-sm text-slate-600">
            Currently assigned to <strong>{ticket.assignedAgentName}</strong> in <strong>{ticket.categoryName}</strong>.
          </p>

          {/* Step 1: the category. Changing it clears the agent and loads that category's agents. */}
          <Select
            label="Category"
            value={categoryId}
            onChange={(event) => {
              setCategoryId(event.target.value)
              setAgentId('')
              setFieldError(null)
            }}
          >
            {/* Shown when the ticket's category was deleted (it is not in the list). */}
            <option value="">Choose a category</option>
            {categoryList.map((c) => (
              <option key={c.id} value={c.id}>
                {c.id === ticket.categoryId ? `${c.name} (current)` : c.name}
              </option>
            ))}
          </Select>

          {/* Step 2: an agent of that category. The agent it is assigned to now can't be picked. */}
          <Select
            label="Agent"
            value={agentId}
            error={fieldError}
            disabled={agents.loading || agentList.length === 0}
            onChange={(event) => {
              setAgentId(event.target.value)
              setFieldError(null)
            }}
          >
            <option value="">{agentPlaceholder}</option>
            {agentList.map((a) => (
              <option key={a.id} value={a.id} disabled={a.id === ticket.assignedAgentId}>
                {a.id === ticket.assignedAgentId ? `${a.name} (assigned now)` : a.name}
              </option>
            ))}
          </Select>

          {agent && categoryId !== ticket.categoryId && (
            <p className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-900">
              The ticket&apos;s category will change from <strong>{ticket.categoryName}</strong> to{' '}
              <strong>{category?.name}</strong>, where {agent.name} works.
            </p>
          )}
        </div>
      )}
    </Modal>
  )
}
