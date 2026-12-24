using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PersonelHesabiKapatmaAcma : Migration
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
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Personel hesabı kapatma/açma denetim kayıtları (Tur = 24, 25) silinemez; kayıt varsa geri alma durdurulur.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [IslemKayitlari] WHERE [Tur] > 23)
                    THROW 51009, N'Personel hesabı kapatma/açma denetim kayıtları korunmalıdır. Şema geri alınamaz.', 1;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23)");
        }
    }
}
