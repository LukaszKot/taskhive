using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskHive.Spaces.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261210084432_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "spaces");

        migrationBuilder.CreateTable(
            name: "Spaces",
            schema: "spaces",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Spaces", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "UserProfiles",
            schema: "spaces",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExternalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserProfiles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Memberships",
            schema: "spaces",
            columns: table => new
            {
                SpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Role = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Memberships", x => new { x.SpaceId, x.UserProfileId });
                table.ForeignKey(
                    name: "FK_Memberships_Spaces_SpaceId",
                    column: x => x.SpaceId,
                    principalSchema: "spaces",
                    principalTable: "Spaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Memberships_UserProfiles_UserProfileId",
                    column: x => x.UserProfileId,
                    principalSchema: "spaces",
                    principalTable: "UserProfiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Memberships_UserProfileId",
            schema: "spaces",
            table: "Memberships",
            column: "UserProfileId");

        migrationBuilder.CreateIndex(
            name: "IX_UserProfiles_ExternalId",
            schema: "spaces",
            table: "UserProfiles",
            column: "ExternalId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Memberships",
            schema: "spaces");

        migrationBuilder.DropTable(
            name: "Spaces",
            schema: "spaces");

        migrationBuilder.DropTable(
            name: "UserProfiles",
            schema: "spaces");
    }
}
