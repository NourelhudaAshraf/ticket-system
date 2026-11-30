import ImageGallery from '../../../components/ui/ImageGallery.jsx'
import { formatDateTime } from '../../../utils/format.js'
import { initials, roleBadge } from '../../../utils/roles.js'

// The ticket's messages, oldest first, as chat rows (FR-144). Each row shows an initials avatar, then
// a bubble with the author's name, a role badge (same colors as the top bar), the time, the text with
// its line breaks, and any images. The viewer's own messages are tinted indigo and, from sm (40rem),
// sit on the right; on phones every bubble is full width and own messages say "You" instead.
// Re-open reasons get an amber label and border. The page only renders this when there are comments.
export default function Conversation({ comments, currentUserId }) {
  return (
    <section aria-labelledby="conversation-heading" className="mt-8">
      <h2 id="conversation-heading" className="mb-4 flex items-center gap-2 text-lg font-semibold text-slate-900">
        Conversation
        <span className="rounded-full bg-slate-100 px-2 py-0.5 text-xs font-medium text-slate-600">
          {comments.length} {comments.length === 1 ? 'comment' : 'comments'}
        </span>
      </h2>

      <ol className="space-y-4">
        {comments.map((c) => (
          <CommentRow key={c.id} comment={c} own={c.authorId === currentUserId} />
        ))}
      </ol>
    </section>
  )
}

function CommentRow({ comment: c, own }) {
  // Own messages: indigo tint; a re-open reason adds an amber left border on top of either look.
  const bubble = own ? 'border-indigo-200 bg-indigo-50' : 'border-slate-200 bg-white'
  const reopen = c.isReopenReason ? 'border-l-4 border-l-amber-400' : ''

  return (
    <li className={`flex items-start gap-3 ${own ? 'sm:flex-row-reverse' : ''}`}>
      <span
        aria-hidden="true"
        className={`flex size-9 shrink-0 items-center justify-center rounded-full text-xs font-semibold ${roleBadge[c.authorRole] ?? 'bg-slate-100 text-slate-600'}`}
      >
        {initials(c.authorName)}
      </span>

      <div className={`min-w-0 flex-1 rounded-2xl border p-4 shadow-sm sm:max-w-[85%] sm:flex-none ${bubble} ${reopen}`}>
        <div className="mb-2 flex flex-wrap items-center gap-x-2 gap-y-1 text-sm">
          <span className="font-semibold text-slate-900">{c.authorName}</span>
          {own && <span className="text-xs font-medium text-indigo-700 sm:hidden">(You)</span>}
          <span className={`inline-flex rounded-full px-2 py-0.5 text-xs font-medium ${roleBadge[c.authorRole] ?? ''}`}>
            {c.authorRole}
          </span>
          <time dateTime={c.createdAt} className="text-slate-500">
            {formatDateTime(c.createdAt)}
          </time>
        </div>

        {c.isReopenReason && (
          <p className="mb-2 inline-flex items-center gap-1 rounded-full bg-amber-100 px-2.5 py-0.5 text-xs font-semibold text-amber-800">
            Re-open reason
          </p>
        )}

        {/* A comment can be only images, so the text is shown only when there is some. */}
        {c.body && <p className="text-sm wrap-break-word whitespace-pre-wrap text-slate-700">{c.body}</p>}
        <ImageGallery attachments={c.attachments} />
      </div>
    </li>
  )
}
