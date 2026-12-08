# LAFADALU frontend/backend contract

Status: implemented by this frontend and its mock adapter; proposed for the real backend. The private backend repository was unavailable during this work. This document supersedes the original draft and does not claim team sign-off or verified database mappings.

## Transport and errors

- Base URL: VITE_API_URL, default /api. JSON property names use camelCase.
- IDs are positive integer identifiers. A graph node ID equals its family member ID.
- Dates use YYYY-MM-DD or null. Timestamps/expiry may use that format for this version.
- The client sends credentials:include and an Authorization:Bearer header when a token exists. Backend owners must settle cookie/bearer behavior, CSRF protection, token/session lifetime and production cookie flags.
- Non-2xx: {message, errors?:{field:string[]}} or ProblemDetails {title,detail,errors}.
- 401 on an authenticated operation clears the local session and stale bearer token. Failed credentials and anonymous private-tree reads do not generate a global expiry event.
- Required-success endpoints must return the documented JSON shape. Empty, HTML, null or wrong-shaped data is rejected with a client API error. Nullable relationship lookup explicitly accepts JSON null.
- Empty mutations return 204 (an empty 200 is tolerated). Do not return the SPA HTML fallback from /api.

## Permissions and public privacy

Membership roles are owner, contributor and viewer. Public is a response-only role for a nonmember reading a link-visible tree; it is never assignable as membership.

| Action | public | viewer | contributor | owner |
| --- | --- | --- | --- | --- |
| Read tree names, gender, topology and calculated labels | link trees | yes | yes | yes |
| Read allowed personal details | no | by visibility | by visibility | yes |
| Read settings and member account list | no | yes | yes | yes |
| Add/edit/delete people and direct links | no | no | yes | yes |
| Change theme or starting person | no | no | yes | yes |
| Create/revoke viewer/contributor invitations | no | no | yes | yes |
| Change privacy, tree name/description, access, delete tree | no | no | no | yes |

Private trees: anonymous requests receive 401; signed-in nonmembers receive 403. Link-visible trees: anonymous and signed-in nonmembers receive role public. Tree-list results include memberships only.

Public responses omit personal details and living/deceased information: birthDate, birthPlace, deathDate, photoUrl and biography are null and listed in hiddenFields; isLiving is null; graph birthYear/deathYear/isLiving are null. Public Tree.description is blank. Public direct-link responses include current spouses only with marriage dates null. Public users cannot fetch account emails, invitations or settings endpoints. The frontend cannot substitute for server-side filtering.

Visibility groups: birth covers birthDate/birthPlace; death covers deathDate; photo covers photoUrl; biography covers biography. Levels are members, contributors, owners. Unknown role/visibility values must fail closed.

## Auth

    POST /auth/register  {email,password,displayName} -> {token?:string|null,user}
    POST /auth/login     {email,password} -> {token?:string|null,user}
    POST /auth/logout    {} -> 204
    GET  /auth/me        -> User

User = {id,email,displayName}. The demo normalizes email by trimming and lowercasing, requires a display name and at least eight password characters, and rejects duplicate email. Real credential storage and authentication belong on the server.

## Trees

    GET    /trees -> TreeSummary[]
    POST   /trees {name,description?,visibility?,theme?} -> Tree
    GET    /trees/{treeId} -> Tree
    PATCH  /trees/{treeId} TreePatch -> Tree
    DELETE /trees/{treeId} -> 204

TreeSummary uses the same fields as Tree:

    {
      id, name, description, visibility: "private"|"link",
      theme: "ink"|"orchard"|"dusk"|"print",
      role: "owner"|"contributor"|"viewer"|"public",
      rootMemberId: number|null, viewerMemberId: number|null,
      memberCount, createdAt,
      defaultFieldVisibility: {birth,death,photo,biography}
    }

viewerMemberId is the current member account's linked person, or null; rootMemberId is the tree's general starting person. The UI uses an explicit valid URL perspective first, then viewerMemberId, rootMemberId, and the first available member.

TreePatch may contain name, description, visibility, theme, rootMemberId, defaultFieldVisibility. Names must not be blank. A non-null rootMemberId must belong to the tree. Theme/root updates allow contributors; other patch fields require owner access.

New trees default to private/ink, empty description and no starting person. The first created person becomes rootMemberId. Default field levels are members for birth/death/photo and contributors for biography. Deletion removes all members, links, marriages, memberships and invitations for that tree.

## Members

    GET    /trees/{treeId}/members -> Member[]
    GET    /trees/{treeId}/members/{id} -> Member
    POST   /trees/{treeId}/members MemberInput -> Member
    PUT    /trees/{treeId}/members/{id} MemberInput -> Member
    DELETE /trees/{treeId}/members/{id} -> 204

Member:

    {
      id, firstName, lastName, gender: "male"|"female"|"unspecified",
      birthDate, deathDate, birthPlace, photoUrl, biography,
      isLiving: boolean|null,
      fieldVisibility: {birth,death,photo,biography},
      fieldVisibilityOverrides: {},
      hiddenFields: string[]
    }

fieldVisibility is the resolved visibility map. For owners, fieldVisibilityOverrides contains only explicit per-person overrides; absent keys inherit the tree default. Other readers receive an empty overrides object. photoUrl and text details can be null when hidden; dates are null when unknown or hidden. isLiving must also be null when death information is withheld.

MemberInput accepts firstName, lastName, gender, birthDate, deathDate, birthPlace, photoUrl, biography and fieldVisibility. Creation requires a nonblank firstName; other fields default to empty/null/unspecified.

