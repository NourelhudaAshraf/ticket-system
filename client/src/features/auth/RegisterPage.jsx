import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { Link } from 'react-router'
import { register as registerAccount, resendVerification } from '../../api/auth.js'
import Button from '../../components/ui/Button.jsx'
import FormErrorSummary from '../../components/ui/FormErrorSummary.jsx'
import Input from '../../components/ui/Input.jsx'
import PasswordChecklist from '../../components/ui/PasswordChecklist.jsx'
import PasswordInput from '../../components/ui/PasswordInput.jsx'
import { useToast } from '../../components/ui/useToast.js'
import { applyServerErrors, confirmPasswordRules, emailRules, nameRules, passwordRules } from '../../utils/validation.js'
import AuthCard from './AuthCard.jsx'

const linkClass = 'font-medium text-indigo-600 hover:text-indigo-800'

// Self-service sign-up (always a Customer), FR-142. Same rules as the API: name 1–100 characters, a
// valid email, password ≥ 8 characters with a letter and a digit. Each field has a hint, the password
// shows a live checklist, and messages appear when a field is left (mode: 'onTouched'). Afterwards the
// user must click the emailed link before they can submit tickets.
export default function RegisterPage() {
  const toast = useToast()
  const [sentTo, setSentTo] = useState(null)
  const [emailTaken, setEmailTaken] = useState(false)
  const [resending, setResending] = useState(false)
  const [formErrors, setFormErrors] = useState([])
  const {
    register,
    handleSubmit,
    getValues,
    setError,
    control,
    formState: { errors, isSubmitting },
  } = useForm({ mode: 'onTouched', defaultValues: { name: '', email: '', password: '', confirmPassword: '' } })

  // Re-renders this page as the password changes, so the checklist updates while typing.
  const password = useWatch({ control, name: 'password' })
  const name = useWatch({ control, name: 'name' })

  async function onSubmit({ name, email, password }) {
    setEmailTaken(false)
    setFormErrors([])
    try {
      await registerAccount({ name: name.trim(), email: email.trim(), password })
      setSentTo(email.trim())
    } catch (error) {
      if (error.code === 'email_taken') {
        setError('email', { type: 'server', message: error.message })
        setEmailTaken(true)
        return
      }
      setFormErrors(applyServerErrors(error, setError, ['name', 'email', 'password']))
    }
  }

  async function sendAgain() {
    setResending(true)
    try {
      await resendVerification(sentTo)
      toast.success('A new link was sent.')
    } catch (error) {
      toast.error(error.message)
    } finally {
      setResending(false)
    }
  }

  if (sentTo) {
    return (
      <AuthCard title="Check your email" subtitle="One more step to finish your account.">
        <div className="space-y-5 text-sm text-slate-600">
          <div className="flex items-start gap-3 rounded-2xl bg-indigo-50 p-4 text-indigo-900">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" className="mt-0.5 size-6 shrink-0 text-indigo-500" aria-hidden="true">
              <path strokeLinecap="round" strokeLinejoin="round" d="M21.75 6.75v10.5a2.25 2.25 0 0 1-2.25 2.25h-15a2.25 2.25 0 0 1-2.25-2.25V6.75m19.5 0A2.25 2.25 0 0 0 19.5 4.5h-15a2.25 2.25 0 0 0-2.25 2.25m19.5 0v.243a2.25 2.25 0 0 1-1.07 1.916l-7.5 4.615a2.25 2.25 0 0 1-2.36 0L3.32 8.91a2.25 2.25 0 0 1-1.07-1.916V6.75" />
            </svg>
            <p className="break-words">
              We sent a verification link to <strong>{sentTo}</strong>. Open it to confirm your email; the link is valid
              for 24 hours.
            </p>
          </div>
          <p>Didn&apos;t get it? Check your spam folder, or send it again.</p>
          <Button variant="secondary" loading={resending} onClick={sendAgain} className="md:w-full">
            Send again
          </Button>
          <p className="text-center">
            <Link to="/login" className={linkClass}>
              Go to sign in
            </Link>
          </p>
        </div>
      </AuthCard>
    )
  }

  return (
    // Wide card with two fields per row from sm (40rem) up, so the whole form fits without
    // scrolling on a laptop; on phones the fields stack in one column as before.
    <AuthCard wide title="Create your account" subtitle="Create an account to submit and track support tickets.">
      <form onSubmit={handleSubmit(onSubmit)} noValidate className="space-y-4">
        <FormErrorSummary messages={formErrors} />

        <div className="grid gap-4 sm:grid-cols-2">
          <Input
            label="Name"
            hint="As you'd like agents to address you"
            autoComplete="name"
            maxLength={100}
            count={name?.length ?? 0}
            error={errors.name?.message}
            {...register('name', nameRules)}
          />

          <div>
            <Input
              label="Email"
              hint="We'll send a verification link here"
              type="email"
              autoComplete="email"
              error={errors.email?.message}
              {...register('email', emailRules)}
            />
            {emailTaken && (
              <p className="mt-1 text-sm text-slate-600">
                Is it yours?{' '}
                <Link to="/forgot-password" className={linkClass}>
                  Reset your password
                </Link>
              </p>
            )}
          </div>

          <PasswordInput
            label="Password"
            autoComplete="new-password"
            error={errors.password?.message}
            {...register('password', passwordRules)}
          />

          <PasswordInput
            label="Confirm password"
            autoComplete="new-password"
            error={errors.confirmPassword?.message}
            {...register('confirmPassword', confirmPasswordRules(getValues))}
          />
        </div>

        {/* The password rules in one row under both password fields (they update while typing). */}
        <PasswordChecklist password={password} inline />

        <Button type="submit" loading={isSubmitting} className="md:w-full">
          Create account
        </Button>

        <p className="text-center text-sm text-slate-500">
          Already have an account?{' '}
          <Link to="/login" className={linkClass}>
            Sign in
          </Link>
        </p>
      </form>
    </AuthCard>
  )
}
