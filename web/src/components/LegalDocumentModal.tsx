import { X } from 'lucide-react'
import { useEffect } from 'react'
import { legalDocuments, type LegalSlug } from '../content/legal'

interface LegalDocumentModalProps {
  slug: LegalSlug
  onClose: () => void
}

/**
 * Shows a legal document's full text as a popup instead of navigating to its page, so the
 * in-progress checkout form behind it is not lost when the user wants to re-read it.
 */
export default function LegalDocumentModal({ slug, onClose }: LegalDocumentModalProps) {
  const document = legalDocuments[slug]

  useEffect(() => {
    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') onClose()
    }
    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [onClose])

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center p-4">
      <button
        type="button"
        aria-label="Kapat"
        className="animate-fade-in absolute inset-0 bg-slate-900/50"
        onClick={onClose}
      />
      <section
        role="dialog"
        aria-modal="true"
        aria-labelledby="legal-modal-title"
        className="animate-pop-in relative max-h-[85vh] w-full max-w-xl overflow-y-auto rounded-2xl bg-white p-5 shadow-float sm:p-6"
      >
        <div className="mb-1 flex items-start justify-between gap-3">
          <h2 id="legal-modal-title" className="text-lg font-bold text-slate-900">
            {document.title}
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Kapat"
            className="icon-btn shrink-0 text-slate-500 hover:bg-slate-100"
          >
            <X className="size-5" aria-hidden="true" />
          </button>
        </div>
        <div className="mt-4 space-y-5">
          {document.sections.map((section) => (
            <section key={section.heading}>
              <h3 className="text-sm font-bold text-slate-900">{section.heading}</h3>
              <p className="mt-1 text-sm leading-relaxed text-slate-700">{section.body}</p>
            </section>
          ))}
        </div>
      </section>
    </div>
  )
}
