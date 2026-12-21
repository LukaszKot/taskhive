using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskHive.Spaces.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261221152800_AddOutboxAndInbox : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "InboxMessages",
            schema: "spaces",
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
            schema: "spaces",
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

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_PublishAt",
            schema: "spaces",
            table: "OutboxMessages",
            column: "PublishAt",
            filter: "[SentAt] IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "InboxMessages",
            schema: "spaces");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "spaces");
    }
}
