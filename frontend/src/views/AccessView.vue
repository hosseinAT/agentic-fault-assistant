<script setup lang="ts">
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { api, apiKey } from '../api/client'

const route = useRoute()
const router = useRouter()
const key = ref('')
const error = ref('')

async function submit() {
  apiKey.set(key.value.trim())
  try {
    await api.statistics()
  } catch (cause) {
    error.value = (cause as Error).message
    return
  }
  // Only paths inside this app, never a full address from the query.
  const next = String(route.query.next ?? '/')
  await router.replace(/^\/(?![/\\])/.test(next) ? next : '/')
}
</script>

<template>
  <form class="card stack access" @submit.prevent="submit">
    <h1>Zugang</h1>
    <label>API-Schlüssel <input v-model="key" type="password" required autocomplete="current-password" /></label>
    <button>Weiter</button>
    <p v-if="error" class="notice" role="alert">{{ error }}</p>
  </form>
</template>

<style scoped>
.access { max-width: 380px; margin: 48px auto; }
</style>
