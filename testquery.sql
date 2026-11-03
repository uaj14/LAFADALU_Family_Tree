

-- =========================================================
-- 1. CREATE TEST USER
-- =========================================================

INSERT INTO public.users (
    first_name,
    last_name,
    email,
    password_hash
)
VALUES (
    'Test',
    'Owner',
    'jfk.test@example.com',
    'TEST_ONLY_NOT_A_REAL_PASSWORD_HASH'
)
ON CONFLICT (email) DO NOTHING;


-- =========================================================
-- 2. CREATE FAMILY TREE
-- =========================================================

INSERT INTO public.family_tree (
    name,
    description,
    created_by
)
SELECT
    'JFK Immediate Family Test',
    'Historical family snapshot as of November 22, 1963',
    u.id
FROM public.users u
WHERE u.email = 'jfk.test@example.com'
  AND NOT EXISTS (
      SELECT 1
      FROM public.family_tree t
      WHERE t.name = 'JFK Immediate Family Test'
        AND t.created_by = u.id
  );


-- =========================================================
-- 3. ASSIGN ADMIN ROLE
-- =========================================================

INSERT INTO public.user_family_tree (
    user_id,
    tree_id,
    role
)
SELECT
    u.id,
    t.id,
    'admin'::public.tree_role
FROM public.users u
JOIN public.family_tree t
    ON t.created_by = u.id
WHERE u.email = 'jfk.test@example.com'
  AND t.name = 'JFK Immediate Family Test'
ON CONFLICT (user_id, tree_id) DO NOTHING;


-- =========================================================
-- 4. INSERT FAMILY MEMBERS
--
-- For this historical snapshot, death_date is populated
-- only for people who had died by November 22, 1963.
-- People alive on that date have NULL death_date.
-- =========================================================

WITH people (
    first_name,
    last_name,
    gender,
    birth_date,
    death_date
) AS (
    VALUES
    -- Parents
    (
        'Joseph Patrick',
        'Kennedy',
        'male'::public.family_gender,
        DATE '1888-09-06',
        NULL::date
    ),
    (
        'Rose Elizabeth Fitzgerald',
        'Kennedy',
        'female'::public.family_gender,
        DATE '1890-07-22',
        NULL::date
    ),

    -- Children of Joseph and Rose
    (
        'Joseph Patrick Jr.',
        'Kennedy',
        'male'::public.family_gender,
        DATE '1915-07-25',
        DATE '1944-08-12'
    ),
    (
        'John Fitzgerald',
        'Kennedy',
        'male'::public.family_gender,
        DATE '1917-05-29',
        DATE '1963-11-22'
    ),
    (
        'Rose Marie',
        'Kennedy',
        'female'::public.family_gender,
        DATE '1918-09-13',
        NULL::date
    ),
    (
        'Kathleen Agnes',
        'Kennedy',
        'female'::public.family_gender,
        DATE '1920-02-20',
        DATE '1948-05-13'
    ),
    (
        'Eunice Mary',
        'Kennedy',
        'female'::public.family_gender,
        DATE '1921-07-10',
        NULL::date
    ),
    (
        'Patricia Helen',
        'Kennedy',
        'female'::public.family_gender,
        DATE '1924-05-06',
        NULL::date
    ),
    (
        'Robert Francis',
        'Kennedy',
        'male'::public.family_gender,
        DATE '1925-11-20',
        NULL::date
    ),
    (
        'Jean Ann',
        'Kennedy',
        'female'::public.family_gender,
        DATE '1928-02-20',
        NULL::date
    ),
    (
        'Edward Moore',
        'Kennedy',
        'male'::public.family_gender,
        DATE '1932-02-22',
        NULL::date
    ),

    -- JFK's wife
    (
        'Jacqueline Lee Bouvier',
        'Kennedy',
        'female'::public.family_gender,
        DATE '1929-07-28',
        NULL::date
    ),

    -- JFK's children
    (
        'Arabella',
        'Kennedy',
        'female'::public.family_gender,
        DATE '1956-08-23',
        DATE '1956-08-23'
    ),
    (
        'Caroline Bouvier',
        'Kennedy',
        'female'::public.family_gender,
        DATE '1957-11-27',
        NULL::date
    ),
    (
        'John Fitzgerald Jr.',
        'Kennedy',
        'male'::public.family_gender,
        DATE '1960-11-25',
        NULL::date
    ),
    (
        'Patrick Bouvier',
        'Kennedy',
        'male'::public.family_gender,
        DATE '1963-08-07',
        DATE '1963-08-09'
    )
)
INSERT INTO public.family_member (
    family_tree_id,
    first_name,
    last_name,
    gender,
    birth_date,
    death_date
)
SELECT
    t.id,
    p.first_name,
    p.last_name,
    p.gender,
    p.birth_date,
    p.death_date
FROM people p
CROSS JOIN public.family_tree t
JOIN public.users u
    ON u.id = t.created_by
