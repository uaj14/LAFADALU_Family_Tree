# LAFADALU Family Tree — Developer 1 Checklist (Updated)

Updated 2026-11-28 based on the provided checklist, repository changes, and
the latest reported successful login.

`[x]` done · `[~]` partly done · `[ ]` not done · `†` inferred; please confirm

## Week 1 — Schema audit & relationship rules

- [x] Review existing family-domain database tables
- [x] Document parent-child relationship conventions
- [x] Define supported relationship types
- [x] Define biological versus adoptive ancestry rules
- [x] Define current versus former spouse rules
- [x] Agree on graph-data contract with Developers 2 and 3 (`API_CONTRACT.md`, `frontend/CONTRACT.md`)
- [ ] Identify remaining database integrity gaps (open: indirect cycles; gender enum mapping and upgrade have now been addressed)

## Week 2 — Domain models & data access

- [x] Finalize C# domain models for current integration requirements
- [x] Implement family-tree data queries
- [x] Load parent-child relationships
- [x] Load marriage records
- [x] Build in-memory family graph
- [x] Separate data access from relationship calculations
- [x] Test with sample family records using PostgreSQL

## Week 3 — Direct relationships

- [x] Find parents and children (implementation)
- [x] Identify full siblings
- [x] Identify spouses
- [x] Identify children shared by a couple (implementation; no dedicated test seen)
- [x] Treat biological and adoptive parent-child relationships identically in the algorithm
- [x] Restrict spouse relationships to current spouses
- [x] Add direct-relationship integration tests for remaining untested relationships (parents, siblings, sons/daughters, grandchildren, husband, wife all tested)
- [~] Test relationships in both directions (opposite-perspective tests exist for first-cousin-once-removed and second-cousin-once-removed; none for other relationships)
- [x] Exclude half-siblings from the supported relationship scope

## Week 4 — Extended relationships & D3 prototype

- [x] Calculate grandparents and grandchildren (implementation)
- [x] Implement ancestry traversal
- [x] Calculate aunts, uncles, nieces, and nephews (implementation)
- [x] Build graph nodes and edges
- [x] Use `family_member.id` as the stable node ID (unique-ID test exists)
- [x] Generate D3-compatible graph data
- [x] Test multigenerational family trees (62-member synthetic tree, 8 graph tests: nodes, links, direction, no duplicate marriage links, JSON round-trip)
- [x] Coordinate graph API integration

## Week 5 — Complete relationship engine

- [x] Calculate cousin relationships (implementation; first, second, and removed cousins tested)
- [x] Implement maternal and paternal lineage
- [x] Implement current-spouse relationships
- [~] Implement supported in-law relationships (implemented; tested only for Paternal Uncle-in-law and three cousin-removed in-law labels)
- [x] Treat biological and adoptive relationships identically during relationship calculations
- [x] Exclude former-spouse relationships
- [x] Exclude half-sibling relationships
- [ ] Prevent and test infinite traversal through cycles (guards exist: Visited flags, lineage cap 2000, deduped BFS in graph generator; no cycle tests; the existing exception test only checks Visited cleanup)
- [~] Add comprehensive regression tests (about 63 test cases in the files provided; gaps in Phase 2 and 4)
- [ ] Optimize repeated relationship lookups

## Week 6 — Refinement & validation

