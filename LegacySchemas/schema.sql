--
-- PostgreSQL database dump
--

\restrict BdIuqlIfxwBt3djBbIxCB8EtXqsIYZRW72h3mzZwjP8EFvfyJtHOsnpqgDmyfSa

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
-- Name: family_gender; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.family_gender AS ENUM (
    'male',
    'female'
);


--
-- Name: invitation_status; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.invitation_status AS ENUM (
    'pending',
    'accepted',
    'revoked',
    'expired'
);


--
-- Name: member_visibility; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.member_visibility AS ENUM (
    'all_members',
    'admins_editors',
    'member_only'
);


--
-- Name: parent_child_type; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.parent_child_type AS ENUM (
    'biological',
    'adoptive'
);


--
-- Name: tree_role; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.tree_role AS ENUM (
    'viewer',
    'editor',
    'admin'
);


--
-- Name: manage_family_member_archive(); Type: FUNCTION; Schema: public; Owner: -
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


--
-- Name: validate_parent_child_tree(); Type: FUNCTION; Schema: public; Owner: -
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


SET default_tablespace = '';

SET default_table_access_method = heap;

--
-- Name: family_member; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.family_member (
    id bigint NOT NULL,
    family_tree_id bigint NOT NULL,
    user_id bigint,
    first_name text NOT NULL,
    last_name text NOT NULL,
    gender public.family_gender NOT NULL,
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


--
-- Name: family_member_id_seq; Type: SEQUENCE; Schema: public; Owner: -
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
-- Name: family_tree; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.family_tree (
    id bigint NOT NULL,
    name text NOT NULL,
    description text,
    created_by bigint NOT NULL,
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: family_tree_id_seq; Type: SEQUENCE; Schema: public; Owner: -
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
-- Name: invitations; Type: TABLE; Schema: public; Owner: -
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


--
-- Name: invitations_id_seq; Type: SEQUENCE; Schema: public; Owner: -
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
-- Name: marriages; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.marriages (
    spouse1_id bigint NOT NULL,
    spouse2_id bigint NOT NULL,
    date_married date,
    date_divorced date,
    CONSTRAINT marriages_date_check CHECK (((date_married IS NULL) OR (date_divorced IS NULL) OR (date_divorced >= date_married))),
    CONSTRAINT marriages_distinct_spouses CHECK ((spouse1_id <> spouse2_id))
);


--
-- Name: parent_child; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.parent_child (
    parent_id bigint NOT NULL,
    child_id bigint NOT NULL,
    type public.parent_child_type NOT NULL,
    CONSTRAINT parent_child_not_self CHECK ((parent_id <> child_id))
);


--
-- Name: user_family_tree; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.user_family_tree (
    user_id bigint NOT NULL,
    tree_id bigint NOT NULL,
    role public.tree_role NOT NULL
);


--
-- Name: users; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.users (
    id bigint NOT NULL,
    first_name text NOT NULL,
    last_name text NOT NULL,
    email text NOT NULL,
    password_hash text NOT NULL,
    email_verified_at timestamp with time zone
);


--
-- Name: users_id_seq; Type: SEQUENCE; Schema: public; Owner: -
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
-- Name: family_member family_member_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.family_member
    ADD CONSTRAINT family_member_pkey PRIMARY KEY (id);


--
-- Name: family_member family_member_tree_id_id_unique; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.family_member
    ADD CONSTRAINT family_member_tree_id_id_unique UNIQUE (family_tree_id, id);


--
-- Name: family_tree family_tree_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.family_tree
    ADD CONSTRAINT family_tree_pkey PRIMARY KEY (id);


--
-- Name: invitations invitations_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.invitations
    ADD CONSTRAINT invitations_pkey PRIMARY KEY (id);


--
-- Name: invitations invitations_token_hash_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.invitations
    ADD CONSTRAINT invitations_token_hash_key UNIQUE (token_hash);


--
-- Name: marriages marriages_pk; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.marriages
    ADD CONSTRAINT marriages_pk PRIMARY KEY (spouse1_id, spouse2_id);


--
-- Name: parent_child parent_child_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parent_child
    ADD CONSTRAINT parent_child_pkey PRIMARY KEY (parent_id, child_id);


--
-- Name: user_family_tree user_family_tree_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.user_family_tree
    ADD CONSTRAINT user_family_tree_pkey PRIMARY KEY (user_id, tree_id);


--
-- Name: users users_email_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_email_key UNIQUE (email);


--
-- Name: users users_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_pkey PRIMARY KEY (id);


--
-- Name: family_member_tree_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX family_member_tree_idx ON public.family_member USING btree (family_tree_id);


--
-- Name: family_member_user_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX family_member_user_idx ON public.family_member USING btree (user_id);


--
-- Name: family_tree_created_by_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX family_tree_created_by_idx ON public.family_tree USING btree (created_by);


--
-- Name: invitations_email_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX invitations_email_idx ON public.invitations USING btree (email);


--
-- Name: invitations_tree_status_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX invitations_tree_status_idx ON public.invitations USING btree (tree_id, status);


--
-- Name: marriages_pair_unique; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX marriages_pair_unique ON public.marriages USING btree (LEAST(spouse1_id, spouse2_id), GREATEST(spouse1_id, spouse2_id));


--
-- Name: marriages_spouse2_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX marriages_spouse2_idx ON public.marriages USING btree (spouse2_id);


--
-- Name: parent_child_child_idx; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX parent_child_child_idx ON public.parent_child USING btree (child_id);


--
-- Name: family_member family_member_archive_trigger; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER family_member_archive_trigger BEFORE INSERT OR UPDATE ON public.family_member FOR EACH ROW EXECUTE FUNCTION public.manage_family_member_archive();


--
-- Name: parent_child parent_child_same_tree_trigger; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER parent_child_same_tree_trigger BEFORE INSERT OR UPDATE ON public.parent_child FOR EACH ROW EXECUTE FUNCTION public.validate_parent_child_tree();


--
-- Name: family_member family_member_family_tree_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.family_member
    ADD CONSTRAINT family_member_family_tree_id_fkey FOREIGN KEY (family_tree_id) REFERENCES public.family_tree(id) ON DELETE CASCADE;


--
-- Name: family_member family_member_user_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.family_member
    ADD CONSTRAINT family_member_user_id_fkey FOREIGN KEY (user_id) REFERENCES public.users(id) ON DELETE SET NULL;


--
-- Name: family_tree family_tree_created_by_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.family_tree
    ADD CONSTRAINT family_tree_created_by_fkey FOREIGN KEY (created_by) REFERENCES public.users(id);


--
-- Name: invitations invitations_created_by_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.invitations
    ADD CONSTRAINT invitations_created_by_fkey FOREIGN KEY (created_by) REFERENCES public.users(id);


--
-- Name: invitations invitations_tree_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.invitations
    ADD CONSTRAINT invitations_tree_id_fkey FOREIGN KEY (tree_id) REFERENCES public.family_tree(id) ON DELETE CASCADE;


--
-- Name: marriages marriages_spouse1_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.marriages
    ADD CONSTRAINT marriages_spouse1_id_fkey FOREIGN KEY (spouse1_id) REFERENCES public.family_member(id) ON DELETE CASCADE;


--
-- Name: marriages marriages_spouse2_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.marriages
    ADD CONSTRAINT marriages_spouse2_id_fkey FOREIGN KEY (spouse2_id) REFERENCES public.family_member(id) ON DELETE CASCADE;


--
-- Name: parent_child parent_child_child_fk; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parent_child
    ADD CONSTRAINT parent_child_child_fk FOREIGN KEY (child_id) REFERENCES public.family_member(id) ON DELETE CASCADE;


--
-- Name: parent_child parent_child_parent_fk; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parent_child
    ADD CONSTRAINT parent_child_parent_fk FOREIGN KEY (parent_id) REFERENCES public.family_member(id) ON DELETE CASCADE;


--
-- Name: user_family_tree user_family_tree_tree_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.user_family_tree
    ADD CONSTRAINT user_family_tree_tree_id_fkey FOREIGN KEY (tree_id) REFERENCES public.family_tree(id) ON DELETE CASCADE;


--
-- Name: user_family_tree user_family_tree_user_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.user_family_tree
    ADD CONSTRAINT user_family_tree_user_id_fkey FOREIGN KEY (user_id) REFERENCES public.users(id) ON DELETE CASCADE;


--
-- PostgreSQL database dump complete
--

\unrestrict BdIuqlIfxwBt3djBbIxCB8EtXqsIYZRW72h3mzZwjP8EFvfyJtHOsnpqgDmyfSa

