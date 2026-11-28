import type { ReactNode } from 'react'
import { PageHeader } from './PageHeader'

interface PlaceholderPageProps {
  title: string
  /** One sentence: what will be built on this screen. */
  description: string
  /** API endpoints the screen will read from / write to, e.g. "GET /api/admin/trips". */
  endpoints: string[]
  /** Extra hints for whoever builds the screen (permissions, filters, ...). */
  notes?: string[]
  /** Additional placeholder sections, rendered below the card. */
  children?: ReactNode
}

/**
 * Skeleton body shared by all not-yet-built screens.
 * Replace the usage in a page with the real UI; delete this file when no page uses it.
 */
export function PlaceholderPage({ title, description, endpoints, notes = [], children }: PlaceholderPageProps) {
  return (
    <>
      <PageHeader title={title} />
      <PlaceholderCard description={description} endpoints={endpoints} notes={notes} />
      {children}
    </>
  )
}

interface PlaceholderCardProps {
  /** Optional heading, for a section inside a page. */
  heading?: string
  description: string
  endpoints: string[]
  notes?: string[]
}

export function PlaceholderCard({ heading, description, endpoints, notes = [] }: PlaceholderCardProps) {
  return (
    <section className="rounded-lg border border-dashed border-slate-300 bg-white p-6">
      {heading && <h2 className="mb-2 text-lg font-semibold text-slate-900">{heading}</h2>}
      <p className="text-xs font-semibold tracking-wide text-amber-700 uppercase">Henüz yapılmadı</p>
      <p className="mt-2 max-w-3xl text-slate-700">{description}</p>

      <h3 className="mt-5 text-sm font-semibold text-slate-900">Veri kaynağı</h3>
      <ul className="mt-2 space-y-1">
        {endpoints.map((endpoint) => (
          <li key={endpoint}>
            <code className="rounded bg-slate-100 px-2 py-1 font-mono text-xs break-all text-slate-800">{endpoint}</code>
          </li>
        ))}
      </ul>

      {notes.length > 0 && (
        <>
          <h3 className="mt-5 text-sm font-semibold text-slate-900">Notlar</h3>
          <ul className="mt-2 list-disc space-y-1 pl-5 text-sm text-slate-600">
            {notes.map((note) => (
              <li key={note}>{note}</li>
            ))}
          </ul>
        </>
      )}
    </section>
  )
}
