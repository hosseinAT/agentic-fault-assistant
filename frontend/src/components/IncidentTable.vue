<script setup lang="ts">
import type { Incident } from '../api/types'
import { faultLabel, formatDateTime } from '../labels'
import StatusBadge from './StatusBadge.vue'

defineProps<{ incidents: Incident[] }>()

function result(incident: Incident): string {
  if (!incident.report) return '–'
  return incident.report.fault ? faultLabel(incident.report.fault) : 'Nicht eindeutig'
}
</script>

<template>
  <div class="scroll">
    <table>
      <thead><tr><th>Maschine</th><th>Beobachtung</th><th>Status</th><th>Ergebnis</th><th>Gemeldet</th></tr></thead>
      <tbody>
        <tr v-for="incident in incidents" :key="incident.id">
          <td class="nowrap"><RouterLink :to="{ name: 'incident', params: { id: incident.id } }">{{ incident.machineId }}</RouterLink></td>
          <td class="symptom" :title="incident.symptom">{{ incident.symptom }}</td>
          <td><StatusBadge :status="incident.status" /></td>
          <td>{{ result(incident) }}</td>
          <td class="nowrap">{{ formatDateTime(incident.createdAt) }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>

<style scoped>
.symptom { max-width: 170px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
</style>
