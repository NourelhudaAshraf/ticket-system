import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { addComment } from '../../../api/tickets.js'
import { useAuth } from '../../../auth/useAuth.js'
import Button from '../../../components/ui/Button.jsx'
import FormErrorSummary from '../../../components/ui/FormErrorSummary.jsx'
import ImagePicker from '../../../components/ui/ImagePicker.jsx'
import Textarea from '../../../components/ui/Textarea.jsx'
import { applyServerErrors, commentRules } from '../../../utils/validation.js'

// Wording per role (FR-145): customers add to their own ticket, staff reply to the customer.
const COPY = {
  customer: {
    title: 'Add a comment',
    button: 'Post comment',
    placeholder: 'Add details, answer the agent’s questions, or tell us if anything changed…',
  },
  staff: {
    title: 'Reply to customer',
    button: 'Send reply',
    placeholder: 'Write your reply to the customer…',
  },
}

// The comment box under the conversation (only rendered when permissions.canComment). A comment is
// text, images, or both. After a successful send it clears itself and calls onAdded so the page reloads.
export default function CommentForm({ ticketId, onAdded }) {
  const { user } = useAuth()
  const copy = user.role === 'Customer' ? COPY.customer : COPY.staff
  const [images, setImages] = useState([])
  const [imagesError, setImagesError] = useState(null)
  // Server messages that belong to no field, e.g. the ticket was resolved meanwhile or upload_failed.
  const [formErrors, setFormErrors] = useState([])
  const {
    register,
    handleSubmit,
    reset,
    setError,
    clearErrors,
    control,
    formState: { errors, isSubmitting },
  } = useForm({ mode: 'onTouched', defaultValues: { body: '' } })
  // For the character counter (also drops back to 0 after reset()).
  const body = useWatch({ control, name: 'body' })

  async function onSubmit({ body }) {
    setImagesError(null)
    setFormErrors([])
    try {
      await addComment(ticketId, { body, images })
      reset()
      setImages([])
      onAdded()
    } catch (error) {
      const { images: imageMessages, ...fieldErrors } = error.errors ?? {}
      if (imageMessages) {
        setImagesError(imageMessages.join(' '))
        return
      }
      setFormErrors(applyServerErrors({ ...error, errors: fieldErrors }, setError, ['body']))
    }
  }

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate className="mt-6 space-y-4 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm md:p-5">
      <FormErrorSummary messages={formErrors} />
      <Textarea
        label={copy.title}
        rows={4}
        maxLength={5000}
        count={body?.length ?? 0}
        placeholder={copy.placeholder}
        error={errors.body?.message}
        // The rule changes with the images: an empty message is fine when images are chosen.
        {...register('body', commentRules(images.length > 0))}
      />
      <ImagePicker
        label="Images (optional)"
        value={images}
        onChange={(next) => {
          setImages(next)
          setImagesError(null)
          if (next.length > 0) clearErrors('body')
        }}
        error={imagesError}
        disabled={isSubmitting}
      />
      <div className="flex md:justify-end">
        <Button type="submit" loading={isSubmitting}>
          {copy.button}
        </Button>
      </div>
    </form>
  )
}
