using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Personal.Budget.Api.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261208145146_Tags : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Tags",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                Color = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Tags", x => x.Id);
            }
        );

        migrationBuilder.CreateIndex(name: "IX_Tags_CreatedAt", table: "Tags", column: "CreatedAt");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "Tags");
    }
}
