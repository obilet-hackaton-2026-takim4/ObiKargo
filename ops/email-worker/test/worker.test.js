// Behaviour of the Worker under Node's own test runner (npm test): no framework, no dependencies, nothing
// sent anywhere. The KV namespace is a Map behind the handful of methods the Worker calls.
import { describe, it } from 'node:test'
import assert from 'node:assert/strict'
import worker from '../src/worker.js'

const SECRET = 'a-shared-secret'
const BASE = 'https://obikargo-email.example.workers.dev'
const MAX_BYTES = 20 * 1024 * 1024
const KEEP = 14

/** The n-th archive, obikargo-db-20261101T0000SSZ.tar.gz: the later the night, the later the name sorts. */
const archive = (n) => {
  const timestamp = new Date(Date.UTC(2026, 10, 1) + n * 1000).toISOString().replace(/[-:]/g, '').replace('.000', '')
  return `obikargo-db-${timestamp}.tar.gz`
}

/**
 * The part of the Workers KV API the Worker uses, over a Map. `list` pages like the real one does: keys in
 * lexical order, at most `pageSize` of them, then list_complete: false and a cursor for the rest.
 */
function fakeKv({ pageSize = 1000 } = {}) {
  const entries = new Map()
  const namespace = {
    entries,
    async put(key, value, { metadata } = {}) {
      entries.set(key, { value: value.slice(0), metadata })
    },
    async getWithMetadata(key, { type } = {}) {
      const entry = entries.get(key)
      if (!entry) return { value: null, metadata: null }
      // The real namespace answers in the type asked for; only binary values are used here.
      return { value: type === 'arrayBuffer' ? entry.value.slice(0) : entry.value, metadata: entry.metadata ?? null }
    },
    async get(key, options) {
      return (await namespace.getWithMetadata(key, typeof options === 'string' ? { type: options } : options)).value
    },
    async list({ prefix = '', cursor } = {}) {
      const names = [...entries.keys()].filter((name) => name.startsWith(prefix)).sort()
      const from = cursor ? Number(cursor) : 0
      const to = Math.min(from + pageSize, names.length)
      return {
        keys: names.slice(from, to).map((name) => {
          const { metadata } = entries.get(name)
          return metadata === undefined ? { name } : { name, metadata }
        }),
        list_complete: to >= names.length,
        cursor: to >= names.length ? '' : String(to),
      }
    },
    async delete(key) {
      entries.delete(key)
    },
  }
  return namespace
}

/** Fills the namespace with `count` one-byte archives, as if that many nights in a row had been uploaded. */
async function seed(kv, from, count) {
  for (let n = from; n < from + count; n++) {
    const metadata = { size: 1, uploadedAt: '2026-11-28T02:41:00.000Z' }
    await kv.put(archive(n), new Uint8Array([1]).buffer, { metadata })
  }
}

/** The stored keys in lexical order, the way a listing shows them. */
const storedNames = (kv) => [...kv.entries.keys()].sort()

/**
 * Calls the Worker the way a client would: `key: null` leaves the x-api-key header out, `secret: null` is a
 * Worker without a secret.
 */
function call(method, path, { key = SECRET, body, headers = {}, kv = fakeKv(), email, secret = SECRET } = {}) {
  const request = new Request(BASE + path, {
    method,
    body,
    headers: { ...(key === null ? {} : { 'x-api-key': key }), ...headers },
  })
  return worker.fetch(request, { SECRET: secret ?? undefined, BACKUPS: kv, EMAIL: email })
}

const upload = (name, bytes = new Uint8Array([1, 2, 3]), options = {}) =>
  call('PUT', `/backups/${name}`, { body: bytes, headers: { 'content-type': 'application/gzip' }, ...options })

