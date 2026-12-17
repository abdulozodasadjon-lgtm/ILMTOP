using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LinkUsersToLeadsAndCenters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ParentId",
                table: "Leads",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Leads_ParentId",
                table: "Leads",
                column: "ParentId");

            migrationBuilder.AddForeignKey(
                name: "FK_Centers_Users_OwnerId",
                table: "Centers",
                column: "OwnerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Leads_Users_ParentId",
                table: "Leads",
                column: "ParentId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Centers_Users_OwnerId",
                table: "Centers");

            migrationBuilder.DropForeignKey(
                name: "FK_Leads_Users_ParentId",
                table: "Leads");

            migrationBuilder.DropIndex(
                name: "IX_Leads_ParentId",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "ParentId",
                table: "Leads");
        }
    }
}
