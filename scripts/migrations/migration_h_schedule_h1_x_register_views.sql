-- Migration H (Slice 2): Read-only Schedule H1 / Schedule X statutory register views
--
-- Safety:
--   - Additive and idempotent: CREATE OR REPLACE VIEW only.
--   - Does NOT alter existing FORCE RLS policies, core.* tables, or create schedule_h_register.
--   - Does NOT apply automatically; review before executing as table owner (postgres).
--   - All views enforce WITH (security_invoker = true) so base-table FORCE RLS applies.
--   - Reconciled live column names:
--       compliance.schedule_h1_register / schedule_x_records:
--         "DispensedByPharmacistId", "DispensedByPharmacistName", expiry_date (nullable date)
--       operations.batches:
--         "ExpiryDate" (date, fallback when snapshot expiry_date is NULL)

BEGIN;

CREATE OR REPLACE VIEW analytics.v_schedule_h1_register
WITH (security_invoker = true) AS
SELECT
    r.tenant_id,
    'H1'::text AS schedule_class,
    r."EntryNumber",
    r."RecordedAtUtc",
    r."SaleId",
    r."InvoiceNumber",
    r."PrescriptionId",
    r."PrescriptionNumber",
    r."PatientName",
    r."PatientAddress",
    r."PrescriberName",
    r."PrescriberRegistrationNumber",
    r."MedicineId",
    r."MedicineNameSnapshot",
    r."BatchId",
    r."BatchNumber",
    COALESCE(r.expiry_date, b."ExpiryDate") AS expiry_date,
    r."QuantityDispensed",
    r."DispensedByPharmacistId",
    r."DispensedByPharmacistName",
    NULL::character varying AS "DuplicateCopyReference",
    NULL::character varying AS "DuplicateCopySha256",
    r."RetentionUntilDate"
FROM compliance.schedule_h1_register r
LEFT JOIN operations.batches b
  ON b."Id" = r."BatchId";

CREATE OR REPLACE VIEW analytics.v_schedule_x_register
WITH (security_invoker = true) AS
SELECT
    r.tenant_id,
    'X'::text AS schedule_class,
    r."EntryNumber",
    r."RecordedAtUtc",
    r."SaleId",
    r."InvoiceNumber",
    r."PrescriptionId",
    r."PrescriptionNumber",
    r."PatientName",
    r."PatientAddress",
    r."PrescriberName",
    r."PrescriberRegistrationNumber",
    r."MedicineId",
    r."MedicineNameSnapshot",
    r."BatchId",
    r."BatchNumber",
    COALESCE(r.expiry_date, b."ExpiryDate") AS expiry_date,
    r."QuantityDispensed",
    r."DispensedByPharmacistId",
    r."DispensedByPharmacistName",
    r."DuplicateCopyReference",
    r."DuplicateCopySha256",
    r."RetentionUntilDate"
FROM compliance.schedule_x_records r
LEFT JOIN operations.batches b
  ON b."Id" = r."BatchId";

CREATE OR REPLACE VIEW analytics.v_schedule_h1_x_register
WITH (security_invoker = true) AS
SELECT * FROM analytics.v_schedule_h1_register
UNION ALL
SELECT * FROM analytics.v_schedule_x_register;

REVOKE ALL ON TABLE analytics.v_schedule_h1_register FROM PUBLIC;
REVOKE ALL ON TABLE analytics.v_schedule_x_register FROM PUBLIC;
REVOKE ALL ON TABLE analytics.v_schedule_h1_x_register FROM PUBLIC;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'chandanala_app') THEN
        GRANT SELECT ON TABLE analytics.v_schedule_h1_register TO chandanala_app;
        GRANT SELECT ON TABLE analytics.v_schedule_x_register TO chandanala_app;
        GRANT SELECT ON TABLE analytics.v_schedule_h1_x_register TO chandanala_app;
    END IF;
END $$;

COMMIT;
