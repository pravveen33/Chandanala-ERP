using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chandanala.ERP.Infrastructure.DocIntel.Migrations
{
    /// <inheritdoc />
    public partial class AddDocIntelFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "docintel");

            migrationBuilder.CreateTable(
                name: "documents",
                schema: "docintel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentCode = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    DocumentType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    OriginalFileName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    StoragePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    sha256_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    business_duplicate_key = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    SourceChannel = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    UploadedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    UploadedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_documents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ocr_runs",
                schema: "docintel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ProviderModel = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    RunNumber = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    AverageConfidence = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    RawResponseJson = table.Column<string>(type: "text", nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ErrorMessage = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ocr_runs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ocr_runs_documents_DocumentId",
                        column: x => x.DocumentId,
                        principalSchema: "docintel",
                        principalTable: "documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "document_proposals",
                schema: "docintel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    OcrRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ProposedPayloadJson = table.Column<string>(type: "text", nullable: false),
                    OverallConfidence = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ReviewedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RejectionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TargetModule = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    TargetEntityId = table.Column<Guid>(type: "uuid", nullable: true),
                    ExecutedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_document_proposals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_document_proposals_documents_DocumentId",
                        column: x => x.DocumentId,
                        principalSchema: "docintel",
                        principalTable: "documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_document_proposals_ocr_runs_OcrRunId",
                        column: x => x.OcrRunId,
                        principalSchema: "docintel",
                        principalTable: "ocr_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ocr_text_blocks",
                schema: "docintel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ocr_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    block_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PageNumber = table.Column<int>(type: "integer", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    Confidence = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    BoundingBoxJson = table.Column<string>(type: "text", nullable: true),
                    BlockType = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ocr_text_blocks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ocr_text_blocks_ocr_runs_ocr_run_id",
                        column: x => x.ocr_run_id,
                        principalSchema: "docintel",
                        principalTable: "ocr_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "evidence_manifests",
                schema: "docintel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProposalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sha256Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    StoragePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    TargetModule = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    TargetEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    ManifestJson = table.Column<string>(type: "text", nullable: false),
                    SealedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SealedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evidence_manifests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_evidence_manifests_document_proposals_ProposalId",
                        column: x => x.ProposalId,
                        principalSchema: "docintel",
                        principalTable: "document_proposals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_evidence_manifests_documents_DocumentId",
                        column: x => x.DocumentId,
                        principalSchema: "docintel",
                        principalTable: "documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "field_corrections",
                schema: "docintel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProposalId = table.Column<Guid>(type: "uuid", nullable: false),
                    FieldName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    OriginalValue = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CorrectedValue = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ValidationStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CorrectedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    CorrectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_field_corrections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_field_corrections_document_proposals_ProposalId",
                        column: x => x.ProposalId,
                        principalSchema: "docintel",
                        principalTable: "document_proposals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_document_proposals_DocumentId",
                schema: "docintel",
                table: "document_proposals",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_document_proposals_OcrRunId",
                schema: "docintel",
                table: "document_proposals",
                column: "OcrRunId");

            migrationBuilder.CreateIndex(
                name: "IX_documents_business_duplicate_key",
                schema: "docintel",
                table: "documents",
                column: "business_duplicate_key");

            migrationBuilder.CreateIndex(
                name: "IX_documents_DocumentCode",
                schema: "docintel",
                table: "documents",
                column: "DocumentCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_documents_sha256_hash",
                schema: "docintel",
                table: "documents",
                column: "sha256_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_evidence_manifests_DocumentId",
                schema: "docintel",
                table: "evidence_manifests",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_evidence_manifests_ProposalId",
                schema: "docintel",
                table: "evidence_manifests",
                column: "ProposalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_field_corrections_ProposalId",
                schema: "docintel",
                table: "field_corrections",
                column: "ProposalId");

            migrationBuilder.CreateIndex(
                name: "IX_ocr_runs_DocumentId_RunNumber",
                schema: "docintel",
                table: "ocr_runs",
                columns: new[] { "DocumentId", "RunNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ocr_text_blocks_ocr_run_id_block_id",
                schema: "docintel",
                table: "ocr_text_blocks",
                columns: new[] { "ocr_run_id", "block_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "evidence_manifests",
                schema: "docintel");

            migrationBuilder.DropTable(
                name: "field_corrections",
                schema: "docintel");

            migrationBuilder.DropTable(
                name: "ocr_text_blocks",
                schema: "docintel");

            migrationBuilder.DropTable(
                name: "document_proposals",
                schema: "docintel");

            migrationBuilder.DropTable(
                name: "ocr_runs",
                schema: "docintel");

            migrationBuilder.DropTable(
                name: "documents",
                schema: "docintel");
        }
    }
}
