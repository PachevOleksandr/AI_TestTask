# Claims frontend

Angular 22 and Angular Material application for the Claims Management System. The shell includes lazy routed workspace content, a Development-only mock role switcher, tab-scoped Bearer sessions, typed API requests, shared pending feedback, and snackbar API errors.

## Requirements

- Node.js `22.22.3` or a newer supported Angular runtime (`.nvmrc` pins `22.22.3`). Angular 22's official compatibility table does not include Node 21.
- npm 10 or later.
- The backend running in Development at the endpoint in `backend/src/ClaimsModule.API/Properties/launchSettings.json`.

## Run

Copy `local.settings.json.example` to `local.settings.json` and set `Api.Endpoint` to the backend origin in the selected backend launch profile. This is an address, not a secret. Do not put credentials in frontend configuration because browser-facing assets and development tooling are not secret stores.

```powershell
npm ci
npm start
```

The Angular dev server listens on `http://localhost:4200`; `npm start` generates a local proxy forwarding `/api` and `/health` to the configured backend. Restart the dev server after changing the endpoint. Select a test role and sign in; the backend's Development-only `/api/testing/mock-token` route issues a 15-minute JWT. The token is kept in `sessionStorage` and attached only to same-origin `/api` calls. Sign out clears the tab's session.

For deployment, configure the hosting reverse proxy to route `/api` and `/health` to the backend. The Angular production bundle uses same-origin paths and does not include local settings.

## Verify

```powershell
npm test
npm run build
```

`npm test` uses Angular's unit-test builder with Vitest and jsdom. The current unit tests cover mock role issuance/session persistence and Bearer attachment boundaries.

Angular's functional HTTP interceptor and standalone application provider patterns follow the [official interceptor guide](https://angular.dev/guide/http/interceptors). Theme setup follows the [Angular Material theming guide](https://v18.material.angular.dev/guide/theming).
