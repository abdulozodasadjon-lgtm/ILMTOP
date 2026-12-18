using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewsLeadStatusesAndCenterProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StatusChangedAt",
                table: "Leads",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Image",
                table: "Centers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Centers",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "Centers",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TelegramChatId",
                table: "Centers",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProposedPhone",
                table: "CenterApplications",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Reviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CenterId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AuthorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Rating = table.Column<int>(type: "integer", nullable: false),
                    Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reviews", x => x.Id);
                    table.CheckConstraint("CK_Reviews_Rating", "\"Rating\" BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_Reviews_Centers_CenterId",
                        column: x => x.CenterId,
                        principalTable: "Centers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Reviews_Users_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "Centers",
                keyColumn: "Id",
                keyValue: "aqua-stars",
                columns: new[] { "Description", "Phone", "Rating", "Reviews", "TelegramChatId" },
                values: new object[] { null, null, 0.0, 0, null });

            migrationBuilder.UpdateData(
                table: "Centers",
                keyColumn: "Id",
                keyValue: "arena-fc",
                columns: new[] { "Description", "Phone", "Rating", "Reviews", "TelegramChatId" },
                values: new object[] { null, null, 0.0, 0, null });

            migrationBuilder.UpdateData(
                table: "Centers",
                keyColumn: "Id",
                keyValue: "art-house",
                columns: new[] { "Description", "Phone", "Rating", "Reviews", "TelegramChatId" },
                values: new object[] { null, null, 0.0, 0, null });

            migrationBuilder.UpdateData(
                table: "Centers",
                keyColumn: "Id",
                keyValue: "avicenna",
                columns: new[] { "Description", "Phone", "Rating", "Reviews", "TelegramChatId" },
                values: new object[] { null, null, 0.0, 0, null });

            migrationBuilder.UpdateData(
                table: "Centers",
                keyColumn: "Id",
                keyValue: "nct-academy",
                columns: new[] { "Description", "Phone", "Rating", "Reviews", "TelegramChatId" },
                values: new object[] { null, null, 0.0, 0, null });

            migrationBuilder.UpdateData(
                table: "Centers",
                keyColumn: "Id",
                keyValue: "smart-kids",
                columns: new[] { "Description", "Phone", "Rating", "Reviews", "TelegramChatId" },
                values: new object[] { null, null, 0.0, 0, null });

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_AuthorId",
                table: "Reviews",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_CenterId_AuthorId",
                table: "Reviews",
                columns: new[] { "CenterId", "AuthorId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_CenterId_CreatedAt",
                table: "Reviews",
                columns: new[] { "CenterId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Reviews");

            migrationBuilder.DropColumn(
                name: "StatusChangedAt",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Centers");

            migrationBuilder.DropColumn(
                name: "Phone",
                table: "Centers");

            migrationBuilder.DropColumn(
                name: "TelegramChatId",
                table: "Centers");

            migrationBuilder.DropColumn(
                name: "ProposedPhone",
                table: "CenterApplications");

            migrationBuilder.AlterColumn<string>(
                name: "Image",
                table: "Centers",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500);

            migrationBuilder.UpdateData(
                table: "Centers",
                keyColumn: "Id",
                keyValue: "aqua-stars",
                columns: new[] { "Rating", "Reviews" },
                values: new object[] { 4.5999999999999996, 54 });

            migrationBuilder.UpdateData(
                table: "Centers",
                keyColumn: "Id",
                keyValue: "arena-fc",
                columns: new[] { "Rating", "Reviews" },
                values: new object[] { 4.7000000000000002, 87 });

            migrationBuilder.UpdateData(
                table: "Centers",
                keyColumn: "Id",
                keyValue: "art-house",
                columns: new[] { "Rating", "Reviews" },
                values: new object[] { 4.9000000000000004, 63 });

            migrationBuilder.UpdateData(
                table: "Centers",
                keyColumn: "Id",
                keyValue: "avicenna",
                columns: new[] { "Rating", "Reviews" },
                values: new object[] { 4.7999999999999998, 96 });

            migrationBuilder.UpdateData(
                table: "Centers",
                keyColumn: "Id",
                keyValue: "nct-academy",
                columns: new[] { "Rating", "Reviews" },
                values: new object[] { 4.7999999999999998, 112 });

            migrationBuilder.UpdateData(
                table: "Centers",
                keyColumn: "Id",
                keyValue: "smart-kids",
                columns: new[] { "Rating", "Reviews" },
                values: new object[] { 4.9000000000000004, 124 });
        }
    }
}
