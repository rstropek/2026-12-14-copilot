// @ts-check
import { HttpResourcePlugin } from '@ng-openapi/http-resource';
import { defineConfig } from 'ng-openapi';

// "*Resource" classes read with signals, "*Service" classes write
export default defineConfig({
  input: '../SolarApi/openapi/solar-api.json',
  output: 'src/app/api/generated',
  plugins: [HttpResourcePlugin],
  options: { dateType: 'string', enumStyle: 'union' },
});
