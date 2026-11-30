// A red box at the top of a form for server messages that belong to no single field (FR-141), e.g.
// "Email or password is incorrect." or "We could not store your images.". Pass the leftover messages
// returned by applyServerErrors. Renders nothing when there are none.
export default function FormErrorSummary({ messages }) {
  if (!messages?.length) return null

  return (
    <div role="alert" className="rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
      {messages.length === 1 ? (
        <p>{messages[0]}</p>
      ) : (
        <ul className="list-disc space-y-0.5 pl-5">
          {messages.map((message) => (
            <li key={message}>{message}</li>
          ))}
        </ul>
      )}
    </div>
  )
}
