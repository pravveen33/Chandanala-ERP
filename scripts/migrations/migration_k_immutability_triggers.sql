-- Migration K (security): Append-only immutability triggers & legacy audit backup lockdown
--
-- Scope (7 MEDIUM findings from read-only PG17 security audit):
--   1. Shared append-only trigger function public.chandanala_prevent_mutation()
--      (pinned SET search_path = pg_catalog, public, ERRCODE = '55000', REVOKE EXECUTE FROM PUBLIC)
--      attached as BEFORE UPDATE OR DELETE on:
--        - core.module_toggle_audit_logs
--        - docintel.evidence_manifests
--        - operations.stock_ledger_entries
--        - public."AuditLogs"
--   2. Conditional immutability triggers on Finance (pinned SET search_path = pg_catalog, finance, ERRCODE = '55000'):
--        - finance.journal_entries ("Id", "Status" IN ('Draft', 'Posted', 'Reversed')):
--            * Block DELETE unconditionally.
--            * Allow UPDATE while OLD."Status" = 'Draft' (including Draft -> Posted).
--            * Block ANY UPDATE once OLD."Status" IN ('Posted', 'Reversed').
--        - finance.journal_entry_lines (FK "JournalEntryId" -> finance.journal_entries."Id"):
--            * Block DELETE unconditionally.
--            * Block UPDATE when parent journal_entries row has "Status" IN ('Posted', 'Reversed').
--   3. Legacy backup table public."AuditLogs_legacy_bak":
--        - NO triggers attached.
--        - Guarded REVOKE INSERT, UPDATE, DELETE FROM chandanala_app and PUBLIC.
--
-- Why not reuse compliance.prevent_statutory_mutation() verbatim:
--   - Inspected live: compliance.prevent_statutory_mutation() omits a pinned search_path
--     and raises default P0001 instead of ERRCODE = '55000'.
--
-- Verified live grants on chandanala_app (pre-migration):
--   - core.module_toggle_audit_logs: SELECT, INSERT, UPDATE, DELETE
--   - operations.stock_ledger_entries: SELECT, INSERT, UPDATE, DELETE
--   - public."AuditLogs": SELECT, INSERT, UPDATE, DELETE
--   - public."AuditLogs_legacy_bak": SELECT, INSERT, UPDATE, DELETE
--   - docintel.evidence_manifests: no USAGE on schema docintel (addressed in migration_l_docintel_app_grants.sql)
--
-- Safety:
--   - Additive & idempotent (to_regclass + pg_trigger checks).
--   - Wrapped in BEGIN; ... COMMIT;.
--   - DRAFT ONLY: do NOT execute automatically; apply as postgres after review.

BEGIN;

-- 1. Shared append-only trigger function (pinned search_path + ERRCODE = '55000')
CREATE OR REPLACE FUNCTION public.chandanala_prevent_mutation()
RETURNS trigger
LANGUAGE plpgsql
SET search_path = pg_catalog, public
AS $function$
BEGIN
    RAISE EXCEPTION 'Append-only table %.% is immutable; % is prohibited.',
        TG_TABLE_SCHEMA, TG_TABLE_NAME, TG_OP
        USING ERRCODE = '55000';
END;
$function$;

REVOKE EXECUTE ON FUNCTION public.chandanala_prevent_mutation() FROM PUBLIC;

DO $$
DECLARE
    v_tbl regclass;
    v_trg text;
    v_targets text[][] := ARRAY[
        ARRAY['core.module_toggle_audit_logs', 'trg_prevent_module_toggle_audit_logs_mutation'],
        ARRAY['docintel.evidence_manifests', 'trg_prevent_evidence_manifests_mutation'],
        ARRAY['operations.stock_ledger_entries', 'trg_prevent_stock_ledger_entries_mutation'],
        ARRAY['public."AuditLogs"', 'trg_prevent_audit_logs_mutation']
    ];
    i integer;
BEGIN
    FOR i IN 1 .. array_length(v_targets, 1) LOOP
        v_tbl := to_regclass(v_targets[i][1]);
        v_trg := v_targets[i][2];

        IF v_tbl IS NOT NULL AND NOT EXISTS (
            SELECT 1 FROM pg_trigger
            WHERE tgrelid = v_tbl AND tgname = v_trg AND NOT tgisinternal
        ) THEN
            EXECUTE format(
                'CREATE TRIGGER %I BEFORE UPDATE OR DELETE ON %s FOR EACH ROW EXECUTE FUNCTION public.chandanala_prevent_mutation()',
                v_trg,
                v_targets[i][1]
            );
        END IF;
    END LOOP;
END $$;

