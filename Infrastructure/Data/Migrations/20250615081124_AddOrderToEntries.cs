using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClassFlow.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderToEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // First add the column as nullable
            migrationBuilder.AddColumn<int>(
                name: "Order",
                table: "Entries",
                type: "INTEGER",
                nullable: true);

            // Update existing entries with sequential order numbers, most recent first
            migrationBuilder.Sql(@"
                WITH OrderedEntries AS (
                    SELECT Id, ROW_NUMBER() OVER (ORDER BY CreatedAt ASC) - 1 as RowNum
                    FROM Entries
                )
                UPDATE Entries
                SET ""Order"" = (
                    SELECT RowNum
                    FROM OrderedEntries
                    WHERE OrderedEntries.Id = Entries.Id
                )");

            // Make the column non-nullable with a default value of -1
            // This ensures new entries will be placed at the top (max order + 1)
            migrationBuilder.AlterColumn<int>(
                name: "Order",
                table: "Entries",
                type: "INTEGER",
                nullable: false,
                defaultValue: -1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Order",
                table: "Entries");
        }
    }
}
