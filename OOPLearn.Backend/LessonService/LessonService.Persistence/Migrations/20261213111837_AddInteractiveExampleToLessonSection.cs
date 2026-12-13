using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LessonService.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInteractiveExampleToLessonSection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "InteractiveExample",
                table: "lesson_sections",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InteractiveExample",
                table: "lesson_sections");
        }
    }
}
