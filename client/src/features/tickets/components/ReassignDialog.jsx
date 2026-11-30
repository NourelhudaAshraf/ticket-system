import { useState } from 'react'
import { listAgents } from '../../../api/agents.js'
import { assignTicket } from '../../../api/tickets.js'
import Button from '../../../components/ui/Button.jsx'
import Modal from '../../../components/ui/Modal.jsx'
import Select from '../../../components/ui/Select.jsx'
import Spinner from '../../../components/ui/Spinner.jsx'
import { useToast } from '../../../components/ui/useToast.js'
import { useApi } from '../../../hooks/useApi.js'

// Hand the ticket to another agent (FR-150). Each agent works in one category, so picking the agent
// is enough: the ticket's category becomes that agent's category. Agents are grouped by category;
// agents without one can't take tickets and are left out.
export default function ReassignDialog({ open, ticket, onClose, onReassigned }) {
  const toast = useToast()
  const agents = useApi(() => (open ? listAgents() : Promise.resolve(null)), [open])
  const [agentId, setAgentId] = useState('')
  const [fieldError, setFieldError] = useState(null)
  const [saving, setSaving] = useState(false)

  // { categoryName → agents }, categories sorted by name (the API sorts agents by name already).
  const available = (agents.data ?? []).filter((a) => a.categoryId)
  const groups = Object.entries(Object.groupBy(available, (a) => a.categoryName)).sort(([x], [y]) => x.localeCompare(y))
  const agent = available.find((a) => a.id === agentId)

  function close() {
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
      {agents.loading && !agents.data ? (
        <div className="flex justify-center py-8 text-indigo-600">
          <Spinner className="size-8" />
        </div>
      ) : (
        <div className="space-y-4">
          <p className="text-sm text-slate-600">
            Currently assigned to <strong>{ticket.assignedAgentName}</strong> in <strong>{ticket.categoryName}</strong>.
          </p>

          <Select
            label="New agent"
            value={agentId}
            error={fieldError}
            onChange={(event) => {
              setAgentId(event.target.value)
              setFieldError(null)
            }}
          >
            <option value="">Choose an agent</option>
            {groups.map(([category, list]) => (
              <optgroup key={category} label={category}>
                {list.map((a) => (
                  <option key={a.id} value={a.id} disabled={a.id === ticket.assignedAgentId}>
                    {a.id === ticket.assignedAgentId ? `${a.name} — ${category} (assigned now)` : `${a.name} — ${category}`}
                  </option>
                ))}
              </optgroup>
            ))}
          </Select>

          {agent && agent.categoryId !== ticket.categoryId && (
            <p className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-900">
              The ticket&apos;s category will change from <strong>{ticket.categoryName}</strong> to{' '}
              <strong>{agent.categoryName}</strong>, where {agent.name} works.
            </p>
          )}
        </div>
      )}
    </Modal>
  )
}
