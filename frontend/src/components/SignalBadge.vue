<script setup lang="ts">
import type { SignalState } from '../api/types'
import { SIGNAL_STATE } from '../labels'

defineProps<{ state: SignalState }>()
const ICON: Record<SignalState, string> = { normal: '✓', high: '↑', low: '↓', unstable: '≈', flat: '–', unavailable: '?' }
</script>

<template>
  <span class="badge" :class="{ alert: state !== 'normal' }"><span aria-hidden="true">{{ ICON[state] }}</span> {{ SIGNAL_STATE[state] }}</span>
</template>
