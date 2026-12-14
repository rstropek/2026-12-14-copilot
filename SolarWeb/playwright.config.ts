import { defineConfig, devices } from '@playwright/test';
import { cpSync, mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

// Own ports: the tests never touch a running dev setup (5200/4200).
const apiUrl = 'http://localhost:5299';
const webUrl = 'http://localhost:4299';
const isCi = process.env['CI'] !== undefined;

// The API works on a copy of data/, removed by global-teardown.ts. Workers evaluate this file
// again and must reuse the copy, so it is passed on in the environment.
process.env['SOLAR_E2E_DATA'] ??= copyData();
const dataFolder = process.env['SOLAR_E2E_DATA'];

function copyData(): string {
  const folder = mkdtempSync(join(tmpdir(), 'solar-e2e-'));
  cpSync(join(__dirname, '../data'), folder, { recursive: true });
  return folder;
}

export default defineConfig({
  testDir: './e2e',
  globalTeardown: './e2e/global-teardown.ts',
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
      env: { ASPNETCORE_ENVIRONMENT: 'Development', DataFolder: dataFolder },
    },
    {
      command: 'npm start -- --port 4299',
      url: webUrl,
      timeout: 120_000,
      env: { API_URL: apiUrl },
    },
  ],
});
