import { useId, useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { reopenTicket } from '../../../api/tickets.js'
import Button from '../../../components/ui/Button.jsx'
import FormErrorSummary from '../../../components/ui/FormErrorSummary.jsx'
import ImagePicker from '../../../components/ui/ImagePicker.jsx'
import Modal from '../../../components/ui/Modal.jsx'
import Textarea from '../../../components/ui/Textarea.jsx'
import { useToast } from '../../../components/ui/useToast.js'
import { applyServerErrors, reopenReasonRules } from '../../../utils/validation.js'

// The customer re-opens a Resolved ticket within its 7 days (US9). A reason is required (10–2,000 characters); it is
// added to the conversation as their comment, labelled "Re-open reason". After success,
// onReopened(updatedTicket) lets the page reload.
export default function ReopenDialog({ ticketId, open, onClose, onReopened }) {
  const toast = useToast()
  const formId = useId()
  const {
    register,
    handleSubmit,
    reset,
    setError,
    control,
    formState: { errors, isSubmitting },
  } = useForm({ mode: 'onTouched', defaultValues: { reason: '' } })
  // For the character counter.
  const reason = useWatch({ control, name: 'reason' })
  // Optional screenshots of the problem that came back.
  const [images, setImages] = useState([])
  const [imagesError, setImagesError] = useState(null)
  // Server messages that belong to no field (e.g. upload_failed), shown at the top of the form.
  const [formErrors, setFormErrors] = useState([])

  function clear() {
    reset()
    setImages([])
    setImagesError(null)
    setFormErrors([])
  }

  function close() {
    clear()
    onClose()
  }

  async function onSubmit({ reason }) {
    setImagesError(null)
    setFormErrors([])
    try {
      const updated = await reopenTicket(ticketId, { reason: reason.trim(), images })
      toast.success('Ticket re-opened. The agent has been told.')
      clear()
      onReopened(updated)
    } catch (error) {
      // The 7 days ended while the dialog was open (US9): the ticket is (about to be) Closed.
      if (error.code === 'reopen_period_ended') {
        toast.error(error.message)
        clear()
        onReopened()
        return
      }
      // Someone (e.g. another tab) re-opened it already, so the page just needs to reload.
      if (error.code === 'invalid_transition') {
        toast.error('This ticket was already re-opened.')
        clear()
        onReopened()
        return
      }
      if (error.errors.images) {
        setImagesError(error.errors.images.join(' '))
        return
      }
      setFormErrors(applyServerErrors(error, setError, ['reason']))
    }
  }

  return (
    <Modal
      open={open}
      onClose={close}
      title="Re-open this ticket"
      footer={
        <>
          <Button variant="secondary" onClick={close} disabled={isSubmitting}>
            Cancel
          </Button>
          <Button type="submit" form={formId} loading={isSubmitting}>
            Re-open ticket
          </Button>
        </>
      }
    >
      <form id={formId} onSubmit={handleSubmit(onSubmit)} noValidate className="space-y-4">
        <FormErrorSummary messages={formErrors} />
        <p className="text-sm text-slate-600">
          Tell the agent what is still wrong. Your reason is added to the conversation.
        </p>
        <Textarea
          label="Why are you re-opening it?"
          rows={5}
          maxLength={2000}
          count={reason?.length ?? 0}
          placeholder="For example: the error came back this morning when I tried to log in."
          error={errors.reason?.message}
          {...register('reason', reopenReasonRules)}
        />
        <ImagePicker
          label="Add screenshots (optional)"
          value={images}
          onChange={(next) => {
            setImages(next)
            setImagesError(null)
          }}
          error={imagesError}
          disabled={isSubmitting}
        />
      </form>
    </Modal>
  )
}
