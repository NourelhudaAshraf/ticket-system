import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { Link, useSearchParams } from 'react-router'
import { resetPassword } from '../../api/auth.js'
import Button from '../../components/ui/Button.jsx'
import FormErrorSummary from '../../components/ui/FormErrorSummary.jsx'
import PasswordChecklist from '../../components/ui/PasswordChecklist.jsx'
import PasswordInput from '../../components/ui/PasswordInput.jsx'
import { applyServerErrors, confirmPasswordRules, passwordRules } from '../../utils/validation.js'
import AuthCard from './AuthCard.jsx'

// Opened from the emailed link /reset-password?userId=...&token=... (password reset or admin
// invitation). Sets a new password; the same rules as the API: ≥ 8 characters, a letter and a digit.
export default function ResetPasswordPage() {
  const [searchParams] = useSearchParams()
  const userId = searchParams.get('userId')
  const token = searchParams.get('token')
  const [done, setDone] = useState(false)
  const [formErrors, setFormErrors] = useState([])
  const {
    register,
    handleSubmit,
    getValues,
    setError,
    control,
    formState: { errors, isSubmitting },
  } = useForm({ mode: 'onTouched', defaultValues: { newPassword: '', confirmPassword: '' } })
  const newPassword = useWatch({ control, name: 'newPassword' })

  if (!userId || !token) {
    return (
      <AuthCard title="Link incomplete">
        <p className="text-sm text-slate-600">
          This link is missing information. Open it again from the email, or{' '}
          <Link to="/forgot-password" className="font-medium text-indigo-600 hover:text-indigo-800">
            request a new link
          </Link>
          .
        </p>
      </AuthCard>
    )
  }

  if (done) {
    return (
      <AuthCard title="Password saved">
        <p className="mb-4 text-sm text-slate-600">Your new password is set. You can sign in with it now.</p>
        <Link
          to="/login"
          className="inline-flex min-h-11 w-full items-center justify-center rounded-xl bg-linear-to-r from-blue-500 to-indigo-500 px-5 text-sm font-semibold text-white shadow-md shadow-indigo-300/40 hover:from-blue-600 hover:to-indigo-600"
        >
          Sign in
        </Link>
      </AuthCard>
    )
  }

  async function onSubmit({ newPassword }) {
    setFormErrors([])
    try {
      await resetPassword({ userId, token, newPassword })
      setDone(true)
    } catch (error) {
      // A field problem goes under the field; anything else (e.g. an expired link) in the summary.
      setFormErrors(applyServerErrors(error, setError, ['newPassword']))
    }
  }

  return (
    <AuthCard title="Choose a new password" subtitle="Pick a password you don’t use anywhere else.">
      <form onSubmit={handleSubmit(onSubmit)} noValidate className="space-y-4">
        <FormErrorSummary messages={formErrors} />
        <PasswordInput
          label="New password"
          autoComplete="new-password"
          error={errors.newPassword?.message}
          {...register('newPassword', passwordRules)}
        >
          <PasswordChecklist password={newPassword} />
        </PasswordInput>
        <PasswordInput
          label="Confirm new password"
          autoComplete="new-password"
          error={errors.confirmPassword?.message}
          {...register('confirmPassword', confirmPasswordRules(getValues, 'newPassword'))}
        />

        <Button type="submit" loading={isSubmitting} className="md:w-full">
          Save password
        </Button>

        <p className="text-center text-sm text-slate-500">
          Link expired?{' '}
          <Link to="/forgot-password" className="font-medium text-indigo-600 hover:text-indigo-800">
            Request a new link
          </Link>
        </p>
      </form>
    </AuthCard>
  )
}
