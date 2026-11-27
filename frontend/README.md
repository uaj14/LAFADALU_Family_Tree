# LAFADALU frontend

React + D3 family-tree interface with a browser-only demo adapter and an HTTP adapter for an ASP.NET backend.

## Run locally

Use Node 22.12 or newer (verified on Node 24.22.1).

    npm ci
    npm run dev

Open the URL printed by Vite. The demo account is prefilled: demo@lafadalu.test / demo1234.

The mock stores fictional data and demo credentials in localStorage. Use test information only. It does not send invitation emails. Reset sample data clears the demo session and restores the fictional family.

## Verify before committing

    npm run check

This runs lint with warnings treated as failures, the Node regression suite, and a production build. The tests cover API responses, session expiry, stale requests, privacy, permissions, invitations, relationship calculations, graph layout, and output-directory safety. Node's VM-module experimental warning is expected for the isolated test harness.

## Implemented behavior

- Account forms; create/edit/delete trees and people; parent/child/current-spouse links.
- Relationship labels, perspective selection, cousin search, highlighted paths, four themes.
- Keyboard-selectable chart nodes; arrow keys pan, +/- zoom, Home fits, Escape clears selection.
- Public link view: names, gender, parent links and current marriages are visible without an account. Personal details and living/deceased status stay hidden from nonmembers.
- Private trees require membership. Owners manage visibility and access; contributors edit people/links and invite viewers or contributors.
- Per-person visibility can inherit each tree default or override it. Editing hidden fields is prohibited.
- Invitations are bound to the recipient's normalized email. Accepted membership retains the selected person association; the tree opens from that person's perspective. Existing membership roles are not silently upgraded.
- All authenticated API 401s expire the session. Invalid successful JSON responses show a useful error instead of crashing.
- Native modal dialogs contain page focus and make the background inert.

The demo role selector can lower actual access; it cannot elevate a viewer or contributor to owner.

## Use the feature-tree database (read-only)

The feature-tree ASP.NET backend exposes table endpoints, not the CONTRACT.md routes. To show its names and families, run that backend (https://localhost:7180), then in .env.local set:

    VITE_BACKEND=dotnet
    BACKEND_URL=https://localhost:7180

src/api/dotnet.js reads /api/FamilyTrees, /api/FamilyMembers, /api/ParentChild and /api/Marriages and reshapes them for the pages. Relationship labels are computed in the browser. There is no login (a fixed local user is shown) and every edit returns a "read-only" error until the backend implements CONTRACT.md.

## Connect the real backend

Copy .env.example to .env.local and set:

    VITE_USE_MOCK=false
    VITE_API_URL=/api
    BACKEND_URL=https://localhost:7001

Restart Vite after changing environment files. The dev proxy forwards /api. Its certificate-validation exception is for the local development proxy only.

CONTRACT.md specifies the interface consumed by this version. It is a proposal for backend integration, not confirmation that the private repository implements these endpoints. Server-side authorization, privacy filtering, invitation email delivery, persistence, session security and CSRF protection still need implementation/verification on the backend.

The client includes cookies and adds a bearer token when login returns one. The backend team must choose the supported authentication scheme and enforce its security requirements.

## Build and deploy safely

    npm run build
    npm run preview

The output goes to this frontend's dist directory. Only that dedicated directory is automatically cleaned. A custom VITE_OUT_DIR is never automatically emptied.

Build into dist, then use a reviewed deployment step to copy the generated SPA files to a dedicated ASP.NET static-file directory. Do not point the build at the server's shared wwwroot. Preserve existing MVC assets and uploads.

For hosting at /family/, set VITE_BASE=/family/ before building. Configure static files and an SPA fallback for /family routes on the host. Keep /api routes out of that fallback: unknown API routes must return an API error, not index.html. The correct ASP.NET routing setup depends on the actual backend project.

For an isolated output override:

    VITE_OUT_DIR=dist-staging
    VITE_BASE=/

## Limits and verification

The checked-in tests exercise the actual frontend modules with isolated browser globals and controlled HTTP responses. They do not replace real ASP.NET/database integration tests.

The chart can handle ordinary multigeneration families and tested synthetic 1,000-person topology. Complex families may still have crossing connectors. Malformed links produce warnings; parent cycles produce an actionable error. Full siblings and their collateral relatives are in scope; half-sibling collateral paths and former-spouse relationships are excluded. Direct ancestry works with a single recorded parent.

Fonts use Google Fonts with system fallbacks. Photo URLs may use external hosts.

See VALIDATION.md for the exact checks completed for this package and remaining integration gates. No repository push or deployment was performed.
