using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExamSphere.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddProctoringAndCameraMonitoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "BlockCopyPaste",
                table: "Examinations",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "EnableCameraMonitoring",
                table: "Examinations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "FullscreenPolicy",
                table: "Examinations",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "WarnOnly");

            migrationBuilder.AddColumn<int>(
                name: "MaxViolationsBeforeAutoSubmit",
                table: "Examinations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequireCameraToStart",
                table: "Examinations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "StrictnessLevel",
                table: "Examinations",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Standard");

            migrationBuilder.AddColumn<bool>(
                name: "TrackTabSwitch",
                table: "Examinations",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsViolation",
                table: "ExamActivityLogs",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "ExamActivityLogs",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Browser");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BlockCopyPaste",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "EnableCameraMonitoring",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "FullscreenPolicy",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "MaxViolationsBeforeAutoSubmit",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "RequireCameraToStart",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "StrictnessLevel",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "TrackTabSwitch",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "IsViolation",
                table: "ExamActivityLogs");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "ExamActivityLogs");
        }
    }
}
