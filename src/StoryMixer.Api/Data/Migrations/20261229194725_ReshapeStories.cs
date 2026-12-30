using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StoryMixer.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ReshapeStories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_stories_user_id",
                table: "stories");

            migrationBuilder.DropColumn(
                name: "inputs",
                table: "stories");

            migrationBuilder.AddColumn<string>(
                name: "answers",
                table: "stories",
                type: "jsonb",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "template_id",
                table: "stories",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "title",
                table: "stories",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_stories_user_id_created_at",
                table: "stories",
                columns: new[] { "user_id", "created_at" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_stories_user_id_created_at",
                table: "stories");

            migrationBuilder.DropColumn(
                name: "answers",
                table: "stories");

            migrationBuilder.DropColumn(
                name: "template_id",
                table: "stories");

            migrationBuilder.DropColumn(
                name: "title",
                table: "stories");

            migrationBuilder.AddColumn<string[]>(
                name: "inputs",
                table: "stories",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.CreateIndex(
                name: "ix_stories_user_id",
                table: "stories",
                column: "user_id");
        }
    }
}
