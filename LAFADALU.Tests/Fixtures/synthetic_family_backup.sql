--
-- PostgreSQL database dump
--

\restrict 8RZEp1VKXyo8o8ICTqHrk1VDLcOF0wcYEuxgqM5QtxeySm7Ua8vCKmrGtSGWgRj

-- Dumped from database version 18.6
-- Dumped by pg_dump version 18.6

SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET transaction_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;

--
-- Name: gender; Type: TYPE; Schema: public; Owner: postgres
--

CREATE TYPE public.gender AS ENUM (
    'male',
    'female',
    'unspecified'
);


ALTER TYPE public.gender OWNER TO postgres;

--
-- Name: invitation_status; Type: TYPE; Schema: public; Owner: postgres
--

CREATE TYPE public.invitation_status AS ENUM (
    'pending',
    'accepted',
    'revoked',
    'expired'
);


ALTER TYPE public.invitation_status OWNER TO postgres;

--
-- Name: member_visibility; Type: TYPE; Schema: public; Owner: postgres
--

CREATE TYPE public.member_visibility AS ENUM (
    'all_members',
    'admins_editors',
    'member_only'
);


ALTER TYPE public.member_visibility OWNER TO postgres;

--
-- Name: parent_child_type; Type: TYPE; Schema: public; Owner: postgres
--

CREATE TYPE public.parent_child_type AS ENUM (
    'biological',
    'adoptive'
);


ALTER TYPE public.parent_child_type OWNER TO postgres;

--
-- Name: tree_role; Type: TYPE; Schema: public; Owner: postgres
--

CREATE TYPE public.tree_role AS ENUM (
    'viewer',
    'editor',
    'admin'
);


ALTER TYPE public.tree_role OWNER TO postgres;

--
-- Name: manage_family_member_archive(); Type: FUNCTION; Schema: public; Owner: postgres
--

CREATE FUNCTION public.manage_family_member_archive() RETURNS trigger
    LANGUAGE plpgsql
    AS $$
BEGIN
    IF TG_OP = 'INSERT' THEN
        IF NEW.is_archived THEN
            NEW.archived_at :=
                COALESCE(NEW.archived_at, CURRENT_TIMESTAMP);
        ELSE
            NEW.archived_at := NULL;
        END IF;

    ELSIF NEW.is_archived IS DISTINCT FROM OLD.is_archived THEN
        IF NEW.is_archived THEN
            NEW.archived_at := CURRENT_TIMESTAMP;
        ELSE
            NEW.archived_at := NULL;
        END IF;

    ELSE
        -- Preserve the original timestamp on unrelated updates.
        NEW.archived_at := OLD.archived_at;
    END IF;

    RETURN NEW;
END;
$$;


ALTER FUNCTION public.manage_family_member_archive() OWNER TO postgres;

--
-- Name: validate_parent_child_tree(); Type: FUNCTION; Schema: public; Owner: postgres
--

CREATE FUNCTION public.validate_parent_child_tree() RETURNS trigger
    LANGUAGE plpgsql
    AS $$
DECLARE
    parent_tree_id BIGINT;
    child_tree_id BIGINT;
BEGIN
    SELECT family_tree_id
      INTO parent_tree_id
      FROM family_member
     WHERE id = NEW.parent_id;

    SELECT family_tree_id
      INTO child_tree_id
      FROM family_member
     WHERE id = NEW.child_id;

    IF parent_tree_id IS DISTINCT FROM child_tree_id THEN
        RAISE EXCEPTION
            'Parent and child must belong to the same family tree';
    END IF;

    RETURN NEW;
END;
$$;


ALTER FUNCTION public.validate_parent_child_tree() OWNER TO postgres;

--
-- Name: enforce_single_direct_relationship(); Type: FUNCTION; Schema: public; Owner: postgres
--

CREATE FUNCTION public.enforce_single_direct_relationship() RETURNS trigger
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


ALTER FUNCTION public.enforce_single_direct_relationship() OWNER TO postgres;

--
-- Name: enforce_acyclic_parent_child(); Type: FUNCTION; Schema: public; Owner: postgres
--

CREATE FUNCTION public.enforce_acyclic_parent_child() RETURNS trigger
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


