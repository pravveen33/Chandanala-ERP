using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.Persistence.Migrations.Core
{
    /// <inheritdoc />
    public partial class AddAdministrationAndAuditTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS "AuditLogs" (
                    "Id" uuid NOT NULL,
                    "Module" character varying(100) NOT NULL,
                    "EntityName" character varying(100) NOT NULL,
                    "EntityId" character varying(100) NOT NULL,
                    "Action" character varying(20) NOT NULL,
                    "Details" character varying(500) NULL,
                    "PerformedBy" character varying(100) NOT NULL,
                    "PerformedOn" timestamp without time zone NOT NULL,
                    CONSTRAINT "PK_AuditLogs" PRIMARY KEY ("Id")
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS "Roles" (
                    "Id" uuid NOT NULL,
                    "Name" character varying(100) NOT NULL,
                    "Description" character varying(500) NOT NULL,
                    "IsActive" boolean NOT NULL DEFAULT TRUE,
                    "CreatedUtc" timestamp without time zone NOT NULL,
                    "CreatedBy" text NULL,
                    "LastModifiedUtc" timestamp without time zone NULL,
                    "LastModifiedBy" text NULL,
                    CONSTRAINT "PK_Roles" PRIMARY KEY ("Id")
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS "UserRoles" (
                    "Id" uuid NOT NULL,
                    "UserId" uuid NOT NULL,
                    "RoleId" uuid NOT NULL,
                    "IsActive" boolean NOT NULL DEFAULT TRUE,
                    "CreatedUtc" timestamp without time zone NOT NULL,
                    "CreatedBy" text NULL,
                    "LastModifiedUtc" timestamp without time zone NULL,
                    "LastModifiedBy" text NULL,
                    CONSTRAINT "PK_UserRoles" PRIMARY KEY ("Id")
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS "Users" (
                    "Id" uuid NOT NULL,
                    "Username" character varying(100) NOT NULL,
                    "PasswordHash" character varying(500) NOT NULL,
                    "IsActive" boolean NOT NULL DEFAULT TRUE,
                    "CreatedUtc" timestamp without time zone NOT NULL,
                    "CreatedBy" text NULL,
                    "LastModifiedUtc" timestamp without time zone NULL,
                    "LastModifiedBy" text NULL,
                    CONSTRAINT "PK_Users" PRIMARY KEY ("Id")
                );
                """);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_schema = current_schema()
                          AND table_name = 'AuditLogs'
                          AND column_name = 'Module'
                    ) THEN
                        CREATE INDEX IF NOT EXISTS "IX_AuditLogs_Module_EntityName_PerformedOn"
                            ON "AuditLogs" ("Module", "EntityName", "PerformedOn");
                    END IF;
                END $$;
                """);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_schema = current_schema()
                          AND table_name = 'Roles'
                          AND column_name = 'Name'
                    ) THEN
                        CREATE UNIQUE INDEX IF NOT EXISTS "IX_Roles_Name"
                            ON "Roles" ("Name");
                    END IF;
                END $$;
                """);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_schema = current_schema()
                          AND table_name = 'UserRoles'
                          AND column_name = 'UserId'
                    ) THEN
                        CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserRoles_UserId_RoleId"
                            ON "UserRoles" ("UserId", "RoleId");
                    END IF;
                END $$;
                """);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_schema = current_schema()
                          AND table_name = 'Users'
                          AND column_name = 'Username'
                    ) THEN
                        CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Username"
                            ON "Users" ("Username");
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "UserRoles");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
