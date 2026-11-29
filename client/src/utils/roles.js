// Shared look for people: the colored role badge and initials avatar used in the top bar (Layout)
// and in the conversation, so a role always has the same color everywhere.
export const roleBadge = {
  Customer: 'bg-emerald-100 text-emerald-700',
  Agent: 'bg-sky-100 text-sky-700',
  Admin: 'bg-violet-100 text-violet-700',
}

// "Nour Elhoda" → "NE"; "nour" → "N".
export function initials(name) {
  return (name ?? '')
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0].toUpperCase())
    .join('')
}
