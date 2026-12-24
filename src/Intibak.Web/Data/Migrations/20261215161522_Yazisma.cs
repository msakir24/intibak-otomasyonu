using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Yazisma : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.AddColumn<int>(
                name: "GelenYaziId",
                table: "MuafiyetBasvurulari",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UstYaziId",
                table: "MuafiyetBasvurulari",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GelenYazilar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DonemId = table.Column<int>(type: "int", nullable: false),
                    Sayi = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false, collation: "Turkish_CI_AS"),
                    Tarih = table.Column<DateOnly>(type: "date", nullable: false),
                    Surum = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    Guncellendi = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GelenYazilar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GelenYazilar_Donemler_DonemId",
                        column: x => x.DonemId,
                        principalTable: "Donemler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UstYazilar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DonemId = table.Column<int>(type: "int", nullable: false),
                    Tarih = table.Column<DateOnly>(type: "date", nullable: false),
                    Toplanti = table.Column<DateOnly>(type: "date", nullable: false),
                    Saat = table.Column<TimeOnly>(type: "time", nullable: false),
                    Gonderildi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Pdf = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Surum = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UstYazilar", x => x.Id);
                    table.CheckConstraint("CK_UstYazilar_Tarih", "[Toplanti] <= [Tarih]");
                    table.ForeignKey(
                        name: "FK_UstYazilar_Donemler_DonemId",
                        column: x => x.DonemId,
                        principalTable: "Donemler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MuafiyetBasvurulari_GelenYaziId",
                table: "MuafiyetBasvurulari",
                column: "GelenYaziId");

            migrationBuilder.CreateIndex(
                name: "IX_MuafiyetBasvurulari_UstYaziId",
                table: "MuafiyetBasvurulari",
                column: "UstYaziId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21)");

            migrationBuilder.CreateIndex(
                name: "IX_GelenYazilar_DonemId_Sayi_Tarih",
                table: "GelenYazilar",
                columns: new[] { "DonemId", "Sayi", "Tarih" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UstYazilar_DonemId",
                table: "UstYazilar",
                column: "DonemId");

            migrationBuilder.AddForeignKey(
                name: "FK_MuafiyetBasvurulari_GelenYazilar_GelenYaziId",
                table: "MuafiyetBasvurulari",
                column: "GelenYaziId",
                principalTable: "GelenYazilar",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MuafiyetBasvurulari_UstYazilar_UstYaziId",
                table: "MuafiyetBasvurulari",
                column: "UstYaziId",
                principalTable: "UstYazilar",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Gelen/üst yazılar (saklanan PDF'ler dahil) ve başvuru bağlantıları silinir; kayıt varsa geri alma durdurulur.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [GelenYazilar])
                    OR EXISTS (SELECT 1 FROM [UstYazilar])
                    OR EXISTS (SELECT 1 FROM [MuafiyetBasvurulari] WHERE [GelenYaziId] IS NOT NULL OR [UstYaziId] IS NOT NULL)
                    OR EXISTS (SELECT 1 FROM [IslemKayitlari] WHERE [Tur] > 18)
                    THROW 51005, N'Gelen yazı, üst yazı ve ilgili denetim kayıtları korunmalıdır. Şema geri alınamaz.', 1;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_MuafiyetBasvurulari_GelenYazilar_GelenYaziId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropForeignKey(
                name: "FK_MuafiyetBasvurulari_UstYazilar_UstYaziId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropTable(
                name: "GelenYazilar");

            migrationBuilder.DropTable(
                name: "UstYazilar");

            migrationBuilder.DropIndex(
                name: "IX_MuafiyetBasvurulari_GelenYaziId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropIndex(
                name: "IX_MuafiyetBasvurulari_UstYaziId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.DropColumn(
                name: "GelenYaziId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropColumn(
                name: "UstYaziId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18)");
        }
    }
}
