import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link } from 'react-router'
import { resendVerification } from '../../api/auth.js'
import { useAuth } from '../../auth/useAuth.js'
import Button from '../../components/ui/Button.jsx'
import FormErrorSummary from '../../components/ui/FormErrorSummary.jsx'
import Input from '../../components/ui/Input.jsx'
import PasswordInput from '../../components/ui/PasswordInput.jsx'
import { applyServerErrors, emailRules } from '../../utils/validation.js'
import AuthCard from './AuthCard.jsx'

// Wrapped in GuestRoute (routes.jsx): once signed in, GuestRoute sends the user to their role's
// home page (My tickets / My queue / Dashboard). A wrong email or password is not about one field,
// so it shows in the summary at the top of the form (FR-141).
// An unverified email can't sign in: the page then shows a box with "Send the link again", which
// works without signing in.
export default function LoginPage() {
  const { login } = useAuth()
  const [formErrors, setFormErrors] = useState([])
  // The email waiting for verification (null = no box), and the resend state.
  const [unverifiedEmail, setUnverifiedEmail] = useState(null)
  const [resending, setResending] = useState(false)
  const [resent, setResent] = useState(false)
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm({ mode: 'onTouched', defaultValues: { email: '', password: '' } })

  async function onSubmit({ email, password }) {
    setFormErrors([])
    setUnverifiedEmail(null)
    setResent(false)
    try {
      await login(email.trim(), password) // sets user → GuestRoute redirects
    } catch (error) {
      if (error.code === 'email_not_verified') {
        setUnverifiedEmail(email.trim())
        return
      }
      setFormErrors(applyServerErrors(error, setError, ['email', 'password'])) // e.g. invalid_credentials
    }
  }

  async function sendAgain() {
    setResending(true)
    try {
      await resendVerification(unverifiedEmail)
      setResent(true)
    } catch (error) {
      setFormErrors([error.message])
    } finally {
      setResending(false)
    }
  }

  return (
    <AuthCard title="Welcome back" subtitle="Sign in to continue to your tickets.">
      <form onSubmit={handleSubmit(onSubmit)} noValidate className="space-y-4">
        <FormErrorSummary messages={formErrors} />
        {unverifiedEmail && (
          <div role="alert" className="space-y-3 rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900">
            <p>
              <strong>Verify your email to sign in.</strong> Use the link we sent to <strong className="break-all">{unverifiedEmail}</strong>
              {' '}— check your spam folder too.
            </p>
            {resent ? (
              <p className="font-medium text-emerald-700">A new link is on its way. Open it, then sign in.</p>
            ) : (
              <Button variant="secondary" loading={resending} onClick={sendAgain} className="md:w-auto">
                Send the link again
              </Button>
            )}
          </div>
        )}
        <Input
          label="Email"
          type="email"
          autoComplete="email"
          error={errors.email?.message}
          {...register('email', emailRules)}
        />
        <PasswordInput
          label="Password"
          autoComplete="current-password"
          error={errors.password?.message}
          {...register('password', { required: 'Password is required.' })}
        />

        <Button type="submit" loading={isSubmitting} className="md:w-full">
          Sign in
        </Button>

        <p className="text-center text-sm">
          <Link to="/forgot-password" className="font-medium text-indigo-600 hover:text-indigo-800">
            Forgot your password?
          </Link>
        </p>
        <p className="text-center text-sm text-slate-500">
          New here?{' '}
          <Link to="/register" className="font-medium text-indigo-600 hover:text-indigo-800">
            Create an account
          </Link>
        </p>
      </form>
    </AuthCard>
  )
}
