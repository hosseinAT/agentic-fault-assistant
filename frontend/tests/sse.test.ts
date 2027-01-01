import { afterEach, describe, expect, it, vi } from 'vitest'
import { followIncident, SseParser } from '../src/api/sse'
import type { Step } from '../src/api/types'

const frame = (id: number, type: string) =>
  `id: ${id}\nevent: ${type}\ndata: ${JSON.stringify({ type, message: `Öl ${id}`, data: {}, at: '' })}\n\n`

/** One byte per chunk, the worst case for both the parser and the text decoder. */
function stream(text: string) {
  const bytes = new TextEncoder().encode(text)
  return new Response(
    new ReadableStream({
      start(controller) {
        for (const byte of bytes) controller.enqueue(new Uint8Array([byte]))
        controller.close()
      },
    }),
  )
}

function follow(...responses: (Response | Error)[]) {
  const fetch = vi.fn()
  for (const r of responses) if (r instanceof Error) fetch.mockRejectedValueOnce(r); else fetch.mockResolvedValueOnce(r)
  vi.stubGlobal('fetch', fetch)
  const steps: Step[] = []
  const done = followIncident('1', {
    signal: new AbortController().signal,
    onStep: (s) => steps.push(s),
    retryDelay: 0,
    maxFailures: 3,
  })
  return { fetch, steps, done }
}

afterEach(() => vi.unstubAllGlobals())

describe('SseParser', () => {
  it('waits for the end of an event', () => {
    const parser = new SseParser()
    expect(parser.push(': waiting\n\n')).toEqual([])
    expect(parser.push('id: 4\ndata: {"a"')).toEqual([])
    expect(parser.push(':1}\n\n')).toEqual([{ id: 4, data: '{"a":1}' }])
  })
})

describe('followIncident', () => {
  it('reads events from arbitrarily split chunks', async () => {
    const { steps, done } = follow(stream(frame(1, 'plan') + frame(2, 'report')))
    await done
    expect(steps.map((s) => s.message)).toEqual(['Öl 1', 'Öl 2'])
  })

  it('reconnects after the last event it has seen', async () => {
    const { fetch, steps, done } = follow(stream(frame(1, 'plan')), new Error('offline'), stream(frame(2, 'report')))
    await done
    expect(steps).toHaveLength(2)
    expect(fetch.mock.calls.map((c) => c[1].headers.get('Last-Event-ID'))).toEqual(['0', '1', '1'])
  })

  it('gives up after repeated failures', async () => {
    const { done } = follow(new Error('a'), new Error('b'), new Error('c'))
    await expect(done).rejects.toThrow('abgebrochen')
  })

  it('does not retry a missing incident', async () => {
    const { fetch, done } = follow(new Response(null, { status: 404 }))
    await expect(done).rejects.toThrow('Nicht gefunden')
    expect(fetch).toHaveBeenCalledTimes(1)
  })
})
