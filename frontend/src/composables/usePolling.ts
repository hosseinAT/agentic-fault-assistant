import { onMounted, onUnmounted } from 'vue'

/** Runs a task now and again after each pause. Skips rounds while the tab is hidden. */
export function usePolling(task: () => Promise<void>, pause: () => number) {
  let timer: ReturnType<typeof setTimeout> | undefined
  let active = true

  async function round() {
    if (!document.hidden) await task()
    if (active) timer = setTimeout(round, pause())
  }

  onMounted(round)
  onUnmounted(() => {
    active = false
    clearTimeout(timer)
  })
}
