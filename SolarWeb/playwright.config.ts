import { defineConfig, devices } from '@playwright/test';

// Own ports: the tests never touch a running dev setup (5200/4200).
const apiUrl = 'http://localhost:5299';
const webUrl = 'http://localhost:4299';
const isCi = process.env['CI'] !== undefined;

export default defineConfig({
  testDir: './e2e',
  forbidOnly: isCi,
  reporter: 'list',
  use: {
    baseURL: webUrl,
    locale: 'de-AT',
    timezoneId: 'Europe/Vienna',
    trace: 'retain-on-failure',
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'], viewport: { width: 1920, height: 1080 } },
    },
  ],
  webServer: [
    {
      command: `dotnet run --project ../SolarApi --no-launch-profile --urls ${apiUrl}`,
      url: `${apiUrl}/openapi/v1.json`,
      timeout: 120_000,
      env: { ASPNETCORE_ENVIRONMENT: 'Development' },
    },
    {
      command: 'npm start -- --port 4299',
      url: webUrl,
      timeout: 120_000,
      env: { API_URL: apiUrl },
    },
  ],
});
