// The real Worker (ops/email-worker/src/worker.js) behind a local HTTP port, on fakes, for the tests of the
// scripts that call it: scripts/test-backup-offsite.sh. Nothing reaches Cloudflare or a mailbox.
//
//   KV        a Map behind the methods the Worker calls
//   e-mail    a stand-in for the binding that records every message instead of sending it
//   the key   "test-secret" (the Worker's SECRET)
//
//   PORT        port to listen on; 0, the default, picks a free one. The first output line is
//              "listening <port>".
//   HIDE_LISTS  the first N listings leave the newest key out: an eventually consistent store lagging behind
//   MAIL_FAILS  1: the e-mail stand-in refuses every message (E_RECIPIENT_PLAN_RESTRICTED, as Cloudflare's
//              binding does for a recipient that is not verified)
//
//   GET  /_state   what the KV holds: name, size, sha256 and metadata of every key
//   GET  /_sent    { mailCalls, sent }: how many messages were handed over, and the accepted ones
//   POST /_reset   empties both
import { createHash } from 'node:crypto'
import http from 'node:http'
import worker from '../../ops/email-worker/src/worker.js'

const SECRET = 'test-secret'
const hideLists = Number(process.env.HIDE_LISTS ?? 0)
const mailFails = process.env.MAIL_FAILS === '1'
const kv = new Map()
const sent = []
let listCalls = 0
let mailCalls = 0

const BACKUPS = {
  async put(key, value, { metadata } = {}) {
    kv.set(key, { value: Buffer.from(value), metadata })
  },
  async get(key) {
    return kv.has(key) ? kv.get(key).value : null
  },
  async list({ prefix = '' } = {}) {
    listCalls++
    const sorted = [...kv.entries()].filter(([name]) => name.startsWith(prefix)).sort(([a], [b]) => (a < b ? -1 : 1))
    const newest = sorted.at(-1)?.[0]
    const shown = listCalls <= hideLists ? sorted.filter(([name]) => name !== newest) : sorted
    return { keys: shown.map(([name, { metadata }]) => ({ name, metadata })), list_complete: true, cursor: '' }
  },
  async delete(key) {
    kv.delete(key)
  },
}

const EMAIL = {
  async send(message) {
    mailCalls++
    if (mailFails) throw Object.assign(new Error('refused'), { code: 'E_RECIPIENT_PLAN_RESTRICTED' })
    sent.push(message)
    return { messageId: `mail-${sent.length}` }
  },
}

http
  .createServer(async (req, res) => {
    const answer = (status, value) => {
      res.writeHead(status, { 'content-type': 'application/json' })
      res.end(JSON.stringify(value))
    }
    if (req.url === '/_state') {
      const state = [...kv].map(([name, { value, metadata }]) => ({
        name,
        size: value.length,
        sha256: createHash('sha256').update(value).digest('hex'),
        metadata,
      }))
      return answer(200, state)
    }
    if (req.url === '/_sent') return answer(200, { mailCalls, sent })
    if (req.url === '/_reset' && req.method === 'POST') {
      kv.clear()
      sent.length = 0
      mailCalls = 0
      listCalls = 0
      return answer(200, { ok: true })
    }

    const chunks = []
    for await (const chunk of req) chunks.push(chunk)
    const headers = new Headers()
    for (const [name, value] of Object.entries(req.headers)) {
      if (value !== undefined) headers.set(name, Array.isArray(value) ? value.join(', ') : value)
    }
    const body = req.method === 'PUT' || req.method === 'POST' ? Buffer.concat(chunks) : undefined
    const request = new Request(`http://${req.headers.host}${req.url}`, { method: req.method, headers, body })
    const response = await worker.fetch(request, { SECRET, BACKUPS, EMAIL })
    res.writeHead(response.status, Object.fromEntries(response.headers))
    res.end(Buffer.from(await response.arrayBuffer()))
  })
  .listen(Number(process.env.PORT ?? 0), '127.0.0.1', function () {
    process.stdout.write(`listening ${this.address().port}\n`)
  })
