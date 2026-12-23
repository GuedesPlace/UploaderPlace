using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Meldeplattform.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase03A_GroupsAndSurveys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "survey_id",
                table: "results",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "survey_id",
                table: "reports",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "reporter_groups",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reporter_groups", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "invitation_group_selections",
                columns: table => new
                {
                    invitation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reporter_group_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invitation_group_selections", x => new { x.invitation_id, x.reporter_group_id });
                    table.ForeignKey(
                        name: "FK_invitation_group_selections_invitations_invitation_id",
                        column: x => x.invitation_id,
                        principalTable: "invitations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_invitation_group_selections_reporter_groups_reporter_group_~",
                        column: x => x.reporter_group_id,
                        principalTable: "reporter_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reporter_group_memberships",
                columns: table => new
                {
                    reporter_group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    joined_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    left_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reporter_group_memberships", x => new { x.reporter_group_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_reporter_group_memberships_reporter_groups_reporter_group_id",
                        column: x => x.reporter_group_id,
                        principalTable: "reporter_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "surveys",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reporter_group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_surveys", x => x.id);
                    table.CheckConstraint("ck_surveys_status", "status IN (0, 1)");
                    table.ForeignKey(
                        name: "FK_surveys_reporter_groups_reporter_group_id",
                        column: x => x.reporter_group_id,
                        principalTable: "reporter_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "invitation_survey_selections",
                columns: table => new
                {
                    invitation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    survey_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invitation_survey_selections", x => new { x.invitation_id, x.survey_id });
                    table.ForeignKey(
                        name: "FK_invitation_survey_selections_invitations_invitation_id",
                        column: x => x.invitation_id,
                        principalTable: "invitations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_invitation_survey_selections_surveys_survey_id",
                        column: x => x.survey_id,
                        principalTable: "surveys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "survey_participants",
                columns: table => new
                {
                    survey_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admitted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    admission_source = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_survey_participants", x => new { x.survey_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_survey_participants_surveys_survey_id",
                        column: x => x.survey_id,
                        principalTable: "surveys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql(
                """
                INSERT INTO reporter_groups
                    (id, name, description, is_active, created_at_utc, updated_at_utc)
                VALUES
                    ('00000000-0000-0000-0000-000000000001',
                     '[Phase 03A migration]',
                     'Temporary migration compatibility group for pre-Phase-03A data.',
                     TRUE,
                     NOW(),
                     NOW())
                ON CONFLICT (id) DO NOTHING;

                CREATE TEMP TABLE phase03_report_surveys
                (
                    report_id uuid PRIMARY KEY,
                    survey_id uuid NOT NULL UNIQUE
                ) ON COMMIT DROP;

                INSERT INTO phase03_report_surveys (report_id, survey_id)
                SELECT id, gen_random_uuid()
                FROM reports;

                INSERT INTO surveys
                    (id, reporter_group_id, title, description, status, created_at_utc, closed_at_utc, created_by_user_id)
                SELECT
                    mapping.survey_id,
                    '00000000-0000-0000-0000-000000000001'::uuid,
                    '[Phase 03A migration: Report]',
                    'Temporary migration compatibility survey for a pre-Phase-03A report.',
                    1,
                    NOW(),
                    NOW(),
                    COALESCE((SELECT "Id" FROM "AspNetUsers" LIMIT 1),
                             '00000000-0000-0000-0000-000000000003'::uuid)
                FROM phase03_report_surveys mapping;

                UPDATE reports
                SET survey_id = mapping.survey_id
                FROM phase03_report_surveys mapping
                WHERE reports.id = mapping.report_id;

                INSERT INTO survey_participants
                    (survey_id, user_id, admitted_at_utc, admission_source)
                SELECT DISTINCT
                    mapping.survey_id,
                    reports.owner_user_id,
                    NOW(),
                    'Phase03AMigration'
                FROM phase03_report_surveys mapping
                JOIN reports ON reports.id = mapping.report_id
                ON CONFLICT (survey_id, user_id) DO NOTHING;

                CREATE TEMP TABLE phase03_result_surveys
                (
                    result_id uuid PRIMARY KEY,
                    survey_id uuid NOT NULL UNIQUE
                ) ON COMMIT DROP;

                INSERT INTO phase03_result_surveys (result_id, survey_id)
                SELECT id, gen_random_uuid()
                FROM results;

                INSERT INTO surveys
                    (id, reporter_group_id, title, description, status, created_at_utc, closed_at_utc, created_by_user_id)
                SELECT
                    mapping.survey_id,
                    '00000000-0000-0000-0000-000000000001'::uuid,
                    '[Phase 03A migration: Result]',
                    'Temporary migration compatibility survey for a pre-Phase-03A result.',
                    1,
                    NOW(),
                    NOW(),
                    COALESCE((SELECT "Id" FROM "AspNetUsers" LIMIT 1),
                             '00000000-0000-0000-0000-000000000003'::uuid)
                FROM phase03_result_surveys mapping;

                UPDATE results
                SET survey_id = mapping.survey_id
                FROM phase03_result_surveys mapping
                WHERE results.id = mapping.result_id;

                INSERT INTO survey_participants
                    (survey_id, user_id, admitted_at_utc, admission_source)
                SELECT DISTINCT
                    mapping.survey_id,
                    recipient.user_id,
                    NOW(),
                    'Phase03AMigration'
                FROM phase03_result_surveys mapping
                JOIN result_recipients recipient ON recipient.result_id = mapping.result_id
                ON CONFLICT (survey_id, user_id) DO NOTHING;

                INSERT INTO invitation_group_selections
                    (invitation_id, reporter_group_id)
                SELECT id, '00000000-0000-0000-0000-000000000001'::uuid
                FROM invitations
                ON CONFLICT (invitation_id, reporter_group_id) DO NOTHING;

                ALTER TABLE reports
                    ALTER COLUMN survey_id SET NOT NULL;
                ALTER TABLE results
                    ALTER COLUMN survey_id SET NOT NULL;

                DROP TABLE result_recipients;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_results_survey_id",
                table: "results",
                column: "survey_id");

            migrationBuilder.CreateIndex(
                name: "ux_reports_survey_owner",
                table: "reports",
                columns: new[] { "survey_id", "owner_user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_invitation_group_selections_reporter_group_id",
                table: "invitation_group_selections",
                column: "reporter_group_id");

            migrationBuilder.CreateIndex(
                name: "IX_invitation_survey_selections_survey_id",
                table: "invitation_survey_selections",
                column: "survey_id");

            migrationBuilder.CreateIndex(
                name: "ix_reporter_group_memberships_user_id",
                table: "reporter_group_memberships",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_reporter_groups_active_name",
                table: "reporter_groups",
                columns: new[] { "name", "is_active" },
                unique: true,
                filter: "is_active = TRUE");

            migrationBuilder.CreateIndex(
                name: "ix_survey_participants_user_id",
                table: "survey_participants",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_surveys_reporter_group_id",
                table: "surveys",
                column: "reporter_group_id");

            migrationBuilder.CreateIndex(
                name: "ix_surveys_status",
                table: "surveys",
                column: "status");

            migrationBuilder.AddForeignKey(
                name: "FK_reports_surveys_survey_id",
                table: "reports",
                column: "survey_id",
                principalTable: "surveys",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_results_surveys_survey_id",
                table: "results",
                column: "survey_id",
                principalTable: "surveys",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_reports_surveys_survey_id",
                table: "reports");

            migrationBuilder.DropForeignKey(
                name: "FK_results_surveys_survey_id",
                table: "results");

            migrationBuilder.DropTable(
                name: "invitation_group_selections");

            migrationBuilder.DropTable(
                name: "invitation_survey_selections");

            migrationBuilder.DropTable(
                name: "reporter_group_memberships");

            migrationBuilder.DropTable(
                name: "survey_participants");

            migrationBuilder.DropTable(
                name: "surveys");

            migrationBuilder.DropTable(
                name: "reporter_groups");

            migrationBuilder.DropIndex(
                name: "ix_results_survey_id",
                table: "results");

            migrationBuilder.DropIndex(
                name: "ux_reports_survey_owner",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "survey_id",
                table: "results");

            migrationBuilder.DropColumn(
                name: "survey_id",
                table: "reports");

            migrationBuilder.CreateTable(
                name: "result_recipients",
                columns: table => new
                {
                    result_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_result_recipients", x => new { x.result_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_result_recipients_results_result_id",
                        column: x => x.result_id,
                        principalTable: "results",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_result_recipients_user_id",
                table: "result_recipients",
                column: "user_id");
        }
    }
}
