import { Fragment } from 'react'

/** **bold**, __bold__ and `code`: the inline marks the support assistant uses. */
const INLINE_MARK = /(\*\*[^*\n]+\*\*|__[^_\n]+__|`[^`\n]+`)/g

/**
 * Renders an assistant reply that may contain light Markdown. Only bold and inline code are turned into
 * elements; "# " heading marks and "* " list bullets are tidied to plain text. Everything is rendered as
 * React text, never as HTML, so a reply cannot inject markup.
 */
export default function ChatText({ text }: { text: string }) {
  const tidied = text
    .replace(/^#{1,6}\s+/gm, '')
    .replace(/^(\s*)[*+]\s+/gm, '$1• ')
    .replace(/^(\s*)-\s+/gm, '$1• ')

  return (
    <>
      {tidied.split(INLINE_MARK).map((part, index) => {
        if (/^(\*\*|__).+(\*\*|__)$/.test(part)) {
          return <strong key={index}>{part.slice(2, -2)}</strong>
        }
        if (/^`.+`$/.test(part)) {
          return (
            <code key={index} className="rounded bg-slate-100 px-1 font-mono text-[0.85em]">
              {part.slice(1, -1)}
            </code>
          )
        }
        return <Fragment key={index}>{part}</Fragment>
      })}
    </>
  )
}