**Update semantics:** despite the retained PUT route, only supplied keys are changed. Omitted keys remain unchanged. Explicit null clears dates; empty text clears text values. Hidden fields must be omitted by the frontend and rejected if supplied by a reader not allowed to edit them. Validate the complete proposed state before committing any changes.

Only an owner may supply fieldVisibility. That object replaces the stored overrides: omitted groups inherit defaults; {} or null resets all groups. The editor sends the existing explicit overrides plus the user's changes, removing groups set to "Use tree default". Do not persist the resolved defaults as overrides.

Validate real calendar dates, death not before birth, known gender/visibility enums and HTTP(S) photo URLs. Deletion removes incident parent/marriage links, clears membership/invitation person associations, and selects another root or null.

## Direct links

    GET    /trees/{treeId}/members/{id}/links
           -> {parents:Link[],children:Link[],spouses:Marriage[]}
    POST   /trees/{treeId}/parent-links {parentId,childId,type} -> Link
    DELETE /trees/{treeId}/parent-links/{linkId} -> 204
    POST   /trees/{treeId}/marriages {spouse1Id,spouse2Id,dateMarried?} -> Marriage
    PATCH  /trees/{treeId}/marriages/{id} {dateDivorced} -> Marriage

Link = {id,parentId,childId,type:"biological"|"adoptive"}.
Marriage = {id,spouse1Id,spouse2Id,dateMarried:null|string,dateDivorced:null|string}.

Validate existing members in the same tree, no duplicate link, at most two parents, no self-link or direct/indirect parent cycle, and one current spouse. The supported model rejects a current spouse who is also an ancestor/descendant, including a new parent link that would introduce that contradiction. End dates must be valid and not precede marriage dates. Removal must scope the link ID to the authorized tree.

## Graph and relationships

    GET /trees/{treeId}/graph -> Graph
    GET /trees/{treeId}/members/{id}/relationships -> RelationshipResult[]
    GET /trees/{treeId}/relationship?from={id}&to={id} -> RelationshipResult|null

Graph:

    {
      treeId,
      nodes:[{id,firstName,lastName,gender,birthYear,deathYear,isLiving}],
      parentLinks:[Link],
      marriages:[{id,spouse1Id,spouse2Id}]
    }

Only current marriages are in Graph. All years and living status must already be privacy-filtered. The server sends topology; the frontend computes positions and paths. Invalid topology should be rejected by the server; the renderer also handles malformed links and reports cycles.

RelationshipResult:

    {
      memberId, lineage:number|null, label, category,
      side:"paternal"|"maternal"|null, isInLaw:boolean, isAdoptive:boolean
    }

Categories: parent, child, sibling, grandparent, grandchild, aunt_uncle, niece_nephew, cousin, spouse, in_law (self may be omitted). Unsupported relationships are omitted; never display "Undefined". Labels carry gender, cousin degree and removal. UI does not decode lineage. Existing draft codes include descendants 1/2, aunt/uncle 121/221, cousins 122/222, nephew line 112-114 and spouse 1000; the actual backend's complete code mapping still needs agreement.

Current spouses, biological/adoptive ancestry, full siblings and their collateral relatives are supported. Full siblings require two shared recorded parents. Half-sibling collateral paths are excluded consistently. Direct ancestry works with one recorded parent. isAdoptive is true if the chosen relationship path includes any adoptive link, including in-law paths.

## Invitations and membership

    GET    /trees/{treeId}/invitations -> Invitation[]
    POST   /trees/{treeId}/invitations {email,role,memberId?} -> Invitation
    DELETE /trees/{treeId}/invitations/{id} -> 204
    GET    /invitations/{token} -> InvitationPreview
    POST   /invitations/{token}/accept {} -> Tree
    GET    /trees/{treeId}/access -> Access[]
    PATCH  /trees/{treeId}/access/{userId} {role} -> Access
    DELETE /trees/{treeId}/access/{userId} -> 204

Invitation = {id,email,role:"viewer"|"contributor",memberId:null|number,status,link,expiresAt,createdAt}.
Status = pending|accepted|revoked|expired.
InvitationPreview = {treeName,invitedBy,invitedEmail:null|string,role,memberName:null|string,status,expiresAt}.
Access = {userId,displayName,email,role,memberId:null|number}.

Preview requires a signed-in account and email invitations are visible only to the account with the same normalized email as the invitation. Authorized previews include the intended email; clients must fail closed if it is absent or does not match. The UI sends signed-out users to login and returns other signed-in accounts to the trees page. Acceptance requires that same recipient account. Shareable-link invitations without an email can be previewed by any signed-in account. The person must belong to the tree and not already be assigned to another account/pending invite. Store the accepted memberId on membership, return it as viewerMemberId and preserve any existing membership role. Repeat acceptance by the same account may return its existing Tree. Other used/revoked/expired tokens cannot grant access.

Reject duplicate pending email invitations. Expired invitations may be replaced. Only pending invitations can be revoked. Deleted trees invalidate all their tokens. Removing a person clears associations while preserving the account's tree membership. Access updates must retain at least one owner; owners cannot remove their own access through this interface.

Invitation links must include the app's deployment base path. The demo uses UUID tokens and 14-day expiry. Actual token storage, one-time acceptance transactions, verified recipient identity and email delivery belong on the backend. The mock creates/copies links only. Whether POST also sends email, plus delivery-error/resend behavior, requires backend agreement.

## Remaining backend decisions

Confirm actual endpoint implementation, schema mappings, authentication/CSRF policy, archived-member filtering, lineage codes, invitation email delivery and production hosting. No claim about the current private repository is made here. Use server integration tests to enforce the same privacy and permission rules; passing the mock tests alone does not prove production security.
