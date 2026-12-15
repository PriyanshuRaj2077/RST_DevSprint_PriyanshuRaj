using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExamSphere.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddProctoringPolicyAndCameraLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Details",
                table: "ExamActivityLogs",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ExamId",
                table: "ExamActivityLogs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.Sql(
                """
                UPDATE "ExamActivityLogs" AS l
                SET "ExamId" = a."ExamId"
                FROM "ExamAttempts" AS a
                WHERE l."AttemptId" = a."Id";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ExamActivityLogs_ExamId_StudentId_OccurredAt",
                table: "ExamActivityLogs",
                columns: new[] { "ExamId", "StudentId", "OccurredAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_ExamActivityLogs_Examinations_ExamId",
                table: "ExamActivityLogs",
                column: "ExamId",
                principalTable: "Examinations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ExamActivityLogs_Examinations_ExamId",
                table: "ExamActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_ExamActivityLogs_ExamId_StudentId_OccurredAt",
                table: "ExamActivityLogs");

            migrationBuilder.DropColumn(
                name: "ExamId",
                table: "ExamActivityLogs");

            migrationBuilder.AlterColumn<string>(
                name: "Details",
                table: "ExamActivityLogs",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);
        }
    }
}
