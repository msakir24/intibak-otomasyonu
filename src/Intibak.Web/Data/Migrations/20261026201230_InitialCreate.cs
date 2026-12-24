using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HavuzTurleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Ad = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Turkish_CI_AS")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HavuzTurleri", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Mufredatlar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Turkish_CI_AS"),
                    Gecerli = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    OlusturulmaZamani = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Mufredatlar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OgretimDilleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Ad = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Turkish_CI_AS")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OgretimDilleri", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SecmeliHavuzlar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MufredatId = table.Column<int>(type: "int", nullable: false),
                    Kod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, collation: "Turkish_CI_AS"),
                    Ad = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false, collation: "Turkish_CI_AS"),
                    HavuzTuruId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecmeliHavuzlar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SecmeliHavuzlar_HavuzTurleri_HavuzTuruId",
                        column: x => x.HavuzTuruId,
                        principalTable: "HavuzTurleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SecmeliHavuzlar_Mufredatlar_MufredatId",
                        column: x => x.MufredatId,
                        principalTable: "Mufredatlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Dersler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MufredatId = table.Column<int>(type: "int", nullable: false),
                    Kod = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false, collation: "Turkish_CI_AS"),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Turkish_CI_AS"),
                    Yariyil = table.Column<byte>(type: "tinyint", nullable: true),
                    Kredi = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Akts = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    OgretimDiliId = table.Column<int>(type: "int", nullable: false),
                    Tur = table.Column<byte>(type: "tinyint", nullable: false),
                    Icerik = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Turkish_CI_AS"),
                    Sira = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Dersler", x => x.Id);
                    table.CheckConstraint("CK_Dersler_Akts_Negatif", "[Akts] >= 0");
                    table.CheckConstraint("CK_Dersler_Kredi_Negatif", "[Kredi] >= 0");
                    table.CheckConstraint("CK_Dersler_Tur", "[Tur] IN (1, 2, 3)");
                    table.CheckConstraint("CK_Dersler_Yariyil", "[Yariyil] IS NULL OR [Yariyil] >= 1");
                    table.CheckConstraint("CK_Dersler_Yariyil_SecmeliDisi", "[Tur] = 3 OR [Yariyil] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_Dersler_Mufredatlar_MufredatId",
                        column: x => x.MufredatId,
                        principalTable: "Mufredatlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dersler_OgretimDilleri_OgretimDiliId",
                        column: x => x.OgretimDiliId,
                        principalTable: "OgretimDilleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HavuzSecimKurallari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SecmeliHavuzId = table.Column<int>(type: "int", nullable: false),
                    Yariyil = table.Column<byte>(type: "tinyint", nullable: false),
                    SecimSayisi = table.Column<byte>(type: "tinyint", nullable: false),
                    YuvaKredisi = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    YuvaAkts = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    Sira = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HavuzSecimKurallari", x => x.Id);
                    table.CheckConstraint("CK_HavuzSecimKurallari_SecimSayisi", "[SecimSayisi] >= 1");
                    table.CheckConstraint("CK_HavuzSecimKurallari_Yariyil", "[Yariyil] >= 1");
                    table.ForeignKey(
                        name: "FK_HavuzSecimKurallari_SecmeliHavuzlar_SecmeliHavuzId",
                        column: x => x.SecmeliHavuzId,
                        principalTable: "SecmeliHavuzlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DersYazOkuluDurumlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DersId = table.Column<int>(type: "int", nullable: false),
                    Yil = table.Column<short>(type: "smallint", nullable: false),
                    Durum = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DersYazOkuluDurumlari", x => x.Id);
                    table.CheckConstraint("CK_DersYazOkuluDurumlari_Durum", "[Durum] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_DersYazOkuluDurumlari_Dersler_DersId",
                        column: x => x.DersId,
                        principalTable: "Dersler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "HavuzDersleri",
                columns: table => new
                {
                    SecmeliHavuzId = table.Column<int>(type: "int", nullable: false),
                    DersId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HavuzDersleri", x => new { x.SecmeliHavuzId, x.DersId });
                    table.ForeignKey(
                        name: "FK_HavuzDersleri_Dersler_DersId",
                        column: x => x.DersId,
                        principalTable: "Dersler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_HavuzDersleri_SecmeliHavuzlar_SecmeliHavuzId",
                        column: x => x.SecmeliHavuzId,
                        principalTable: "SecmeliHavuzlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "HavuzTurleri",
                columns: new[] { "Id", "Ad" },
                values: new object[,]
                {
                    { 1, "Teknik" },
                    { 2, "Sosyal" }
                });

            migrationBuilder.InsertData(
                table: "OgretimDilleri",
                columns: new[] { "Id", "Ad" },
                values: new object[,]
                {
                    { 1, "Türkçe" },
                    { 2, "İngilizce" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Dersler_MufredatId_Kod",
                table: "Dersler",
                columns: new[] { "MufredatId", "Kod" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Dersler_OgretimDiliId",
                table: "Dersler",
                column: "OgretimDiliId");

            migrationBuilder.CreateIndex(
                name: "IX_DersYazOkuluDurumlari_DersId_Yil",
                table: "DersYazOkuluDurumlari",
                columns: new[] { "DersId", "Yil" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HavuzDersleri_DersId",
                table: "HavuzDersleri",
                column: "DersId");

            migrationBuilder.CreateIndex(
                name: "IX_HavuzSecimKurallari_SecmeliHavuzId",
                table: "HavuzSecimKurallari",
                column: "SecmeliHavuzId");

            migrationBuilder.CreateIndex(
                name: "IX_HavuzTurleri_Ad",
                table: "HavuzTurleri",
                column: "Ad",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Mufredatlar_TekGecerli",
                table: "Mufredatlar",
                column: "Gecerli",
                unique: true,
                filter: "[Gecerli] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_OgretimDilleri_Ad",
                table: "OgretimDilleri",
                column: "Ad",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SecmeliHavuzlar_HavuzTuruId",
                table: "SecmeliHavuzlar",
                column: "HavuzTuruId");

            migrationBuilder.CreateIndex(
                name: "IX_SecmeliHavuzlar_MufredatId_Kod",
                table: "SecmeliHavuzlar",
                columns: new[] { "MufredatId", "Kod" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DersYazOkuluDurumlari");

            migrationBuilder.DropTable(
                name: "HavuzDersleri");

            migrationBuilder.DropTable(
                name: "HavuzSecimKurallari");

            migrationBuilder.DropTable(
                name: "Dersler");

            migrationBuilder.DropTable(
                name: "SecmeliHavuzlar");

            migrationBuilder.DropTable(
                name: "OgretimDilleri");

            migrationBuilder.DropTable(
                name: "HavuzTurleri");

            migrationBuilder.DropTable(
                name: "Mufredatlar");
        }
    }
}
