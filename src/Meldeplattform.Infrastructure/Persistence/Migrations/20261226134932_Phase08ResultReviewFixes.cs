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

            migrationBuilder.AddCheckConstraint(
                name: "ck_results_withdraw_reason",
                table: "results",
                sql: "status <> 3 OR (withdraw_reason IS NOT NULL AND char_length(btrim(withdraw_reason)) BETWEEN 1 AND 2000)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_results_withdraw_reason",
                table: "results");

            migrationBuilder.DropColumn(
                name: "withdraw_reason",
                table: "results");
        }
    }
}
