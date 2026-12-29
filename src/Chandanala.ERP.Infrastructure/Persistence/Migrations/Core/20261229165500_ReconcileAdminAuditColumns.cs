using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Core
{
    /// <inheritdoc />
    public partial class ReconcileAdminAuditColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE IF EXISTS "Roles"
                    ADD COLUMN IF NOT EXISTS "CreatedUtc" timestamp without time zone NOT NULL DEFAULT (NOW() AT TIME ZONE 'UTC'),
                    ADD COLUMN IF NOT EXISTS "CreatedBy" text NULL,
                    ADD COLUMN IF NOT EXISTS "LastModifiedUtc" timestamp without time zone NULL,
                    ADD COLUMN IF NOT EXISTS "LastModifiedBy" text NULL;
                """);

            migrationBuilder.Sql("""
                ALTER TABLE IF EXISTS "Users"
                    ADD COLUMN IF NOT EXISTS "CreatedUtc" timestamp without time zone NOT NULL DEFAULT (NOW() AT TIME ZONE 'UTC'),
                    ADD COLUMN IF NOT EXISTS "CreatedBy" text NULL,
                    ADD COLUMN IF NOT EXISTS "LastModifiedUtc" timestamp without time zone NULL,
                    ADD COLUMN IF NOT EXISTS "LastModifiedBy" text NULL;
                """);

            migrationBuilder.Sql("""
                ALTER TABLE IF EXISTS "UserRoles"
                    ADD COLUMN IF NOT EXISTS "CreatedUtc" timestamp without time zone NOT NULL DEFAULT (NOW() AT TIME ZONE 'UTC'),
                    ADD COLUMN IF NOT EXISTS "CreatedBy" text NULL,
                    ADD COLUMN IF NOT EXISTS "LastModifiedUtc" timestamp without time zone NULL,
                    ADD COLUMN IF NOT EXISTS "LastModifiedBy" text NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally no-op: this migration only reconciles missing AuditableEntity columns
            // skipped by earlier CREATE TABLE IF NOT EXISTS statements; rolling back must not drop audit data.
        }
    }
}
