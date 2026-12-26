using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Meldeplattform.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase08ResultReviewFixes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "withdraw_reason",
                table: "results",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "withdraw_reason",
                table: "results");
        }
    }
}
