using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class OgrenciKayitListesi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.CreateTable(
                name: "KaydaUygunOgrenciler",
                columns: table => new
                {
                    OgrenciNo = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false, collation: "Latin1_General_100_BIN2"),
                    AdSoyad = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false, collation: "Turkish_CI_AS"),
                    Eposta = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KaydaUygunOgrenciler", x => x.OgrenciNo);
                    table.CheckConstraint("CK_KaydaUygunOgrenciler_OgrenciNo", "LEN([OgrenciNo]) BETWEEN 5 AND 12 AND [OgrenciNo] NOT LIKE N'%[^0-9]%'");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16)");

            migrationBuilder.CreateIndex(
                name: "IX_KaydaUygunOgrenciler_Eposta",
                table: "KaydaUygunOgrenciler",
                column: "Eposta",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [KaydaUygunOgrenciler])
                    OR EXISTS (SELECT 1 FROM [IslemKayitlari] WHERE [Tur] = 16)
                    THROW 51002, N'Öğrenci listesi ve denetim kayıtları korunmalıdır. Şema geri alınamaz.', 1;
                """);

            migrationBuilder.DropTable(
                name: "KaydaUygunOgrenciler");

            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15)");
        }
    }
}
