using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCrossEntityGrants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CrossEntityGrants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceGovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetGovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Scope = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CrossEntityGrants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CrossEntityGrants_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CrossEntityGrants_GovernmentEntities_SourceGovernmentEntity~",
                        column: x => x.SourceGovernmentEntityId,
                        principalTable: "GovernmentEntities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CrossEntityGrants_GovernmentEntities_TargetGovernmentEntity~",
                        column: x => x.TargetGovernmentEntityId,
                        principalTable: "GovernmentEntities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CrossEntityGrants_CreatedByUserId",
                table: "CrossEntityGrants",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CrossEntityGrants_SourceGovernmentEntityId",
                table: "CrossEntityGrants",
                column: "SourceGovernmentEntityId");

            migrationBuilder.CreateIndex(
                name: "IX_CrossEntityGrants_TargetGovernmentEntityId",
                table: "CrossEntityGrants",
                column: "TargetGovernmentEntityId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CrossEntityGrants");
        }
    }
}
