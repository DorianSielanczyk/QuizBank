using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuizBank.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSuggestedAnswerAndConfirmed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AnswerConfirmed",
                table: "Questions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SuggestedAnswer",
                table: "Questions",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnswerConfirmed",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "SuggestedAnswer",
                table: "Questions");
        }
    }
}
