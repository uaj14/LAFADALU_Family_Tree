# Frontend validation and handoff

Reviewed and corrected November 4, 2026.

## Verdict

The supplied frontend has been hardened and is ready for a source-control review branch. The problems identified in the original frontend review have been addressed in this package. This is not production/backend sign-off: the private ASP.NET repository and a running real backend were unavailable.

Use this corrected archive instead of the original AI-generated ZIP. Original Downloads files were left unchanged. No branch, commit, push or deployment was made.

## Corrections

- Public-link routes now work for anonymous visitors with an explicit public privacy policy. Names, gender and family structure are public; personal details, descriptions and living/deceased information remain hidden.
- Required API response shapes are checked. Unexpected HTML, empty JSON and invalid payloads produce recoverable errors. Authenticated 401s expire sessions on writes as well as reads. Requests from an old session cannot replace current data.
- Account changes clear stale views across tabs, including cookie-only sessions. Incoming synchronization preserves a newly written bearer token.
- Mock permissions cannot be elevated with the role preview. Mutations validate dates, names, enums, URLs, tree ownership, parent cycles and spouse constraints. Tree/member deletion cleans up related records.
- Invitations are recipient-bound, normalize email, preserve the selected person association and handle expiry, revocation and repeat acceptance consistently.
- Per-person privacy retains inheritance from tree defaults; owners can reset an override. Hidden fields are preserved when omitted from an edit.
- Adoption is reflected in in-law labels and mixed parent connectors. Malformed graphs are handled explicitly; small/large layouts retain finite zoom values. Keyboard selection, pan/zoom and fit are supported.
- Native dialogs keep background content inert. Mobile controls wrap into a usable layout; the chart uses available height without a fixed header assumption.
- Builds clean only the frontend's own dist directory. Custom output directories are preserved. The revised contract documents endpoint inputs, outputs, permissions and integration decisions.

## Checks completed

| Check | Result and scope |
| --- | --- |
| Archive verification | 58 source/document/test files; integrity checked, extracted cleanly, locked dependency installation and full check passed from the extracted copy |
| Automated regression suite | 101 tests passed, zero failures |
| Lint | Passed with warnings treated as failures |
| Production build | Passed in mock and HTTP modes |
| Dependency audit | Zero reported vulnerabilities at review time; not an application security audit |
| Module coverage | All 27 HTTP route mappings, invalid responses, session expiry/races, permissions/privacy, invitations, relationships/layout and build-output safety |
| Browser: mock flows | Sign-in, tree/person creation and editing, wrong-recipient invitation denial, account switching, registration return route, invitation acceptance and linked-person perspective |
| Browser: privacy | Anonymous public profile hides private details and write/settings controls; private routes require sign-in; cross-tab logout clears private content; cookie-only logout/login verified in two tabs |
| Browser: HTTP fixture | Production HTTP build using actual fetch requests; sign-in, chart/profile/edit, 401 during save, return to the editor after login, malformed graph response and retry recovery |
| Browser: interaction | Cousin search, keyboard selection, details dismissal, Home-to-fit, modal focus and background behavior |
| Responsive checks | Desktop 1280x720; embedded browser viewports at 320x640, 390x640 and 768x640 CSS pixels |
| Graph size smoke check | Synthetic 1,000-person topology has finite coordinates and bounded scale; this is not a physical-device rendering benchmark |

Runtime: Node 24.22.1. Node's experimental VM-module warning is expected from the isolated test harness. Responsive checks used browser iframe viewports, not physical phones or cross-browser certification. The controlled local HTTP fixture is not the ASP.NET backend.

## Reproduce

From the extracted lafadalu-frontend folder, with Node 22.12 or newer:

    npm ci
    npm run check
    npm run dev

Use the prefilled fictional demo account. All mock data stays in the browser; use test information only. Email is not sent by the mock. Sequential cross-tab changes are synchronized, but localStorage is not a transactional database.

To use the contract HTTP adapter, copy .env.example to .env.local, set VITE_BACKEND=http and the real API/proxy URLs, then restart Vite. See README.md and CONTRACT.md before integration.

## Remaining integration gates

1. Match the documented routes and DTOs against the actual private backend, including recipient-bound invites, viewerMemberId, public filtering and fieldVisibilityOverrides. Review the selected policies with the backend owner.
2. Verify server-side authorization, privacy filtering, cookie/token behavior, CSRF handling and credential storage using real accounts and a test database.
3. Exercise persistence, invitation email delivery, database constraints and concurrent edits against the real server.
4. Confirm ASP.NET static-file and SPA fallback routing at the chosen deployment subpath. Never let an unknown /api route fall back to index.html.
5. Run target-browser/device accessibility and touch checks before release. Complex family graphs can still have crossing connectors. The requested full-sibling relationship scope excludes half-sibling collateral paths and former-spouse relationships.

The three planning PDFs also contain schedule discrepancies: the third plan's appendix shifts freeze/deployment/release one day later, and the verbose plan reuses task letters inconsistently. Those planning issues should be reconciled separately; they were not silently treated as code requirements.
