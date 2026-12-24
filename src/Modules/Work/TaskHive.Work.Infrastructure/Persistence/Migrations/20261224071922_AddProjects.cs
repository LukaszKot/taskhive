using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskHive.Work.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224071922_AddProjects : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "work");

        migrationBuilder.CreateTable(
            name: "InboxMessages",
            schema: "work",
            columns: table => new
            {
                MessageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Handler = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                HandledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InboxMessages", x => new { x.MessageId, x.Handler });
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "work",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Payload = table.Column<string>(type: "nvarchar(max)", nullable: false),
                PublishAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Projects",
            schema: "work",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Purpose = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                Colour = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Access = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                State = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                ChangeSeq = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                SpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FieldClocks = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Revision = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Projects", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ProjectMembers",
            schema: "work",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Role = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                ChangeSeq = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                SpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FieldClocks = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Revision = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProjectMembers", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProjectMembers_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalSchema: "work",
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ProjectPreferences",
            schema: "work",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Favourite = table.Column<bool>(type: "bit", nullable: false),
                Following = table.Column<bool>(type: "bit", nullable: false),
                ChangeSeq = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                SpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FieldClocks = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Revision = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProjectPreferences", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProjectPreferences_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalSchema: "work",
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_PublishAt",
            schema: "work",
            table: "OutboxMessages",
            column: "PublishAt",
            filter: "[SentAt] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectMembers_ProjectId_UserProfileId",
            schema: "work",
            table: "ProjectMembers",
            columns: new[] { "ProjectId", "UserProfileId" },
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectMembers_SpaceId_ChangeSeq",
            schema: "work",
            table: "ProjectMembers",
            columns: new[] { "SpaceId", "ChangeSeq" });

        migrationBuilder.CreateIndex(
            name: "IX_ProjectPreferences_ProjectId_UserProfileId",
            schema: "work",
            table: "ProjectPreferences",
            columns: new[] { "ProjectId", "UserProfileId" },
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectPreferences_SpaceId_ChangeSeq",
            schema: "work",
            table: "ProjectPreferences",
            columns: new[] { "SpaceId", "ChangeSeq" });

        migrationBuilder.CreateIndex(
            name: "IX_Projects_SpaceId_ChangeSeq",
            schema: "work",
            table: "Projects",
            columns: new[] { "SpaceId", "ChangeSeq" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "InboxMessages",
            schema: "work");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "work");

        migrationBuilder.DropTable(
            name: "ProjectMembers",
            schema: "work");

        migrationBuilder.DropTable(
            name: "ProjectPreferences",
            schema: "work");

        migrationBuilder.DropTable(
            name: "Projects",
            schema: "work");
    }
}
