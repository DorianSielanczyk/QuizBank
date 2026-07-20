using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuizBank.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddAnswerConcern : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AnswerConcern",
                table: "Questions",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnswerConcern",
                table: "Questions");
        }
    }
}
