import Notice from '../components/Notice'
import PageHeader from '../components/PageHeader'
import { legalDocuments, type LegalDocument, type LegalSlug } from '../content/legal'
import { useDocumentMeta } from '../hooks/useDocumentMeta'

/** Generic renderer for every legal page; the text lives in src/content/legal.ts. */
export default function LegalPage({ slug }: { slug: LegalSlug }) {
  const document: LegalDocument = legalDocuments[slug]
  useDocumentMeta(document.title, document.description)

  return (
    <article className="container-page max-w-3xl py-8 sm:py-12">
      <PageHeader title={document.title} eyebrow="Hukuki" />
      <Notice tone="info" title="Hackathon notu">
        <p>
          Bu metinler hackathon projesi kapsamında hazırlanmıştır; hukuki danışma niteliği taşımaz.
        </p>
      </Notice>
      <div className="card mt-6 space-y-6">
        {document.sections.map((section) => (
          <section key={section.heading}>
            <h2 className="text-lg font-bold text-slate-900">{section.heading}</h2>
            <p className="mt-1.5 leading-relaxed text-slate-700">{section.body}</p>
          </section>
        ))}
      </div>
    </article>
  )
}
