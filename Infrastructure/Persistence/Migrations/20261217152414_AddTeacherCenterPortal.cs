using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTeacherCenterPortal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CenterId",
                table: "StudentResults",
                type: "character varying(100)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CenterApplications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExistingCenterId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ProposedName = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: true),
                    ProposedCategory = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ProposedDistrict = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ProposedAddress = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                    ProposedLandmark = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: true),
                    ProposedAge = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    ProposedLat = table.Column<double>(type: "double precision", nullable: false),
                    ProposedLng = table.Column<double>(type: "double precision", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ReviewNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ReviewedById = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CenterApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CenterApplications_Centers_ExistingCenterId",
                        column: x => x.ExistingCenterId,
                        principalTable: "Centers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CenterApplications_Users_ApplicantId",
                        column: x => x.ApplicantId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CenterApplications_Users_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "CenterStudentEnrollments",
                columns: table => new
                {
                    CenterId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CenterStudentEnrollments", x => new { x.CenterId, x.StudentId });
                    table.ForeignKey(
                        name: "FK_CenterStudentEnrollments_Centers_CenterId",
                        column: x => x.CenterId,
                        principalTable: "Centers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CenterStudentEnrollments_Users_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CenterTeacherMemberships",
                columns: table => new
                {
                    CenterId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TeacherId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReviewedById = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CenterTeacherMemberships", x => new { x.CenterId, x.TeacherId });
                    table.ForeignKey(
                        name: "FK_CenterTeacherMemberships_Centers_CenterId",
                        column: x => x.CenterId,
                        principalTable: "Centers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CenterTeacherMemberships_Users_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_CenterTeacherMemberships_Users_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentResults_CenterId",
                table: "StudentResults",
                column: "CenterId");

            migrationBuilder.CreateIndex(
                name: "IX_CenterApplications_ApplicantId_Status",
                table: "CenterApplications",
                columns: new[] { "ApplicantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CenterApplications_ExistingCenterId",
                table: "CenterApplications",
                column: "ExistingCenterId");

            migrationBuilder.CreateIndex(
                name: "IX_CenterApplications_ReviewedById",
                table: "CenterApplications",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_CenterStudentEnrollments_StudentId_Status",
                table: "CenterStudentEnrollments",
                columns: new[] { "StudentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CenterTeacherMemberships_ReviewedById",
                table: "CenterTeacherMemberships",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_CenterTeacherMemberships_TeacherId_Status",
                table: "CenterTeacherMemberships",
                columns: new[] { "TeacherId", "Status" });

            migrationBuilder.AddForeignKey(
                name: "FK_StudentResults_Centers_CenterId",
                table: "StudentResults",
                column: "CenterId",
                principalTable: "Centers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StudentResults_Centers_CenterId",
                table: "StudentResults");

            migrationBuilder.DropTable(
                name: "CenterApplications");

            migrationBuilder.DropTable(
                name: "CenterStudentEnrollments");

            migrationBuilder.DropTable(
                name: "CenterTeacherMemberships");

            migrationBuilder.DropIndex(
                name: "IX_StudentResults_CenterId",
                table: "StudentResults");

            migrationBuilder.DropColumn(
                name: "CenterId",
                table: "StudentResults");
        }
    }
}
