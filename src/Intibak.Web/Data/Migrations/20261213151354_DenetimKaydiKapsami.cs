using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class DenetimKaydiKapsami : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.AlterColumn<string>(
                name: "KullaniciId",
                table: "IslemKayitlari",
                type: "nvarchar(450)",
                nullable: true,
                collation: "Turkish_CI_AS",
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldCollation: "Turkish_CI_AS");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [IslemKayitlari] WHERE [Tur] > 7 OR [KullaniciId] IS NULL)
                    THROW 51001, N'Yeni denetim kayıtları korunmalıdır. Bu şema güncellemesi geri alınamaz.', 1;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.AlterColumn<string>(
                name: "KullaniciId",
                table: "IslemKayitlari",
                type: "nvarchar(450)",
                nullable: false,
                collation: "Turkish_CI_AS",
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true,
                oldCollation: "Turkish_CI_AS");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7)");
        }
    }
}
