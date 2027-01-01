import type { Incident, NewIncident, Statistics } from './types'

const KEY = 'fault-assistant-api-key'

// sessionStorage, so the key is gone when the tab is closed.
export const apiKey = {
  get: () => sessionStorage.getItem(KEY) ?? '',
  set: (value: string) => sessionStorage.setItem(KEY, value),
}

export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
  ) {
    super(message)
  }
}

let unauthorized = () => {}
export const onUnauthorized = (handler: () => void) => {
  unauthorized = handler
}

interface Problem {
  title?: string
  errors?: Record<string, string[]>
}

export async function request(path: string, init: RequestInit = {}): Promise<Response> {
  const headers = new Headers(init.headers)
  if (apiKey.get()) headers.set('X-Api-Key', apiKey.get())
  if (init.body) headers.set('Content-Type', 'application/json')

  let response: Response
  try {
    response = await fetch(`/api${path}`, { ...init, headers })
  } catch (error) {
    if (init.signal?.aborted) throw error
    throw new ApiError(0, 'Der Server ist nicht erreichbar.')
  }
  if (response.ok) return response

  if (response.status === 401) {
    unauthorized()
    throw new ApiError(401, 'Der API-Schlüssel fehlt oder ist ungültig.')
  }
  if (response.status === 404) throw new ApiError(404, 'Nicht gefunden.')
  if (response.status === 429) throw new ApiError(429, 'Zu viele Anfragen. Bitte kurz warten.')
  const problem: Problem = await response.json().catch(() => ({}))
  const details = Object.entries(problem.errors ?? {}).map(([field, text]) => `${field}: ${text.join(' ')}`)
  throw new ApiError(response.status, details.join(' ') || problem.title || `Fehler ${response.status}`)
}

const json = async <T>(path: string, init?: RequestInit): Promise<T> => (await request(path, init)).json()

export const api = {
  list: (machineId = '') =>
    json<Incident[]>(`/incidents?limit=200${machineId ? `&machineId=${encodeURIComponent(machineId)}` : ''}`),
  get: (id: string) => json<Incident>(`/incidents/${encodeURIComponent(id)}`),
  create: (body: NewIncident) => json<Incident>('/incidents', { method: 'POST', body: JSON.stringify(body) }),
  confirm: (id: string, fault: string) =>
    json<Incident>(`/incidents/${encodeURIComponent(id)}/confirmation`, {
      method: 'PUT',
      body: JSON.stringify({ fault }),
    }),
  statistics: () => json<Statistics>('/statistics'),
}
