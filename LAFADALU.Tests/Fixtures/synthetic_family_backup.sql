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
96	1	\N	G1-1-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
97	1	\N	G1-2-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
98	1	\N	G2-1-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
99	1	\N	G2-2-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
100	1	\N	G2-3-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
101	1	\N	G2-4-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
102	1	\N	G3-1-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
103	1	\N	G3-2-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
104	1	\N	G3-3-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
105	1	\N	G3-4-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
106	1	\N	G3-5-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
107	1	\N	G3-6-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
108	1	\N	G3-7-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
109	1	\N	G3-8-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
110	1	\N	G4-1-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
111	1	\N	G4-2-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
112	1	\N	G4-3-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
113	1	\N	G4-4-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
114	1	\N	G4-5-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
115	1	\N	G4-6-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
116	1	\N	G4-7-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
117	1	\N	G4-8-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
118	1	\N	G4-9-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
119	1	\N	G4-10-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
120	1	\N	G4-11-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
121	1	\N	G4-12-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
122	1	\N	G4-13-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
123	1	\N	G4-14-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
124	1	\N	G4-15-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
125	1	\N	G4-16-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
126	1	\N	G5-1-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
127	1	\N	G5-2-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
128	1	\N	G5-3-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
129	1	\N	G5-4-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
130	1	\N	G5-5-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
131	1	\N	G5-6-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
132	1	\N	G5-7-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
133	1	\N	G5-8-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
134	1	\N	G5-9-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
135	1	\N	G5-10-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
136	1	\N	G5-11-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
137	1	\N	G5-12-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
138	1	\N	G5-13-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
139	1	\N	G5-14-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
140	1	\N	G5-15-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
141	1	\N	G5-16-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
142	1	\N	G5-17-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
143	1	\N	G5-18-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
144	1	\N	G5-19-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
145	1	\N	G5-20-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
146	1	\N	G5-21-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
147	1	\N	G5-22-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
148	1	\N	G5-23-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
149	1	\N	G5-24-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
150	1	\N	G5-25-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
151	1	\N	G5-26-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
152	1	\N	G5-27-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
153	1	\N	G5-28-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
154	1	\N	G5-29-M	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
155	1	\N	G5-30-F-Spouse	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
156	1	\N	G5-31-F	Synthetic Test	female	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
157	1	\N	G5-32-M-Spouse	Synthetic Test	male	\N	\N	\N	\N	all_members	all_members	all_members	all_members	f	\N
\.


--
-- Data for Name: family_tree; Type: TABLE DATA; Schema: public; Owner: postgres
--

COPY public.family_tree (id, name, description, created_by, created_at) FROM stdin;
1	Synthetic Family Test	Five-generation synthetic family tree for integration testing.	5	2026-11-04 11:49:53.956993-05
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
96	97	\N	\N	1
98	99	\N	\N	1
100	101	\N	\N	1
102	103	\N	\N	1
104	105	\N	\N	1
106	107	\N	\N	1
108	109	\N	\N	1
110	111	\N	\N	1
112	113	\N	\N	1
114	115	\N	\N	1
116	117	\N	\N	1
118	119	\N	\N	1
120	121	\N	\N	1
122	123	\N	\N	1
124	125	\N	\N	1
126	127	\N	\N	1
128	129	\N	\N	1
130	131	\N	\N	1
132	133	\N	\N	1
134	135	\N	\N	1
136	137	\N	\N	1
138	139	\N	\N	1
140	141	\N	\N	1
142	143	\N	\N	1
144	145	\N	\N	1
146	147	\N	\N	1
148	149	\N	\N	1
150	151	\N	\N	1
152	153	\N	\N	1
154	155	\N	\N	1
156	157	\N	\N	1
\.


--
-- Data for Name: parent_child; Type: TABLE DATA; Schema: public; Owner: postgres
--

COPY public.parent_child (parent_id, child_id, type, family_tree_id) FROM stdin;
96	98	biological	1
97	98	biological	1
96	100	biological	1
97	100	biological	1
98	102	biological	1
99	102	biological	1
98	104	biological	1
99	104	biological	1
100	106	biological	1
101	106	biological	1
100	108	biological	1
101	108	biological	1
102	110	biological	1
103	110	biological	1
102	112	biological	1
103	112	biological	1
104	114	biological	1
105	114	biological	1
104	116	biological	1
105	116	biological	1
106	118	biological	1
107	118	biological	1
106	120	biological	1
107	120	biological	1
108	122	biological	1
109	122	biological	1
108	124	biological	1
109	124	biological	1
110	126	biological	1
111	126	biological	1
110	128	biological	1
111	128	biological	1
112	130	biological	1
113	130	biological	1
112	132	biological	1
113	132	biological	1
114	134	biological	1
115	134	biological	1
114	136	biological	1
115	136	biological	1
116	138	biological	1
117	138	biological	1
116	140	biological	1
117	140	biological	1
118	142	biological	1
119	142	biological	1
118	144	biological	1
119	144	biological	1
120	146	biological	1
121	146	biological	1
120	148	biological	1
121	148	biological	1
122	150	biological	1
123	150	biological	1
122	152	biological	1
123	152	biological	1
124	154	biological	1
125	154	biological	1
124	156	biological	1
125	156	biological	1
\.


--
-- Data for Name: user_family_tree; Type: TABLE DATA; Schema: public; Owner: postgres
--

COPY public.user_family_tree (user_id, tree_id, role) FROM stdin;
5	1	admin
\.


--
-- Data for Name: users; Type: TABLE DATA; Schema: public; Owner: postgres
--

COPY public.users (id, first_name, last_name, email, password_hash, email_verified_at) FROM stdin;
5	Test	User	familytree.test@example.com	pass	\N
\.


--
-- Name: family_member_id_seq; Type: SEQUENCE SET; Schema: public; Owner: postgres
--

SELECT pg_catalog.setval('public.family_member_id_seq', 157, true);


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

SELECT pg_catalog.setval('public.users_id_seq', 5, true);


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