WHERE u.email = 'jfk.test@example.com'
  AND t.name = 'JFK Immediate Family Test'
  AND NOT EXISTS (
      SELECT 1
      FROM public.family_member existing
      WHERE existing.family_tree_id = t.id
        AND existing.first_name = p.first_name
        AND existing.last_name = p.last_name
  );


-- =========================================================
-- 5. INSERT PARENT-CHILD RELATIONSHIPS
--
-- Joseph and Rose are parents of all nine children.
-- JFK and Jacqueline are parents of their four children.
-- =========================================================

WITH relationships (parent_name, child_name) AS (
    VALUES
    -- Joseph Kennedy Sr. -> children
    ('Joseph Patrick', 'Joseph Patrick Jr.'),
    ('Joseph Patrick', 'John Fitzgerald'),
    ('Joseph Patrick', 'Rose Marie'),
    ('Joseph Patrick', 'Kathleen Agnes'),
    ('Joseph Patrick', 'Eunice Mary'),
    ('Joseph Patrick', 'Patricia Helen'),
    ('Joseph Patrick', 'Robert Francis'),
    ('Joseph Patrick', 'Jean Ann'),
    ('Joseph Patrick', 'Edward Moore'),

    -- Rose Kennedy -> children
    ('Rose Elizabeth Fitzgerald', 'Joseph Patrick Jr.'),
    ('Rose Elizabeth Fitzgerald', 'John Fitzgerald'),
    ('Rose Elizabeth Fitzgerald', 'Rose Marie'),
    ('Rose Elizabeth Fitzgerald', 'Kathleen Agnes'),
    ('Rose Elizabeth Fitzgerald', 'Eunice Mary'),
    ('Rose Elizabeth Fitzgerald', 'Patricia Helen'),
    ('Rose Elizabeth Fitzgerald', 'Robert Francis'),
    ('Rose Elizabeth Fitzgerald', 'Jean Ann'),
    ('Rose Elizabeth Fitzgerald', 'Edward Moore'),

    -- JFK -> children
    ('John Fitzgerald', 'Arabella'),
    ('John Fitzgerald', 'Caroline Bouvier'),
    ('John Fitzgerald', 'John Fitzgerald Jr.'),
    ('John Fitzgerald', 'Patrick Bouvier'),

    -- Jacqueline -> children
    ('Jacqueline Lee Bouvier', 'Arabella'),
    ('Jacqueline Lee Bouvier', 'Caroline Bouvier'),
    ('Jacqueline Lee Bouvier', 'John Fitzgerald Jr.'),
    ('Jacqueline Lee Bouvier', 'Patrick Bouvier')
)
INSERT INTO public.parent_child (
    parent_id,
    child_id,
    type
)
SELECT
    parent.id,
    child.id,
    'biological'::public.parent_child_type
FROM relationships r
JOIN public.family_member parent
    ON parent.first_name = r.parent_name
JOIN public.family_member child
    ON child.first_name = r.child_name
JOIN public.family_tree t
    ON t.id = parent.family_tree_id
JOIN public.users u
    ON u.id = t.created_by
WHERE u.email = 'jfk.test@example.com'
  AND t.name = 'JFK Immediate Family Test'
  AND child.family_tree_id = t.id
ON CONFLICT (parent_id, child_id) DO NOTHING;


-- =========================================================
-- 6. INSERT MARRIAGES
-- =========================================================

WITH marriages_to_insert (
    spouse1_name,
    spouse2_name,
    date_married
) AS (
    VALUES
    (
        'Joseph Patrick',
        'Rose Elizabeth Fitzgerald',
        DATE '1914-10-07'
    ),
    (
        'John Fitzgerald',
        'Jacqueline Lee Bouvier',
        DATE '1953-09-12'
    )
)
INSERT INTO public.marriages (
    spouse1_id,
    spouse2_id,
    date_married
)
SELECT
    a.id,
    b.id,
    m.date_married
FROM marriages_to_insert m
JOIN public.family_member a
    ON a.first_name = m.spouse1_name
JOIN public.family_member b
    ON b.first_name = m.spouse2_name
JOIN public.family_tree t
    ON t.id = a.family_tree_id
JOIN public.users u
    ON u.id = t.created_by
WHERE u.email = 'jfk.test@example.com'
  AND t.name = 'JFK Immediate Family Test'
  AND b.family_tree_id = t.id
ON CONFLICT DO NOTHING;




---

SELECT COUNT(*) AS member_count
FROM public.family_member fm
JOIN public.family_tree t
    ON t.id = fm.family_tree_id
JOIN public.users u
    ON u.id = t.created_by
WHERE u.email = 'jfk.test@example.com'
  AND t.name = 'JFK Immediate Family Test';

  ---

  SELECT COUNT(*) AS parent_child_count
FROM public.parent_child pc
JOIN public.family_member fm
    ON fm.id = pc.parent_id
JOIN public.family_tree t
    ON t.id = fm.family_tree_id
JOIN public.users u
    ON u.id = t.created_by
WHERE u.email = 'jfk.test@example.com'
  AND t.name = 'JFK Immediate Family Test';