ALTER FUNCTION public.enforce_acyclic_parent_child() OWNER TO postgres;

SET default_tablespace = '';

SET default_table_access_method = heap;

--
-- Name: family_member; Type: TABLE; Schema: public; Owner: postgres
--

CREATE TABLE public.family_member (
    id bigint NOT NULL,
    family_tree_id bigint NOT NULL,
    user_id bigint,
    first_name text NOT NULL,
    last_name text NOT NULL,
    gender public.gender NOT NULL,
    birth_date date,
    death_date date,
    photo_url text,
    biography text,
    birth_visibility public.member_visibility DEFAULT 'all_members'::public.member_visibility NOT NULL,
    death_visibility public.member_visibility DEFAULT 'all_members'::public.member_visibility NOT NULL,
    photo_visibility public.member_visibility DEFAULT 'all_members'::public.member_visibility NOT NULL,
    biography_visibility public.member_visibility DEFAULT 'all_members'::public.member_visibility NOT NULL,
    is_archived boolean DEFAULT false NOT NULL,
    archived_at timestamp with time zone,
    CONSTRAINT family_member_archive_check CHECK ((((is_archived = false) AND (archived_at IS NULL)) OR ((is_archived = true) AND (archived_at IS NOT NULL)))),
    CONSTRAINT family_member_dates_check CHECK (((birth_date IS NULL) OR (death_date IS NULL) OR (death_date >= birth_date)))
);


ALTER TABLE public.family_member OWNER TO postgres;

--
-- Name: family_member_id_seq; Type: SEQUENCE; Schema: public; Owner: postgres
--

