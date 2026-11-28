# Family tree API contract

The tree-scoped API is the frontend-facing contract. IDs in paths and payloads
are numeric database IDs. Enums are JSON strings, for example `"Female"` and
`"Biological"`. Dates use ISO `yyyy-MM-dd` values.

## Tree details

- `GET /api/trees` lists family trees.
- `POST /api/trees` creates a tree and returns `201 Created`.
- `GET /api/trees/{treeId}` returns the tree's ID, name, and description.
- `PUT /api/trees/{treeId}` updates its name and description.
- `DELETE /api/trees/{treeId}` deletes the tree, its members, and its
  relationships.

The create request accepts `name`, optional `description`, and `createdBy`.
`createdBy` is required by the current database schema. Until authentication is
implemented, clients must send the ID of an existing database user; this field
is not an authorization mechanism.

## Members

- `GET /api/trees/{treeId}/members` returns active members in that tree.
- `POST /api/trees/{treeId}/members` creates a member and returns `201`.
- `GET /api/trees/{treeId}/members/{memberId}` retrieves an active member.
- `PUT /api/trees/{treeId}/members/{memberId}` updates member details.
- `DELETE /api/trees/{treeId}/members/{memberId}` removes the member and their
  parent-child and marriage links.

Member request fields are `firstName`, `lastName`, `gender`, optional
`birthDate`, `deathDate`, `photoUrl`, and `biography`. `familyTreeId` is taken
from the route. `PUT` replaces these editable member fields; omitted optional
values are cleared.
Gender values are `"Male"`, `"Female"`, and `"Unspecified"`. Existing
databases must apply `Migrations/20261127_AddUnspecifiedGender.sql` before
creating members with `"Unspecified"`.

## Graph

- `GET /api/trees/{treeId}/graph` returns `{ "nodes": [...], "links": [...] }`.
- Optional `startingPersonId` validates a requested active member; the response
  still includes every active member in the tree, including disconnected
  components.
- Nodes contain `id`, `name`, `gender`, `birthDate`, `deathDate`, `isLiving`, and
  `familyTreeId`. Links contain `source`, `target`, and `relationship`.
- An existing tree with no active members returns empty `nodes` and `links`
  arrays. A nonexistent tree returns `404`.

## Relationships

- `GET /api/trees/{treeId}/parent-links` lists directed parent-child links.
- `POST /api/trees/{treeId}/parent-links` accepts `parentId`, `childId`, and
  `type`.
- `PUT /api/trees/{treeId}/parent-links/{parentId}/{childId}` updates the
  relationship `type`.
- `DELETE /api/trees/{treeId}/parent-links/{parentId}/{childId}` deletes a
  composite-key parent-child link.
- `GET /api/trees/{treeId}/marriages` lists marriages.
- `POST /api/trees/{treeId}/marriages` accepts `spouse1Id`, `spouse2Id`, and
  optional `dateMarried` and `dateDivorced`.
- `PUT /api/trees/{treeId}/marriages/{spouse1Id}/{spouse2Id}` replaces the
  marriage dates; send `null` to clear either date.
- `DELETE /api/trees/{treeId}/marriages/{spouse1Id}/{spouse2Id}` deletes a
  composite-key marriage.

The previous table endpoints remain available for compatibility. Their list
endpoints require a `treeId` query parameter; relationship item endpoints use
both key values.

The application currently has no authentication provider configured. As a
safe default, fields whose visibility is `admins_editors` or `member_only` are
omitted from member and graph responses; only `all_members` fields are sent.
Role- and owner-based access will require wiring the authentication provider
and tree membership authorization.
