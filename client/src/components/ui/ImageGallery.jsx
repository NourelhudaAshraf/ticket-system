import { useState } from 'react'
import Modal from './Modal.jsx'

// The images of a ticket or comment as a grid of thumbnails; clicking one opens it full size in a
// dialog. URLs come signed from the API (only people who can see the ticket get them). Width and
// height are set on every <img> so the page does not jump while the images load. Renders nothing
// when there are no images.
export default function ImageGallery({ attachments }) {
  const [open, setOpen] = useState(null) // the attachment shown full size, or null

  if (!attachments?.length) return null

  return (
    <>
      <ul className="mt-3 grid grid-cols-2 gap-2 sm:grid-cols-3 md:grid-cols-4">
        {attachments.map((a) => (
          <li key={a.url}>
            <button
              type="button"
              onClick={() => setOpen(a)}
              className="block w-full overflow-hidden rounded-lg ring ring-slate-200 transition hover:ring-2 hover:ring-indigo-400 focus-visible:outline focus-visible:outline-offset-[0.125rem] focus-visible:outline-indigo-600"
            >
              {/* Thumbnails are always 320×240 (cropped by Cloudinary). */}
              <img
                src={a.thumbnailUrl}
                alt={a.fileName}
                width={320}
                height={240}
                loading="lazy"
                className="aspect-4/3 h-auto w-full bg-slate-100 object-cover"
              />
            </button>
          </li>
        ))}
      </ul>

      <Modal open={open !== null} onClose={() => setOpen(null)} title={open?.fileName ?? ''} fullScreen>
        {open && (
          <img
            src={open.url}
            alt={open.fileName}
            width={open.width}
            height={open.height}
            className="h-auto max-h-full w-auto max-w-full rounded-lg object-contain shadow-2xl"
          />
        )}
      </Modal>
    </>
  )
}
