BEGIN;

DO $$
BEGIN
    IF EXISTS (
        SELECT 1
        FROM public.family_tree
        WHERE id = 2
          AND created_by <> 1
    ) THEN
        RAISE EXCEPTION 'Family tree 2 is not owned by test user 1; refusing to replace it.';
    END IF;

    IF NOT EXISTS (
        SELECT 1
        FROM public.family_tree
        WHERE id = 1
          AND created_by = 1
    ) OR NOT EXISTS (
        SELECT 1
        FROM public.users
        WHERE id = 1
          AND email = 'test@test.ca'
    ) THEN
        RAISE EXCEPTION 'Expected family tree 1 and its test owner (user 1) before seeding tree 2.';
    END IF;

    IF (SELECT count(*) FROM public.family_member WHERE family_tree_id = 1) <> 62
       OR (SELECT count(*) FROM public.parent_child WHERE family_tree_id = 1) <> 60
       OR (SELECT count(*) FROM public.marriages WHERE family_tree_id = 1) <> 31 THEN
        RAISE EXCEPTION 'Unexpected source tree data; expected 62 members, 60 parent-child links, and 31 marriages in tree 1.';
    END IF;
END;
$$;

DELETE FROM public.parent_child
WHERE family_tree_id = 2
  AND EXISTS (
      SELECT 1
      FROM public.family_tree
      WHERE id = 2
        AND created_by = 1
  );
DELETE FROM public.marriages
WHERE family_tree_id = 2
  AND EXISTS (
      SELECT 1
      FROM public.family_tree
      WHERE id = 2
        AND created_by = 1
  );
DELETE FROM public.family_tree
WHERE id = 2
  AND created_by = 1;

CREATE TEMP TABLE tree_2_member_map (
    source_id bigint NOT NULL,
    family_copy text NOT NULL,
    target_id bigint NOT NULL UNIQUE,
    PRIMARY KEY (source_id, family_copy)
) ON COMMIT DROP;

WITH source_members AS (
    SELECT
        id,
        row_number() OVER (ORDER BY id) AS ordinal
    FROM public.family_member
    WHERE family_tree_id = 1
),
member_id_range AS (
    SELECT COALESCE(max(id), 0) AS max_id
    FROM public.family_member
)
INSERT INTO tree_2_member_map (source_id, family_copy, target_id)
SELECT source_members.id, 'Family1', member_id_range.max_id + source_members.ordinal
FROM source_members
CROSS JOIN member_id_range;

WITH source_members AS (
    SELECT
        id,
        row_number() OVER (ORDER BY id) AS ordinal
    FROM public.family_member
    WHERE family_tree_id = 1
),
member_id_range AS (
    SELECT COALESCE(max(id), 0) AS max_id
    FROM public.family_member
)
INSERT INTO tree_2_member_map (source_id, family_copy, target_id)
SELECT source_members.id, 'Family2', member_id_range.max_id + 62 + source_members.ordinal
FROM source_members
CROSS JOIN member_id_range;

INSERT INTO public.family_tree (id, name, description, created_by, created_at)
OVERRIDING SYSTEM VALUE
VALUES (
    2,
    'Family1 and Family2 Integration Test',
    'Two disconnected, identical copies of the synthetic family with surnames Family1 and Family2.',
    1,
    CURRENT_TIMESTAMP
);

INSERT INTO public.family_member (
    id,
    family_tree_id,
    user_id,
    first_name,
    last_name,
    gender,
    birth_date,
    death_date,
    photo_url,
    biography,
    birth_visibility,
    death_visibility,
    photo_visibility,
    biography_visibility,
    is_archived,
    archived_at
)
OVERRIDING SYSTEM VALUE
SELECT
    member_map.target_id,
    2,
    source_member.user_id,
    source_member.first_name,
    member_map.family_copy,
    source_member.gender,
    source_member.birth_date,
    source_member.death_date,
    source_member.photo_url,
    source_member.biography,
    source_member.birth_visibility,
    source_member.death_visibility,
    source_member.photo_visibility,
    source_member.biography_visibility,
    source_member.is_archived,
    source_member.archived_at
FROM tree_2_member_map AS member_map
JOIN public.family_member AS source_member
  ON source_member.id = member_map.source_id
 AND source_member.family_tree_id = 1;

INSERT INTO public.parent_child (parent_id, child_id, type, family_tree_id)
SELECT
    parent_map.target_id,
    child_map.target_id,
    source_link.type,
    2
FROM public.parent_child AS source_link
JOIN tree_2_member_map AS parent_map
  ON parent_map.source_id = source_link.parent_id
 AND parent_map.family_copy = 'Family1'
JOIN tree_2_member_map AS child_map
  ON child_map.source_id = source_link.child_id
 AND child_map.family_copy = 'Family1'
WHERE source_link.family_tree_id = 1;

INSERT INTO public.parent_child (parent_id, child_id, type, family_tree_id)
SELECT
    parent_map.target_id,
    child_map.target_id,
    source_link.type,
    2
FROM public.parent_child AS source_link
JOIN tree_2_member_map AS parent_map
  ON parent_map.source_id = source_link.parent_id
 AND parent_map.family_copy = 'Family2'
JOIN tree_2_member_map AS child_map
  ON child_map.source_id = source_link.child_id
 AND child_map.family_copy = 'Family2'
WHERE source_link.family_tree_id = 1;

