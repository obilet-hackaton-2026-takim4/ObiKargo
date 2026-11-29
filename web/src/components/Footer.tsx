import { Mail, ShieldCheck } from 'lucide-react'
import { Link } from 'react-router'
import { legalDocuments, legalPath, legalSlugs } from '../content/legal'
import { paths } from '../lib/paths'
import Logo from './Logo'

const serviceLinks = [
  { to: paths.home, label: 'Kargo gönder' },
  { to: paths.tracking(), label: 'Gönderi sorgula' },
]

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
      <h2 className="text-sm font-bold text-white">{title}</h2>
      <ul className="mt-3 space-y-0.5">
        {links.map((link) => (
          <li key={link.to}>
            <Link
              to={link.to}
              className="focus-ring inline-flex min-h-9 items-center rounded text-sm text-brand-100/80 transition-colors hover:text-white"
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
    // Extra bottom padding keeps the last line clear of the floating support button.
    <footer className="mt-10 bg-brand-950 pb-[calc(6rem+env(safe-area-inset-bottom))] text-brand-100/80 sm:pb-[calc(2.5rem+env(safe-area-inset-bottom))]">
      <div className="container-page grid gap-10 py-12 sm:grid-cols-2 lg:grid-cols-5">
        <div className="lg:col-span-2">
          <Logo tone="light" />
          <p className="mt-4 max-w-sm text-sm leading-relaxed">
            Şehirler arası otobüs seferlerinin boş bagaj kapasitesinde, uygun fiyatlı ve takip
            edilebilir kargo gönderimi.
          </p>
          <ul className="mt-5 space-y-2 text-sm">
            <li className="flex items-center gap-2">
              <Mail className="size-4 text-accent-400" aria-hidden="true" />
              <a
                href="mailto:destek@obikargo.co"
                className="focus-ring rounded hover:text-white"
              >
                destek@obikargo.co
              </a>
            </li>
            <li className="flex items-center gap-2">
              <ShieldCheck className="size-4 text-accent-400" aria-hidden="true" />
              Demo ödeme: gerçek tahsilat yapılmaz
            </li>
          </ul>
        </div>
        <FooterLinks title="Hizmetler" links={serviceLinks} />
        <FooterLinks title="Kurumsal" links={companyLinks} />
        <FooterLinks title="Hukuki" links={legalLinks} />
      </div>
      <div className="border-t border-white/10">
        <p className="container-page py-5 text-xs text-brand-100/60">
          © {currentYear} ObiKargo. Bu site bir hackathon projesidir; firma, sefer ve kişi bilgileri
          kurgusaldır.
        </p>
      </div>
    </footer>
  )
}
