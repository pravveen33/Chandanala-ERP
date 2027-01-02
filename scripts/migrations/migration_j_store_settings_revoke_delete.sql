-- Migration J (pos-4 hardening): Revoke excess DELETE privilege on core.store_settings
--
-- Purpose:
--   Ensure least-privilege runtime role chandanala_app has only SELECT, INSERT, UPDATE
--   (no DELETE) on core.store_settings, matching migration_e_core_store_settings_force_rls.sql.
--
-- Safety:
--   - Additive/idempotent privilege tightening. Safe to re-run.
--   - Does NOT modify rows, schema, or FORCE RLS policies.

BEGIN;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'chandanala_app') THEN
        REVOKE DELETE ON TABLE core.store_settings FROM chandanala_app;
    END IF;
END $$;

COMMIT;
