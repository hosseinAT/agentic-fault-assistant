<script setup lang="ts">
import { toRef } from 'vue'
import ConfirmationForm from '../components/ConfirmationForm.vue'
import HypothesisBars from '../components/HypothesisBars.vue'
import ReportCard from '../components/ReportCard.vue'
import SignalBadge from '../components/SignalBadge.vue'
import SignalChart from '../components/SignalChart.vue'
import StatusBadge from '../components/StatusBadge.vue'
import { useInvestigation } from '../composables/useInvestigation'
import { formatDateTime, formatNumber } from '../labels'

const props = defineProps<{ id: string }>()
const { incident, steps, hypotheses, measurements, error, confirm } = useInvestigation(toRef(props, 'id'))
</script>

<template>
  <p><RouterLink to="/incidents">Alle Störungen</RouterLink></p>
  <p v-if="error" class="notice" role="alert">{{ error }}</p>
  <template v-if="incident">
    <header>
      <h1>{{ incident.machineId }} <StatusBadge :status="incident.status" /></h1>
      <p>{{ incident.symptom }}</p>
      <p class="muted">Zeitraum {{ formatDateTime(incident.from) }} bis {{ formatDateTime(incident.to) }}</p>
    </header>

    <ReportCard v-if="incident.report" :report="incident.report" />

    <div class="split">
      <section class="card">
        <h2>Hypothesen</h2>
        <HypothesisBars v-if="hypotheses.length" :hypotheses="hypotheses" />
        <p v-else class="muted">Die Untersuchung hat noch nicht begonnen.</p>
      </section>
      <section class="card">
        <h2>Verlauf</h2>
        <ol class="steps" aria-live="polite">
          <template v-for="(step, index) in steps" :key="index">
            <li v-if="step.type !== 'tool_call'">{{ step.type === 'report' ? `Ergebnis: ${step.message}` : step.message }}</li>
          </template>
        </ol>
      </section>
    </div>

    <section v-if="measurements.length" class="card">
      <h2>Messwerte</h2>
      <p class="muted">Hinterlegt ist der Störungszeitraum. Die gestrichelte Linie zeigt den Referenzwert aus der Zeit davor.</p>
      <div class="charts">
        <SignalChart v-for="m in measurements" :key="m.signal" :measurement="m" :from="incident.from" :to="incident.to" />
      </div>
      <details>
        <summary>Als Tabelle anzeigen</summary>
        <div class="scroll">
          <table>
            <thead><tr><th>Messwert</th><th>Referenz</th><th>Zuletzt</th><th>Einheit</th><th>Bewertung</th></tr></thead>
            <tbody>
              <tr v-for="m in measurements" :key="m.signal">
                <td>{{ m.label }}</td><td>{{ formatNumber(m.reference) }}</td><td>{{ formatNumber(m.current) }}</td>
                <td>{{ m.unit }}</td><td><SignalBadge :state="m.state" /></td>
              </tr>
            </tbody>
          </table>
        </div>
      </details>
    </section>

    <ConfirmationForm
      v-if="incident.report"
      :key="incident.id"
      :diagnosed="incident.report.fault"
      :confirmed="incident.confirmedFault"
      :save="confirm"
    />
  </template>
  <p v-else-if="!error" class="muted">Wird geladen …</p>
</template>

<style scoped>
.steps { margin: 0; padding-left: 20px; } .steps li { padding: 3px 0; }
.charts { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(300px, 100%), 1fr)); gap: 24px; align-items: end; margin-bottom: 16px; }
</style>
