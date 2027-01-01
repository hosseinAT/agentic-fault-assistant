import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { api } from '../api/client'
import type { Incident, NewIncident, Statistics } from '../api/types'

const isOpen = (incident: Incident) => incident.status === 'Queued' || incident.status === 'Running'

export const useIncidentStore = defineStore('incidents', () => {
  const incidents = ref<Incident[]>([])
  const statistics = ref<Statistics | null>(null)
  const loaded = ref(false)
  const error = ref('')

  const hasOpen = computed(() => incidents.value.some(isOpen))
  const fieldAccuracy = computed(() => {
    const s = statistics.value
    return s && s.confirmed > 0 ? s.confirmedCorrect / s.confirmed : null
  })

  async function refresh() {
    try {
      const [list, numbers] = await Promise.all([api.list(), api.statistics()])
      incidents.value = list
      statistics.value = numbers
      error.value = ''
      loaded.value = true
    } catch (cause) {
      error.value = (cause as Error).message
    }
  }

  async function create(body: NewIncident) {
    const incident = await api.create(body)
    incidents.value = [incident, ...incidents.value]
    return incident
  }

  return { incidents, statistics, loaded, error, hasOpen, fieldAccuracy, refresh, create }
})
