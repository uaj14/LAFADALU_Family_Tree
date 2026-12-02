DO $$
DECLARE
    cyclic_paths text;
BEGIN
    WITH RECURSIVE reachable AS (
        SELECT family_tree_id, parent_id AS ancestor_id, child_id AS descendant_id
        FROM public.parent_child

        UNION

        SELECT
            reachable.family_tree_id,
            reachable.ancestor_id,
            parent_child.child_id
        FROM reachable
        JOIN public.parent_child AS parent_child
          ON parent_child.family_tree_id = reachable.family_tree_id
         AND parent_child.parent_id = reachable.descendant_id
    )
    SELECT string_agg(
        format('tree %s, member %s', family_tree_id, ancestor_id),
        E'\n'
    )
    INTO cyclic_paths
    FROM (
        SELECT DISTINCT family_tree_id, ancestor_id
        FROM reachable
        WHERE ancestor_id = descendant_id
    ) AS cycles;

    IF cyclic_paths IS NOT NULL THEN
        RAISE NOTICE 'Existing parent-child cycles were retained; new links that create cycles will be rejected. Affected paths: %',
            cyclic_paths;
    END IF;
END;
$$;

CREATE OR REPLACE FUNCTION public.enforce_acyclic_parent_child()
RETURNS trigger
LANGUAGE plpgsql
AS $$
DECLARE
    old_parent_id bigint;
    old_child_id bigint;
    cycle_exists boolean;
BEGIN
    IF TG_OP = 'UPDATE'
       AND NEW.parent_id = OLD.parent_id
       AND NEW.child_id = OLD.child_id
       AND NEW.family_tree_id = OLD.family_tree_id THEN
        RETURN NEW;
    END IF;

    IF TG_OP = 'UPDATE' THEN
        old_parent_id := OLD.parent_id;
        old_child_id := OLD.child_id;
    END IF;

    PERFORM id
    FROM public.family_tree
    WHERE id = NEW.family_tree_id
    FOR UPDATE;

    WITH RECURSIVE descendants(member_id) AS (
        SELECT NEW.child_id

        UNION

        SELECT parent_child.child_id
        FROM descendants
        JOIN public.parent_child AS parent_child
          ON parent_child.family_tree_id = NEW.family_tree_id
         AND parent_child.parent_id = descendants.member_id
        WHERE (TG_OP <> 'UPDATE'
               OR (parent_child.parent_id, parent_child.child_id)
                  IS DISTINCT FROM (old_parent_id, old_child_id))
    )
    SELECT EXISTS (
        SELECT 1
        FROM descendants
        WHERE member_id = NEW.parent_id
    )
    INTO cycle_exists;

    IF cycle_exists THEN
        RAISE EXCEPTION USING
            ERRCODE = '23514',
            CONSTRAINT = 'parent_child_acyclic',
            MESSAGE = 'This parent-child link would create a cycle in the family tree.';
    END IF;

    RETURN NEW;
END;
$$;

DROP TRIGGER IF EXISTS parent_child_acyclic_trigger
    ON public.parent_child;
DROP TRIGGER IF EXISTS parent_child_z_acyclic_trigger
    ON public.parent_child;
CREATE TRIGGER parent_child_z_acyclic_trigger
    BEFORE INSERT OR UPDATE ON public.parent_child
    FOR EACH ROW
    EXECUTE FUNCTION public.enforce_acyclic_parent_child();
