// Dev server: /api → backend. The e2e tests start their own backend on another port (API_URL).
export default {
  '/api': {
    target: process.env.API_URL ?? 'http://localhost:5200',
    secure: false,
  },
};
