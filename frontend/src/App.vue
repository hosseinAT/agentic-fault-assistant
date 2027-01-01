<template>
  <nav class="top" aria-label="Hauptnavigation">
    <strong>Fault Assistant</strong>
    <RouterLink to="/">Übersicht</RouterLink>
    <RouterLink to="/incidents">Störungen</RouterLink>
  </nav>
  <main><RouterView /></main>
  <footer class="muted">Demo mit simulierten Maschinendaten. Das System gibt Empfehlungen und steuert keine Maschinen.</footer>
</template>

<style scoped>
.top { display: flex; gap: 20px; align-items: center; padding: 12px 24px; background: var(--surface); border-bottom: 1px solid var(--line); }
.top a { color: inherit; text-decoration: none; padding: 4px 0; border-bottom: 2px solid transparent; }
.top a.router-link-exact-active { border-color: var(--series); }
footer { max-width: 1160px; margin: auto; padding: 0 24px 32px; font-size: 0.9rem; }
</style>
