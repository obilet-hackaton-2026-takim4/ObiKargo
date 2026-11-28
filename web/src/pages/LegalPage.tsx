import Notice from '../components/Notice'
import PageHeader from '../components/PageHeader'
import { legalDocuments, type LegalDocument, type LegalSlug } from '../content/legal'
import { useDocumentMeta } from '../hooks/useDocumentMeta'

/** Generic renderer for every legal page; the text lives in src/content/legal.ts. */
export default function LegalPage({ slug }: { slug: LegalSlug }) {
  const document: LegalDocument = legalDocuments[slug]
  useDocumentMeta(document.title, document.description)

  return (
    <article>
      <PageHeader title={document.title} />
      <Notice tone="warning" title="Örnek metin">
        <p>
          Bu metin hackathon için hazırlanmış örnek bir metindir; hukuki geçerliliği yoktur.
        </p>
      </Notice>
      <div className="card mt-6 space-y-5">
        {document.sections.map((section) => (
          <section key={section.heading}>
            <h2 className="font-semibold text-slate-900">{section.heading}</h2>
            <p className="mt-1 text-slate-700">{section.body}</p>
          </section>
        ))}
      </div>
    </article>
  )
}
