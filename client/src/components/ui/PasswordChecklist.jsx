// The password rules as a live checklist under the password field: each row turns green with a check
// as soon as it is met, so users see what is missing while they type (FR-142). Same rules as
// passwordRules in utils/validation.js and the API.
const RULES = [
  { label: 'At least 8 characters', test: (value) => value.length >= 8 },
  { label: 'Contains a letter', test: (value) => /[A-Za-z]/.test(value) },
  { label: 'Contains a number', test: (value) => /\d/.test(value) },
]

// `inline`: the rules side by side in one wrapping row instead of a column (saves height).
export default function PasswordChecklist({ password = '', inline = false }) {
  return (
    <ul aria-live="polite" className={`text-sm ${inline ? 'flex flex-wrap gap-x-5 gap-y-1' : 'mt-2 space-y-1'}`}>
      {RULES.map((rule) => {
        const met = rule.test(password)
        return (
          <li key={rule.label} className={`flex items-center gap-2 ${met ? 'text-emerald-700' : 'text-slate-500'}`}>
            {met ? (
              <svg viewBox="0 0 20 20" fill="currentColor" className="size-4 shrink-0" aria-hidden="true">
                <path
                  fillRule="evenodd"
                  d="M16.704 4.153a.75.75 0 0 1 .143 1.052l-8 10.5a.75.75 0 0 1-1.127.075l-4.5-4.5a.75.75 0 0 1 1.06-1.06l3.894 3.893 7.48-9.817a.75.75 0 0 1 1.05-.143Z"
                  clipRule="evenodd"
                />
              </svg>
            ) : (
              <span className="flex size-4 shrink-0 items-center justify-center" aria-hidden="true">
                <span className="size-1.5 rounded-full bg-slate-400" />
              </span>
            )}
            {rule.label}
            {/* The icon is hidden from screen readers, so say the state in words. */}
            <span className="sr-only">{met ? '(done)' : '(not yet)'}</span>
          </li>
        )
      })}
    </ul>
  )
}
