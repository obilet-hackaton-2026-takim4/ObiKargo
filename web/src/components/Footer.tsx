import { Link } from 'react-router'
import { legalDocuments, legalPath, legalSlugs } from '../content/legal'
import { paths } from '../lib/paths'

const companyLinks = [
  { to: paths.about, label: 'Hakkımızda' },
  { to: paths.contact, label: 'İletişim' },
]

const legalLinks = legalSlugs.map((slug) => ({
  to: legalPath(slug),
  label: legalDocuments[slug].title,
}))

// Evaluated once at load time; components must stay pure (no Date calls during render).
const currentYear = new Date().getFullYear()

function FooterLinks({ title, links }: { title: string; links: { to: string; label: string }[] }) {
  return (
    <nav aria-label={title}>
      <h2 className="text-sm font-semibold text-slate-900">{title}</h2>
      <ul className="mt-2">
        {links.map((link) => (
          <li key={link.to}>
            <Link
              to={link.to}
              className="inline-flex min-h-9 items-center text-sm text-slate-600 hover:text-brand-700 hover:underline"
            >
              {link.label}
            </Link>
          </li>
        ))}
      </ul>
    </nav>
  )
}

export default function Footer() {
  return (
    // Extra bottom padding keeps the last links clear of the floating support button.
    <footer className="border-t border-slate-200 bg-white pb-20">
      <div className="mx-auto grid w-full max-w-5xl gap-8 px-4 py-8 sm:grid-cols-3 sm:px-6">
        <div>
          <p className="text-lg font-bold text-brand-700">ObiKargo</p>
          <p className="mt-2 text-sm text-slate-600">
            Şehirler arası otobüs seferlerinin boş bagaj kapasitesinde kargo gönderimi.
          </p>
        </div>
        <FooterLinks title="Kurumsal" links={companyLinks} />
        <FooterLinks title="Hukuki" links={legalLinks} />
      </div>
      <p className="mx-auto w-full max-w-5xl px-4 text-xs text-slate-500 sm:px-6">
        © {currentYear} ObiKargo. Bu site bir hackathon projesidir.
      </p>
    </footer>
  )
}