ALTER TABLE public.family_member ALTER COLUMN id ADD GENERATED ALWAYS AS IDENTITY (
    SEQUENCE NAME public.family_member_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: family_tree; Type: TABLE; Schema: public; Owner: postgres
--

CREATE TABLE public.family_tree (
    id bigint NOT NULL,
    name text NOT NULL,
    description text,
    created_by bigint NOT NULL,
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


ALTER TABLE public.family_tree OWNER TO postgres;

--
-- Name: family_tree_id_seq; Type: SEQUENCE; Schema: public; Owner: postgres
--

ALTER TABLE public.family_tree ALTER COLUMN id ADD GENERATED ALWAYS AS IDENTITY (
    SEQUENCE NAME public.family_tree_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: invitations; Type: TABLE; Schema: public; Owner: postgres
--

CREATE TABLE public.invitations (
    id bigint NOT NULL,
    tree_id bigint NOT NULL,
    email text,
    role public.tree_role NOT NULL,
    token_hash text NOT NULL,
    created_by bigint NOT NULL,
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    expires_at timestamp with time zone DEFAULT (CURRENT_TIMESTAMP + '14 days'::interval) NOT NULL,
    max_uses integer,
    use_count integer DEFAULT 0 NOT NULL,
    status public.invitation_status DEFAULT 'pending'::public.invitation_status NOT NULL,
    CONSTRAINT invitations_expiration_check CHECK ((expires_at > created_at)),
    CONSTRAINT invitations_max_uses_check CHECK (((max_uses IS NULL) OR (max_uses > 0))),
    CONSTRAINT invitations_type_check CHECK ((((email IS NOT NULL) AND (max_uses IS NULL)) OR ((email IS NULL) AND (max_uses = 10) AND (role = ANY (ARRAY['viewer'::public.tree_role, 'editor'::public.tree_role]))))),
    CONSTRAINT invitations_use_count_check CHECK ((use_count >= 0))
);


ALTER TABLE public.invitations OWNER TO postgres;

--
-- Name: invitations_id_seq; Type: SEQUENCE; Schema: public; Owner: postgres
--

ALTER TABLE public.invitations ALTER COLUMN id ADD GENERATED ALWAYS AS IDENTITY (
    SEQUENCE NAME public.invitations_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: marriages; Type: TABLE; Schema: public; Owner: postgres
--

CREATE TABLE public.marriages (
    spouse1_id bigint NOT NULL,
    spouse2_id bigint NOT NULL,
    date_married date,
    date_divorced date,
    family_tree_id bigint NOT NULL,
    CONSTRAINT marriages_date_check CHECK (((date_married IS NULL) OR (date_divorced IS NULL) OR (date_divorced >= date_married))),
    CONSTRAINT marriages_distinct_spouses CHECK ((spouse1_id <> spouse2_id))
);


ALTER TABLE public.marriages OWNER TO postgres;

--
-- Name: parent_child; Type: TABLE; Schema: public; Owner: postgres
--

CREATE TABLE public.parent_child (
    parent_id bigint NOT NULL,
    child_id bigint NOT NULL,
    type public.parent_child_type NOT NULL,
    family_tree_id bigint NOT NULL,
    CONSTRAINT parent_child_not_self CHECK ((parent_id <> child_id))
);


ALTER TABLE public.parent_child OWNER TO postgres;

--
-- Name: user_family_tree; Type: TABLE; Schema: public; Owner: postgres
--

CREATE TABLE public.user_family_tree (
    user_id bigint NOT NULL,
    tree_id bigint NOT NULL,
    role public.tree_role NOT NULL
);


ALTER TABLE public.user_family_tree OWNER TO postgres;

--
-- Name: users; Type: TABLE; Schema: public; Owner: postgres
--

CREATE TABLE public.users (
    id bigint NOT NULL,
    first_name text NOT NULL,
    last_name text NOT NULL,
    email text NOT NULL,
    password_hash text NOT NULL,
    email_verified_at timestamp with time zone
);


ALTER TABLE public.users OWNER TO postgres;

--
-- Name: users_id_seq; Type: SEQUENCE; Schema: public; Owner: postgres
--

ALTER TABLE public.users ALTER COLUMN id ADD GENERATED ALWAYS AS IDENTITY (
    SEQUENCE NAME public.users_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Data for Name: family_member; Type: TABLE DATA; Schema: public; Owner: postgres
--

COPY public.family_member (id, family_tree_id, user_id, first_name, last_name, gender, birth_date, death_date, photo_url, biography, birth_visibility, death_visibility, photo_visibility, biography_visibility, is_archived, archived_at) FROM stdin;
1	1	\N	G1-1-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
2	1	\N	G1-2-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
3	1	\N	G2-1-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
4	1	\N	G2-2-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
5	1	\N	G2-3-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
6	1	\N	G2-4-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
7	1	\N	G3-1-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
8	1	\N	G3-2-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
9	1	\N	G3-3-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
10	1	\N	G3-4-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
11	1	\N	G3-5-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
12	1	\N	G3-6-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
13	1	\N	G3-7-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
14	1	\N	G3-8-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
15	1	\N	G4-1-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
16	1	\N	G4-2-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
17	1	\N	G4-3-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
18	1	\N	G4-4-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
19	1	\N	G4-5-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
20	1	\N	G4-6-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
21	1	\N	G4-7-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
22	1	\N	G4-8-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
23	1	\N	G4-9-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
24	1	\N	G4-10-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
25	1	\N	G4-11-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
26	1	\N	G4-12-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
27	1	\N	G4-13-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
28	1	\N	G4-14-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
29	1	\N	G4-15-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
30	1	\N	G4-16-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
31	1	\N	G5-1-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
32	1	\N	G5-2-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
33	1	\N	G5-3-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
34	1	\N	G5-4-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
35	1	\N	G5-5-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
36	1	\N	G5-6-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
37	1	\N	G5-7-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
38	1	\N	G5-8-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
39	1	\N	G5-9-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
40	1	\N	G5-10-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
41	1	\N	G5-11-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
42	1	\N	G5-12-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
43	1	\N	G5-13-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
44	1	\N	G5-14-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
45	1	\N	G5-15-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
46	1	\N	G5-16-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
47	1	\N	G5-17-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
48	1	\N	G5-18-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
49	1	\N	G5-19-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
50	1	\N	G5-20-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
51	1	\N	G5-21-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
52	1	\N	G5-22-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
53	1	\N	G5-23-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
54	1	\N	G5-24-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
55	1	\N	G5-25-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
56	1	\N	G5-26-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
57	1	\N	G5-27-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
58	1	\N	G5-28-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
59	1	\N	G5-29-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
60	1	\N	G5-30-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
61	1	\N	G5-31-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
62	1	\N	G5-32-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
\.


--
-- Data for Name: family_tree; Type: TABLE DATA; Schema: public; Owner: postgres
--

COPY public.family_tree (id, name, description, created_by, created_at) FROM stdin;
1	Synthetic Family Test	Five-generation synthetic family tree for integration testing.	1	2026-11-04 11:49:53.956993-05
\.


--
-- Data for Name: invitations; Type: TABLE DATA; Schema: public; Owner: postgres
--

COPY public.invitations (id, tree_id, email, role, token_hash, created_by, created_at, expires_at, max_uses, use_count, status) FROM stdin;
\.


--
-- Data for Name: marriages; Type: TABLE DATA; Schema: public; Owner: postgres
--

COPY public.marriages (spouse1_id, spouse2_id, date_married, date_divorced, family_tree_id) FROM stdin;
1	2	\N	\N	1
3	4	\N	\N	1
5	6	\N	\N	1
7	8	\N	\N	1
9	10	\N	\N	1
11	12	\N	\N	1
13	14	\N	\N	1
15	16	\N	\N	1
17	18	\N	\N	1
19	20	\N	\N	1
21	22	\N	\N	1
23	24	\N	\N	1
25	26	\N	\N	1
27	28	\N	\N	1
29	30	\N	\N	1
31	32	\N	\N	1
33	34	\N	\N	1
35	36	\N	\N	1
37	38	\N	\N	1
39	40	\N	\N	1
41	42	\N	\N	1
43	44	\N	\N	1
45	46	\N	\N	1
47	48	\N	\N	1
49	50	\N	\N	1
51	52	\N	\N	1
53	54	\N	\N	1
55	56	\N	\N	1
57	58	\N	\N	1
59	60	\N	\N	1
61	62	\N	\N	1
\.


--
-- Data for Name: parent_child; Type: TABLE DATA; Schema: public; Owner: postgres
--

COPY public.parent_child (parent_id, child_id, type, family_tree_id) FROM stdin;
1	3	biological	1
2	3	biological	1
1	5	biological	1
2	5	biological	1
3	7	biological	1
4	7	biological	1
3	9	biological	1
4	9	biological	1
5	11	biological	1
6	11	biological	1
5	13	biological	1
6	13	biological	1
7	15	biological	1
8	15	biological	1
7	17	biological	1
8	17	biological	1
9	19	biological	1
10	19	biological	1
9	21	biological	1
10	21	biological	1
11	23	biological	1
12	23	biological	1
11	25	biological	1
12	25	biological	1
13	27	biological	1
14	27	biological	1
13	29	biological	1
14	29	biological	1
15	31	biological	1
16	31	biological	1
15	33	biological	1
16	33	biological	1
17	35	biological	1
18	35	biological	1
17	37	biological	1
18	37	biological	1
19	39	biological	1
20	39	biological	1
19	41	biological	1
20	41	biological	1
21	43	biological	1
22	43	biological	1
21	45	biological	1
22	45	biological	1
23	47	biological	1
24	47	biological	1
23	49	biological	1
24	49	biological	1
25	51	biological	1
26	51	biological	1
25	53	biological	1
26	53	biological	1
27	55	biological	1
28	55	biological	1
27	57	biological	1
28	57	biological	1
29	59	biological	1
30	59	biological	1
29	61	biological	1
30	61	biological	1
\.


--
-- Data for Name: user_family_tree; Type: TABLE DATA; Schema: public; Owner: postgres
--

COPY public.user_family_tree (user_id, tree_id, role) FROM stdin;
1	1	admin
\.


--
-- Data for Name: users; Type: TABLE DATA; Schema: public; Owner: postgres
--

COPY public.users (id, first_name, last_name, email, password_hash, email_verified_at) FROM stdin;
1	Test	User	test@test.ca	AQAAAAIAAYagAAAAEFE+aDqflJAGSyW0s++IVnnCcklh0sIkRQGI3dkPawbBIQdEC4+H7b+sQU3CvMkD3A==	\N
\.


--
-- Name: family_member_id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public.family_member_id_seq', 62, true);


--
-- Name: family_tree_id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public.family_tree_id_seq', 1, true);


--
-- Name: invitations_id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public.invitations_id_seq', 1, false);


--
-- Name: users_id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public.users_id_seq', 1, true);


--
-- Name: family_member family_member_pkey; Type: CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.family_member
    ADD CONSTRAINT family_member_pkey PRIMARY KEY (id);


--
-- Name: family_member family_member_tree_id_id_unique; Type: CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.family_member
    ADD CONSTRAINT family_member_tree_id_id_unique UNIQUE (family_tree_id, id);


--
-- Name: family_tree family_tree_pkey; Type: CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.family_tree
    ADD CONSTRAINT family_tree_pkey PRIMARY KEY (id);


--
-- Name: invitations invitations_pkey; Type: CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.invitations
    ADD CONSTRAINT invitations_pkey PRIMARY KEY (id);


--
-- Name: invitations invitations_token_hash_key; Type: CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.invitations
    ADD CONSTRAINT invitations_token_hash_key UNIQUE (token_hash);


--
-- Name: marriages marriages_pk; Type: CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.marriages
    ADD CONSTRAINT marriages_pk PRIMARY KEY (spouse1_id, spouse2_id);


--
-- Name: parent_child parent_child_pkey; Type: CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.parent_child
    ADD CONSTRAINT parent_child_pkey PRIMARY KEY (parent_id, child_id);


--
-- Name: parent_child uq_parent_child; Type: CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.parent_child
    ADD CONSTRAINT uq_parent_child UNIQUE (parent_id, child_id);


--
-- Name: user_family_tree user_family_tree_pkey; Type: CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.user_family_tree
    ADD CONSTRAINT user_family_tree_pkey PRIMARY KEY (user_id, tree_id);


--
-- Name: users users_email_key; Type: CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_email_key UNIQUE (email);


--
-- Name: users users_pkey; Type: CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_pkey PRIMARY KEY (id);


--
-- Name: family_member_tree_idx; Type: INDEX; Schema: public; Owner: postgres
--

CREATE INDEX family_member_tree_idx ON public.family_member USING btree (family_tree_id);


--
-- Name: family_member_user_idx; Type: INDEX; Schema: public; Owner: postgres
--

CREATE INDEX family_member_user_idx ON public.family_member USING btree (user_id);


--
-- Name: family_tree_created_by_idx; Type: INDEX; Schema: public; Owner: postgres
--

CREATE INDEX family_tree_created_by_idx ON public.family_tree USING btree (created_by);


--
-- Name: invitations_email_idx; Type: INDEX; Schema: public; Owner: postgres
--

CREATE INDEX invitations_email_idx ON public.invitations USING btree (email);


--
-- Name: invitations_tree_status_idx; Type: INDEX; Schema: public; Owner: postgres
--

CREATE INDEX invitations_tree_status_idx ON public.invitations USING btree (tree_id, status);


--
-- Name: marriages_pair_unique; Type: INDEX; Schema: public; Owner: postgres
--

CREATE UNIQUE INDEX marriages_pair_unique ON public.marriages USING btree (LEAST(spouse1_id, spouse2_id), GREATEST(spouse1_id, spouse2_id));


--
-- Name: marriages_spouse2_idx; Type: INDEX; Schema: public; Owner: postgres
--

CREATE INDEX marriages_spouse2_idx ON public.marriages USING btree (spouse2_id);


--
-- Name: parent_child_child_idx; Type: INDEX; Schema: public; Owner: postgres
--

CREATE INDEX parent_child_child_idx ON public.parent_child USING btree (child_id);


--
-- Name: family_member family_member_archive_trigger; Type: TRIGGER; Schema: public; Owner: postgres
--

CREATE TRIGGER family_member_archive_trigger BEFORE INSERT OR UPDATE ON public.family_member FOR EACH ROW EXECUTE FUNCTION public.manage_family_member_archive();


--
-- Name: parent_child parent_child_same_tree_trigger; Type: TRIGGER; Schema: public; Owner: postgres
--

CREATE TRIGGER parent_child_same_tree_trigger BEFORE INSERT OR UPDATE ON public.parent_child FOR EACH ROW EXECUTE FUNCTION public.validate_parent_child_tree();

--
-- Name: parent_child parent_child_single_direct_relationship_trigger; Type: TRIGGER; Schema: public; Owner: postgres
--

CREATE TRIGGER parent_child_single_direct_relationship_trigger BEFORE INSERT OR UPDATE ON public.parent_child FOR EACH ROW EXECUTE FUNCTION public.enforce_single_direct_relationship();

--
-- Name: parent_child parent_child_z_acyclic_trigger; Type: TRIGGER; Schema: public; Owner: postgres
--

CREATE TRIGGER parent_child_z_acyclic_trigger BEFORE INSERT OR UPDATE ON public.parent_child FOR EACH ROW EXECUTE FUNCTION public.enforce_acyclic_parent_child();

--
-- Name: marriages marriages_single_direct_relationship_trigger; Type: TRIGGER; Schema: public; Owner: postgres
--

CREATE TRIGGER marriages_single_direct_relationship_trigger BEFORE INSERT OR UPDATE ON public.marriages FOR EACH ROW EXECUTE FUNCTION public.enforce_single_direct_relationship();

--
-- Name: family_member family_member_family_tree_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.family_member
    ADD CONSTRAINT family_member_family_tree_id_fkey FOREIGN KEY (family_tree_id) REFERENCES public.family_tree(id) ON DELETE CASCADE;


--
-- Name: family_member family_member_user_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.family_member
    ADD CONSTRAINT family_member_user_id_fkey FOREIGN KEY (user_id) REFERENCES public.users(id) ON DELETE SET NULL;


--
-- Name: family_tree family_tree_created_by_fkey; Type: FK CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.family_tree
    ADD CONSTRAINT family_tree_created_by_fkey FOREIGN KEY (created_by) REFERENCES public.users(id);


--
-- Name: invitations invitations_created_by_fkey; Type: FK CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.invitations
    ADD CONSTRAINT invitations_created_by_fkey FOREIGN KEY (created_by) REFERENCES public.users(id);


--
-- Name: invitations invitations_tree_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.invitations
    ADD CONSTRAINT invitations_tree_id_fkey FOREIGN KEY (tree_id) REFERENCES public.family_tree(id) ON DELETE CASCADE;


--
-- Name: marriages marriages_spouse1_tree_fk; Type: FK CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.marriages
    ADD CONSTRAINT marriages_spouse1_tree_fk FOREIGN KEY (family_tree_id, spouse1_id) REFERENCES public.family_member(family_tree_id, id);


--
-- Name: marriages marriages_spouse2_tree_fk; Type: FK CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.marriages
    ADD CONSTRAINT marriages_spouse2_tree_fk FOREIGN KEY (family_tree_id, spouse2_id) REFERENCES public.family_member(family_tree_id, id);


--
-- Name: parent_child parent_child_child_tree_fk; Type: FK CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.parent_child
    ADD CONSTRAINT parent_child_child_tree_fk FOREIGN KEY (family_tree_id, child_id) REFERENCES public.family_member(family_tree_id, id);


--
-- Name: parent_child parent_child_parent_tree_fk; Type: FK CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.parent_child
    ADD CONSTRAINT parent_child_parent_tree_fk FOREIGN KEY (family_tree_id, parent_id) REFERENCES public.family_member(family_tree_id, id);


--
-- Name: user_family_tree user_family_tree_tree_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.user_family_tree
    ADD CONSTRAINT user_family_tree_tree_id_fkey FOREIGN KEY (tree_id) REFERENCES public.family_tree(id) ON DELETE CASCADE;


--
-- Name: user_family_tree user_family_tree_user_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: postgres
--

ALTER TABLE ONLY public.user_family_tree
    ADD CONSTRAINT user_family_tree_user_id_fkey FOREIGN KEY (user_id) REFERENCES public.users(id) ON DELETE CASCADE;


--
-- PostgreSQL database dump complete
--

\unrestrict 8RZEp1VKXyo8o8ICTqHrk1VDLcOF0wcYEuxgqM5QtxeySm7Ua8vCKmrGtSGWgRj
