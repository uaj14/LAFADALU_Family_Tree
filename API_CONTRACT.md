# Family tree API contract

The tree-scoped API is the frontend-facing contract. IDs in paths and payloads
are numeric database IDs. Enums are JSON strings, for example `"Female"` and
`"Biological"`. Dates use ISO `yyyy-MM-dd` values.

All tree and graph endpoints require an authenticated session. A user can list
and view a tree only when they have a `viewer`, `editor`, or `admin` membership
in `user_family_tree`. Viewers can read; editors can read and modify tree
members and relationships; only admins can change tree details or delete a
tree. The legacy `/api/FamilyTrees`, `/api/FamilyMembers`, `/api/ParentChild`,
and `/api/Marriages` routes use the same authentication and membership checks.
Nonmembers receive `404 Not Found` for tree-scoped resources. Creating a tree
assigns the signed-in user as its creator and grants them the `admin` role;
clients do not supply a creator ID.

## Tree details

- `GET /api/trees` lists family trees with the signed-in user's role in each.
- `POST /api/trees` creates a tree, returns `201 Created`, and reports the
  creator's `"owner"` role.
- `GET /api/trees/{treeId}` returns the tree's ID, name, description, and the
  signed-in user's role (`"viewer"`, `"contributor"`, or `"owner"`).
- `PUT /api/trees/{treeId}` updates its name and description.
- `DELETE /api/trees/{treeId}` deletes the tree, its members, and its
  relationships.

The create request accepts `name` and optional `description`. The signed-in
user is recorded as the creator and is granted the `admin` role.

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
databases must apply `Database/Upgrades/20261128_add_unspecified_gender.sql` before
creating members with `"Unspecified"`.

## Invitations

- `GET /api/trees/{treeId}/invitations` lists invitations for editors and admins.
- `POST /api/trees/{treeId}/invitations` accepts `email` and `role`
  (`"viewer"` or `"contributor"`) and returns `201 Created`.
- `DELETE /api/trees/{treeId}/invitations/{invitationId}` revokes a pending
  invitation.
- `GET /api/invitations/{token}` previews an invitation for the signed-in
  recipient. Email invitations return `403 Forbidden` to other accounts.
- `POST /api/invitations/{token}/accept` accepts it for the signed-in account.

Email invitations are normalized and must match the accepting account's email.
Invitation previews require authentication; shareable-link invitations without
an email address may be previewed by any signed-in account. Authorized previews
include `invitedEmail` so clients can fail closed if recipient identity is absent
or does not match the signed-in account.
The create response includes the invitation link once; list responses omit it.
Invitations expire after 14 days. The current backend does not associate an
invitation with a family-tree person.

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

- `GET /api/trees/{treeId}/members/{memberId}/relationships` calculates the
  reachable relatives from `memberId`'s point of view using the backend
  `FamilyRelationsIdentifier`. The response is an array of objects containing
  `memberId`, `lineage`, `label`, `category`, `side`, `isInLaw`, and
  `isAdoptive`. The starting member is omitted from this list.
- `GET /api/trees/{treeId}/relationship?from={memberId}&to={memberId}` returns
  the calculated relationship from `from` to `to`, or JSON `null` when the
  target is not reached by the relationship traversal. Either member being
  missing, archived, or outside the tree returns `404`.
- `GET /api/trees/{treeId}/parent-links` lists directed parent-child links.
- `POST /api/trees/{treeId}/parent-links` accepts `parentId`, `childId`, and
  `type`. It returns `409 Conflict` if that pair already has any direct
  relationship, including a parent-child link in the opposite direction or a
  marriage, or if adding the link would create a parent-child cycle.
- `DELETE /api/trees/{treeId}/parent-links/{parentId}/{childId}` deletes a
  composite-key parent-child link.
- `GET /api/trees/{treeId}/marriages` lists marriages.
- `POST /api/trees/{treeId}/marriages` accepts `spouse1Id`, `spouse2Id`, and
  optional `dateMarried` and `dateDivorced`. It returns `409 Conflict` if the
  pair already has a marriage or a parent-child relationship in either
  direction.
- `DELETE /api/trees/{treeId}/marriages/{spouse1Id}/{spouse2Id}` deletes a
  composite-key marriage.

The previous table endpoints remain available for compatibility. Their list
endpoints require a `treeId` query parameter; relationship item endpoints use
both key values. Both parent-child creation endpoints reject links that would
create a cycle and return `409 Conflict`.

Relationship labels and lineage values come from the backend relationship
engine. The frontend is responsible only for presenting those results.

The application currently has no authentication provider configured. As a
safe default, fields whose visibility is `admins_editors` or `member_only` are
omitted from member and graph responses; only `all_members` fields are sent.
Role- and owner-based access will require wiring the authentication provider
and tree membership authorization.
