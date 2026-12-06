using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskHive.Habits.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206074205_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Database-wide, so made by the first module's first migration.
        // Platform creates id-taskhive-api but grants it no role (ADR-0004).
        // Local and test databases have no such user.
        migrationBuilder.Sql("""
            IF DATABASE_PRINCIPAL_ID(N'id-taskhive-api') IS NOT NULL
            BEGIN
                EXEC (N'ALTER ROLE db_datareader ADD MEMBER [id-taskhive-api]');
                EXEC (N'ALTER ROLE db_datawriter ADD MEMBER [id-taskhive-api]');
            END
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF DATABASE_PRINCIPAL_ID(N'id-taskhive-api') IS NOT NULL
            BEGIN
                EXEC (N'ALTER ROLE db_datawriter DROP MEMBER [id-taskhive-api]');
                EXEC (N'ALTER ROLE db_datareader DROP MEMBER [id-taskhive-api]');
            END
            """);
    }
}
