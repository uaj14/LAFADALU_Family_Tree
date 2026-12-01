# LAFADALU Family Tree — Developer 1 Checklist (Updated)

Updated 2026-12-01 based on the current repository, PostgreSQL-backed
integration tests, database seed validation, and local setup documentation.

`[x]` done · `[~]` partly done · `[ ]` not done · `†` inferred; please confirm

## Week 1 — Schema audit & relationship rules

- [x] Review existing family-domain database tables
- [x] Document parent-child relationship conventions
- [x] Define supported relationship types
- [x] Define biological versus adoptive ancestry rules
- [x] Define current versus former spouse rules
- [x] Agree on graph-data contract with Developers 2 and 3 (`API_CONTRACT.md`, `frontend/CONTRACT.md`)
- [x] Identify remaining database integrity gaps (new parent-child cycles and multiple direct relationship types are blocked by database rules; pre-existing cycles are reported but retained)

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
- [x] Test relationships in both directions (direct parent/child, sibling, spouse, adoptive paths, and cousin-removed perspectives are covered in `FamilyRelationsIdentifierTests`)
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

- [x] Calculate cousin relationships (first, second, third, and removed-cousin labels have lineage and relationship tests, including extended third-cousin removals)
- [x] Extend direct-line relationships (great-grandchildren, great-great-grandchildren, great-great-grandparents, great-great aunts/uncles, and great-grandnieces/nephews have dedicated tests)
- [x] Implement maternal and paternal lineage
- [x] Implement current-spouse relationships
- [x] Implement supported in-law relationships (parent-, sibling-, child-, aunt/uncle-, and cousin-in-law paths and labels are tested)
- [x] Treat biological and adoptive relationships identically during relationship calculations
- [x] Exclude former-spouse relationships
- [x] Exclude half-sibling relationships
- [x] Prevent and test infinite traversal through cycles (API and PostgreSQL reject newly introduced parent-child cycles; a pre-existing cyclic graph is also tested for termination and visited-state cleanup)
- [~] Add comprehensive regression tests (112 .NET and 114 frontend tests pass; undefined relationships, gender edge cases, and manual UAT remain open)
- [ ] Optimize repeated relationship lookups

## Week 6 — Refinement & validation

