import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { addComment } from '../../../api/tickets.js'
import Button from '../../../components/ui/Button.jsx'
import ImagePicker from '../../../components/ui/ImagePicker.jsx'
import Textarea from '../../../components/ui/Textarea.jsx'
import { useToast } from '../../../components/ui/useToast.js'
import { commentRules } from '../../../utils/validation.js'

// Reply box under the conversation (only rendered when permissions.canComment). A reply is text,
// images, or both. After a successful send it clears itself and calls onAdded so the page reloads.
export default function CommentForm({ ticketId, onAdded }) {
  const toast = useToast()
  const [images, setImages] = useState([])
  const [imagesError, setImagesError] = useState(null)
  const {
    register,
    handleSubmit,
    reset,
    setError,
    clearErrors,
    formState: { errors, isSubmitting },
  } = useForm({ defaultValues: { body: '' } })

  async function onSubmit({ body }) {
    setImagesError(null)
    try {
      await addComment(ticketId, { body, images })
      reset()
      setImages([])
      onAdded()
    } catch (error) {
      if (error.errors.body) setError('body', { message: error.errors.body[0] })
      else if (error.errors.images) setImagesError(error.errors.images.join(' '))
      else toast.error(error.message) // e.g. the ticket was resolved meanwhile, or upload_failed
    }
  }

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate className="mt-6 space-y-4 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm md:p-5">
      <Textarea
        label="Reply"
        rows={4}
        maxLength={5000}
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
          Send reply
        </Button>
      </div>
    </form>
  )
}
