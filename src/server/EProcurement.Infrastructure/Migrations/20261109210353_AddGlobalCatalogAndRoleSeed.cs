using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddGlobalCatalogAndRoleSeed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GovernmentEntities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GovernmentEntities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PermissionDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    RequiredScope = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PermissionDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RoleDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AllowedAssignmentKinds = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Suppliers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    LegalName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    LegalNameAr = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Suppliers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    RoleDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    PermissionDefinitionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => new { x.RoleDefinitionId, x.PermissionDefinitionId });
                    table.ForeignKey(
                        name: "FK_RolePermissions_PermissionDefinitions_PermissionDefinitionId",
                        column: x => x.PermissionDefinitionId,
                        principalTable: "PermissionDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RolePermissions_RoleDefinitions_RoleDefinitionId",
                        column: x => x.RoleDefinitionId,
                        principalTable: "RoleDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "PermissionDefinitions",
                columns: new[] { "Id", "Name", "RequiredScope" },
                values: new object[,]
                {
                    { new Guid("0960641e-0f5d-5737-b761-c2b7fd0f2d04"), "entity.tenders.publish", "Entity" },
                    { new Guid("1c4241f1-8213-52b5-b368-26657b966721"), "entity.bids.open", "Entity" },
                    { new Guid("2232773c-a617-5abe-a6b7-829a2e3c6dc3"), "entity.supplier.eligibility.manage", "Entity" },
                    { new Guid("25a0074a-7e2f-59ef-8152-87e5cb93c1e2"), "entity.scoring.run_official", "Entity" },
                    { new Guid("2c6a424b-cfec-5997-9341-6c050a0b6a71"), "entity.evaluation.submit", "Entity" },
                    { new Guid("2e0dea2c-1574-5adf-8cc2-940416b7a67a"), "platform.entities.create", "Platform" },
                    { new Guid("2e4e8db8-5c11-5071-9959-27237959c596"), "supplier.users.manage", "SupplierOrganization" },
                    { new Guid("3bd66cd6-d7b2-529a-97d6-41ab6ade6c56"), "supplier.tenders.view_published", "SupplierOrganization" },
                    { new Guid("41a3ad3e-d0a0-54b6-bf1f-6cec582452b7"), "platform.users.break_glass", "Platform" },
                    { new Guid("42da6459-52a7-589a-a145-c996a0440726"), "platform.cross_entity_grant.manage", "Platform" },
                    { new Guid("50d5b7c9-d2f9-574b-8876-49f409ed084f"), "committee.bids.view_technical", "Committee" },
                    { new Guid("57be0929-baea-5e34-a00d-c7c72686717a"), "tender.update", "Tender" },
                    { new Guid("5e3663e3-ff0f-5c46-b5a2-cbad4bc9b7d0"), "committee.bids.view_opened", "Committee" },
                    { new Guid("5e6d0099-d558-5f93-96ad-c76c9ac8d880"), "platform.audit.read", "Platform" },
                    { new Guid("5f60759c-478d-5018-9d08-c12abe9ea4fa"), "entity.awards.decide", "Entity" },
                    { new Guid("663d0cd3-7d60-5066-9380-53d353b0d3b9"), "entity.tenders.manage_committee", "Entity" },
                    { new Guid("6f117933-69c2-5304-a86d-ed82e5ade3c1"), "supplier.org.manage", "SupplierOrganization" },
                    { new Guid("77fa46ea-cc22-5d15-bd79-13c10ec9f9db"), "platform.entities.suspend", "Platform" },
                    { new Guid("7bfa8a2b-e0ce-5f48-b85f-40e15cfd5339"), "tender.documents.manage", "Tender" },
                    { new Guid("7c92b10b-b028-5ba4-9254-10648974a5b1"), "supplier.bids.view_own", "SupplierOrganization" },
                    { new Guid("7f71826d-53e9-5074-9499-2836758d8784"), "platform.reports.cross_entity", "Platform" },
                    { new Guid("831522ca-0106-5141-82fa-f550ddc151af"), "supplier.bids.submit", "SupplierOrganization" },
                    { new Guid("98e49a15-c318-5eb5-9018-055d8272a60e"), "entity.settings.manage", "Entity" },
                    { new Guid("a1cd6b39-cfee-54c4-95e8-de25ef441bc4"), "platform.entities.configure", "Platform" },
                    { new Guid("c2b8e7b6-1153-50d4-8015-167b87242060"), "tender.view_internal", "Tender" },
                    { new Guid("c33c331e-f97e-58ad-b453-b9fa16e6d312"), "entity.tenders.create", "Entity" },
                    { new Guid("ce8c9c12-f8e6-50bf-b533-b563e6d7067f"), "supplier.bids.withdraw", "SupplierOrganization" },
                    { new Guid("ced02b21-119a-5730-ba45-7c0650363ea2"), "committee.evaluation.record", "Committee" },
                    { new Guid("d279f562-d082-5484-a4b0-4ec38c2dd714"), "entity.audit.read", "Entity" },
                    { new Guid("e90b7aa5-5915-5547-8d53-8763f729bebf"), "entity.users.manage", "Entity" },
                    { new Guid("fff7f148-9c1b-5520-a859-528f35e65041"), "committee.bids.view_financial", "Committee" }
                });

            migrationBuilder.InsertData(
                table: "RoleDefinitions",
                columns: new[] { "Id", "AllowedAssignmentKinds", "Name" },
                values: new object[,]
                {
                    { new Guid("11e808ab-4341-57bc-86eb-feda7df7ff4e"), 10, "AwardApprover" },
                    { new Guid("205db726-a7b2-5da7-9650-572c71a11f26"), 1, "PlatformAdministrator" },
                    { new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9"), 10, "TenderCreator" },
                    { new Guid("63be1559-2afb-5430-9cc3-fa217de72dba"), 10, "BidOpeningOfficer" },
                    { new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1"), 4, "SupplierUser" },
                    { new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6"), 2, "ProcurementOfficer" },
                    { new Guid("752d1289-f628-5e7d-8e88-eb5edc820616"), 2, "EntityAdministrator" },
                    { new Guid("a32eada2-376c-54b0-b03f-3e39a3c6e043"), 10, "FinancialReviewer" },
                    { new Guid("cc2eec2a-bfc0-5126-a7da-13745aa19970"), 16, "CommitteeMember" },
                    { new Guid("e9856dbe-9197-59cb-af24-3132a964e924"), 3, "AuthorizedAuditor" },
                    { new Guid("f5545cf5-d534-555d-9913-0e70330903bf"), 4, "SupplierOrgAdmin" },
                    { new Guid("fbd0a2f9-4b02-5fb4-8fa3-3f2d828dd2eb"), 16, "CommitteeChair" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                values: new object[,]
                {
                    { new Guid("5f60759c-478d-5018-9d08-c12abe9ea4fa"), new Guid("11e808ab-4341-57bc-86eb-feda7df7ff4e") },
                    { new Guid("2e0dea2c-1574-5adf-8cc2-940416b7a67a"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") },
                    { new Guid("41a3ad3e-d0a0-54b6-bf1f-6cec582452b7"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") },
                    { new Guid("42da6459-52a7-589a-a145-c996a0440726"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") },
                    { new Guid("5e6d0099-d558-5f93-96ad-c76c9ac8d880"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") },
                    { new Guid("77fa46ea-cc22-5d15-bd79-13c10ec9f9db"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") },
                    { new Guid("7f71826d-53e9-5074-9499-2836758d8784"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") },
                    { new Guid("a1cd6b39-cfee-54c4-95e8-de25ef441bc4"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") },
                    { new Guid("57be0929-baea-5e34-a00d-c7c72686717a"), new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9") },
                    { new Guid("7bfa8a2b-e0ce-5f48-b85f-40e15cfd5339"), new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9") },
                    { new Guid("c2b8e7b6-1153-50d4-8015-167b87242060"), new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9") },
                    { new Guid("c33c331e-f97e-58ad-b453-b9fa16e6d312"), new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9") },
                    { new Guid("1c4241f1-8213-52b5-b368-26657b966721"), new Guid("63be1559-2afb-5430-9cc3-fa217de72dba") },
                    { new Guid("3bd66cd6-d7b2-529a-97d6-41ab6ade6c56"), new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1") },
                    { new Guid("7c92b10b-b028-5ba4-9254-10648974a5b1"), new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1") },
                    { new Guid("831522ca-0106-5141-82fa-f550ddc151af"), new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1") },
                    { new Guid("ce8c9c12-f8e6-50bf-b533-b563e6d7067f"), new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1") },
                    { new Guid("0960641e-0f5d-5737-b761-c2b7fd0f2d04"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") },
                    { new Guid("1c4241f1-8213-52b5-b368-26657b966721"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") },
                    { new Guid("2232773c-a617-5abe-a6b7-829a2e3c6dc3"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") },
                    { new Guid("663d0cd3-7d60-5066-9380-53d353b0d3b9"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") },
                    { new Guid("c33c331e-f97e-58ad-b453-b9fa16e6d312"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") },
                    { new Guid("d279f562-d082-5484-a4b0-4ec38c2dd714"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") },
                    { new Guid("0960641e-0f5d-5737-b761-c2b7fd0f2d04"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") },
                    { new Guid("2232773c-a617-5abe-a6b7-829a2e3c6dc3"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") },
                    { new Guid("663d0cd3-7d60-5066-9380-53d353b0d3b9"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") },
                    { new Guid("98e49a15-c318-5eb5-9018-055d8272a60e"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") },
                    { new Guid("c33c331e-f97e-58ad-b453-b9fa16e6d312"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") },
                    { new Guid("d279f562-d082-5484-a4b0-4ec38c2dd714"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") },
                    { new Guid("e90b7aa5-5915-5547-8d53-8763f729bebf"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") },
                    { new Guid("2c6a424b-cfec-5997-9341-6c050a0b6a71"), new Guid("a32eada2-376c-54b0-b03f-3e39a3c6e043") },
                    { new Guid("50d5b7c9-d2f9-574b-8876-49f409ed084f"), new Guid("cc2eec2a-bfc0-5126-a7da-13745aa19970") },
                    { new Guid("5e3663e3-ff0f-5c46-b5a2-cbad4bc9b7d0"), new Guid("cc2eec2a-bfc0-5126-a7da-13745aa19970") },
                    { new Guid("ced02b21-119a-5730-ba45-7c0650363ea2"), new Guid("cc2eec2a-bfc0-5126-a7da-13745aa19970") },
                    { new Guid("fff7f148-9c1b-5520-a859-528f35e65041"), new Guid("cc2eec2a-bfc0-5126-a7da-13745aa19970") },
                    { new Guid("2e4e8db8-5c11-5071-9959-27237959c596"), new Guid("f5545cf5-d534-555d-9913-0e70330903bf") },
                    { new Guid("3bd66cd6-d7b2-529a-97d6-41ab6ade6c56"), new Guid("f5545cf5-d534-555d-9913-0e70330903bf") },
                    { new Guid("6f117933-69c2-5304-a86d-ed82e5ade3c1"), new Guid("f5545cf5-d534-555d-9913-0e70330903bf") },
                    { new Guid("7c92b10b-b028-5ba4-9254-10648974a5b1"), new Guid("f5545cf5-d534-555d-9913-0e70330903bf") },
                    { new Guid("831522ca-0106-5141-82fa-f550ddc151af"), new Guid("f5545cf5-d534-555d-9913-0e70330903bf") },
                    { new Guid("ce8c9c12-f8e6-50bf-b533-b563e6d7067f"), new Guid("f5545cf5-d534-555d-9913-0e70330903bf") },
                    { new Guid("50d5b7c9-d2f9-574b-8876-49f409ed084f"), new Guid("fbd0a2f9-4b02-5fb4-8fa3-3f2d828dd2eb") },
                    { new Guid("5e3663e3-ff0f-5c46-b5a2-cbad4bc9b7d0"), new Guid("fbd0a2f9-4b02-5fb4-8fa3-3f2d828dd2eb") },
                    { new Guid("ced02b21-119a-5730-ba45-7c0650363ea2"), new Guid("fbd0a2f9-4b02-5fb4-8fa3-3f2d828dd2eb") },
                    { new Guid("fff7f148-9c1b-5520-a859-528f35e65041"), new Guid("fbd0a2f9-4b02-5fb4-8fa3-3f2d828dd2eb") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_GovernmentEntities_Code",
                table: "GovernmentEntities",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PermissionDefinitions_Name",
                table: "PermissionDefinitions",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoleDefinitions_Name",
                table: "RoleDefinitions",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_PermissionDefinitionId",
                table: "RolePermissions",
                column: "PermissionDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_Code",
                table: "Suppliers",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditLogs_GovernmentEntities_GovernmentEntityId",
                table: "AuditLogs",
                column: "GovernmentEntityId",
                principalTable: "GovernmentEntities",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AuditLogs_GovernmentEntities_GovernmentEntityId",
                table: "AuditLogs");

            migrationBuilder.DropTable(
                name: "GovernmentEntities");

            migrationBuilder.DropTable(
                name: "RolePermissions");

            migrationBuilder.DropTable(
                name: "Suppliers");

            migrationBuilder.DropTable(
                name: "PermissionDefinitions");

            migrationBuilder.DropTable(
                name: "RoleDefinitions");
        }
    }
}
