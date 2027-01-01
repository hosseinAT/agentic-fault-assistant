<script setup lang="ts">
import { computed, ref } from 'vue'
import type { Measurement } from '../api/types'
import { formatNumber, formatTime } from '../labels'
import { niceTicks, padRange } from './chart'
import SignalBadge from './SignalBadge.vue'

const props = defineProps<{ measurement: Measurement; from: string; to: string }>()

const W = 360
const H = 150
const M = { top: 10, right: 10, bottom: 22, left: 44 }

const start = computed(() => new Date(props.from).getTime())
const end = computed(() => new Date(props.to).getTime())
const points = computed(() => {
  const { reference, current } = props.measurement.series
  const span = end.value - start.value
  const spread = (values: number[], offset: number) =>
    values.map((value, i) => ({ time: offset + (span * i) / values.length, value }))
  return [...spread(reference, start.value - span), ...spread(current, start.value)]
})
const range = computed(() => padRange([...points.value.map((p) => p.value), props.measurement.reference]))
const x = (time: number) => {
  const first = 2 * start.value - end.value
  return M.left + ((time - first) / (end.value - first)) * (W - M.left - M.right)
}
const y = (value: number) => {
  const [min, max] = range.value
  return H - M.bottom - ((value - min) / (max - min)) * (H - M.top - M.bottom)
}
const path = computed(() => points.value.map((p, i) => `${i ? 'L' : 'M'}${x(p.time).toFixed(1)},${y(p.value).toFixed(1)}`).join(''))
const ticks = computed(() => niceTicks(...range.value))

const active = ref<number | null>(null)
const activePoint = computed(() => (active.value === null ? undefined : points.value[active.value]))

function track(event: PointerEvent) {
  const box = (event.currentTarget as SVGElement).getBoundingClientRect()
  const position = ((event.clientX - box.left) / box.width) * W
  const share = (position - M.left) / (W - M.left - M.right)
  active.value = clamp(Math.round(share * points.value.length))
}
function move(delta: number) {
  active.value = clamp((active.value ?? Math.floor(points.value.length / 2)) + delta)
}
const clamp = (index: number) => Math.max(0, Math.min(points.value.length - 1, index))
</script>

<template>
  <figure class="chart">
    <figcaption>
      <strong>{{ measurement.label }}</strong> <span class="muted">in {{ measurement.unit }}</span>
      <SignalBadge :state="measurement.state" />
    </figcaption>
    <div class="plot">
      <svg
        :viewBox="`0 0 ${W} ${H}`"
        role="img"
        tabindex="0"
        :aria-label="`${measurement.label}: zuletzt ${formatNumber(measurement.current)}, Referenz ${formatNumber(measurement.reference)} ${measurement.unit}`"
        @pointermove="track"
        @pointerleave="active = null"
        @blur="active = null"
        @keydown.left.prevent="move(-1)"
        @keydown.right.prevent="move(1)"
      >
        <rect class="window" :x="x(start)" :y="M.top" :width="x(end) - x(start)" :height="H - M.top - M.bottom" />
        <g v-for="tick in ticks" :key="tick">
          <line class="grid" :x1="M.left" :x2="W - M.right" :y1="y(tick)" :y2="y(tick)" />
          <text :x="M.left - 6" :y="y(tick) + 3" text-anchor="end">{{ formatNumber(tick) }}</text>
        </g>
        <line class="reference" :x1="M.left" :x2="W - M.right" :y1="y(measurement.reference)" :y2="y(measurement.reference)" />
        <path class="line" :d="path" />
        <text :x="x(start)" :y="H - 6" text-anchor="middle">{{ formatTime(start) }}</text>
        <text :x="W - M.right" :y="H - 6" text-anchor="end">{{ formatTime(end) }}</text>
        <g v-if="activePoint">
          <line class="crosshair" :x1="x(activePoint.time)" :x2="x(activePoint.time)" :y1="M.top" :y2="H - M.bottom" />
          <circle class="dot" :cx="x(activePoint.time)" :cy="y(activePoint.value)" r="4" />
        </g>
      </svg>
      <div
        v-if="activePoint"
        class="tooltip"
        :style="x(activePoint.time) > W / 2 ? { left: '48px' } : { right: '12px' }"
      >
        <strong>{{ formatNumber(activePoint.value) }} {{ measurement.unit }}</strong>
        <span class="muted">{{ formatTime(activePoint.time) }}</span>
      </div>
    </div>
  </figure>
</template>

<style scoped>
.chart { margin: 0; min-width: 0; }
figcaption { display: flex; flex-wrap: wrap; gap: 4px 8px; align-items: center; margin-bottom: 4px; }
.plot { position: relative; }
svg { display: block; width: 100%; touch-action: pan-y; }
text { fill: var(--muted); font-size: 11px; font-variant-numeric: tabular-nums; }
.window { fill: var(--series); opacity: 0.07; }
.grid { stroke: var(--line); }
.reference { stroke: var(--muted); stroke-width: 1.5; stroke-dasharray: 6 4; }
.line { fill: none; stroke: var(--series); stroke-width: 2; stroke-linejoin: round; stroke-linecap: round; }
.crosshair { stroke: var(--muted); }
.dot { fill: var(--series); stroke: var(--surface); stroke-width: 2; }
.tooltip { position: absolute; top: 4px; display: flex; gap: 8px; padding: 4px 8px; font-size: 0.85rem; background: var(--surface); border: 1px solid var(--line); border-radius: 4px; pointer-events: none; }
</style>
