using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class OgrenciAdinaBelgeDogrulama : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Belgeler_KontrolDurumu",
                table: "Belgeler");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Belgeler_Tur",
                table: "Belgeler");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Belgeler_KontrolDurumu",
                table: "Belgeler",
                sql: "[KontrolDurumu] IN (1, 2, 3, 4)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Belgeler_Tur",
                table: "Belgeler",
                sql: "[Tur] IN (1, 2, 3, 4)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Daraltılan CHECK kısıtları, yeni tür (4) veya kontrol durumu (4) taşıyan belge varken uygulanamaz.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [Belgeler] WHERE [Tur] = 4 OR [KontrolDurumu] = 4)
                    THROW 51006, N'Öğrenci adına doğrulanan belgeler korunmalıdır. Şema geri alınamaz.', 1;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_Belgeler_KontrolDurumu",
                table: "Belgeler");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Belgeler_Tur",
                table: "Belgeler");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Belgeler_KontrolDurumu",
                table: "Belgeler",
                sql: "[KontrolDurumu] IN (1, 2, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Belgeler_Tur",
                table: "Belgeler",
                sql: "[Tur] IN (1, 2, 3)");
        }
    }
}
