using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class SifreYenilemeDenetimi : Migration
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
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // İşlem kayıtları değiştirilemez; daraltılan CHECK, yeni türdeki kayıtlar varken uygulanamaz (ham 547 hatası verir).
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [IslemKayitlari] WHERE [Tur] > 17)
                    THROW 51004, N'Parola yenileme denetim kayıtları korunmalıdır. Şema geri alınamaz.', 1;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17)");
        }
    }
}
