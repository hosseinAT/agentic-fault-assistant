import { computed, onScopeDispose, ref, shallowRef, watch, type Ref } from 'vue'
import { api } from '../api/client'
import { followIncident } from '../api/sse'
import type { Hypothesis, Incident, Measurement, Step } from '../api/types'

/** Loads an incident and keeps its steps up to date while the agent is working. */
export function useInvestigation(id: Ref<string>) {
  const incident = shallowRef<Incident | null>(null)
  const steps = ref<Step[]>([])
  const error = ref('')
  let controller = new AbortController()

  const hypotheses = computed<Hypothesis[]>(() => {
    for (const step of [...steps.value].reverse())
      if ('hypotheses' in step.data) return step.data.hypotheses
    return []
  })
  const measurements = computed<Measurement[]>(() =>
    steps.value.flatMap((step) => (step.type === 'observation' && 'series' in step.data ? [step.data] : [])),
  )

  function add(step: Step) {
    // Every run begins with a plan. A second one means the server restarted the investigation.
    if (step.type === 'plan') steps.value = []
    steps.value.push(step)
  }

  async function load() {
    controller.abort()
    const { signal } = (controller = new AbortController())
    incident.value = null
    steps.value = []
    error.value = ''
    try {
      const first = await api.get(id.value)
      if (signal.aborted) return
      incident.value = first
      await followIncident(first.id, { signal, onStep: add })
      if (signal.aborted) return
      const final = await api.get(first.id)
      if (!signal.aborted) incident.value = final
    } catch (cause) {
      if (!signal.aborted) error.value = (cause as Error).message
    }
  }

  async function confirm(fault: string) {
    incident.value = await api.confirm(id.value, fault)
  }

  watch(id, load, { immediate: true })
  onScopeDispose(() => controller.abort())
  return { incident, steps, hypotheses, measurements, error, confirm }
}