- [~] Verify calculations against realistic family structures (synthetic 62-member tree and †Kennedy fixture; no real-family verification)
- [~] Refine D3 layout and interactions (backend data now feeds the frontend; stale-layout handling, chart refresh on tree changes, and stable relationship IDs were fixed; full visual/UAT verification remains)
- [ ] Handle archived members consistently (reads, tree-scoped updates and graph loading filter archived; DELETE finds archived members and hard-deletes; relationship DELETE and legacy PUT don't check archived; no endpoint sets `is_archived`; subject to scope decision)
- [x] Coordinate privacy filtering with Developer 3 (visibility filter in member and graph responses; unit test covers MemberOnly/AdminsEditors hiding)
- [ ] Role-based and owner-based visibility (needs auth and tree-membership authorization)
- [x] Fix identified integration defects (frontend/backend connection, auth adapter, database enum setup, and database connection configuration issues addressed)
- [~] Complete regression tests for fixes (frontend suite passes 114 tests; backend/integration coverage remains incomplete or unverified)
- [~] Verify presentation distinguishes biological and adoptive relationships where appropriate (graph links carry "Biological"/"Adoptive", unit-tested; frontend rendering unverified)

## Week 7 — Full integration

- [ ] Connect relationship service to backend APIs (graph loader and generator are wired up and registered in `Program.cs`; `FamilyRelationsIdentifier` is neither registered nor used by any controller)
- [~] Verify graph response matches React requirements (frontend uses backend members, parent-links, and marriages data to construct its graph; live graph rendering and the separate graph endpoint contract are not fully verified)
- [x] Test calculations against persisted data
- [~] Test member and relationship updates (API editing tests cover tree CRUD and updates; frontend adapter tests cover requests; live create/delete verification remains incomplete)
- [~] Resolve graph-data inconsistencies (stable relationship IDs and stale chart-layout handling fixed; remaining API/visualization validation is open)
- [x] Run the full relationship-engine test suite (earlier run passed; update count after the next backend suite run)
- [x] Freeze unrelated new features during relationship verification

## Week 8 — Hardening & testing

- [ ] Test large family trees and deep ancestry
- [ ] Test missing parents within the existing two-parent traversal requirement
- [ ] Test multiple marriages while recognizing that only one current spouse is supported by intended functionality
- [~] Test disconnected branches and invalid cycles (disconnected members tested at graph level; cycles untested)
- [ ] Measure graph-generation performance
- [ ] Optimize relationship calculations and rendering
- [ ] Fix algorithm and visualization defects
- [ ] Run regression tests

## Week 9 — UAT & release

- [ ] Fix relationship defects reported during UAT
- [ ] Fix D3 graph and highlighting issues
- [ ] Verify expected results for critical scenarios
- [ ] Run the complete regression suite
- [ ] Support production verification
- [ ] Document remaining limitations

## Database integrity review

- [ ] Prevent direct and indirect parent-child cycles (APIs block self-links only)
- [x] Enforce same-tree marriage consistency
- [x] Enforce same-tree parent-child consistency (composite FKs; API checks)
- [x] Define current-spouse semantics (`date_divorced IS NULL`)
- [x] Define biological and adoptive links as equivalent for algorithmic traversal
- [x] Exclude half-sibling identification from supported functionality
- [x] Exclude former-spouse and divorced relationships
- [ ] Review gender-dependent relationship labels (Unspecified is represented in the API/database enum; relationship-label behavior still needs review)

## Current active development checklist

### Phase 1 — Existing implementation

- [x] Connect relationship identification algorithm to PostgreSQL
- [x] Implement `FamilyRelationsDataLoader`
- [x] Build in-memory family graph
- [x] Connect parent-child navigation properties
- [x] Connect current marriage navigation properties
- [x] Preserve existing numerical lineage encoding
- [x] Preserve two-parent traversal requirement
- [x] Implement visited-state cleanup (also on exceptions)
- [x] Verify starting person
- [x] Verify father and mother
- [x] Verify siblings
- [x] Verify paternal and maternal grandparents (paternal grandparents explicitly tested; maternal †)
- [x] Verify database graph isolation
- [x] Verify independent graph instances
- [x] Verify divorced marriages are excluded
- [x] Run integration tests successfully (update count)

### Phase 2 — Remaining relationship tests

- [x] Son (lineage 1)
- [x] Daughter (lineage 1)
- [x] Grandson (lineage 2)
- [x] Granddaughter (lineage 2)
- [x] Paternal uncle (lineage 121)
- [x] Paternal aunt (lineage 121)
- [x] Maternal uncle (lineage 221)
- [x] Maternal aunt (lineage 221)
- [x] Paternal cousin (lineage 122)
- [x] Maternal cousin (lineage 222)
- [x] Nephew (lineage 112)
- [x] Niece (lineage 112)
- [x] Grandnephew (lineage 113)
- [x] Grandniece (lineage 113)
- [ ] Great-grandnephew (lineage 114)
- [ ] Great-grandniece (lineage 114)
- [x] Husband (lineage 1000)
- [x] Wife (lineage 1000)
- [~] In-law relationships (tested: Paternal Uncle-in-law 1121, cousin-removed in-laws 1123/1124/1232; not tested: parent-, sibling-, child-in-law and others)
- [x] Cousins once, twice and second-cousin removed (new: lineage helper theories plus database-backed tests for paternal and maternal)

### Phase 3 — Integration test quality

- [x] Use actual PostgreSQL database
- [x] Use existing application database configuration
- [x] Use EF Core `AsNoTracking()`
- [x] Verify family-tree isolation
- [x] Verify independent graph instances
- [x] Verify visited-state cleanup
- [ ] Use rollback transactions for additional test data (ApiEditing tests use try/finally restore instead)
- [ ] Ensure tests do not modify persistent baseline data (ApiEditing tests edit tree 2 data temporarily; a failed restore would leave it changed)
- [x] Run complete integration suite successfully (update count)
- [x] Verify relationship lineage values and labels for currently tested relationships
- [ ] Remove or finish `CousinRelationshipTests.cs` (fully commented out; targets non-existent `IRelationshipService`; cases overlap with `FamilyRelationsIdentifierTests`)

### Phase 4 — Relationship engine completion

- [~] Verify all supported relationships against realistic family structures
- [~] Confirm expected lineage values for remaining relationships
- [ ] Confirm gender-dependent relationship labels
- [~] Confirm in-law suffix behavior
- [ ] Verify undefined relationship handling (no tests for "Undefined" labels, lineage >= 2000)
- [~] Verify biological/adoptive presentation distinction
- [ ] Complete regression testing
- [ ] Document remaining algorithmic limitations

## New work

### API & contract

- [x] Tree-scoped REST API: trees, members, parent-links, marriages (`TreeDataController`)
- [x] Graph endpoint with `startingPersonId` validation; includes disconnected components
- [x] API contract documented (`API_CONTRACT.md`)
- [x] Visibility-based privacy default (`TreeMemberResponse` and graph nodes)
- [x] Add "Unspecified" gender to API and migration (`Database/Upgrades/20261128_add_unspecified_gender.sql`)
- [x] Add "unspecified" to `HasPostgresEnum("gender")` in `FamilyTreeDbContext`
- [ ] Make `FamilyRelationsIdentifier` handle Unspecified: parents are found only as Male/Female, and labels fall to the female branch
- [ ] Move `FamilyGraphNode` into the `LAFADALU.Services.FamilyGraph` namespace (currently global)
- [ ] Controller-level tests: graph endpoint (404 for missing tree or starting person, empty tree), member/link/marriage create and delete, Conflict and NotFound paths

### Auth & security

- [x] Register, login, logout, me endpoints (PBKDF2 hashing, decoy hash, uniform failure responses, rate-limit policy "auth")
- [x] Cookie auth configured in `Program.cs` (`__Host-` cookie, HttpOnly, Secure, SameSite=Strict, 4-hour fixed expiry, 401/403 instead of redirects)
- [x] Rate limiting configured (10 attempts per IP per 15 minutes)
- [x] †Security headers and origin-check middleware wired in (source not seen)
- [ ] Apply `[Authorize]` to tree-scoped and legacy controllers (not applied; `Program.cs` refers to `Patches/existing-controllers-authorize.txt`, not in the project tree)
- [ ] Enforce tree membership and roles (`user_family_tree`) and replace client-supplied `createdBy` with the signed-in user
- [ ] Lock down or retire legacy table endpoints (FamilyTrees PUT/POST bind the entity directly, so they're open to overposting)
- [ ] Invitations backend (model and DbContext set exist; no controller seen; †frontend AcceptInvitePage exists)
- [~] Auth tests (frontend adapter tests exist and manual login against the configured backend was reported successful; automated backend auth/security tests remain unverified)

### Frontend integration

- [x] React frontend with mock API, .NET adapter and unit tests (`frontend/tests`)
- [~] End-to-end check of the frontend against the real backend (login was reported working after correcting the database connection; live member CRUD and graph rendering still need verification)

### Setup and diagnostics follow-up

- [x] Document local PostgreSQL, backend, and frontend setup in `README.md`
- [x] Confirm backend API is reachable through the Vite proxy when both processes are running
- [x] Diagnose the login failure as an incorrect user-secret database name (`lafadalu` did not exist)
- [x] Correct the effective local database connection configuration; the user reported login working again
- [x] Improve frontend diagnostics so non-JSON backend 5xx errors are not mislabeled as proxy connectivity failures
- [x] Validate frontend after the error-handling change (114 tests passing; production build succeeds)

## Remaining verification notes

- A working login confirms that the frontend can reach the backend and that the configured database connection works for authentication. It does not by itself verify family-tree/member persistence, authorization boundaries, or D3 rendering against live data.
- The default checked-in connection string targets database `postgres`, but a .NET user secret or `ConnectionStrings__DefaultConnection` environment variable can override it. Keep the connection string and any `psql -d` target aligned.
- The app does not create the PostgreSQL database or initialize the full schema automatically.
