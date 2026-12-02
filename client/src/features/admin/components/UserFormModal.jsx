import { useEffect, useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { createUser, updateUser } from '../../../api/users.js'
import Button from '../../../components/ui/Button.jsx'
import FormErrorSummary from '../../../components/ui/FormErrorSummary.jsx'
import Input from '../../../components/ui/Input.jsx'
import Modal from '../../../components/ui/Modal.jsx'
import Select from '../../../components/ui/Select.jsx'
import { useToast } from '../../../components/ui/useToast.js'
import { applyServerErrors, emailRules, nameRules } from '../../../utils/validation.js'

const ROLES = ['Customer', 'Agent', 'Admin']

// One dialog for "Invite agent" / "Invite admin" (user = null; inviteRole says which) and "Edit user"
// (user = the row being edited). Inviting creates the user without a password; they get an email to
// choose one (valid 72 h). Editing changes name, role, and category (the email can't change). Only
// agents have a category: exactly one (FR-146), required once any category exists.
export default function UserFormModal({ open, user, inviteRole = 'Agent', categories, onClose, onSaved }) {
  const toast = useToast()
  const editing = !!user
  // Server messages that belong to no field, e.g. "This agent is a category's default agent…".
  const [formErrors, setFormErrors] = useState([])
  const {
    register,
    handleSubmit,
    control,
    reset,
    setError,
    formState: { errors, isSubmitting },
  } = useForm({ mode: 'onTouched' })

  // Closing also clears any server messages, so the next opening starts clean.
  function close() {
    setFormErrors([])
    onClose()
  }

  // Fill the form each time the dialog opens (empty for an invite, the user's values for an edit).
  useEffect(() => {
    if (open) {
      reset({
        name: user?.name ?? '',
        email: user?.email ?? '',
        role: user?.role ?? inviteRole,
        categoryId: user?.categoryId ?? '',
      })
    }
  }, [open, user, inviteRole, reset])

  // The current role (shows or hides the category) and category (keeps the dropdowns' labels in
  // sync after reset()).
  const role = useWatch({ control, name: 'role' })
  const categoryId = useWatch({ control, name: 'categoryId' })
  const name = useWatch({ control, name: 'name' })

  async function onSubmit(values) {
    // Customers and admins never have a category.
    const categoryId = values.role === 'Agent' && values.categoryId ? values.categoryId : null
    setFormErrors([])
    try {
      const saved = editing
        ? await updateUser(user.id, { name: values.name.trim(), role: values.role, categoryId })
        : await createUser({ name: values.name.trim(), email: values.email.trim(), role: inviteRole, categoryId })
      toast.success(editing ? 'User saved.' : `Invitation sent to ${saved.email}.`)
      onSaved(saved)
    } catch (error) {
      // Field problems (email_taken, name, category…) go under their fields; the rest (e.g.
      // agent_is_default) in the summary at the top.
      if (error.code === 'email_taken') return setError('email', { type: 'server', message: error.message })
      setFormErrors(applyServerErrors(error, setError, ['name', 'email', 'role', 'categoryId']))
    }
  }

  return (
    <Modal
      open={open}
      onClose={close}
      title={editing ? `Edit ${user.name}` : `Invite ${inviteRole.toLowerCase()}`}
      footer={
        <>
          <Button variant="secondary" onClick={close}>
            Cancel
          </Button>
          <Button type="submit" form="user-form" loading={isSubmitting}>
            {editing ? 'Save' : 'Send invitation'}
          </Button>
        </>
      }
    >
      <form id="user-form" onSubmit={handleSubmit(onSubmit)} noValidate className="space-y-4">
        <FormErrorSummary messages={formErrors} />
        <Input
          label="Name"
          maxLength={100}
          count={name?.length ?? 0}
          error={errors.name?.message}
          {...register('name', nameRules)}
        />

        {editing ? (
          <div>
            <span className="mb-1.5 block text-sm font-medium text-slate-700">Email</span>
            <p className="text-sm text-slate-600">{user.email}</p>
          </div>
        ) : (
          <Input
            label="Email"
            type="email"
            error={errors.email?.message}
            {...register('email', emailRules)}
          />
        )}

        {editing && (
          <Select label="Role" value={role ?? ''} error={errors.role?.message} {...register('role', { required: 'Choose a role.' })}>
            {ROLES.map((r) => (
              <option key={r} value={r}>
                {r}
              </option>
            ))}
          </Select>
        )}

        {role === 'Agent' &&
          (categories.length === 0 ? (
            // A brand-new system: the first agent is invited before any category exists. Creating a
            // category with them as default agent puts them in it.
            <p className="rounded-xl bg-slate-50 px-4 py-3 text-sm text-slate-600">
              No categories yet. After inviting this agent, create a category and choose them as its default agent.
            </p>
          ) : (
            <div>
              <Select
                label="Category"
                value={categoryId ?? ''}
                error={errors.categoryId?.message}
                {...register('categoryId', { required: 'Choose a category for this agent.' })}
              >
                <option value="">Choose a category</option>
                {categories.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.name}
                  </option>
                ))}
              </Select>
              <p className="mt-1 text-xs text-slate-500">
                Each agent works in one category. They see its tickets and any ticket assigned to them.
              </p>
            </div>
          ))}

        {editing && user.role === 'Agent' && role !== 'Agent' && (
          <p className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-900">
            {user.name} will stop being an agent and leave their category.
          </p>
        )}

      </form>
    </Modal>
  )
}
