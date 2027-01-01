<script setup lang="ts">
import type { Hypothesis } from '../api/types'
import { formatPercent } from '../labels'

defineProps<{ hypotheses: Hypothesis[] }>()
</script>

<template>
  <ol class="bars">
    <li v-for="h in hypotheses" :key="h.fault">
      <span>{{ h.label }}</span>
      <span class="value">{{ formatPercent(h.probability) }}</span>
      <span class="track"><span class="fill" :style="{ width: `${h.probability * 100}%` }" /></span>
    </li>
  </ol>
</template>

<style scoped>
.bars { list-style: none; margin: 0; padding: 0; display: grid; gap: 14px; }
li { display: grid; grid-template-columns: 1fr auto; gap: 4px 12px; }
.value { font-variant-numeric: tabular-nums; font-weight: 600; }
.track { grid-column: 1 / -1; height: 10px; background: var(--line); border-radius: 0 4px 4px 0; }
.fill { display: block; height: 100%; background: var(--series); border-radius: 0 4px 4px 0; transition: width 0.3s; }
@media (prefers-reduced-motion: reduce) { .fill { transition: none; } }
</style>
