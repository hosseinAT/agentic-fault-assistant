<script setup lang="ts">
import { computed } from 'vue'
import { useRouter } from 'vue-router'
import type { Incident } from '../api/types'
import IncidentForm from '../components/IncidentForm.vue'
import IncidentTable from '../components/IncidentTable.vue'
import { usePolling } from '../composables/usePolling'
import { formatPercent } from '../labels'
import { useIncidentStore } from '../stores/incidents'

const store = useIncidentStore()
const router = useRouter()
usePolling(store.refresh, () => (store.hasOpen ? 2000 : 15_000))

const tiles = computed(() => {
  const s = store.statistics
  return [
    { label: 'Untersuchungen', value: s?.total ?? '–' },
    { label: 'Nicht eindeutig', value: s?.inconclusive ?? '–' },
    { label: 'Fehlgeschlagen', value: s?.failed ?? '–' },
    {
      label: 'Trefferquote',
      value: store.fieldAccuracy === null ? '–' : formatPercent(store.fieldAccuracy),
      note: s?.confirmed ? `bestätigte Fälle: ${s.confirmed}` : 'noch keine bestätigten Fälle',
    },
  ]
})
const open = (incident: Incident) => router.push({ name: 'incident', params: { id: incident.id } })
</script>

<template>
  <h1>Übersicht</h1>
  <p v-if="store.error" class="notice" role="alert">{{ store.error }}</p>
  <dl class="tiles">
    <div v-for="tile in tiles" :key="tile.label" class="card">
      <dt>{{ tile.label }}</dt>
      <dd>{{ tile.value }}</dd>
      <dd v-if="tile.note" class="note muted">{{ tile.note }}</dd>
    </div>
  </dl>
  <div class="split">
    <IncidentForm @created="open" />
    <section class="card">
      <h2>Zuletzt gemeldet</h2>
      <IncidentTable v-if="store.incidents.length" :incidents="store.incidents.slice(0, 8)" />
      <p v-else-if="store.loaded" class="muted">Noch keine Störungen. Melde links die erste.</p>
    </section>
  </div>
</template>

<style scoped>
.tiles { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: 16px; margin: 0 0 16px; }
dt { color: var(--muted); } dd { margin: 0; font-size: 1.8rem; font-weight: 600; } .note { font-size: 0.85rem; font-weight: 400; }
</style>
