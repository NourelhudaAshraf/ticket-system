import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { useNavigate } from 'react-router'
import { listCategories } from '../../api/categories.js'
import { createTicket } from '../../api/tickets.js'
import { useAuth } from '../../auth/useAuth.js'
import UnverifiedBanner from '../../components/UnverifiedBanner.jsx'
import Button from '../../components/ui/Button.jsx'
import FormErrorSummary from '../../components/ui/FormErrorSummary.jsx'
import ImagePicker from '../../components/ui/ImagePicker.jsx'
import Input from '../../components/ui/Input.jsx'
import LinkButton from '../../components/ui/LinkButton.jsx'
import Select from '../../components/ui/Select.jsx'
import Textarea from '../../components/ui/Textarea.jsx'
import { useToast } from '../../components/ui/useToast.js'
import { useApi } from '../../hooks/useApi.js'
import { applyServerErrors, categoryRules, descriptionRules, titleRules } from '../../utils/validation.js'

const PRIORITIES = ['Low', 'Medium', 'High', 'Urgent']
const FORM_FIELDS = ['title', 'description', 'categoryId', 'priority']

// /tickets/new — submit a ticket. Same limits as the API: title ≤ 150, description ≤ 5,000, a category,
// and up to 5 optional screenshots (JPG/PNG, 5 MB each).
// A problem that comes back on an old ticket is handled by re-opening that ticket, not here.
// On an error the typed values stay in the form (react-hook-form keeps them).
export default function NewTicketPage() {
  const { user } = useAuth()
  const navigate = useNavigate()
  const toast = useToast()
  const categories = useApi(listCategories)

  const {
    register,
    handleSubmit,
    setError,
    control,
    formState: { errors, isSubmitting },
  } = useForm({ mode: 'onTouched', defaultValues: { title: '', description: '', categoryId: '', priority: 'Medium' } })
  // Re-render as the text changes, for the character counters.
  const [title, description] = useWatch({ control, name: ['title', 'description'] })

  // The files live outside react-hook-form: they are File objects, not text inputs.
  const [images, setImages] = useState([])
  const [imagesError, setImagesError] = useState(null)
  // Server messages that belong to no field (e.g. upload_failed, request_too_large), shown on top.
  const [formErrors, setFormErrors] = useState([])

  const canSubmit = user.emailVerified

  async function onSubmit(values) {
    setImagesError(null)
    setFormErrors([])
    try {
      const ticket = await createTicket({ ...values, title: values.title.trim(), description: values.description.trim(), images })
      toast.success('Your ticket was submitted.')
      navigate(`/tickets/${ticket.id}`)
    } catch (error) {
      // The category was deleted while the form was open: ask for another one, under that field.
      if (error.code === 'category_deleted') {
        setError('categoryId', { type: 'server', message: error.message })
        return
      }
      // Image problems go under the picker; the rest under their fields or in the summary.
      const { images: imageMessages, ...fieldErrors } = error.errors ?? {}
      if (imageMessages) setImagesError(imageMessages.join(' '))
      const leftover = applyServerErrors({ ...error, errors: fieldErrors }, setError, FORM_FIELDS)
      // applyServerErrors adds the general message when no field matched; skip it if the picker shows it.
      setFormErrors(imageMessages && leftover.length === 1 && leftover[0] === error.message ? [] : leftover)
    }
  }

  return (
    <div className="mx-auto max-w-3xl">
      <UnverifiedBanner />

      <h1 className="mb-6 text-2xl font-bold tracking-tight text-slate-900">New ticket</h1>

      <form
        onSubmit={handleSubmit(onSubmit)}
        noValidate
        className="space-y-5 rounded-2xl border border-slate-200 bg-white p-5 shadow-sm md:p-6"
      >
        <FormErrorSummary messages={formErrors} />

        <Input
          label="Title"
          maxLength={150}
          count={title?.length ?? 0}
          error={errors.title?.message}
          {...register('title', titleRules)}
        />

        <Textarea
          label="Description"
          hint="Include what you expected, what happened, and any error messages"
          rows={8}
          maxLength={5000}
          count={description?.length ?? 0}
          error={errors.description?.message}
          {...register('description', descriptionRules)}
        />

        <ImagePicker
          label="Screenshots (optional)"
          value={images}
          onChange={(next) => {
            setImages(next)
            setImagesError(null)
          }}
          error={imagesError}
          disabled={isSubmitting}
        />

        <div className="grid gap-5 md:grid-cols-2">
          <Select
            label="Category"
            disabled={categories.loading}
            error={errors.categoryId?.message}
            {...register('categoryId', categoryRules)}
          >
            <option value="">{categories.loading ? 'Loading…' : 'Choose a category'}</option>
            {categories.data?.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </Select>

          <Select label="Priority" error={errors.priority?.message} {...register('priority')}>
            {PRIORITIES.map((p) => (
              <option key={p} value={p}>
                {p}
              </option>
            ))}
          </Select>
        </div>

        {categories.error && <p className="text-sm text-red-600">{categories.error.message}</p>}

        <div className="flex flex-col-reverse gap-3 md:flex-row md:justify-end">
          <LinkButton to="/tickets" variant="secondary">
            Cancel
          </LinkButton>
          <Button type="submit" loading={isSubmitting} disabled={!canSubmit}>
            Submit ticket
          </Button>
        </div>
      </form>
    </div>
  )
}
