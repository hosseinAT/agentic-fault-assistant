<script setup lang="ts">
import type { Report } from '../api/types'
import { faultLabel, formatPercent } from '../labels'

defineProps<{ report: Report }>()
</script>

<template>
  <section class="card" aria-labelledby="report-title">
    <h2 id="report-title">Ergebnis</h2>
    <p v-if="report.fault" class="result">{{ faultLabel(report.fault) }} <span class="muted">mit {{ formatPercent(report.confidence) }} Sicherheit</span></p>
    <p v-else class="result">Keine eindeutige Diagnose</p>
    <p v-if="report.unavailableSignals.length" class="muted">Einige Messwerte fehlten: {{ report.unavailableSignals.length }}</p>
    <p v-if="report.safetyNotice" class="notice">{{ report.safetyNotice }}</p>
    <div class="columns">
      <div v-if="report.checks.length">
        <h3>Prüfschritte</h3>
        <ul><li v-for="item in report.checks" :key="item">{{ item }}</li></ul>
      </div>
      <div v-if="report.actions.length">
        <h3>Maßnahmen</h3>
        <ul><li v-for="item in report.actions" :key="item">{{ item }}</li></ul>
      </div>
    </div>
    <p v-if="report.source" class="muted">Quelle: {{ report.source }}</p>
  </section>
</template>

<style scoped>
.result { font-size: 1.25rem; font-weight: 600; margin-top: 0; }
.result .muted { font-size: 1rem; font-weight: 400; }
.columns { margin-bottom: 12px; display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); gap: 0 24px; }
</style>
