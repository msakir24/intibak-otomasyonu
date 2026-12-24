using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class OgrenciHesabiDenetimi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // İşlem kayıtları değiştirilemez; daraltılan CHECK, yeni türdeki kayıtlar varken uygulanamaz (ham 547 hatası verir).
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [IslemKayitlari] WHERE [Tur] > 16)
                    THROW 51003, N'Öğrenci hesabı denetim kayıtları korunmalıdır. Şema geri alınamaz.', 1;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16)");
        }
    }
}
