<script setup lang="ts">
import { ref } from 'vue'
import type { Incident } from '../api/types'
import { DEMO_MACHINES } from '../labels'
import { useIncidentStore } from '../stores/incidents'

const emit = defineEmits<{ created: [incident: Incident] }>()
const store = useIncidentStore()

const machineId = ref('PRESS-07')
const symptom = ref('')
const hours = ref(1)
const busy = ref(false)
const error = ref('')

async function submit() {
  busy.value = true
  error.value = ''
  const to = new Date()
  const from = new Date(to.getTime() - hours.value * 3_600_000)
  try {
    emit('created', await store.create({
      machineId: machineId.value.trim(),
      symptom: symptom.value,
      from: from.toISOString(),
      to: to.toISOString(),
    }))
  } catch (cause) {
    error.value = (cause as Error).message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <form class="card stack" @submit.prevent="submit">
    <h2>Störung melden</h2>
    <label>Maschine
      <input v-model="machineId" list="machines" required maxlength="64" pattern="[A-Za-z0-9_\-]+" />
    </label>
    <datalist id="machines"><option v-for="m in DEMO_MACHINES" :key="m" :value="m" /></datalist>
    <label>Beobachtung
      <textarea v-model="symptom" required minlength="3" maxlength="2000" rows="3" placeholder="Zum Beispiel: Ungewöhnliche Vibration am Hauptlager" />
    </label>
    <label>Zeitraum
      <select v-model.number="hours">
        <option :value="1">Letzte Stunde</option>
        <option :value="8">Letzte 8 Stunden</option>
        <option :value="24">Letzte 24 Stunden</option>
      </select>
    </label>
    <button :disabled="busy">Untersuchung starten</button>
    <p v-if="error" class="notice" role="alert">{{ error }}</p>
  </form>
</template>
