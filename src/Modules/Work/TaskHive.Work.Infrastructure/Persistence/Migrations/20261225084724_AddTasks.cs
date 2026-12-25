using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskHive.Work.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225084724_AddTasks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Tasks",
            schema: "work",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                AssigneeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Starred = table.Column<bool>(type: "bit", nullable: false),
                Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ClosedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ChangeSeq = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                DueDate = table.Column<DateOnly>(type: "date", nullable: true),
                DueTime = table.Column<TimeOnly>(type: "time(0)", precision: 0, nullable: true),
                SpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FieldClocks = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Revision = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Tasks", x => x.Id);
                table.ForeignKey(
                    name: "FK_Tasks_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalSchema: "work",
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Tasks_ProjectId",
            schema: "work",
            table: "Tasks",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_Tasks_SpaceId_ChangeSeq",
            schema: "work",
            table: "Tasks",
            columns: new[] { "SpaceId", "ChangeSeq" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Tasks",
            schema: "work");
    }
}
