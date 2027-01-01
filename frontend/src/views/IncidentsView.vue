<script setup lang="ts">
import { computed, ref } from 'vue'
import type { IncidentStatus } from '../api/types'
import IncidentTable from '../components/IncidentTable.vue'
import { usePolling } from '../composables/usePolling'
import { STATUS } from '../labels'
import { useIncidentStore } from '../stores/incidents'

const store = useIncidentStore()
usePolling(store.refresh, () => (store.hasOpen ? 2000 : 15_000))

const machine = ref('')
const status = ref<IncidentStatus | ''>('')
const machines = computed(() => [...new Set(store.incidents.map((i) => i.machineId))].sort())
const filtered = computed(() =>
  store.incidents.filter(
    (i) => (!machine.value || i.machineId === machine.value) && (!status.value || i.status === status.value),
  ),
)
</script>

<template>
  <h1>Störungen</h1>
  <p v-if="store.error" class="notice" role="alert">{{ store.error }}</p>
  <div class="inline filters">
    <label>Maschine
      <select v-model="machine"><option value="">Alle</option><option v-for="m in machines" :key="m">{{ m }}</option></select>
    </label>
    <label>Status
      <select v-model="status"><option value="">Alle</option><option v-for="(label, key) in STATUS" :key="key" :value="key">{{ label }}</option></select>
    </label>
  </div>
  <section class="card">
    <IncidentTable v-if="filtered.length" :incidents="filtered" />
    <p v-else-if="store.loaded" class="muted">Keine passenden Störungen.</p>
    <p v-if="store.incidents.length === 200" class="muted">Angezeigt werden die 200 neuesten Störungen.</p>
  </section>
</template>

<style scoped>
.filters { margin-bottom: 16px; }
</style>
