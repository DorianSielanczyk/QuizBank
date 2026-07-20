using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuizBank.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddFactCheckedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FactCheckedAt",
                table: "Questions",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FactCheckedAt",
                table: "Questions");
        }
    }
}
