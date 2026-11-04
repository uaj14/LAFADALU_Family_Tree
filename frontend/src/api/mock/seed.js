// Sample data for the mock API. Shapes follow CONTRACT.md.
// A fictional four-generation family covering every relationship type in Dev 1's scope:
// both grandparent sides, aunts/uncles, cousins, a nephew, a grandnephew-level descendant,
// in-laws, one adoptive child and one divorced (excluded) marriage.

const m = (id, firstName, lastName, gender, birthDate, deathDate = null, birthPlace = '', biography = '') => ({
  id,
  firstName,
  lastName,
  gender,
  birthDate,
  deathDate,
  birthPlace,
  biography,
  photoUrl: '',
  fieldVisibility: null, // null = use the tree default
})

export function createSeed() {
  const members = [
    // Generation 1 — paternal grandparents
    m(1, 'Tesfaye', 'Bekele', 'male', '1938-05-02', '2015-01-19', 'Gondar', 'Ran a bakery in Piassa for 30 years.'),
    m(2, 'Almaz', 'Haile', 'female', '1942-09-11', null, 'Gondar'),
    // Generation 1 — maternal grandparents
    m(3, 'Getachew', 'Alemu', 'male', '1940-02-27', null, 'Dessie'),
    m(4, 'Tsehay', 'Mengistu', 'female', '1945-07-08', '2019-11-30', 'Dessie'),

    // Generation 2
    m(5, 'Yonas', 'Bekele', 'male', '1965-04-15', null, 'Addis Ababa'),
    m(6, 'Hirut', 'Alemu', 'female', '1968-12-03', null, 'Dessie'),
    m(7, 'Mekdes', 'Bekele', 'female', '1970-06-21', null, 'Addis Ababa'),
    m(8, 'Daniel', 'Tadesse', 'male', '1967-03-09', null, 'Bahir Dar'),
    m(9, 'Samuel', 'Bekele', 'male', '1972-10-30', null, 'Addis Ababa'),
    m(10, 'Liya', 'Kebede', 'female', '1975-01-12', null, 'Toronto'),
    m(11, 'Ruth', 'Girma', 'female', '1973-08-05', null, 'Addis Ababa', 'Samuel’s former spouse.'),
    m(12, 'Kebede', 'Alemu', 'male', '1971-05-18', null, 'Dessie'),
    m(13, 'Sara', 'Wolde', 'female', '1974-02-22', null, 'Hawassa'),
    m(14, 'Assefa', 'Girma', 'male', '1970-11-01', null, 'Adama'),
    m(15, 'Bethlehem', 'Tefera', 'female', '1972-04-17', null, 'Adama'),

    // Generation 3
    m(16, 'Abel', 'Bekele', 'male', '1998-03-14', null, 'Ottawa'),
    m(17, 'Selam', 'Bekele', 'female', '2001-07-26', null, 'Ottawa'),
    m(18, 'Meron', 'Assefa', 'female', '1999-09-09', null, 'Adama'),
    m(19, 'Nahom', 'Tadesse', 'male', '1995-12-12', null, 'Addis Ababa'),
    m(20, 'Rahel', 'Tadesse', 'female', '2000-02-02', null, 'Addis Ababa', 'Adopted by Mekdes and Daniel in 2003.'),
    m(21, 'Eden', 'Bekele', 'female', '2005-06-06', null, 'Toronto'),
    m(22, 'Biruk', 'Alemu', 'male', '1999-10-19', null, 'Dessie'),
    m(23, 'Hanna', 'Desta', 'female', '1996-01-28', null, 'Mekelle'),
    m(24, 'Robel', 'Haile', 'male', '2000-04-04', null, 'Ottawa'),

    // Generation 4
    m(25, 'Yafet', 'Tadesse', 'male', '2022-08-15', null, 'Addis Ababa'),
    m(26, 'Kidus', 'Haile', 'male', '2024-05-01', null, 'Ottawa'),
  ]

  let linkId = 1
  const pl = (parentId, childId, type = 'biological') => ({ id: linkId++, treeId: 1, parentId, childId, type })
  const parentLinks = [
    pl(1, 5), pl(2, 5), pl(1, 7), pl(2, 7), pl(1, 9), pl(2, 9),
    pl(3, 6), pl(4, 6), pl(3, 12), pl(4, 12),
    pl(5, 16), pl(6, 16), pl(5, 17), pl(6, 17),
    pl(7, 19), pl(8, 19), pl(7, 20, 'adoptive'), pl(8, 20, 'adoptive'),
    pl(9, 21), pl(10, 21),
    pl(12, 22), pl(13, 22),
    pl(14, 18), pl(15, 18),
    pl(19, 25), pl(23, 25),
    pl(17, 26), pl(24, 26),
  ]

  let marriageId = 1
  const mar = (spouse1Id, spouse2Id, dateMarried, dateDivorced = null) => ({
    id: marriageId++, treeId: 1, spouse1Id, spouse2Id, dateMarried, dateDivorced,
  })
  const marriages = [
    mar(1, 2, '1962-01-20'),
    mar(3, 4, '1964-06-14'),
    mar(5, 6, '1994-09-03'),
    mar(7, 8, '1993-02-11'),
    mar(9, 11, '1998-05-30', '2002-03-15'), // divorced — excluded from graph and relationships
    mar(9, 10, '2003-12-20'),
    mar(12, 13, '1997-08-08'),
    mar(14, 15, '1996-04-27'),
    mar(16, 18, '2025-07-19'),
    mar(19, 23, '2020-10-10'),
    mar(17, 24, '2023-06-24'),
  ]

  const users = [
    { id: 1, email: 'demo@lafadalu.test', password: 'demo1234', displayName: 'Demo User' },
    { id: 2, email: 'hirut@example.com', password: 'x', displayName: 'Hirut Alemu' },
    { id: 3, email: 'biruk@example.com', password: 'x', displayName: 'Biruk Alemu' },
  ]

  const trees = [
    {
      id: 1,
      name: 'Bekele family',
      description: 'Both sides of the family, back to the grandparents in Gondar and Dessie.',
      visibility: 'private',
      theme: 'ink',
      rootMemberId: 16,
      defaultFieldVisibility: { birth: 'members', death: 'members', photo: 'members', biography: 'contributors' },
      createdAt: '2026-10-12',
    },
  ]

  const access = [
    { treeId: 1, userId: 1, role: 'owner', memberId: 16 },
    { treeId: 1, userId: 2, role: 'contributor', memberId: 6 },
    { treeId: 1, userId: 3, role: 'viewer', memberId: 22 },
  ]

  const invitations = [
    {
      id: 1, treeId: 1, email: 'selam@example.com', role: 'contributor', memberId: 17,
      token: 'demo-invite-selam', status: 'pending', invitedByUserId: 1,
      expiresAt: new Date(Date.now() + 14 * 864e5).toISOString().slice(0, 10), createdAt: new Date().toISOString().slice(0, 10),
    },
    {
      id: 2, treeId: 1, email: 'biruk@example.com', role: 'viewer', memberId: 22,
      token: 'demo-invite-biruk', status: 'accepted', invitedByUserId: 1, acceptedByUserId: 3,
      expiresAt: '2026-11-01', createdAt: '2026-10-18',
    },
  ]

  members.forEach((x) => (x.treeId = 1))

  return { users, trees, access, members, parentLinks, marriages, invitations, nextIds: { member: 27, link: linkId, marriage: marriageId, tree: 2, user: 4, invitation: 3 } }
}
