// ObiKargo outbound e-mail bridge, and the off-site store of the database backups.
//
// The API container has no outbound e-mail provider of its own. Cloudflare "Email Sending" is enabled
// for obikargo.co, and this Worker exposes the account-scoped send_email binding behind a shared
// secret so the .NET API can trigger a delivery with a plain HTTPS call. No Cloudflare credential
// ever reaches the server: only SECRET, which this Worker also holds.
//
// The same Worker keeps the newest fourteen nightly database backups in a Workers KV namespace.
// scripts/backup-offsite.sh on the server uploads one every night, so a copy of each backup exists
// somewhere else than on the server whose disk it was taken from.
//
// Contract (called only by the ObiKargo API and by the server; every route wants the header
// x-api-key: <SECRET> and answers 403 without it):
//   POST {worker-url}/send
//   body:   { "to": "user@example.com", "subject": "...", "html": "...", "text": "..." (optional) }
//   200:    { "messageId": "..." }
//
//   PUT  {worker-url}/backups/<name>    body: the archive itself, binary
//   200:    { "name": "...", "size": 8653348, "stored": 14 }
//   GET  {worker-url}/backups
//   200:    [ { "name": "...", "size": 8653348, "uploadedAt": "2026-11-29T02:41:03.000Z" }, ... ]  newest first
//   GET  {worker-url}/backups/<name>
//   200:    the bytes as application/gzip, 404 when no such archive is stored
//
//   <name> is obikargo-db-<UTC timestamp>.tar.gz, as scripts/backup-db.sh names it. Every upload
//   deletes the archives beyond the newest fourteen.
//
// Deploy: cd ops/email-worker && wrangler deploy   (then wrangler secret put SECRET once)
// Tests:  cd ops/email-worker && npm test

const MAX_SUBJECT = 998
const MAX_HTML = 128 * 1024
const MAX_TEXT = 128 * 1024
const MAX_TO = 254

const EMAIL_PATTERN = /^[^\s@]{1,64}@[^\s@.]+(\.[^\s@.]+)+$/

// obikargo-db-20261128T013004Z.tar.gz. The timestamp is UTC and fixed-width, so the names sort by time.
const BACKUP_PATTERN = /^obikargo-db-\d{8}T\d{6}Z\.tar\.gz$/
const BACKUP_PREFIX = 'obikargo-db-'
const KEEP_BACKUPS = 14
// Workers KV refuses a value above 25 MiB on the free plan; one archive is about 9 MB.
const MAX_BACKUP_BYTES = 20 * 1024 * 1024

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
  if (body.text !== undefined && (typeof body.text !== 'string' || body.text.length === 0 || body.text.length > MAX_TEXT)) {
    errors.push('text')
  }
  return errors
}

/** The secret is set with `wrangler secret put SECRET`; a missing secret must fail closed. */
function isAuthorized(request, env) {
  return Boolean(env.SECRET) && request.headers.get('x-api-key') === env.SECRET
}

const unauthorized = () => new Response('Yetkisiz', { status: 403 })
const notFound = () => new Response('Bulunamadı', { status: 404 })
const methodNotAllowed = () => new Response('Yöntem desteklenmiyor', { status: 405 })
const tooLarge = () => Response.json({ error: 'Arşiv çok büyük', limit: MAX_BACKUP_BYTES }, { status: 413 })

async function send(request, env) {
  if (request.method !== 'POST') {
    return methodNotAllowed()
  }
  if (!isAuthorized(request, env)) {
    return unauthorized()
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
      ...(body.text === undefined ? {} : { text: body.text }),
    })
    return Response.json({ messageId: result.messageId })
  } catch (error) {
    // Surface the upstream code (e.g. rate limits) without leaking the message body.
    return Response.json(
      { error: 'E-posta gönderilemedi', code: error?.code ?? null },
      { status: 502 },
    )
  }
}

/** Every stored archive, following the cursor the way the KV API pages (a thousand keys at a time). */
async function listBackupKeys(env) {
  const keys = []
  let cursor
  do {
    const page = await env.BACKUPS.list(cursor ? { prefix: BACKUP_PREFIX, cursor } : { prefix: BACKUP_PREFIX })
    keys.push(...page.keys)
    cursor = page.list_complete ? undefined : page.cursor
  } while (cursor)
  return keys
}

async function listBackups(request, env) {
  if (!isAuthorized(request, env)) {
    return unauthorized()
  }
  if (request.method !== 'GET') {
    return methodNotAllowed()
  }

  // The size and time come from the metadata the upload stored, so listing reads no archive.
  const backups = (await listBackupKeys(env)).map((key) => ({
    name: key.name,
    size: key.metadata?.size ?? null,
    uploadedAt: key.metadata?.uploadedAt ?? null,
  }))
  // KV lists keys in lexical order, which is oldest first here.
  backups.reverse()
  return Response.json(backups)
}

async function storeBackup(request, env, name) {
  if (!BACKUP_PATTERN.test(name)) {
    return Response.json({ error: 'Geçersiz yedek adı' }, { status: 400 })
  }
  // A request that states its size is refused before its body is read; one that does not is measured.
  const declared = Number(request.headers.get('content-length'))
  if (declared > MAX_BACKUP_BYTES) {
    return tooLarge()
  }
  const bytes = await request.arrayBuffer()
  if (bytes.byteLength > MAX_BACKUP_BYTES) {
    return tooLarge()
  }
  // An empty body is not an archive, and storing it would replace a good copy with nothing.
  if (bytes.byteLength === 0) {
    return Response.json({ error: 'Boş arşiv' }, { status: 400 })
  }

  const uploadedAt = new Date().toISOString()
  await env.BACKUPS.put(name, bytes, { metadata: { size: bytes.byteLength, uploadedAt } })

  // The listing can lag behind the write (KV is eventually consistent). That costs nothing: a key it
  // does not show yet is kept until the next upload, one it still shows after its deletion is deleted
  // again, and a key it calls too old always has fourteen newer ones.
  const names = (await listBackupKeys(env)).map((key) => key.name).sort().reverse()
  const stale = names.slice(KEEP_BACKUPS)
  await Promise.all(stale.map((staleName) => env.BACKUPS.delete(staleName)))
  return Response.json({ name, size: bytes.byteLength, stored: names.length - stale.length })
}

async function readBackup(env, name) {
  // A key that is not an archive name is no backup, whatever a hand put under the prefix: no lookup.
  if (!BACKUP_PATTERN.test(name)) {
    return notFound()
  }
  const bytes = await env.BACKUPS.get(name, 'arrayBuffer')
  if (bytes === null) {
    return notFound()
  }
  return new Response(bytes, {
    headers: {
      'content-type': 'application/gzip',
      'content-disposition': `attachment; filename="${name}"`,
    },
  })
}

export default {
  async fetch(request, env) {
    const { pathname } = new URL(request.url)

    if (pathname === '/send') {
      return send(request, env)
    }
    if (pathname === '/backups') {
      return listBackups(request, env)
    }
    if (pathname.startsWith('/backups/')) {
      const name = pathname.slice('/backups/'.length)
      // The key is asked for first, whatever the method: without it nobody learns what is stored.
      if (!isAuthorized(request, env)) {
        return unauthorized()
      }
      if (request.method === 'PUT') {
        return storeBackup(request, env, name)
      }
      if (request.method === 'GET') {
        return readBackup(env, name)
      }
      return methodNotAllowed()
    }
    return notFound()
  },
}
