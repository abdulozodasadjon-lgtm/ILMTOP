using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    NameRu = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    NameTj = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Icon = table.Column<string>(type: "text", nullable: false),
                    Count = table.Column<int>(type: "integer", nullable: false),
                    Slug = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Centers",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    District = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Landmark = table.Column<string>(type: "text", nullable: false),
                    Address = table.Column<string>(type: "text", nullable: false),
                    Rating = table.Column<double>(type: "double precision", nullable: false),
                    Reviews = table.Column<int>(type: "integer", nullable: false),
                    MinPrice = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Discount = table.Column<int>(type: "integer", nullable: false),
                    FreeTrial = table.Column<bool>(type: "boolean", nullable: false),
                    Verified = table.Column<bool>(type: "boolean", nullable: false),
                    Category = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Age = table.Column<string>(type: "text", nullable: false),
                    AgeMin = table.Column<int>(type: "integer", nullable: false),
                    AgeMax = table.Column<int>(type: "integer", nullable: false),
                    Image = table.Column<string>(type: "text", nullable: false),
                    Lat = table.Column<double>(type: "double precision", nullable: false),
                    Lng = table.Column<double>(type: "double precision", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Centers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FullName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Phone = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PasswordHash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Leads",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PromoCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    CenterId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Course = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    ParentName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ChildAge = table.Column<int>(type: "integer", nullable: false),
                    Phone = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Leads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Leads_Centers_CenterId",
                        column: x => x.CenterId,
                        principalTable: "Centers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Categories",
                columns: new[] { "Id", "Count", "Icon", "NameRu", "NameTj", "Slug" },
                values: new object[,]
                {
                    { 1, 24, "language", "Английский язык", "Забони англисӣ", "angliyskiy-yazyk" },
                    { 2, 18, "calculate", "Ментальная арифметика", "Ҳисоби равонӣ", "mentalnaya-arifmetika" },
                    { 3, 31, "sports_soccer", "Футбол", "Футбол", "futbol" },
                    { 4, 12, "pool", "Плавание", "Шиноварӣ", "plavanie" },
                    { 5, 16, "code", "Программирование", "Барноманависӣ", "programmirovanie" },
                    { 6, 20, "school", "Подготовка к НЦТ", "Тайёрӣ ба НМТ", "podgotovka-k-nct" },
                    { 7, 15, "palette", "Рисование", "Расмкашӣ", "risovanie" },
                    { 8, 14, "chess", "Шахматы", "Шоҳмот", "shakhmaty" }
                });

            migrationBuilder.InsertData(
                table: "Centers",
                columns: new[] { "Id", "Address", "Age", "AgeMax", "AgeMin", "Category", "Discount", "District", "FreeTrial", "Image", "Landmark", "Lat", "Lng", "MinPrice", "Name", "OwnerId", "Rating", "Reviews", "Verified" },
                values: new object[,]
                {
                    { "aqua-stars", "ул. Н. Хусрав 9", "4–15 лет", 15, 4, "Плавание", 12, "Фирдавси", true, "https://images.unsplash.com/photo-1530137073520-4ea6e9f6b5d2?auto=format&fit=crop&w=900&q=80", "Зарафшон", 38.578000000000003, 68.768000000000001, 320m, "Aqua Stars", null, 4.5999999999999996, 54, true },
                    { "arena-fc", "ул. Бехруз 21", "5–16 лет", 16, 5, "Футбол", 0, "И. Сомони", true, "https://images.unsplash.com/photo-1579952363873-27f3bade9f55?auto=format&fit=crop&w=900&q=80", "102 мкр", 38.552, 68.820999999999998, 300m, "Arena Football", null, 4.7000000000000002, 87, true },
                    { "art-house", "ул. Айни 33", "3–14 лет", 14, 3, "Рисование", 20, "Шохмансур", true, "https://images.unsplash.com/photo-1513364776144-60967b0f800f?auto=format&fit=crop&w=900&q=80", "Садбарг", 38.585000000000001, 68.754999999999995, 220m, "Art House", null, 4.9000000000000004, 63, false },
                    { "avicenna", "пр. Рудаки 78", "8–17 лет", 17, 8, "Программирование", 10, "Фирдавси", true, "https://images.unsplash.com/photo-1503676260728-1c00da094a0b?auto=format&fit=crop&w=900&q=80", "Центр", 38.572000000000003, 68.778000000000006, 380m, "Avicenna Education", null, 4.7999999999999998, 96, true },
                    { "nct-academy", "ул. Турсунзаде 44", "14–17 лет", 17, 14, "Подготовка к НЦТ", 10, "Сино", false, "https://images.unsplash.com/photo-1523050854058-8df90110c9f1?auto=format&fit=crop&w=900&q=80", "91 мкр", 38.558, 68.799999999999997, 450m, "NCT Academy", null, 4.7999999999999998, 112, true },
                    { "smart-kids", "ул. Лохути 14", "6–13 лет", 13, 6, "Английский язык", 15, "Сино", true, "https://images.unsplash.com/photo-1509062522246-3755977927d7?auto=format&fit=crop&w=900&q=80", "82 мкр", 38.564999999999998, 68.790000000000006, 250m, "Smart Kids", null, 4.9000000000000004, 124, true }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Categories_Slug",
                table: "Categories",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Centers_Category",
                table: "Centers",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_Centers_District",
                table: "Centers",
                column: "District");

            migrationBuilder.CreateIndex(
                name: "IX_Centers_OwnerId",
                table: "Centers",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_CenterId",
                table: "Leads",
                column: "CenterId");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_CreatedAt",
                table: "Leads",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_PromoCode",
                table: "Leads",
                column: "PromoCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Phone",
                table: "Users",
                column: "Phone",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Categories");

            migrationBuilder.DropTable(
                name: "Leads");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "Centers");
        }
    }
}
