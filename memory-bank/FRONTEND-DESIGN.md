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

## T13 dashboard and FNOL

- **Dashboard:** Server-paged claim table with status/date/handler/cause/search filters, page size, result count, empty/error states, and keyboard-accessible claim navigation.
- **FNOL:** Three-step reactive workflow for policy and loss, parties and risk objects, and reserve/review. Policy lookup and cause lists come from backend APIs. Frontend reserve authority preview is advisory; the backend remains authoritative.
- **Warnings:** Unknown policy, policy period mismatch, and missing risk objects are presented before submission with an acknowledgement control. Successful creation navigates to the claim summary route and carries the generated claim number.
- **Verification:** Angular tests and production build are recorded in `TEST-RESULTS.md`; browser-level interaction remains unverified.

## T14 claim detail

- **Navigation:** Claim detail uses keyboard-accessible Overview, Parties, Reserves, Documents, and Audit tabs. Valid status actions come from the API and use a confirmation dialog with transition-specific inputs.
- **Reserves:** The UI shows component balances, pending amounts, transaction history, submitter/approver, and GL status. It offers approve/reject only when the current test role meets the transaction threshold and is not the submitter; retract is limited to the submitter. The API remains authoritative.
- **Documents and audit:** Upload uses multipart requests and upload progress. SAS URLs open directly; local downloads use the authorized claim download endpoint. Audit events are read-only and paginated newest first.
- **Verification:** Commands and observed results are recorded in `TEST-RESULTS.md`; browser testing remains for T15.
