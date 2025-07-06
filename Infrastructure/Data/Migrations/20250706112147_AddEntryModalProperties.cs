using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClassFlow.Migrations
{
    /// <inheritdoc />
    public partial class AddEntryModalProperties : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPaid",
                table: "Entries",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LessonNotes",
                table: "Entries",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Minutes",
                table: "Entries",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Subjects",
                table: "Entries",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsPaid",
                table: "Entries");

            migrationBuilder.DropColumn(
                name: "LessonNotes",
                table: "Entries");

            migrationBuilder.DropColumn(
                name: "Minutes",
                table: "Entries");

            migrationBuilder.DropColumn(
                name: "Subjects",
                table: "Entries");
        }
    }
}
