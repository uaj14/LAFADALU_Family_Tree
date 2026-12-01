# LAFADALU frontend

React + D3 family-tree interface backed by the tree-scoped ASP.NET API by default. A browser-only demo adapter and a separate contract HTTP adapter are available as explicit alternatives.

## Run locally

Use Node 22.12 or newer (verified on Node 24.22.1).

Configure the backend database as described in the repository README and start
the ASP.NET app:

    dotnet run --launch-profile https

Copy `.env.example` to `.env.local`; the example selects the tree-scoped
ASP.NET API and proxies `/api` to `https://localhost:7180`. Then run:

    npm ci
    npm run dev

Open the URL printed by Vite. The default .NET adapter reads tree, member,
parent-link, and marriage data from the backend API; the browser calculates
relationships and D3 positions from those API results. Sign in or register with
the backend before creating trees. This adapter is intended only for a
development database.

To explicitly run the browser-only demo with fictional localStorage data, set
`VITE_BACKEND=mock` in `.env.local`. To use the separate `CONTRACT.md` HTTP
adapter, set `VITE_BACKEND=http`. Restart Vite after changing environment files.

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

## API scope and limits

The tree-scoped API supports CRUD for trees, people, parent links, and
marriages. The frontend fetches those records and creates graph nodes and links
for the D3 layout; it does not use the mock seed as the family chart's source.
Login, registration, logout, and current-user lookup use the backend's cookie
session endpoints. Invitations, access management, visibility settings, and
themes are not integrated. Keep this mode on a development database.

`VITE_BACKEND=http` selects the separate `CONTRACT.md` HTTP adapter. That
contract describes broader account, privacy, and invitation behavior, but is
not the API implemented by this repository's tree-scoped controller.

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
