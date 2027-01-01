import { createRouter, createWebHistory, type RouterHistory } from 'vue-router'
import { onUnauthorized } from './api/client'
import OverviewView from './views/OverviewView.vue'

export function createAppRouter(history: RouterHistory = createWebHistory()) {
  const router = createRouter({
    history,
    routes: [
      { path: '/', name: 'overview', component: OverviewView },
      { path: '/incidents', name: 'incidents', component: () => import('./views/IncidentsView.vue') },
      { path: '/incidents/:id', name: 'incident', props: true, component: () => import('./views/IncidentDetailView.vue') },
      { path: '/access', name: 'access', component: () => import('./views/AccessView.vue') },
      { path: '/:path(.*)*', redirect: '/' },
    ],
  })
  onUnauthorized(() => {
    const current = router.currentRoute.value
    if (current.name !== 'access') void router.push({ name: 'access', query: { next: current.fullPath } })
  })
  return router
}
