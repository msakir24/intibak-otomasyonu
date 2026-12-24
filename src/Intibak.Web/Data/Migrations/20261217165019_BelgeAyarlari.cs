using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class BelgeAyarlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.AddColumn<string>(
                name: "KararImzalari",
                table: "MuafiyetBasvurulari",
                type: "nvarchar(max)",
                nullable: true,
                collation: "Turkish_CI_AS");

            migrationBuilder.CreateTable(
                name: "BelgeAyarlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Icerik = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Turkish_CI_AS"),
                    Surum = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BelgeAyarlari", x => x.Id);
                    table.CheckConstraint("CK_BelgeAyarlari_Icerik", "ISJSON([Icerik]) = 1");
                    table.CheckConstraint("CK_BelgeAyarlari_Tekil", "[Id] = 1");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_MuafiyetBasvurulari_KararImzalari",
                table: "MuafiyetBasvurulari",
                sql: "[KararImzalari] IS NULL OR ([KararTamamlanmaZamani] IS NOT NULL AND ISJSON([KararImzalari]) = 1)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Belge ayarları ve tamamlanmış kararların imza anlık görüntüsü (KararImzalari) silinir; kayıt varsa durdurulur.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [BelgeAyarlari])
                    OR EXISTS (SELECT 1 FROM [MuafiyetBasvurulari] WHERE [KararImzalari] IS NOT NULL)
                    OR EXISTS (SELECT 1 FROM [IslemKayitlari] WHERE [Tur] > 21)
                    THROW 51007, N'Belge ayarları, karar imzaları ve ilgili denetim kayıtları korunmalıdır. Şema geri alınamaz.', 1;
                """);

            migrationBuilder.DropTable(
                name: "BelgeAyarlari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MuafiyetBasvurulari_KararImzalari",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.DropColumn(
                name: "KararImzalari",
                table: "MuafiyetBasvurulari");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21)");
        }
    }
}