- [~] Verify calculations against realistic family structures (synthetic 62-member PostgreSQL tree and in-memory relationship fixtures are covered; validation against real-world scenarios remains manual)
- [~] Refine D3 layout and interactions (layout, path highlighting, disconnected nodes, invalid graph data, and large fixtures have automated tests; browser visual/UAT verification remains)
- [ ] Handle archived members consistently (reads, tree-scoped updates and graph loading filter archived; DELETE finds archived members and hard-deletes; relationship DELETE and legacy PUT don't check archived; no endpoint sets `is_archived`; subject to scope decision)
- [x] Coordinate privacy filtering with Developer 3 (visibility filter in member and graph responses; unit test covers MemberOnly/AdminsEditors hiding)
- [x] Role-based and owner-based visibility (authenticated users see only member trees; viewer/editor/admin permissions and authenticated tree listing are tested)
- [x] Fix identified integration defects (frontend/backend connection, auth adapter, database enum setup, and database connection configuration issues addressed)
- [~] Complete regression tests for fixes (latest full run: 112 .NET and 114 frontend tests passed; remaining manual UAT and explicitly open edge cases are tracked below)
- [x] Verify presentation distinguishes biological and adoptive relationships where appropriate (backend results carry `isAdoptive`; D3 node labels display the adoptive marker)

## Week 7 — Full integration

- [x] Connect relationship service to backend APIs (`FamilyRelationsIdentifier` is registered and used by tree-scoped per-member and pairwise relationship endpoints)
- [~] Verify graph response matches React requirements (API tests cover graph nodes/links, empty and invalid graphs, extended relationship labels, in-law metadata, and adoptive metadata; browser visual verification remains)
- [x] Test calculations against persisted data
- [x] Test member and relationship updates (PostgreSQL-backed API tests cover member/link/marriage create, read, update, and delete; frontend adapter tests verify the corresponding request routes)
- [~] Resolve graph-data inconsistencies (stable relationship IDs, stale chart-layout handling, and backend response mappings are covered by API/adapter/layout tests; visual UAT remains open)
- [x] Run the full relationship-engine test suite (112 .NET tests and 114 frontend tests passed in this validation)
- [x] Freeze unrelated new features during relationship verification

## Week 8 — Hardening & testing

- [ ] Test large family trees and deep ancestry
- [ ] Test missing parents within the existing two-parent traversal requirement
- [ ] Test multiple marriages while recognizing that only one current spouse is supported by intended functionality
- [x] Test disconnected branches and invalid cycles (disconnected members are tested at graph level; API/database cycle rejection and defensive traversal of pre-existing cycles are tested)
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

- [x] Prevent new parent-child cycles (API DFS check and PostgreSQL recursive trigger; integration-tested; pre-existing cycles are retained and reported by the upgrade)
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
- [x] Run integration tests successfully (112 .NET tests passed in the latest full run)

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
- [x] Great-grandnephew (lineage 114; relationship traversal test)
- [x] Great-grandniece (lineage 114; relationship traversal test)
- [x] Husband (lineage 1000)
- [x] Wife (lineage 1000)
- [x] In-law relationships (parent-, sibling-, child-, uncle-, and cousin-in-law paths and suffixes are tested)
- [x] Cousins once, twice, second-cousin removed, and newer third-cousin labels (lineage and output-label tests cover the added degrees/removals)
- [x] Great-grandchild and great-great-grandchild labels (relationship traversal and API response tests)
- [x] Great-great-grandparent and great-great-aunt/uncle labels (traversal and output-label tests)

### Phase 3 — Integration test quality

- [x] Use actual PostgreSQL database
- [x] Use existing application database configuration (tests reuse its host/credentials but override the database to isolated `lafadalu_dev`)
- [x] Use EF Core `AsNoTracking()`
- [x] Verify family-tree isolation
- [x] Verify independent graph instances
- [x] Verify visited-state cleanup
- [ ] Use rollback transactions for additional test data (ApiEditing tests use try/finally restore instead)
- [ ] Ensure tests do not modify persistent baseline data (ApiEditing tests edit tree 1 data temporarily; a failed restore would leave it changed)
- [x] Run complete integration suite successfully (112 .NET tests passed in the latest full run)
- [x] Verify relationship lineage values and labels for currently tested relationships
- [ ] Remove or finish `CousinRelationshipTests.cs` (fully commented out; targets non-existent `IRelationshipService`; cases overlap with `FamilyRelationsIdentifierTests`)

### Phase 4 — Relationship engine completion

- [~] Verify all supported relationships against realistic family structures (synthetic and in-memory cases are automated; real-world scenario validation remains manual)
- [~] Confirm expected lineage values for remaining relationships (new extended relationship and API response values are covered; undefined lineage handling remains open)
- [ ] Confirm gender-dependent relationship labels
- [x] Confirm in-law suffix behavior (direct and collateral suffixes, including parent-, sibling-, child-, and cousin-in-law paths, are tested)
- [ ] Verify undefined relationship handling (no tests for "Undefined" labels, lineage >= 2000)
- [x] Verify biological/adoptive presentation distinction (traversal and API tests verify adoptive metadata; frontend graph tests verify distinct connector styling)
- [~] Complete regression testing (112 .NET and 114 frontend tests pass; undefined/gender edge cases and manual UAT remain open)
- [ ] Document remaining algorithmic limitations

## New work

### API & contract

- [x] Tree-scoped REST API: trees, members, parent-links, marriages (`TreeDataController`)
- [x] Graph endpoint with `startingPersonId` validation; includes disconnected components
- [x] API contract documented (`API_CONTRACT.md`)
- [x] Visibility-based privacy default (`TreeMemberResponse` and graph nodes)
- [x] Add "Unspecified" gender to API and migration (`Database/Upgrades/20261128_add_unspecified_gender.sql`)
- [x] Add "unspecified" to `HasPostgresEnum("gender")` in `FamilyTreeDbContext`
- [ ] Make `FamilyRelationsIdentifier` handle Unspecified consistently (parent lookup still selects only Male/Female; gender-based labels fall through to the non-male branch)
- [ ] Move `FamilyGraphNode` into the `LAFADALU.Services.FamilyGraph` namespace (currently global)
- [x] Controller/API integration tests (tree and member/link/marriage CRUD, graph empty/error cases, relationship metadata, authorization, conflicts, and cycle rejection are covered)

### Auth & security

- [x] Register, login, logout, me endpoints (PBKDF2 hashing, decoy hash, uniform failure responses, rate-limit policy "auth")
- [x] Cookie auth configured in `Program.cs` (`__Host-` cookie, HttpOnly, Secure, SameSite=Strict, 4-hour fixed expiry, 401/403 instead of redirects)
- [x] Rate limiting configured (10 attempts per IP per 15 minutes)
- [x] †Security headers and origin-check middleware wired in (source not seen)
- [x] Apply `[Authorize]` to tree-scoped and legacy controllers (authentication is enforced on protected tree and legacy routes)
- [x] Enforce tree membership and roles (`user_family_tree`) and replace client-supplied `createdBy` with the signed-in user (role checks and authenticated tree creation/listing are tested)
- [x] Lock down or retire legacy table endpoints (legacy routes are protected and resource membership is resolved from the persisted resource rather than caller-supplied IDs)
- [ ] Invitations backend (model and DbContext set exist; no controller seen; †frontend AcceptInvitePage exists)
- [~] Auth tests (backend login is exercised to obtain the principal used in tree-list and membership/role checks; frontend has 114 passing auth/session tests; full HTTP cookie and invalid-credential flows remain outside the controller/filter integration coverage)

### Frontend integration

- [x] React frontend with mock API, .NET adapter and unit tests (`frontend/tests`)
- [x] Use backend relationship calculations in the default .NET frontend mode (adapter calls the per-member and pairwise relationship endpoints; it no longer imports the mock relationship algorithm)
- [x] Display the origin-relative backend label on each D3 member node (chart consumes relationship results and includes labels in node text/title and details)
- [~] End-to-end check of the frontend against the real backend (API and frontend adapter contracts pass automated tests; browser rendering and live user-driven CRUD verification remain)

### Setup and diagnostics follow-up

- [x] Document local PostgreSQL, backend, and frontend setup in `README.md`
- [x] Confirm backend API is reachable through the Vite proxy when both processes are running
- [x] Diagnose the login failure as an incorrect user-secret database name (`lafadalu` did not exist)
- [x] Correct the effective local database connection configuration; the user reported login working again
- [x] Improve frontend diagnostics so non-JSON backend 5xx errors are not mislabeled as proxy connectivity failures
- [x] Validate frontend after the error-handling change (114 tests passing; production build succeeds)
- [x] Add backend relationship endpoints for all reachable relatives and a requested origin/destination pair; document them in `API_CONTRACT.md` and `FamilyTreeApi.http`
- [x] Verify relationship endpoints against the local PostgreSQL-backed API (tree members, per-origin labels, and pairwise response returned successfully)
- [x] Forward adoptive-path metadata through the C# traversal and API response (traversal and API response tests verify `isAdoptive`; live UI badge verification remains part of UAT)
- [x] Expose newly added relationship types in the backend API response (API integration tests verify extended grandchild and in-law labels, category, side, and metadata)

### Relationship integrity and repeatable test data

- [x] Enforce one direct relationship type per member pair in PostgreSQL (parent-child and marriage triggers, with integration coverage)
- [x] Reject parent-child links that create cycles in both the API and PostgreSQL (API and database rejection tests)
- [x] Seed test user ID 1 with `test@test.ca`, a valid hash for `pass`, and ownership of tree 1
- [x] Keep tree 1 fixture member IDs in the range 1–62
- [x] Generate tree 2 repeatably with 124 members (62 each for Family1 and Family2) and 62 marriages
- [x] Add exactly two cross-family biological parent links: Family1 `G4-15-F` and `G4-16-M-Spouse` are parents of Family2 `G5-2-F-Spouse`
- [x] Validate tree 2's member, relationship, ownership, and cross-family-link counts in both the seed and `build-dev-db.ps1`

## Remaining verification notes

- The frontend's default .NET adapter now gets relationship results from `FamilyRelationsIdentifier` via the backend; the frontend mock/demo adapter remains separate.
- The relationship API was smoke-tested against persisted local data, and the full .NET suite last passed with 95 tests. The latest expanded kinship labels still need focused regression tests and browser-level verification.
- A working login confirms that the frontend can reach the backend and that the configured database connection works for authentication. It does not by itself verify authorization boundaries or all family-tree/member flows.
- The default checked-in connection string targets database `postgres`, but a .NET user secret or `ConnectionStrings__DefaultConnection` environment variable can override it. Keep the connection string and any `psql -d` target aligned.
- The app does not create the PostgreSQL database or initialize the full schema automatically.
- The isolated `lafadalu_dev` fixture is rebuilt by `build-dev-db.ps1`; its tree 2 seed preserves the two explicitly requested cross-family parent links and rejects any other cross-family relationships.
