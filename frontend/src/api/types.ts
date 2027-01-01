export type IncidentStatus = 'Queued' | 'Running' | 'Completed' | 'Failed'
export type SignalState = 'normal' | 'high' | 'low' | 'unstable' | 'flat' | 'unavailable'

export interface Hypothesis {
  fault: string
  label: string
  probability: number
}

export interface Report {
  conclusive: boolean
  fault: string | null
  confidence: number
  hypotheses: Hypothesis[]
  evidence: { signal: string; state: string }[]
  unavailableSignals: string[]
  source: string | null
  checks: string[]
  actions: string[]
  safetyNotice: string | null
}

export interface Incident {
  id: string
  machineId: string
  symptom: string
  from: string
  to: string
  createdAt: string
  status: IncidentStatus
  report: Report | null
  confirmedFault: string | null
}

export interface NewIncident {
  machineId: string
  symptom: string
  from: string
  to: string
}

export interface Statistics {
  total: number
  completed: number
  failed: number
  inconclusive: number
  confirmed: number
  confirmedCorrect: number
}

/** Present on every observation except when the signal is unavailable. */
export interface Measurement {
  signal: string
  label: string
  unit: string
  state: SignalState
  current: number
  reference: number
  series: { reference: number[]; current: number[] }
}

interface StepBase {
  message: string
  at: string
}

export type Step =
  | (StepBase & { type: 'plan'; data: { planner: string; hypotheses: Hypothesis[] } })
  | (StepBase & { type: 'tool_call'; data: { signal: string } })
  | (StepBase & {
      type: 'observation'
      data: (Measurement & { hypotheses: Hypothesis[] }) | { signal: string; state: 'unavailable' }
    })
  | (StepBase & { type: 'report'; data: Report })
  | (StepBase & { type: 'error'; data: object })
