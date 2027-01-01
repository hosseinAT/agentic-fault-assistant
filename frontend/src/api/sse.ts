import { ApiError, request } from './client'
import type { Step } from './types'

export interface ServerEvent {
  id: number
  data: string
}

/** Collects text chunks and returns events once their closing blank line has arrived. */
export class SseParser {
  private buffer = ''

  push(chunk: string): ServerEvent[] {
    this.buffer += chunk
    const blocks = this.buffer.split('\n\n')
    this.buffer = blocks.pop() ?? ''
    return blocks.flatMap((block) => {
      const fields = new Map(
        block.split('\n').map((line): [string, string] => {
          const colon = line.indexOf(':')
          return [line.slice(0, colon), line.slice(colon + 1).trimStart()]
        }),
      )
      const data = fields.get('data')
      return data === undefined ? [] : [{ id: Number(fields.get('id')), data }]
    })
  }
}

export interface FollowOptions {
  signal: AbortSignal
  onStep: (step: Step) => void
  retryDelay?: number
  maxFailures?: number
}

/**
 * Follows an investigation until its final step and reconnects where it left off.
 * EventSource is not an option, because it cannot send the API key header.
 */
export async function followIncident(id: string, options: FollowOptions): Promise<void> {
  const { signal, onStep, retryDelay = 1000, maxFailures = 5 } = options
  let last = 0
  for (let failures = 0; failures < maxFailures; failures++) {
    try {
      const response = await request(`/incidents/${encodeURIComponent(id)}/events`, {
        signal,
        headers: { 'Last-Event-ID': String(last) },
      })
      const reader = response.body!.getReader()
      const decoder = new TextDecoder()
      const parser = new SseParser()
      for (;;) {
        const { done, value } = await reader.read()
        if (done) break
        for (const event of parser.push(decoder.decode(value, { stream: true }))) {
          const step = JSON.parse(event.data) as Step
          last = event.id
          failures = 0
          onStep(step)
          if (step.type === 'report' || step.type === 'error') return
        }
      }
    } catch (error) {
      if (signal.aborted) return
      // Waiting does not help if the request itself was refused.
      if (error instanceof ApiError && [401, 404].includes(error.status)) throw error
    }
    await new Promise((resolve) => setTimeout(resolve, retryDelay))
    if (signal.aborted) return
  }
  throw new ApiError(0, 'Die Verbindung zum Server ist abgebrochen.')
}
