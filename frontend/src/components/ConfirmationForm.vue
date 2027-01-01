<script setup lang="ts">
import { ref } from 'vue'
import { FAULTS, faultLabel } from '../labels'

const props = defineProps<{ diagnosed: string | null; confirmed: string | null; save: (fault: string) => Promise<void> }>()

const selected = ref(props.confirmed ?? props.diagnosed ?? '')
const busy = ref(false)
const error = ref('')

async function submit() {
  busy.value = true
  error.value = ''
  try {
    await props.save(selected.value)
  } catch (cause) {
    error.value = (cause as Error).message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <section class="card">
    <h2>Tatsächliche Ursache</h2>
    <p v-if="confirmed" role="status">
      Eingetragen: <strong>{{ faultLabel(confirmed) }}</strong>.
      {{ confirmed === diagnosed ? 'Die Diagnose war richtig.' : 'Die Diagnose stimmte nicht damit überein.' }}
    </p>
    <p v-else class="muted">Was wurde an der Maschine gefunden? Daraus berechnet sich die Trefferquote.</p>
    <form class="inline" @submit.prevent="submit">
      <label>Ursache
        <select v-model="selected" required>
          <option value="" disabled>Bitte wählen</option>
          <option v-for="(label, fault) in FAULTS" :key="fault" :value="fault">{{ label }}</option>
        </select>
      </label>
      <button :disabled="busy">{{ confirmed ? 'Ändern' : 'Eintragen' }}</button>
    </form>
    <p v-if="error" class="notice" role="alert">{{ error }}</p>
  </section>
</template>
