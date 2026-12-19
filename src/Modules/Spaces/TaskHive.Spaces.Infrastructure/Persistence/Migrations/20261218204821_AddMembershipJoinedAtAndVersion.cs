using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskHive.Spaces.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261218204821_AddMembershipJoinedAtAndVersion : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "MembershipVersion",
            schema: "spaces",
            table: "Spaces",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "JoinedAt",
            schema: "spaces",
            table: "Memberships",
            type: "datetimeoffset",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        migrationBuilder.Sql(
            """
            UPDATE m SET m.JoinedAt = s.CreatedAt
            FROM spaces.Memberships m
            JOIN spaces.Spaces s ON s.Id = m.SpaceId;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "MembershipVersion",
            schema: "spaces",
            table: "Spaces");

        migrationBuilder.DropColumn(
            name: "JoinedAt",
            schema: "spaces",
            table: "Memberships");
    }
}
