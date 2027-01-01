import type { IncidentStatus, SignalState } from './api/types'

export const FAULTS: Record<string, string> = {
  no_fault: 'Kein Fehler gefunden',
  bearing_wear: 'Lagerverschleiß',
  lubrication_failure: 'Ausfall der Schmierung',
  hydraulic_leak: 'Leckage im Hydrauliksystem',
  pump_cavitation: 'Kavitation der Hydraulikpumpe',
  motor_overload: 'Mechanische Überlast des Antriebs',
  cooling_failure: 'Ausfall der Ölkühlung',
  sensor_fault: 'Defekter Schwingungssensor',
}

export const faultLabel = (fault: string): string => FAULTS[fault] ?? fault

export const STATUS: Record<IncidentStatus, string> = {
  Queued: 'Wartet',
  Running: 'Läuft',
  Completed: 'Abgeschlossen',
  Failed: 'Fehlgeschlagen',
}

export const SIGNAL_STATE: Record<SignalState, string> = {
  normal: 'Unauffällig',
  high: 'Erhöht',
  low: 'Zu niedrig',
  unstable: 'Schwankend',
  flat: 'Eingefroren',
  unavailable: 'Keine Daten',
}

export const DEMO_MACHINES = [
  'PRESS-07', 'PRESS-08', 'PRESS-09', 'PRESS-10', 'MILL-01', 'MILL-02', 'MILL-03', 'MILL-04',
]

const dateTime = new Intl.DateTimeFormat('de-DE', { dateStyle: 'short', timeStyle: 'short' })
const time = new Intl.DateTimeFormat('de-DE', { hour: '2-digit', minute: '2-digit' })
const number = new Intl.NumberFormat('de-DE', { maximumFractionDigits: 2 })
const percent = new Intl.NumberFormat('de-DE', { style: 'percent', maximumFractionDigits: 0 })

export const formatDateTime = (value: string) => dateTime.format(new Date(value))
export const formatTime = (value: number) => time.format(value)
export const formatNumber = (value: number) => number.format(value)
export const formatPercent = (value: number) => percent.format(value)
