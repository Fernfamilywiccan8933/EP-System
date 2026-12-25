using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ConsolidateProcurementRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("5f60759c-478d-5018-9d08-c12abe9ea4fa"), new Guid("11e808ab-4341-57bc-86eb-feda7df7ff4e") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("57be0929-baea-5e34-a00d-c7c72686717a"), new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("7bfa8a2b-e0ce-5f48-b85f-40e15cfd5339"), new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("c2b8e7b6-1153-50d4-8015-167b87242060"), new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("c33c331e-f97e-58ad-b453-b9fa16e6d312"), new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("3bd66cd6-d7b2-529a-97d6-41ab6ade6c56"), new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("7c92b10b-b028-5ba4-9254-10648974a5b1"), new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("831522ca-0106-5141-82fa-f550ddc151af"), new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("ce8c9c12-f8e6-50bf-b533-b563e6d7067f"), new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("1c4241f1-8213-52b5-b368-26657b966721"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("2232773c-a617-5abe-a6b7-829a2e3c6dc3"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("d279f562-d082-5484-a4b0-4ec38c2dd714"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("0960641e-0f5d-5737-b761-c2b7fd0f2d04"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("663d0cd3-7d60-5066-9380-53d353b0d3b9"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("c33c331e-f97e-58ad-b453-b9fa16e6d312"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("2c6a424b-cfec-5997-9341-6c050a0b6a71"), new Guid("a32eada2-376c-54b0-b03f-3e39a3c6e043") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("25a0074a-7e2f-59ef-8152-87e5cb93c1e2"), new Guid("ab0f7914-28a5-5d94-99e9-dff006d94db4") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("50d5b7c9-d2f9-574b-8876-49f409ed084f"), new Guid("cc2eec2a-bfc0-5126-a7da-13745aa19970") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("5e3663e3-ff0f-5c46-b5a2-cbad4bc9b7d0"), new Guid("cc2eec2a-bfc0-5126-a7da-13745aa19970") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("ced02b21-119a-5730-ba45-7c0650363ea2"), new Guid("cc2eec2a-bfc0-5126-a7da-13745aa19970") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("fff7f148-9c1b-5520-a859-528f35e65041"), new Guid("cc2eec2a-bfc0-5126-a7da-13745aa19970") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("2e4e8db8-5c11-5071-9959-27237959c596"), new Guid("f5545cf5-d534-555d-9913-0e70330903bf") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("3bd66cd6-d7b2-529a-97d6-41ab6ade6c56"), new Guid("f5545cf5-d534-555d-9913-0e70330903bf") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("6f117933-69c2-5304-a86d-ed82e5ade3c1"), new Guid("f5545cf5-d534-555d-9913-0e70330903bf") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("7c92b10b-b028-5ba4-9254-10648974a5b1"), new Guid("f5545cf5-d534-555d-9913-0e70330903bf") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("831522ca-0106-5141-82fa-f550ddc151af"), new Guid("f5545cf5-d534-555d-9913-0e70330903bf") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("ce8c9c12-f8e6-50bf-b533-b563e6d7067f"), new Guid("f5545cf5-d534-555d-9913-0e70330903bf") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("50d5b7c9-d2f9-574b-8876-49f409ed084f"), new Guid("fbd0a2f9-4b02-5fb4-8fa3-3f2d828dd2eb") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("5e3663e3-ff0f-5c46-b5a2-cbad4bc9b7d0"), new Guid("fbd0a2f9-4b02-5fb4-8fa3-3f2d828dd2eb") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("ced02b21-119a-5730-ba45-7c0650363ea2"), new Guid("fbd0a2f9-4b02-5fb4-8fa3-3f2d828dd2eb") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("fff7f148-9c1b-5520-a859-528f35e65041"), new Guid("fbd0a2f9-4b02-5fb4-8fa3-3f2d828dd2eb") });

            migrationBuilder.AddColumn<bool>(
                name: "CanReviewFinancial",
                table: "TenderCommitteeMembers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanReviewTechnical",
                table: "TenderCommitteeMembers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanManageUsers",
                table: "SupplierMemberships",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.UpdateData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("63be1559-2afb-5430-9cc3-fa217de72dba"),
                column: "AllowedAssignmentKinds",
                value: 2);

            migrationBuilder.UpdateData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6"),
                column: "AllowedAssignmentKinds",
                value: 10);

            migrationBuilder.UpdateData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("a32eada2-376c-54b0-b03f-3e39a3c6e043"),
                column: "AllowedAssignmentKinds",
                value: 16);

            migrationBuilder.InsertData(
                table: "RoleDefinitions",
                columns: new[] { "Id", "AllowedAssignmentKinds", "Name" },
                values: new object[,]
                {
                    { new Guid("1bbf8ba3-3953-5de6-9d9d-a9d47858f0bc"), 4, "SupplierRepresentative" },
                    { new Guid("c4381a7f-9595-5a4e-8197-7b1c29f6e22b"), 16, "TechnicalReviewer" },
                    { new Guid("f7d57c49-fb58-5a8c-8463-818b5ff5b692"), 2, "AwardOfficer" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                values: new object[,]
                {
                    { new Guid("57be0929-baea-5e34-a00d-c7c72686717a"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") },
                    { new Guid("7bfa8a2b-e0ce-5f48-b85f-40e15cfd5339"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") },
                    { new Guid("c2b8e7b6-1153-50d4-8015-167b87242060"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") },
                    { new Guid("5e3663e3-ff0f-5c46-b5a2-cbad4bc9b7d0"), new Guid("a32eada2-376c-54b0-b03f-3e39a3c6e043") },
                    { new Guid("ced02b21-119a-5730-ba45-7c0650363ea2"), new Guid("a32eada2-376c-54b0-b03f-3e39a3c6e043") },
                    { new Guid("fff7f148-9c1b-5520-a859-528f35e65041"), new Guid("a32eada2-376c-54b0-b03f-3e39a3c6e043") },
                    { new Guid("3bd66cd6-d7b2-529a-97d6-41ab6ade6c56"), new Guid("1bbf8ba3-3953-5de6-9d9d-a9d47858f0bc") },
                    { new Guid("7c92b10b-b028-5ba4-9254-10648974a5b1"), new Guid("1bbf8ba3-3953-5de6-9d9d-a9d47858f0bc") },
                    { new Guid("831522ca-0106-5141-82fa-f550ddc151af"), new Guid("1bbf8ba3-3953-5de6-9d9d-a9d47858f0bc") },
                    { new Guid("ce8c9c12-f8e6-50bf-b533-b563e6d7067f"), new Guid("1bbf8ba3-3953-5de6-9d9d-a9d47858f0bc") },
                    { new Guid("50d5b7c9-d2f9-574b-8876-49f409ed084f"), new Guid("c4381a7f-9595-5a4e-8197-7b1c29f6e22b") },
                    { new Guid("5e3663e3-ff0f-5c46-b5a2-cbad4bc9b7d0"), new Guid("c4381a7f-9595-5a4e-8197-7b1c29f6e22b") },
                    { new Guid("ced02b21-119a-5730-ba45-7c0650363ea2"), new Guid("c4381a7f-9595-5a4e-8197-7b1c29f6e22b") },
                    { new Guid("25a0074a-7e2f-59ef-8152-87e5cb93c1e2"), new Guid("f7d57c49-fb58-5a8c-8463-818b5ff5b692") },
                    { new Guid("5f60759c-478d-5018-9d08-c12abe9ea4fa"), new Guid("f7d57c49-fb58-5a8c-8463-818b5ff5b692") }
                });

            migrationBuilder.Sql("""
                ALTER TABLE "EntityMembershipRoles" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "TenderRoleAssignments" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "TenderCommitteeMembers" NO FORCE ROW LEVEL SECURITY;

                INSERT INTO "EntityMembershipRoles" ("Id", "GovernmentEntityId", "EntityMembershipId", "RoleDefinitionId")
                    SELECT gen_random_uuid(), assignment."GovernmentEntityId", assignment."EntityMembershipId", replacement."Id"
                    FROM "EntityMembershipRoles" AS assignment
                    JOIN "RoleDefinitions" AS legacy ON legacy."Id" = assignment."RoleDefinitionId"
                    JOIN (VALUES
                        ('EntityAdministrator', 'ProcurementOfficer'),
                        ('TenderCreator', 'ProcurementOfficer'),
                        ('ProcurementOfficer', 'BidOpeningOfficer'),
                        ('ScoringOfficer', 'AwardOfficer'),
                        ('AwardApprover', 'AwardOfficer')
                    ) AS mapping(old_name, new_name) ON mapping.old_name = legacy."Name"
                    JOIN "RoleDefinitions" AS replacement ON replacement."Name" = mapping.new_name
                    ON CONFLICT ("EntityMembershipId", "RoleDefinitionId") DO NOTHING;

                INSERT INTO "TenderRoleAssignments" ("GovernmentEntityId", "TenderId", "EntityMembershipId", "RoleDefinitionId")
                    SELECT assignment."GovernmentEntityId", assignment."TenderId", assignment."EntityMembershipId", replacement."Id"
                    FROM "TenderRoleAssignments" AS assignment
                    JOIN "RoleDefinitions" AS legacy ON legacy."Id" = assignment."RoleDefinitionId" AND legacy."Name" = 'TenderCreator'
                    JOIN "RoleDefinitions" AS replacement ON replacement."Name" = 'ProcurementOfficer'
                    ON CONFLICT DO NOTHING;

                UPDATE "SupplierMemberships" AS member SET "CanManageUsers" = true
                    WHERE EXISTS (
                        SELECT 1 FROM "SupplierMembershipRoles" AS assignment
                        JOIN "RoleDefinitions" AS role ON role."Id" = assignment."RoleDefinitionId"
                        WHERE assignment."SupplierMembershipId" = member."Id" AND role."Name" = 'SupplierOrgAdmin'
                    );
                INSERT INTO "SupplierMembershipRoles" ("Id", "SupplierMembershipId", "RoleDefinitionId")
                    SELECT gen_random_uuid(), member."Id", role."Id"
                    FROM "SupplierMemberships" AS member
                    JOIN "RoleDefinitions" AS role ON role."Name" = 'SupplierRepresentative'
                    ON CONFLICT ("SupplierMembershipId", "RoleDefinitionId") DO NOTHING;

                UPDATE "TenderCommitteeMembers" SET "CanReviewTechnical" = true, "CanReviewFinancial" = true;
                ALTER TABLE "TenderCommitteeMembers" ADD CONSTRAINT "CK_TenderReviewer_Envelope"
                    CHECK ("CanReviewTechnical" OR "CanReviewFinancial");

                DELETE FROM "EntityMembershipRoles" AS assignment USING "RoleDefinitions" AS role
                    WHERE assignment."RoleDefinitionId" = role."Id"
                        AND role."Name" IN ('TenderCreator', 'ScoringOfficer', 'AwardApprover', 'FinancialReviewer', 'AuthorizedAuditor');
                DELETE FROM "TenderRoleAssignments" AS assignment USING "RoleDefinitions" AS role
                    WHERE assignment."RoleDefinitionId" = role."Id" AND role."Name" <> 'ProcurementOfficer';
                DELETE FROM "SupplierMembershipRoles" AS assignment USING "RoleDefinitions" AS role
                    WHERE assignment."RoleDefinitionId" = role."Id" AND role."Name" IN ('SupplierUser', 'SupplierOrgAdmin');
                DELETE FROM "PlatformUserRoles" AS assignment USING "RoleDefinitions" AS role
                    WHERE assignment."RoleDefinitionId" = role."Id" AND role."Name" = 'AuthorizedAuditor';

                ALTER TABLE "EntityMembershipRoles" FORCE ROW LEVEL SECURITY;
                ALTER TABLE "TenderRoleAssignments" FORCE ROW LEVEL SECURITY;
                ALTER TABLE "TenderCommitteeMembers" FORCE ROW LEVEL SECURITY;
                GRANT UPDATE ("CanReviewTechnical", "CanReviewFinancial") ON "TenderCommitteeMembers" TO eprocurement_app;
                """);

            AddRolePolicies(migrationBuilder);
            migrationBuilder.DeleteData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("e9856dbe-9197-59cb-af24-3132a964e924"));

            migrationBuilder.DeleteData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("11e808ab-4341-57bc-86eb-feda7df7ff4e"));

            migrationBuilder.DeleteData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9"));

            migrationBuilder.DeleteData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1"));

            migrationBuilder.DeleteData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("ab0f7914-28a5-5d94-99e9-dff006d94db4"));

            migrationBuilder.DeleteData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("cc2eec2a-bfc0-5126-a7da-13745aa19970"));

            migrationBuilder.DeleteData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("f5545cf5-d534-555d-9913-0e70330903bf"));

            migrationBuilder.DeleteData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("fbd0a2f9-4b02-5fb4-8fa3-3f2d828dd2eb"));

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("3bd66cd6-d7b2-529a-97d6-41ab6ade6c56"), new Guid("1bbf8ba3-3953-5de6-9d9d-a9d47858f0bc") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("7c92b10b-b028-5ba4-9254-10648974a5b1"), new Guid("1bbf8ba3-3953-5de6-9d9d-a9d47858f0bc") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("831522ca-0106-5141-82fa-f550ddc151af"), new Guid("1bbf8ba3-3953-5de6-9d9d-a9d47858f0bc") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("ce8c9c12-f8e6-50bf-b533-b563e6d7067f"), new Guid("1bbf8ba3-3953-5de6-9d9d-a9d47858f0bc") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("57be0929-baea-5e34-a00d-c7c72686717a"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("7bfa8a2b-e0ce-5f48-b85f-40e15cfd5339"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("c2b8e7b6-1153-50d4-8015-167b87242060"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("5e3663e3-ff0f-5c46-b5a2-cbad4bc9b7d0"), new Guid("a32eada2-376c-54b0-b03f-3e39a3c6e043") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("ced02b21-119a-5730-ba45-7c0650363ea2"), new Guid("a32eada2-376c-54b0-b03f-3e39a3c6e043") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("fff7f148-9c1b-5520-a859-528f35e65041"), new Guid("a32eada2-376c-54b0-b03f-3e39a3c6e043") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("50d5b7c9-d2f9-574b-8876-49f409ed084f"), new Guid("c4381a7f-9595-5a4e-8197-7b1c29f6e22b") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("5e3663e3-ff0f-5c46-b5a2-cbad4bc9b7d0"), new Guid("c4381a7f-9595-5a4e-8197-7b1c29f6e22b") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("ced02b21-119a-5730-ba45-7c0650363ea2"), new Guid("c4381a7f-9595-5a4e-8197-7b1c29f6e22b") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("25a0074a-7e2f-59ef-8152-87e5cb93c1e2"), new Guid("f7d57c49-fb58-5a8c-8463-818b5ff5b692") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("5f60759c-478d-5018-9d08-c12abe9ea4fa"), new Guid("f7d57c49-fb58-5a8c-8463-818b5ff5b692") });

            migrationBuilder.UpdateData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("63be1559-2afb-5430-9cc3-fa217de72dba"),
                column: "AllowedAssignmentKinds",
                value: 10);

            migrationBuilder.UpdateData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6"),
                column: "AllowedAssignmentKinds",
                value: 2);

            migrationBuilder.UpdateData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("a32eada2-376c-54b0-b03f-3e39a3c6e043"),
                column: "AllowedAssignmentKinds",
                value: 10);

            migrationBuilder.InsertData(
                table: "RoleDefinitions",
                columns: new[] { "Id", "AllowedAssignmentKinds", "Name" },
                values: new object[,]
                {
                    { new Guid("11e808ab-4341-57bc-86eb-feda7df7ff4e"), 10, "AwardApprover" },
                    { new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9"), 10, "TenderCreator" },
                    { new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1"), 4, "SupplierUser" },
                    { new Guid("ab0f7914-28a5-5d94-99e9-dff006d94db4"), 2, "ScoringOfficer" },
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
                    { new Guid("1c4241f1-8213-52b5-b368-26657b966721"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") },
                    { new Guid("2232773c-a617-5abe-a6b7-829a2e3c6dc3"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") },
                    { new Guid("d279f562-d082-5484-a4b0-4ec38c2dd714"), new Guid("6b932e04-0d6b-5983-a2d5-e6f88ceec3c6") },
                    { new Guid("0960641e-0f5d-5737-b761-c2b7fd0f2d04"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") },
                    { new Guid("663d0cd3-7d60-5066-9380-53d353b0d3b9"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") },
                    { new Guid("c33c331e-f97e-58ad-b453-b9fa16e6d312"), new Guid("752d1289-f628-5e7d-8e88-eb5edc820616") },
                    { new Guid("2c6a424b-cfec-5997-9341-6c050a0b6a71"), new Guid("a32eada2-376c-54b0-b03f-3e39a3c6e043") },
                    { new Guid("5f60759c-478d-5018-9d08-c12abe9ea4fa"), new Guid("11e808ab-4341-57bc-86eb-feda7df7ff4e") },
                    { new Guid("57be0929-baea-5e34-a00d-c7c72686717a"), new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9") },
                    { new Guid("7bfa8a2b-e0ce-5f48-b85f-40e15cfd5339"), new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9") },
                    { new Guid("c2b8e7b6-1153-50d4-8015-167b87242060"), new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9") },
                    { new Guid("c33c331e-f97e-58ad-b453-b9fa16e6d312"), new Guid("5327f395-10eb-562e-89fb-ddfb1d0361f9") },
                    { new Guid("3bd66cd6-d7b2-529a-97d6-41ab6ade6c56"), new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1") },
                    { new Guid("7c92b10b-b028-5ba4-9254-10648974a5b1"), new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1") },
                    { new Guid("831522ca-0106-5141-82fa-f550ddc151af"), new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1") },
                    { new Guid("ce8c9c12-f8e6-50bf-b533-b563e6d7067f"), new Guid("64c60ede-214f-5998-bec5-d673d4ee1bc1") },
                    { new Guid("25a0074a-7e2f-59ef-8152-87e5cb93c1e2"), new Guid("ab0f7914-28a5-5d94-99e9-dff006d94db4") },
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

            RemoveRolePolicies(migrationBuilder);
            migrationBuilder.Sql("""
                ALTER TABLE "EntityMembershipRoles" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "TenderRoleAssignments" NO FORCE ROW LEVEL SECURITY;
                INSERT INTO "EntityMembershipRoles" ("Id", "GovernmentEntityId", "EntityMembershipId", "RoleDefinitionId")
                    SELECT gen_random_uuid(), assignment."GovernmentEntityId", assignment."EntityMembershipId", legacy."Id"
                    FROM "EntityMembershipRoles" AS assignment
                    JOIN "RoleDefinitions" AS role ON role."Id" = assignment."RoleDefinitionId" AND role."Name" = 'AwardOfficer'
                    JOIN "RoleDefinitions" AS legacy ON legacy."Name" IN ('ScoringOfficer', 'AwardApprover')
                    ON CONFLICT ("EntityMembershipId", "RoleDefinitionId") DO NOTHING;
                INSERT INTO "TenderRoleAssignments" ("GovernmentEntityId", "TenderId", "EntityMembershipId", "RoleDefinitionId")
                    SELECT assignment."GovernmentEntityId", assignment."TenderId", assignment."EntityMembershipId", legacy."Id"
                    FROM "TenderRoleAssignments" AS assignment
                    JOIN "RoleDefinitions" AS role ON role."Id" = assignment."RoleDefinitionId" AND role."Name" = 'ProcurementOfficer'
                    JOIN "RoleDefinitions" AS legacy ON legacy."Name" = 'TenderCreator'
                    ON CONFLICT DO NOTHING;
                INSERT INTO "SupplierMembershipRoles" ("Id", "SupplierMembershipId", "RoleDefinitionId")
                    SELECT gen_random_uuid(), member."Id", legacy."Id"
                    FROM "SupplierMemberships" AS member
                    JOIN "RoleDefinitions" AS legacy ON legacy."Name" = CASE WHEN member."CanManageUsers"
                        THEN 'SupplierOrgAdmin' ELSE 'SupplierUser' END
                    ON CONFLICT ("SupplierMembershipId", "RoleDefinitionId") DO NOTHING;
                DELETE FROM "EntityMembershipRoles" AS assignment USING "RoleDefinitions" AS role
                    WHERE assignment."RoleDefinitionId" = role."Id" AND role."Name" = 'AwardOfficer';
                DELETE FROM "TenderRoleAssignments" AS assignment USING "RoleDefinitions" AS role
                    WHERE assignment."RoleDefinitionId" = role."Id" AND role."Name" = 'ProcurementOfficer';
                DELETE FROM "SupplierMembershipRoles" AS assignment USING "RoleDefinitions" AS role
                    WHERE assignment."RoleDefinitionId" = role."Id" AND role."Name" = 'SupplierRepresentative';
                ALTER TABLE "EntityMembershipRoles" FORCE ROW LEVEL SECURITY;
                ALTER TABLE "TenderRoleAssignments" FORCE ROW LEVEL SECURITY;
                REVOKE UPDATE ("CanReviewTechnical", "CanReviewFinancial") ON "TenderCommitteeMembers" FROM eprocurement_app;
                ALTER TABLE "TenderCommitteeMembers" DROP CONSTRAINT "CK_TenderReviewer_Envelope";
                """);

            migrationBuilder.DropColumn(
                name: "CanReviewFinancial",
                table: "TenderCommitteeMembers");

            migrationBuilder.DropColumn(
                name: "CanReviewTechnical",
                table: "TenderCommitteeMembers");

            migrationBuilder.DropColumn(
                name: "CanManageUsers",
                table: "SupplierMemberships");

            migrationBuilder.DeleteData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("1bbf8ba3-3953-5de6-9d9d-a9d47858f0bc"));

            migrationBuilder.DeleteData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("c4381a7f-9595-5a4e-8197-7b1c29f6e22b"));

            migrationBuilder.DeleteData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("f7d57c49-fb58-5a8c-8463-818b5ff5b692"));

        }

        private static void AddRolePolicies(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE FUNCTION public.bid_reviewer_role(entity_id uuid, tender_id uuid, technical boolean)
                    RETURNS boolean LANGUAGE sql STABLE SECURITY INVOKER SET search_path TO pg_catalog, public
                    AS $body$
                        SELECT public.bid_evaluation_assigned(entity_id, tender_id) AND EXISTS (
                            SELECT 1 FROM public."TenderCommitteeMembers" AS assignment
                            JOIN public."EntityMemberships" AS membership
                                ON membership."GovernmentEntityId" = assignment."GovernmentEntityId"
                                AND membership."Id" = assignment."EntityMembershipId"
                            WHERE assignment."GovernmentEntityId" = entity_id AND assignment."TenderId" = tender_id
                                AND membership."Status" = 'Active'
                                AND membership."UserId" = NULLIF(current_setting('app.current_bid_reviewer', true), '')::uuid
                                AND CASE WHEN technical THEN assignment."CanReviewTechnical" ELSE assignment."CanReviewFinancial" END
                        )
                    $body$;
                REVOKE ALL ON FUNCTION public.bid_reviewer_role(uuid, uuid, boolean) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION public.bid_reviewer_role(uuid, uuid, boolean) TO eprocurement_app;

                CREATE POLICY bid_technical_document_role ON "BidDocuments" AS RESTRICTIVE FOR SELECT USING (
                    "Envelope" <> 'Technical' OR NULLIF(current_setting('app.current_bid_reviewer', true), '') IS NULL
                    OR public.bid_reviewer_role("GovernmentEntityId", "TenderId", true));
                CREATE POLICY bid_technical_review_role_insert ON "TechnicalBidEvaluations" AS RESTRICTIVE FOR INSERT
                    WITH CHECK (public.bid_reviewer_role("GovernmentEntityId", "TenderId", true));
                CREATE POLICY bid_technical_review_role_update ON "TechnicalBidEvaluations" AS RESTRICTIVE FOR UPDATE
                    USING (public.bid_reviewer_role("GovernmentEntityId", "TenderId", true))
                    WITH CHECK (public.bid_reviewer_role("GovernmentEntityId", "TenderId", true));

                CREATE POLICY audit_award_reviewer_history ON "AuditLogs" FOR SELECT USING (
                    "ActorUserId" = NULLIF(current_setting('app.current_award_actor', true), '')::uuid
                    AND "Action" IN ('entity.bid.technical_evaluated', 'entity.bid.financial_evaluated')
                    AND "MetadataJson"::jsonb->>'tenderId' = current_setting('app.current_award_tender', true)
                    AND public.award_approval_allowed("GovernmentEntityId",
                        NULLIF(current_setting('app.current_award_tender', true), '')::uuid));
                CREATE FUNCTION public.award_reviewer_conflict(entity_id uuid, tender_id uuid)
                    RETURNS boolean LANGUAGE sql STABLE SECURITY INVOKER SET search_path TO pg_catalog, public
                    AS $body$
                        SELECT EXISTS (
                            SELECT 1 FROM public."AuditLogs" AS review
                            WHERE review."GovernmentEntityId" = entity_id
                                AND review."ActorUserId" = NULLIF(current_setting('app.current_award_actor', true), '')::uuid
                                AND review."Action" IN ('entity.bid.technical_evaluated', 'entity.bid.financial_evaluated')
                                AND review."MetadataJson"::jsonb->>'tenderId' = tender_id::text
                        )
                    $body$;
                REVOKE ALL ON FUNCTION public.award_reviewer_conflict(uuid, uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION public.award_reviewer_conflict(uuid, uuid) TO eprocurement_app;
                CREATE POLICY awards_independent_approver ON "TenderAwards" AS RESTRICTIVE FOR INSERT
                    WITH CHECK (NOT public.award_reviewer_conflict("GovernmentEntityId", "TenderId"));

                CREATE POLICY audit_supplier_management_insert ON "AuditLogs" FOR INSERT WITH CHECK (
                    current_setting('app.platform_access', true) = 'true' AND "GovernmentEntityId" IS NULL
                    AND "ActorUserId" IS NOT NULL AND "Action" = 'platform.supplier.user_management_changed');
                CREATE POLICY audit_supplier_management_read ON "AuditLogs" FOR SELECT USING (
                    current_setting('app.platform_access', true) = 'true' AND "GovernmentEntityId" IS NULL
                    AND "Action" = 'platform.supplier.user_management_changed');
                """);
            ConfigureFinancialAccess(migrationBuilder, requireFinancialRole: true);
        }

        private static void RemoveRolePolicies(MigrationBuilder migrationBuilder)
        {
            ConfigureFinancialAccess(migrationBuilder, requireFinancialRole: false);
            migrationBuilder.Sql("""
                DROP POLICY audit_supplier_management_read ON "AuditLogs";
                DROP POLICY audit_supplier_management_insert ON "AuditLogs";
                DROP POLICY awards_independent_approver ON "TenderAwards";
                DROP FUNCTION public.award_reviewer_conflict(uuid, uuid);
                DROP POLICY audit_award_reviewer_history ON "AuditLogs";
                DROP POLICY bid_technical_review_role_update ON "TechnicalBidEvaluations";
                DROP POLICY bid_technical_review_role_insert ON "TechnicalBidEvaluations";
                DROP POLICY bid_technical_document_role ON "BidDocuments";
                DROP FUNCTION public.bid_reviewer_role(uuid, uuid, boolean);
                """);
        }

        private static void ConfigureFinancialAccess(MigrationBuilder migrationBuilder, bool requireFinancialRole)
        {
            var hasRole = requireFinancialRole
                ? "public.bid_reviewer_role(entity_id, tender_id, false)"
                : "public.bid_evaluation_assigned(entity_id, tender_id)";
            migrationBuilder.Sql($"""
                CREATE OR REPLACE FUNCTION public.bid_financial_access(entity_id uuid, tender_id uuid, bid_id uuid)
                    RETURNS boolean LANGUAGE sql STABLE SECURITY INVOKER SET search_path TO pg_catalog, public
                    AS $body$
                        SELECT {hasRole} AND EXISTS (
                            SELECT 1 FROM public."FinancialOpenings" AS opening
                            JOIN public."TechnicalBidEvaluations" AS review USING ("GovernmentEntityId", "TenderId")
                            WHERE opening."GovernmentEntityId" = entity_id AND opening."TenderId" = tender_id
                                AND review."BidId" = bid_id AND review."Passed"
                        )
                    $body$;
                """);
        }
    }
}
