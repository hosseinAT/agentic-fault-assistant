import { expect, test } from '@playwright/test'

test('report a fault, follow the investigation and confirm the cause', async ({ page }) => {
  await page.goto('/')
  await page.getByLabel('API-Schlüssel').fill(process.env.API_KEY ?? '')
  await page.getByRole('button', { name: 'Weiter' }).click()

  await page.getByLabel('Maschine').fill('PRESS-07')
  await page.getByLabel('Beobachtung').fill('Ungewöhnliche Vibration am Hauptlager')
  await page.getByRole('button', { name: 'Untersuchung starten' }).click()

  const result = page.getByRole('region', { name: 'Ergebnis' })
  await expect(result).toContainText('Lagerverschleiß')
  await expect(page.getByRole('img', { name: /Schwinggeschwindigkeit/ })).toBeVisible()

  await page.getByRole('button', { name: 'Eintragen' }).click()
  await expect(page.getByText('Die Diagnose war richtig.')).toBeVisible()

  // A reload opens the same page through the server's fallback route.
  await page.reload()
  await expect(result).toContainText('Lagerverschleiß')
})