describe('POST /send', () => {
  const mail = { to: 'user@example.com', subject: 'Siparişiniz alındı', html: '<p>Teşekkürler</p>', text: 'Teşekkürler' }
  const send = (options = {}) =>
    call('POST', '/send', { body: JSON.stringify(mail), headers: { 'content-type': 'application/json' }, ...options })

  it('sends through the EMAIL binding and answers with the message id', async () => {
    const sent = []
    const email = { send: async (message) => { sent.push(message); return { messageId: 'id-1' } } }
    const response = await send({ email })
    assert.equal(response.status, 200)
    assert.deepEqual(await response.json(), { messageId: 'id-1' })
    assert.deepEqual(sent, [{ from: 'no-reply@obikargo.co', ...mail }])
  })
  it('keeps the legacy HTML-only request valid', async () => {
    const { text: _, ...legacy } = mail
    const sent = []
    const response = await send({
      body: JSON.stringify(legacy),
      email: { send: async (message) => { sent.push(message); return { messageId: 'id-2' } } },
    })
    assert.equal(response.status, 200)
    assert.deepEqual(sent, [{ from: 'no-reply@obikargo.co', ...legacy }])
  })

  it('answers 400 naming the fields that are not valid', async () => {
    const response = await call('POST', '/send', {
      body: JSON.stringify({ to: 'not-an-address', subject: '', html: '<p>Merhaba</p>' }),
    })
    assert.equal(response.status, 400)
    assert.deepEqual(await response.json(), { error: 'Geçersiz alan(lar): to, subject' })
  })

  it('answers 400 for a body that is not JSON', async () => {
    const response = await call('POST', '/send', { body: 'not json' })
    assert.equal(response.status, 400)
    assert.deepEqual(await response.json(), { error: 'Geçersiz JSON gövdesi' })
  })

  it('answers 502 with the code of the binding when the message is refused', async () => {
    const refusal = Object.assign(new Error('refused'), { code: 'E_RECIPIENT_PLAN_RESTRICTED' })
    const response = await send({ email: { send: async () => { throw refusal } } })
    assert.equal(response.status, 502)
    assert.deepEqual(await response.json(), { error: 'E-posta gönderilemedi', code: 'E_RECIPIENT_PLAN_RESTRICTED' })
  })

  it('answers 405 for every method but POST', async () => {
    assert.equal((await call('GET', '/send')).status, 405)
  })
})

describe('the x-api-key header', () => {
  const ROUTES = [
    ['POST', '/send', { body: JSON.stringify({ to: 'user@example.com', subject: 'Konu', html: '<p>Merhaba</p>' }) }],
    ['PUT', `/backups/${archive(0)}`, { body: new Uint8Array([1]) }],
    ['GET', '/backups', {}],
    ['GET', `/backups/${archive(0)}`, {}],
  ]

  for (const [method, path, options] of ROUTES) {
    const what = `${method} ${path.startsWith('/backups/') ? '/backups/<name>' : path}`
    it(`${what} answers 403 without the header, with a wrong key, or when the Worker has no secret`, async () => {
      const kv = fakeKv()
      const sent = []
      const email = { send: async (message) => { sent.push(message); return { messageId: 'id-1' } } }
      for (const refused of [{ key: null }, { key: 'another-key' }, { secret: null }]) {
        const response = await call(method, path, { ...options, ...refused, kv, email })
        assert.equal(response.status, 403, `${method} ${what} with ${JSON.stringify(refused)}`)
      }
      assert.deepEqual(sent, [])
      assert.deepEqual(storedNames(kv), [])
    })
  }

  it('is checked before the request is judged: an upload without the key is refused, not found invalid', async () => {
    const response = await call('PUT', '/backups/not-an-archive-name', { key: null, body: new Uint8Array([1]) })
    assert.equal(response.status, 403)
  })
})

