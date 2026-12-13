import { defineConfig, devices } from '@playwright/test';

// Pruebas end-to-end contra la app completa (API + Angular), por ejemplo la imagen Docker:
//   docker run -p 8080:8080 -e ASPNETCORE_ENVIRONMENT=Production -e Jwt__Key=... -e OrderTracking__StepSeconds=5 shoppingcart
//   npx playwright test
export default defineConfig({
  testDir: './e2e',
  timeout: 60_000,
  fullyParallel: false,
  workers: 1, // la API guarda el stock en memoria: las pruebas comparten datos
  retries: process.env['CI'] ? 1 : 0,
  reporter: process.env['CI'] ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: process.env['E2E_BASE_URL'] ?? 'http://localhost:8080',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure'
  },
  projects: [
    {
      name: 'escritorio',
      // En local usa el Edge instalado; en el CI, el Chromium que descarga Playwright
      use: { ...devices['Desktop Chrome'], channel: process.env['CI'] ? undefined : 'msedge' }
    }
  ]
});
