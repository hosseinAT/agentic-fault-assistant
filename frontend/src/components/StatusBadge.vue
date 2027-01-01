<script setup lang="ts">
import type { IncidentStatus } from '../api/types'
import { STATUS } from '../labels'

defineProps<{ status: IncidentStatus }>()
const ICON: Record<IncidentStatus, string> = { Queued: '○', Running: '◐', Completed: '✓', Failed: '!' }
</script>

<template>
  <span class="badge" :class="{ alert: status === 'Failed' }"><span aria-hidden="true">{{ ICON[status] }}</span> {{ STATUS[status] }}</span>
</template>
