export const fullName = (p) => (p ? `${p.firstName ?? ''} ${p.lastName ?? ''}`.trim() || 'Unnamed' : '')
export const initials = (p) => `${p?.firstName?.[0] ?? ''}${p?.lastName?.[0] ?? ''}`.toUpperCase() || '?'

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']
export function formatDate(iso) {
  if (!iso) return ''
  const [y, m, d] = iso.split('-').map(Number)
  if (!m) return String(y)
  return `${d} ${MONTHS[m - 1]} ${y}`
}

export function lifespan(p) {
  const by = p.birthYear ?? (p.birthDate ? Number(p.birthDate.slice(0, 4)) : null)
  const dy = p.deathYear ?? (p.deathDate ? Number(p.deathDate.slice(0, 4)) : null)
  if (!by && !dy) return p.isLiving === false ? 'Deceased' : ''
  if (dy) return `${by ?? '?'}–${dy}`
  return p.isLiving === false ? `${by}–?` : `b. ${by}`
}

export const ROLE_LABEL = { owner: 'Owner', contributor: 'Contributor', viewer: 'Viewer', public: 'Public view' }
export const canEdit = (role) => role === 'owner' || role === 'contributor'
export const isOwner = (role) => role === 'owner'

export const FIELD_LABEL = { birthDate: 'Date of birth', birthPlace: 'Place of birth', deathDate: 'Date of death', photoUrl: 'Photo', biography: 'Biography' }

// Matches the four family_member visibility columns: birth_visibility, death_visibility,
// photo_visibility, biography_visibility. Each group covers one or more member fields.
export const VISIBILITY_GROUPS = {
  birth: { label: 'Birth date and place', fields: ['birthDate', 'birthPlace'] },
  death: { label: 'Date of death', fields: ['deathDate'] },
  photo: { label: 'Photo', fields: ['photoUrl'] },
  biography: { label: 'Biography', fields: ['biography'] },
}
export const groupOfField = (field) => Object.keys(VISIBILITY_GROUPS).find((g) => VISIBILITY_GROUPS[g].fields.includes(field))
export const VISIBILITY_LABEL = {
  members: 'Everyone in the tree',
  contributors: 'Contributors and owners',
  owners: 'Owners only',
}

export const CATEGORY_LABEL = {
  spouse: 'Spouse',
  parent: 'Parents',
  child: 'Children',
  sibling: 'Siblings',
  grandparent: 'Grandparents',
  grandchild: 'Grandchildren',
  aunt_uncle: 'Aunts and uncles',
  niece_nephew: 'Nieces and nephews',
  cousin: 'Cousins',
  in_law: 'In-laws',
  other: 'Other relationships',
}
export const CATEGORY_ORDER = ['spouse', 'parent', 'child', 'sibling', 'grandparent', 'grandchild', 'aunt_uncle', 'niece_nephew', 'cousin', 'in_law', 'other']
