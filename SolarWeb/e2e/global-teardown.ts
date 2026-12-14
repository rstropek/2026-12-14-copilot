import { rmSync } from 'node:fs';

export default function globalTeardown(): void {
  const dataFolder = process.env['SOLAR_E2E_DATA'];
  if (dataFolder !== undefined) {
    rmSync(dataFolder, { recursive: true, force: true });
  }
}
