// ObiKargo outbound e-mail bridge.
//
// The API container has no outbound e-mail provider of its own. Cloudflare "Email Sending" is enabled
// for obikargo.co, and this Worker exposes the account-scoped send_email binding behind a shared
// secret so the .NET API can trigger a delivery with a plain HTTPS call. No Cloudflare credential
// ever reaches the server: only SECRET, which this Worker also holds.
//
// Contract (called only by the ObiKargo API):
//   POST {worker-url}/send
//   header: x-api-key: <SECRET>
//   body:   { "to": "user@example.com", "subject": "...", "html": "..." }
//   200:    { "messageId": "..." }
//
// Deploy: cd ops/email-worker && wrangler deploy   (then wrangler secret put SECRET once)

const MAX_SUBJECT = 998
const MAX_HTML = 128 * 1024
const MAX_TO = 254

const EMAIL_PATTERN = /^[^\s@]{1,64}@[^\s@.]+(\.[^\s@.]+)+$/

/** Minimal shape check so bad input fails fast with a clear status instead of upstream errors. */
function parseRequest(body) {
  const errors = []
  if (typeof body.to !== 'string' || !EMAIL_PATTERN.test(body.to) || body.to.length > MAX_TO) {
    errors.push('to')
  }
  if (typeof body.subject !== 'string' || body.subject.length === 0 || body.subject.length > MAX_SUBJECT) {
    errors.push('subject')
  }
  if (typeof body.html !== 'string' || body.html.length === 0 || body.html.length > MAX_HTML) {
    errors.push('html')
  }
  return errors
}

export default {
  async fetch(request, env) {
    if (request.method !== 'POST') {
      return new Response('Yöntem desteklenmiyor', { status: 405 })
    }
    if (new URL(request.url).pathname !== '/send') {
      return new Response('Bulunamadı', { status: 404 })
    }
    // The secret is set with `wrangler secret put SECRET`; a missing secret must fail closed.
    if (!env.SECRET || request.headers.get('x-api-key') !== env.SECRET) {
      return new Response('Yetkisiz', { status: 403 })
    }

    let body
    try {
      body = await request.json()
    } catch {
      return Response.json({ error: 'Geçersiz JSON gövdesi' }, { status: 400 })
    }

    const invalid = parseRequest(body)
    if (invalid.length > 0) {
      return Response.json({ error: `Geçersiz alan(lar): ${invalid.join(', ')}` }, { status: 400 })
    }

    try {
      const result = await env.EMAIL.send({
        from: 'no-reply@obikargo.co',
        to: body.to,
        subject: body.subject,
        html: body.html,
      })
      return Response.json({ messageId: result.messageId })
    } catch (error) {
      // Surface the upstream code (e.g. rate limits) without leaking the message body.
      return Response.json(
        { error: 'E-posta gönderilemedi', code: error?.code ?? null },
        { status: 502 },
      )
    }
  },
}