INSERT INTO public.parent_child (parent_id, child_id, type, family_tree_id)
SELECT
    parent_map.target_id,
    child_map.target_id,
    'biological'::public.parent_child_type,
    2
FROM public.family_member AS source_parent
JOIN tree_2_member_map AS parent_map
  ON parent_map.source_id = source_parent.id
 AND parent_map.family_copy = 'Family1'
JOIN public.family_member AS source_child
  ON source_child.family_tree_id = 1
 AND source_child.first_name = 'G5-2-F-Spouse'
JOIN tree_2_member_map AS child_map
  ON child_map.source_id = source_child.id
 AND child_map.family_copy = 'Family2'
WHERE source_parent.family_tree_id = 1
  AND source_parent.first_name IN ('G4-15-F', 'G4-16-M-Spouse');

INSERT INTO public.marriages (
    spouse1_id,
    spouse2_id,
    date_married,
    date_divorced,
    family_tree_id
)
SELECT
    spouse1_map.target_id,
    spouse2_map.target_id,
    source_marriage.date_married,
    source_marriage.date_divorced,
    2
FROM public.marriages AS source_marriage
JOIN tree_2_member_map AS spouse1_map
  ON spouse1_map.source_id = source_marriage.spouse1_id
 AND spouse1_map.family_copy = 'Family1'
JOIN tree_2_member_map AS spouse2_map
  ON spouse2_map.source_id = source_marriage.spouse2_id
 AND spouse2_map.family_copy = 'Family1'
WHERE source_marriage.family_tree_id = 1;

INSERT INTO public.marriages (
    spouse1_id,
    spouse2_id,
    date_married,
    date_divorced,
    family_tree_id
)
SELECT
    spouse1_map.target_id,
    spouse2_map.target_id,
    source_marriage.date_married,
    source_marriage.date_divorced,
    2
FROM public.marriages AS source_marriage
JOIN tree_2_member_map AS spouse1_map
  ON spouse1_map.source_id = source_marriage.spouse1_id
 AND spouse1_map.family_copy = 'Family2'
JOIN tree_2_member_map AS spouse2_map
  ON spouse2_map.source_id = source_marriage.spouse2_id
 AND spouse2_map.family_copy = 'Family2'
WHERE source_marriage.family_tree_id = 1;

INSERT INTO public.user_family_tree (user_id, tree_id, role)
VALUES (1, 2, 'admin');

SELECT setval(
    pg_get_serial_sequence('public.family_member', 'id'),
    (SELECT max(id) FROM public.family_member),
    true
);
SELECT setval(
    pg_get_serial_sequence('public.family_tree', 'id'),
    (SELECT max(id) FROM public.family_tree),
    true
);

DO $$
BEGIN
    IF (SELECT count(*) FROM public.family_member WHERE family_tree_id = 2) <> 124
       OR (SELECT count(*) FROM public.family_member WHERE family_tree_id = 2 AND last_name = 'Family1') <> 62
       OR (SELECT count(*) FROM public.family_member WHERE family_tree_id = 2 AND last_name = 'Family2') <> 62
       OR (SELECT count(*) FROM public.parent_child WHERE family_tree_id = 2) <> 122
       OR (SELECT count(*) FROM public.marriages WHERE family_tree_id = 2) <> 62
       OR EXISTS (
           SELECT 1
           FROM public.parent_child link
           JOIN public.family_member parent
             ON parent.family_tree_id = link.family_tree_id
            AND parent.id = link.parent_id
           JOIN public.family_member child
             ON child.family_tree_id = link.family_tree_id
            AND child.id = link.child_id
           WHERE link.family_tree_id = 2
             AND parent.last_name <> child.last_name
             AND NOT (
                 parent.last_name = 'Family1'
                 AND parent.first_name IN ('G4-15-F', 'G4-16-M-Spouse')
                 AND child.last_name = 'Family2'
                 AND child.first_name = 'G5-2-F-Spouse'
                 AND link.type = 'biological'
             )
       )
       OR (
           SELECT count(*)
           FROM public.parent_child link
           JOIN public.family_member parent
             ON parent.family_tree_id = link.family_tree_id
            AND parent.id = link.parent_id
           JOIN public.family_member child
             ON child.family_tree_id = link.family_tree_id
            AND child.id = link.child_id
           WHERE link.family_tree_id = 2
             AND parent.last_name = 'Family1'
             AND parent.first_name IN ('G4-15-F', 'G4-16-M-Spouse')
             AND child.last_name = 'Family2'
             AND child.first_name = 'G5-2-F-Spouse'
             AND link.type = 'biological'
       ) <> 2
       OR EXISTS (
           SELECT 1
           FROM public.marriages marriage
           JOIN public.family_member spouse1
             ON spouse1.family_tree_id = marriage.family_tree_id
            AND spouse1.id = marriage.spouse1_id
           JOIN public.family_member spouse2
             ON spouse2.family_tree_id = marriage.family_tree_id
            AND spouse2.id = marriage.spouse2_id
           WHERE marriage.family_tree_id = 2
             AND spouse1.last_name <> spouse2.last_name
       )
       OR NOT EXISTS (
           SELECT 1
           FROM public.user_family_tree
           WHERE user_id = 1
             AND tree_id = 2
             AND role = 'admin'
       ) THEN
        RAISE EXCEPTION 'Tree 2 seed validation failed.';
    END IF;
END;
$$;

COMMIT;
