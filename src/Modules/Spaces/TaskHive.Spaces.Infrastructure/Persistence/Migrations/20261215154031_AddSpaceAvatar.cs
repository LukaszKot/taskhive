using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskHive.Spaces.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261215154031_AddSpaceAvatar : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Colour",
            schema: "spaces",
            table: "Spaces",
            type: "nvarchar(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "Blue");

        migrationBuilder.AddColumn<string>(
            name: "Emoji",
            schema: "spaces",
            table: "Spaces",
            type: "nvarchar(16)",
            maxLength: 16,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Colour",
            schema: "spaces",
            table: "Spaces");

        migrationBuilder.DropColumn(
            name: "Emoji",
            schema: "spaces",
            table: "Spaces");
    }
}
