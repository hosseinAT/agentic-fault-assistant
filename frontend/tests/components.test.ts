import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../src/App.vue'
import { api, apiKey } from '../src/api/client'
import type { Measurement, Report } from '../src/api/types'
import { niceTicks, padRange } from '../src/components/chart'
import ConfirmationForm from '../src/components/ConfirmationForm.vue'
import ReportCard from '../src/components/ReportCard.vue'
import SignalChart from '../src/components/SignalChart.vue'
import { createAppRouter } from '../src/router'
import { useIncidentStore } from '../src/stores/incidents'

const report: Report = {
  conclusive: true, fault: 'bearing_wear', confidence: 0.98, hypotheses: [], evidence: [], unavailableSignals: [],
  source: 'knowledge/bearing_wear.md', checks: ['Lagerspiel messen'], actions: ['Lager wechseln'], safetyNotice: 'Maschine sichern',
}
const answer = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

beforeEach(() => { sessionStorage.clear(); setActivePinia(createPinia()) })
afterEach(() => vi.unstubAllGlobals())

describe('chart helpers', () => {
  it.each([[0, 10], [1.9, 4.6], [41.7, 47.3], [0, 9.9], [-3, 3], [170, 190], [0.001, 0.004]])('gives round ticks inside %f to %f', (min, max) => {
    const ticks = niceTicks(min, max)
    expect(ticks.length).toBeGreaterThanOrEqual(2)
    expect(ticks.length).toBeLessThanOrEqual(5)
    expect(ticks.every((t) => t >= min && t <= max)).toBe(true)
  })

  it('keeps a usable range for constant values', () => {
    const [min, max] = padRange([5, 5])
    expect(max).toBeGreaterThan(min)
  })
})

describe('SignalChart', () => {
  const measurement: Measurement = {
    signal: 'vibration', label: 'Schwinggeschwindigkeit', unit: 'mm/s', state: 'high', current: 4, reference: 2,
    series: { reference: [2, 2], current: [3, 4] },
  }
  it('shows a value with the keyboard', async () => {
    const chart = mount(SignalChart, { props: { measurement, from: '2026-01-01T08:00:00Z', to: '2026-01-01T09:00:00Z' } })
    expect(chart.find('.tooltip').exists()).toBe(false)
    await chart.find('svg').trigger('keydown', { key: 'ArrowRight' })
    expect(chart.find('.tooltip').text()).toContain('4 mm/s')
  })
})

describe('ReportCard', () => {
  it('shows the diagnosis with its safety notice', () => {
    const text = mount(ReportCard, { props: { report } }).text()
    expect(text).toContain('Lagerverschleiß')
    expect(text).toContain('Maschine sichern')
  })

  it('does not claim a fault when inconclusive', () => {
    const text = mount(ReportCard, { props: { report: { ...report, conclusive: false, fault: null } } }).text()
    expect(text).toContain('Keine eindeutige Diagnose')
    expect(text).not.toContain('Sicherheit')
  })
})

describe('ConfirmationForm', () => {
  it('suggests the diagnosis and reports errors', async () => {
    const save = vi.fn().mockRejectedValue(new Error('Konflikt'))
    const form = mount(ConfirmationForm, { props: { diagnosed: 'bearing_wear', confirmed: null, save } })
    await form.find('form').trigger('submit')
    await flushPromises()
    expect(save).toHaveBeenCalledWith('bearing_wear')
    expect(form.find('[role=alert]').text()).toBe('Konflikt')
  })
})

describe('store', () => {
  it('has no hit rate without confirmed cases', async () => {
    const numbers = { total: 3, completed: 3, failed: 0, inconclusive: 0, confirmed: 0, confirmedCorrect: 0 }
    vi.stubGlobal('fetch', vi.fn(async (url: string) => answer(url.includes('statistics') ? numbers : [])))
    const store = useIncidentStore()
    await store.refresh()
    expect(store.fieldAccuracy).toBeNull()
    numbers.confirmed = 4
    numbers.confirmedCorrect = 3
    await store.refresh()
    expect(store.fieldAccuracy).toBe(0.75)
  })
})

describe('client', () => {
  it('sends the key and explains validation errors', async () => {
    const fetch = vi.fn().mockResolvedValue(answer({ errors: { to: ['Must be after from.'] } }, 400))
    vi.stubGlobal('fetch', fetch)
    apiKey.set('secret')
    await expect(api.statistics()).rejects.toThrow('to: Must be after from.')
    expect(fetch.mock.calls[0]![1].headers.get('X-Api-Key')).toBe('secret')
  })
})

describe('access', () => {
  async function open(path: string) {
    const router = createAppRouter(createMemoryHistory())
    await router.push(path)
    const app = mount(App, { global: { plugins: [createPinia(), router] } })
    await flushPromises()
    return { router, app }
  }

  it('asks for a key after a 401 and returns to the page', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => answer({}, 401)))
    const { router, app } = await open('/incidents')
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('access'))
    await vi.waitFor(() => expect(app.find('input[type=password]').exists()).toBe(true))

    vi.stubGlobal('fetch', vi.fn(async (url: string) => answer(url.includes('statistics') ? {} : [])))
    await app.find('input').setValue('key')
    await app.find('form').trigger('submit')
    await vi.waitFor(() => expect(router.currentRoute.value.fullPath).toBe('/incidents'))
    app.unmount()
  })

  it('ignores a foreign address as return target', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => answer(url.includes('statistics') ? {} : [])))
    const { router, app } = await open('/access?next=//evil.example')
    await vi.waitFor(() => expect(app.find('input').exists()).toBe(true))
    await app.find('input').setValue('key')
    await app.find('form').trigger('submit')
    await vi.waitFor(() => expect(router.currentRoute.value.fullPath).toBe('/'))
    app.unmount()
  })
})
