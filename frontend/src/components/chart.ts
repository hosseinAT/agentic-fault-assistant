/** Two to five round axis values that lie inside the range. */
export function niceTicks(min: number, max: number): number[] {
  if (max <= min) return [min]
  const power = 10 ** Math.floor(Math.log10(max - min))
  // The widest round step that still puts two values inside the range.
  for (const factor of [1, 0.5, 0.2, 0.1]) {
    const step = factor * power
    const ticks: number[] = []
    for (let i = Math.ceil(min / step); i * step <= max; i++) ticks.push(Number((i * step).toPrecision(12)))
    if (ticks.length >= 2) return ticks.length > 5 ? ticks.filter((_, i) => i % 2 === 0) : ticks
  }
  return [min]
}

export function padRange(values: number[]): [number, number] {
  const min = Math.min(...values)
  const max = Math.max(...values)
  const pad = (max - min) * 0.1 || Math.abs(max) * 0.05 || 1
  return [min - pad, max + pad]
}