describe('PUT /backups/<name>', () => {
  it('stores the body under its name, with its size and the time as metadata', async () => {
    const kv = fakeKv()
    const response = await upload(archive(0), new Uint8Array([1, 2, 3]), { kv })
    assert.equal(response.status, 200)
    assert.deepEqual(await response.json(), { name: archive(0), size: 3, stored: 1 })

    const { value, metadata } = kv.entries.get(archive(0))
    assert.deepEqual([...new Uint8Array(value)], [1, 2, 3])
    assert.equal(metadata.size, 3)
    // An ISO 8601 moment from now, give or take the seconds the upload took.
    assert.ok(Math.abs(Date.parse(metadata.uploadedAt) - Date.now()) < 60_000, metadata.uploadedAt)
  })

  it('answers 400 for a name that is not an archive name, and stores nothing', async () => {
    const kv = fakeKv()
    const names = [
      'backup.tar.gz',
      'obikargo-db-20261128T013004Z.zip',
      'obikargo-db-20261128T013004Z.tar.gz.bak',
      'obikargo-db-20261128t013004z.tar.gz',
      'obikargo-db-20261128T013004Z.tar.gz/',
      '..%2Fobikargo-db-20261128T013004Z.tar.gz',
      '',
    ]
    for (const name of names) {
      const response = await upload(name, new Uint8Array([1]), { kv })
      assert.equal(response.status, 400, `PUT /backups/${name}`)
    }
    assert.deepEqual(storedNames(kv), [])
  })

  it('answers 413 above 20 MiB without storing anything', async () => {
    // A request that announces its size is refused before its body is read.
    const announced = fakeKv()
    const tooBig = { 'content-type': 'application/gzip', 'content-length': String(MAX_BYTES + 1) }
    const first = await call('PUT', `/backups/${archive(0)}`, {
      body: new Uint8Array([1]),
      headers: tooBig,
      kv: announced,
    })
    assert.equal(first.status, 413)
    assert.deepEqual(storedNames(announced), [])

    // One that does not (chunked) is measured instead.
    const measured = fakeKv()
    const second = await upload(archive(0), new Uint8Array(MAX_BYTES + 1), { kv: measured })
    assert.equal(second.status, 413)
    assert.deepEqual(storedNames(measured), [])
  })

  it('accepts exactly 20 MiB', async () => {
    const response = await upload(archive(0), new Uint8Array(MAX_BYTES))
    assert.equal(response.status, 200)
    assert.deepEqual(await response.json(), { name: archive(0), size: MAX_BYTES, stored: 1 })
  })

  it('answers 400 for an empty body, so that a good copy is never replaced with nothing', async () => {
    const kv = fakeKv()
    await seed(kv, 0, 1)
    const response = await upload(archive(0), new Uint8Array(0), { kv })
    assert.equal(response.status, 400)
    assert.equal(kv.entries.get(archive(0)).value.byteLength, 1)
  })

  it('replaces an archive that is uploaded again under the same name', async () => {
    const kv = fakeKv()
    await upload(archive(0), new Uint8Array([1, 2, 3]), { kv })
    const response = await upload(archive(0), new Uint8Array([9, 9]), { kv })
    assert.deepEqual(await response.json(), { name: archive(0), size: 2, stored: 1 })
    assert.equal(kv.entries.get(archive(0)).metadata.size, 2)
  })

  it('keeps the newest 14 archives, deletes the older ones and leaves other keys alone', async () => {
    const kv = fakeKv()
    await seed(kv, 0, KEEP)
    await kv.put('README', new Uint8Array([1]).buffer)

    const response = await upload(archive(KEEP), new Uint8Array([2]), { kv })
    assert.equal(response.status, 200)
    assert.deepEqual(await response.json(), { name: archive(KEEP), size: 1, stored: KEEP })
    assert.deepEqual(storedNames(kv), ['README', ...Array.from({ length: KEEP }, (_, i) => archive(i + 1))])
  })

  it('sees every page of the listing before it decides what is old', async () => {
    const kv = fakeKv({ pageSize: 5 })
    await seed(kv, 0, KEEP)
    const response = await upload(archive(KEEP), new Uint8Array([2]), { kv })
    assert.deepEqual(await response.json(), { name: archive(KEEP), size: 1, stored: KEEP })
    assert.deepEqual(storedNames(kv), Array.from({ length: KEEP }, (_, i) => archive(i + 1)))
  })

  it('does not keep an archive that is older than the fourteen already stored', async () => {
    const kv = fakeKv()
    await seed(kv, 0, KEEP)
    const response = await upload(archive(-1), new Uint8Array([2]), { kv })
    assert.deepEqual(await response.json(), { name: archive(-1), size: 1, stored: KEEP })
    assert.ok(!storedNames(kv).includes(archive(-1)))
  })
})

