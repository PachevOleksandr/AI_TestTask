# Frontend Design

## T12 foundation

- **Framework:** Angular 22 standalone application with Angular Material. The project keeps route components lazy-loaded so later dashboard, FNOL, and claim-detail features can grow independently.
- **Shell:** Dark marine top bar, light workspace rail, restrained teal accents, and a flexible content column. At 896px and below, the side rail moves above content; the role controls wrap on narrow screens.
- **Current route:** A concise claims workspace welcome screen. T13 replaces/extends it with the paginated dashboard and FNOL flow.
- **Roles:** The Development mock-token endpoint issues handler, supervisor, and manager identities. The active role and server-issued user/organisation IDs appear in the shell.
- **Session:** Store the mock JWT in `sessionStorage` with its expiry; clear expired tokens on restore or access. Sign out clears the current tab. The backend remains the authorization boundary.
- **HTTP:** `ApiClientService` provides typed JSON calls. The functional auth interceptor only attaches Bearer tokens to the configured same-origin API path and excludes mock-token issuance and external storage URLs. A shared pending-request indicator covers calls; API failures use a Material snackbar.
- **Development integration:** Angular's dev server proxies `/api` and `/health` to backend `http://localhost:5214`, avoiding a frontend CORS dependency during local development.
- **Node runtime:** `.nvmrc` pins Node `22.22.3`, the current minimum supported by the selected Angular 22 CLI.

## Visual and interaction rules

- Use explicit labels, semantic navigation, visible keyboard focus, native role selection, and a single main-content landmark.
- Keep loading and disabled states adjacent to the action that caused them; use the shared top progress indicator for network activity.
- Use a responsive 20rem minimum viewport baseline; avoid relying on color alone for user/role state.
- Keep business validation and authorization in the backend. Frontend role context may guide future UI affordances but never grants permission.

## References

- Angular 22 release and support information: https://angular.dev/reference/releases
- Angular functional HTTP interceptors: https://angular.dev/guide/http/interceptors
- Angular Material theming: https://material.angular.dev/guide/theming