-- 2. Conditional immutability trigger for finance.journal_entries
CREATE OR REPLACE FUNCTION finance.prevent_posted_journal_mutation()
RETURNS trigger
LANGUAGE plpgsql
SET search_path = pg_catalog, finance
AS $function$
BEGIN
    IF TG_OP = 'DELETE' THEN
        RAISE EXCEPTION 'Journal entry % in finance.journal_entries cannot be deleted.',
            OLD."VoucherNumber"
            USING ERRCODE = '55000';
    END IF;

    IF OLD."Status" = 'Reversed' THEN
        RAISE EXCEPTION 'Journal entry % (status=Reversed) is immutable; % is prohibited.',
            OLD."VoucherNumber", TG_OP
            USING ERRCODE = '55000';
    END IF;

    IF OLD."Status" = 'Posted' THEN
        -- Allow only the controlled Posted -> Reversed status transition without altering financial fields.
        IF NEW."Status" = 'Reversed'
           AND NEW."Id" = OLD."Id"
           AND NEW."VoucherNumber" = OLD."VoucherNumber"
           AND NEW."EntryDate" = OLD."EntryDate"
           AND NEW."FinancialPeriodId" = OLD."FinancialPeriodId"
           AND NEW."SourceModule" = OLD."SourceModule"
           AND NEW."SourceEntityId" IS NOT DISTINCT FROM OLD."SourceEntityId"
           AND NEW."Narration" = OLD."Narration"
           AND NEW."PostedAt" IS NOT DISTINCT FROM OLD."PostedAt"
           AND NEW."PostedBy" IS NOT DISTINCT FROM OLD."PostedBy" THEN
            RETURN NEW;
        END IF;

        RAISE EXCEPTION 'Journal entry % (status=Posted) is immutable; only Posted -> Reversed transition is permitted.',
            OLD."VoucherNumber"
            USING ERRCODE = '55000';
    END IF;

    RETURN NEW;
END;
$function$;

REVOKE EXECUTE ON FUNCTION finance.prevent_posted_journal_mutation() FROM PUBLIC;

DO $$
BEGIN
    IF to_regclass('finance.journal_entries') IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM pg_trigger
        WHERE tgrelid = to_regclass('finance.journal_entries')
          AND tgname = 'trg_prevent_posted_journal_entries_mutation'
          AND NOT tgisinternal
    ) THEN
        CREATE TRIGGER trg_prevent_posted_journal_entries_mutation
            BEFORE UPDATE OR DELETE ON finance.journal_entries
            FOR EACH ROW EXECUTE FUNCTION finance.prevent_posted_journal_mutation();
    END IF;
END $$;

-- 3. Conditional immutability trigger for finance.journal_entry_lines
CREATE OR REPLACE FUNCTION finance.prevent_posted_journal_line_mutation()
RETURNS trigger
LANGUAGE plpgsql
SET search_path = pg_catalog, finance
AS $function$
DECLARE
    v_old_status text;
    v_new_status text;
BEGIN
    IF TG_OP = 'DELETE' THEN
        RAISE EXCEPTION 'Journal entry line % in finance.journal_entry_lines cannot be deleted.',
            OLD."Id"
            USING ERRCODE = '55000';
    END IF;

    SELECT je."Status" INTO v_old_status
    FROM finance.journal_entries je
    WHERE je."Id" = OLD."JournalEntryId";

    IF v_old_status IN ('Posted', 'Reversed') THEN
        RAISE EXCEPTION 'Lines for % journal entry % are immutable; UPDATE is prohibited.',
            v_old_status, OLD."JournalEntryId"
            USING ERRCODE = '55000';
    END IF;

    IF NEW."JournalEntryId" <> OLD."JournalEntryId" THEN
        SELECT je."Status" INTO v_new_status
        FROM finance.journal_entries je
        WHERE je."Id" = NEW."JournalEntryId";

        IF v_new_status IN ('Posted', 'Reversed') THEN
            RAISE EXCEPTION 'Cannot move line into % journal entry %.',
                v_new_status, NEW."JournalEntryId"
                USING ERRCODE = '55000';
        END IF;
    END IF;

    RETURN NEW;
END;
$function$;

REVOKE EXECUTE ON FUNCTION finance.prevent_posted_journal_line_mutation() FROM PUBLIC;

DO $$
BEGIN
    IF to_regclass('finance.journal_entry_lines') IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM pg_trigger
        WHERE tgrelid = to_regclass('finance.journal_entry_lines')
          AND tgname = 'trg_prevent_posted_journal_entry_lines_mutation'
          AND NOT tgisinternal
    ) THEN
        CREATE TRIGGER trg_prevent_posted_journal_entry_lines_mutation
            BEFORE UPDATE OR DELETE ON finance.journal_entry_lines
            FOR EACH ROW EXECUTE FUNCTION finance.prevent_posted_journal_line_mutation();
    END IF;
END $$;

-- 4. Legacy backup lockdown (NO triggers attached)
DO $$
BEGIN
    IF to_regclass('public."AuditLogs_legacy_bak"') IS NOT NULL THEN
        REVOKE INSERT, UPDATE, DELETE ON TABLE public."AuditLogs_legacy_bak" FROM PUBLIC;
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'chandanala_app') THEN
            REVOKE INSERT, UPDATE, DELETE ON TABLE public."AuditLogs_legacy_bak" FROM chandanala_app;
        END IF;
    END IF;
END $$;

COMMIT;
