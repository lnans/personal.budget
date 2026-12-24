using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Api.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223164652_Users : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Login = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                PasswordHash = table.Column<string>(
                    type: "nvarchar(256)",
                    maxLength: 256,
                    nullable: false
                ),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
            }
        );

        migrationBuilder.CreateTable(
            name: "Sessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AccessTokenHash = table.Column<string>(
                    type: "char(64)",
                    unicode: false,
                    fixedLength: true,
                    maxLength: 64,
                    nullable: false
                ),
                AccessTokenExpiresAt = table.Column<DateTimeOffset>(
                    type: "datetimeoffset",
                    nullable: false
                ),
                RefreshTokenHash = table.Column<string>(
                    type: "char(64)",
                    unicode: false,
                    fixedLength: true,
                    maxLength: 64,
                    nullable: false
                ),
                RefreshTokenExpiresAt = table.Column<DateTimeOffset>(
                    type: "datetimeoffset",
                    nullable: false
                ),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sessions", x => x.Id);
                table.ForeignKey(
                    name: "FK_Sessions_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict
                );
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_Sessions_AccessTokenHash",
            table: "Sessions",
            column: "AccessTokenHash",
            unique: true
        );

        migrationBuilder.CreateIndex(
            name: "IX_Sessions_CreatedAt",
            table: "Sessions",
            column: "CreatedAt"
        );

        migrationBuilder.CreateIndex(
            name: "IX_Sessions_RefreshTokenHash",
            table: "Sessions",
            column: "RefreshTokenHash",
            unique: true
        );

        migrationBuilder.CreateIndex(
            name: "IX_Sessions_UserId",
            table: "Sessions",
            column: "UserId"
        );

        migrationBuilder.CreateIndex(
            name: "IX_Users_CreatedAt",
            table: "Users",
            column: "CreatedAt"
        );

        migrationBuilder.CreateIndex(
            name: "IX_Users_Login",
            table: "Users",
            column: "Login",
            unique: true,
            filter: "[DeletedAt] IS NULL"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "Sessions");

        migrationBuilder.DropTable(name: "Users");
    }
}