describe('GET /backups', () => {
  it('lists the archives newest first, each with its size and upload time', async () => {
    const kv = fakeKv()
    // Stored out of order, next to a key that is no archive.
    for (const [n, size] of [[2, 30], [0, 10], [1, 20]]) {
      const metadata = { size, uploadedAt: `2026-11-0${n + 1}T02:41:00.000Z` }
      await kv.put(archive(n), new Uint8Array([1]).buffer, { metadata })
    }
    await kv.put('README', new Uint8Array([1]).buffer)

    const response = await call('GET', '/backups', { kv })
    assert.equal(response.status, 200)
    assert.match(response.headers.get('content-type'), /^application\/json/)
    assert.deepEqual(await response.json(), [
      { name: archive(2), size: 30, uploadedAt: '2026-11-03T02:41:00.000Z' },
      { name: archive(1), size: 20, uploadedAt: '2026-11-02T02:41:00.000Z' },
      { name: archive(0), size: 10, uploadedAt: '2026-11-01T02:41:00.000Z' },
    ])
  })

  it('lists every page', async () => {
    const kv = fakeKv({ pageSize: 4 })
    await seed(kv, 0, KEEP)
    const listing = await (await call('GET', '/backups', { kv })).json()
    assert.deepEqual(listing.map((entry) => entry.name), Array.from({ length: KEEP }, (_, i) => archive(KEEP - 1 - i)))
  })

  it('answers an empty array when nothing is stored', async () => {
    const response = await call('GET', '/backups')
    assert.equal(response.status, 200)
    assert.deepEqual(await response.json(), [])
  })

  it('answers 405 for every method but GET', async () => {
    assert.equal((await call('POST', '/backups', { body: '{}' })).status, 405)
    assert.equal((await call('PUT', '/backups', { body: 'x' })).status, 405)
  })
})

describe('GET /backups/<name>', () => {
  it('answers the stored bytes as a gzip attachment under the archive name', async () => {
    const kv = fakeKv()
    await upload(archive(0), new Uint8Array([0, 1, 2, 253, 254, 255]), { kv })
    const response = await call('GET', `/backups/${archive(0)}`, { kv })
    assert.equal(response.status, 200)
    assert.equal(response.headers.get('content-type'), 'application/gzip')
    assert.equal(response.headers.get('content-disposition'), `attachment; filename="${archive(0)}"`)
    assert.deepEqual([...new Uint8Array(await response.arrayBuffer())], [0, 1, 2, 253, 254, 255])
  })

  it('answers 404 for an archive that is not stored, or whose name cannot be one', async () => {
    const kv = fakeKv()
    await upload(archive(0), new Uint8Array([1]), { kv })
    for (const name of [archive(1), '..', '..%2Fetc%2Fpasswd', `${archive(0)}/`]) {
      const response = await call('GET', `/backups/${name}`, { kv })
      assert.equal(response.status, 404, `GET /backups/${name}`)
    }
  })

  it('answers 404 for a key under the prefix that is not an archive name, even though it is stored', async () => {
    // Only the Worker is meant to write here, but wrangler can: whatever a hand put there is no backup.
    const kv = fakeKv()
    await kv.put('obikargo-db-notes', new Uint8Array([1]).buffer)
    const response = await call('GET', '/backups/obikargo-db-notes', { kv })
    assert.equal(response.status, 404)
  })

  it('answers 405 for every method but GET and PUT, and deletes nothing', async () => {
    const kv = fakeKv()
    await upload(archive(0), new Uint8Array([1]), { kv })
    const response = await call('DELETE', `/backups/${archive(0)}`, { kv })
    assert.equal(response.status, 405)
    assert.deepEqual(storedNames(kv), [archive(0)])
  })
})

describe('paths that are no route', () => {
  it('answer 404, whatever the method and the key', async () => {
    const paths = [['GET', '/'], ['POST', '/health'], ['GET', '/send/'], ['GET', '/backupsx'], ['GET', '/Backups']]
    for (const [method, path] of paths) {
      const response = await call(method, path, { ...(method === 'POST' ? { body: '{}' } : {}) })
      assert.equal(response.status, 404, `${method} ${path}`)
    }
  })
})
