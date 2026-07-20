using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuizBank.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOptionFactCheck : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Concern",
                table: "AnswerOptions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Confirmed",
                table: "AnswerOptions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SuggestedText",
                table: "AnswerOptions",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Concern",
                table: "AnswerOptions");

            migrationBuilder.DropColumn(
                name: "Confirmed",
                table: "AnswerOptions");

            migrationBuilder.DropColumn(
                name: "SuggestedText",
                table: "AnswerOptions");
        }
    }
}
