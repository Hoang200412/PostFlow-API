using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PostFlow.Migrations
{
    /// <inheritdoc />
    public partial class SimplifyPostAndAddPublishResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CallToAction",
                table: "Posts");

            migrationBuilder.DropColumn(
                name: "Hook",
                table: "Posts");

            migrationBuilder.DropColumn(
                name: "ImagePrompt",
                table: "Posts");

            migrationBuilder.DropColumn(
                name: "ImageStyle",
                table: "Posts");

            migrationBuilder.DropColumn(
                name: "Platform",
                table: "Posts");

            migrationBuilder.DropColumn(
                name: "ShortDescription",
                table: "Posts");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Posts");

            migrationBuilder.RenameColumn(
                name: "Keywords",
                table: "Posts",
                newName: "PublishResults");

            migrationBuilder.AddColumn<string>(
                name: "ReferenceImageUrl",
                table: "Posts",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReferenceImageUrl",
                table: "Posts");

            migrationBuilder.RenameColumn(
                name: "PublishResults",
                table: "Posts",
                newName: "Keywords");

            migrationBuilder.AddColumn<string>(
                name: "CallToAction",
                table: "Posts",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Hook",
                table: "Posts",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ImagePrompt",
                table: "Posts",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ImageStyle",
                table: "Posts",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Platform",
                table: "Posts",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ShortDescription",
                table: "Posts",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Posts",
                type: "timestamp without time zone",
                nullable: true);
        }
    }
}
