import { defineConfig } from '@playwright/test'

// Runs against a system that is already up, see README.
export default defineConfig({
  testDir: 'e2e',
  use: {
    baseURL: process.env.BASE_URL ?? 'http://localhost:8080',
    launchOptions: { executablePath: process.env.CHROMIUM_PATH },
  },
})
