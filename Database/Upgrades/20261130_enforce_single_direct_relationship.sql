DO $$
DECLARE
    conflicting_pairs text;
BEGIN
    WITH relationship_pairs AS (
        SELECT
            family_tree_id,
            LEAST(parent_id, child_id) AS member1_id,
            GREATEST(parent_id, child_id) AS member2_id,
            'parent-child'::text AS relationship_type
        FROM public.parent_child

        UNION ALL

        SELECT
            family_tree_id,
            LEAST(spouse1_id, spouse2_id),
            GREATEST(spouse1_id, spouse2_id),
            'spouse'::text
        FROM public.marriages
    )
    SELECT string_agg(
        format(
            'tree %s, members %s and %s (%s)',
            family_tree_id,
            member1_id,
            member2_id,
            relationship_types
        ),
        E'\n'
    )
    INTO conflicting_pairs
    FROM (
        SELECT
            family_tree_id,
            member1_id,
            member2_id,
            string_agg(relationship_type, ' and ' ORDER BY relationship_type)
                AS relationship_types
        FROM relationship_pairs
        GROUP BY family_tree_id, member1_id, member2_id
        HAVING count(*) > 1
    ) AS conflicts;

    IF conflicting_pairs IS NOT NULL THEN
        RAISE EXCEPTION USING
            MESSAGE = 'Existing data contains pairs with more than one direct relationship; resolve these conflicts before applying this upgrade.',
            DETAIL = conflicting_pairs;
    END IF;
END;
$$;

CREATE OR REPLACE FUNCTION public.enforce_single_direct_relationship()
RETURNS trigger
LANGUAGE plpgsql
AS $$
DECLARE
    first_member_id bigint;
    second_member_id bigint;
    old_parent_id bigint;
    old_child_id bigint;
    relationship_exists boolean;
BEGIN
    IF TG_TABLE_NAME = 'parent_child' THEN
        first_member_id := NEW.parent_id;
        second_member_id := NEW.child_id;
    ELSE
        first_member_id := NEW.spouse1_id;
        second_member_id := NEW.spouse2_id;
    END IF;

    IF TG_OP = 'UPDATE' AND TG_TABLE_NAME = 'parent_child' THEN
        old_parent_id := OLD.parent_id;
        old_child_id := OLD.child_id;
    END IF;

    PERFORM member.id
    FROM public.family_member AS member
    WHERE member.family_tree_id = NEW.family_tree_id
      AND member.id IN (first_member_id, second_member_id)
    ORDER BY member.id
    FOR UPDATE;

    IF TG_TABLE_NAME = 'parent_child' THEN
        SELECT EXISTS (
            SELECT 1
            FROM public.marriages AS marriage
            WHERE marriage.family_tree_id = NEW.family_tree_id
              AND (
                    (marriage.spouse1_id = first_member_id AND marriage.spouse2_id = second_member_id)
                 OR (marriage.spouse1_id = second_member_id AND marriage.spouse2_id = first_member_id)
              )
        ) OR EXISTS (
            SELECT 1
            FROM public.parent_child AS existing_link
            WHERE existing_link.family_tree_id = NEW.family_tree_id
              AND existing_link.parent_id = second_member_id
              AND existing_link.child_id = first_member_id
              AND (existing_link.parent_id, existing_link.child_id)
                  IS DISTINCT FROM (old_parent_id, old_child_id)
        )
        INTO relationship_exists;
    ELSE
        SELECT EXISTS (
            SELECT 1
            FROM public.parent_child AS parent_link
            WHERE parent_link.family_tree_id = NEW.family_tree_id
              AND (
                    (parent_link.parent_id = first_member_id AND parent_link.child_id = second_member_id)
                 OR (parent_link.parent_id = second_member_id AND parent_link.child_id = first_member_id)
              )
        )
        INTO relationship_exists;
    END IF;

    IF relationship_exists THEN
        RAISE EXCEPTION USING
            ERRCODE = '23514',
            CONSTRAINT = 'family_pair_single_relationship',
            MESSAGE = 'Two family members can have only one direct relationship: parent-child or spouse.';
    END IF;

    RETURN NEW;
END;
$$;

DROP TRIGGER IF EXISTS parent_child_single_direct_relationship_trigger
    ON public.parent_child;
CREATE TRIGGER parent_child_single_direct_relationship_trigger
    BEFORE INSERT OR UPDATE ON public.parent_child
    FOR EACH ROW
    EXECUTE FUNCTION public.enforce_single_direct_relationship();

DROP TRIGGER IF EXISTS marriages_single_direct_relationship_trigger
    ON public.marriages;
CREATE TRIGGER marriages_single_direct_relationship_trigger
    BEFORE INSERT OR UPDATE ON public.marriages
    FOR EACH ROW
    EXECUTE FUNCTION public.enforce_single_direct_relationship();
