using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PostFlow.Migrations
{
    /// <inheritdoc />
    public partial class SimplifyTtsVoiceTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TtsVoices_IsActive_SortOrder",
                table: "TtsVoices");

            migrationBuilder.DropColumn(
                name: "Accent",
                table: "TtsVoices");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "TtsVoices");

            migrationBuilder.DropColumn(
                name: "Provider",
                table: "TtsVoices");

            migrationBuilder.DropColumn(
                name: "SampleAudioObjectKey",
                table: "TtsVoices");

            migrationBuilder.DropColumn(
                name: "SampleText",
                table: "TtsVoices");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "TtsVoices");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "TtsVoices");

            migrationBuilder.CreateIndex(
                name: "IX_TtsVoices_IsActive_IsDefault_CreatedAt",
                table: "TtsVoices",
                columns: new[] { "IsActive", "IsDefault", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TtsVoices_IsActive_IsDefault_CreatedAt",
                table: "TtsVoices");

            migrationBuilder.AddColumn<string>(
                name: "Accent",
                table: "TtsVoices",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Language",
                table: "TtsVoices",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Provider",
                table: "TtsVoices",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SampleAudioObjectKey",
                table: "TtsVoices",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SampleText",
                table: "TtsVoices",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "TtsVoices",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "TtsVoices",
                type: "timestamp without time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.CreateIndex(
                name: "IX_TtsVoices_IsActive_SortOrder",
                table: "TtsVoices",
                columns: new[] { "IsActive", "SortOrder" });
        }
    }
}
