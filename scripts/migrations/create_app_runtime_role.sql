-- Idempotent least-privilege runtime role setup for Chandanala ERP
--
-- Purpose:
--   Creates or hardens the application runtime role `chandanala_app` without
--   SUPERUSER or BYPASSRLS so PostgreSQL FORCE ROW LEVEL SECURITY policies
--   are enforced on every runtime query.
--
-- Usage (never hardcode passwords in this script or commit credentials):
--   psql -h <host> -U postgres -d chandanala_erp \
--        -v ON_ERROR_STOP=1 \
--        -v app_password='<strong-secret>' \
--        -f scripts/migrations/create_app_runtime_role.sql
--
-- Safety:
--   - Idempotent: safe to re-run against an existing database.
--   - Does NOT modify tables, RLS policies, or existing superuser roles.
--   - Does NOT grant DDL, CREATE, TRUNCATE, SUPERUSER, or BYPASSRLS privileges.

\if :{?app_password}
\else
\echo 'ERROR: Missing psql variable app_password. Pass -v app_password=<secret>.'
\quit 1
\endif

BEGIN;

-- 1. Create role if absent (password set separately below via psql variable)
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'chandanala_app') THEN
        CREATE ROLE chandanala_app
            LOGIN
            NOSUPERUSER
            NOBYPASSRLS
            NOCREATEDB
            NOCREATEROLE
            NOREPLICATION;
    END IF;
END $$;

-- 2. Enforce least-privilege attributes and rotate/set password from psql variable
ALTER ROLE chandanala_app WITH
    LOGIN
    NOSUPERUSER
    NOBYPASSRLS
    NOCREATEDB
    NOCREATEROLE
    NOREPLICATION
    PASSWORD :'app_password';

-- 3. Grant minimal CONNECT privilege on current database
DO $$
BEGIN
    EXECUTE format('GRANT CONNECT ON DATABASE %I TO chandanala_app', current_database());
END $$;

-- 4. Grant USAGE, table CRUD, view SELECT, sequence USAGE/SELECT, and default privileges
--    across all application schemas without granting CREATE or DDL privileges.
DO $$
DECLARE
    v_schema text;
    v_schemas text[] := ARRAY[
        'public',
        'core',
        'catalog',
        'operations',
        'procurement',
        'finance',
        'compliance',
        'mdm',
        'analytics'
    ];
BEGIN
    FOREACH v_schema IN ARRAY v_schemas
    LOOP
        IF EXISTS (SELECT 1 FROM pg_namespace WHERE nspname = v_schema) THEN
            EXECUTE format('GRANT USAGE ON SCHEMA %I TO chandanala_app', v_schema);

            -- Analytics schema is read-only (views with security_invoker = true enforce base-table RLS)
            IF v_schema = 'analytics' THEN
                EXECUTE format(
                    'GRANT SELECT ON ALL TABLES IN SCHEMA %I TO chandanala_app',
                    v_schema);
                EXECUTE format(
                    'ALTER DEFAULT PRIVILEGES IN SCHEMA %I GRANT SELECT ON TABLES TO chandanala_app',
                    v_schema);
            ELSE
                -- Base tables: CRUD only (no TRUNCATE, REFERENCES, TRIGGER, or DDL)
                EXECUTE format(
                    'GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA %I TO chandanala_app',
                    v_schema);

                -- Sequences: USAGE + SELECT for identity/serial allocation
                EXECUTE format(
                    'GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA %I TO chandanala_app',
                    v_schema);

                -- Ensure future tables/sequences created by the migrating role inherit the same grants
                EXECUTE format(
                    'ALTER DEFAULT PRIVILEGES IN SCHEMA %I GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO chandanala_app',
                    v_schema);
                EXECUTE format(
                    'ALTER DEFAULT PRIVILEGES IN SCHEMA %I GRANT USAGE, SELECT ON SEQUENCES TO chandanala_app',
                    v_schema);
            END IF;
        END IF;
    END LOOP;
END $$;

COMMIT;

-- 5. Verification query (read-only)
SELECT rolname, rolcanlogin, rolsuper, rolbypassrls, rolcreatedb, rolcreaterole
FROM pg_roles
WHERE rolname = 'chandanala_app';
