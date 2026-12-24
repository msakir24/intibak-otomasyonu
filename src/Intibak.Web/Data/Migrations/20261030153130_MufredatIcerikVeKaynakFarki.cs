using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class MufredatIcerikVeKaynakFarki : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_HavuzSecimKurallari_Yariyil",
                table: "HavuzSecimKurallari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Dersler_Yariyil",
                table: "Dersler");

            migrationBuilder.AddColumn<DateTime>(
                name: "IcerikAlinmaZamani",
                table: "Dersler",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "IcerikDurumu",
                table: "Dersler",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)1);

            migrationBuilder.AddColumn<string>(
                name: "IcerikKaynagi",
                table: "Dersler",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                collation: "Turkish_CI_AS");

            migrationBuilder.AddColumn<byte>(
                name: "TeorikSaat",
                table: "Dersler",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "UygulamaSaat",
                table: "Dersler",
                type: "tinyint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DersKaynakFarklari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DersId = table.Column<int>(type: "int", nullable: false),
                    Alan = table.Column<byte>(type: "tinyint", nullable: false),
                    EsasKaynak = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Turkish_CI_AS"),
                    EsasDeger = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false, collation: "Turkish_CI_AS"),
                    KarsiKaynak = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Turkish_CI_AS"),
                    KarsiDeger = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false, collation: "Turkish_CI_AS"),
                    Aciklama = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true, collation: "Turkish_CI_AS"),
                    TespitZamani = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DersKaynakFarklari", x => x.Id);
                    table.CheckConstraint("CK_DersKaynakFarklari_Alan", "[Alan] IN (1, 2, 3, 4, 5, 6, 7, 8)");
                    table.CheckConstraint("CK_DersKaynakFarklari_FarkliDeger", "[EsasDeger] <> [KarsiDeger]");
                    table.ForeignKey(
                        name: "FK_DersKaynakFarklari_Dersler_DersId",
                        column: x => x.DersId,
                        principalTable: "Dersler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_HavuzSecimKurallari_Yariyil",
                table: "HavuzSecimKurallari",
                sql: "[Yariyil] BETWEEN 1 AND 8");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Dersler_IcerikDurumu",
                table: "Dersler",
                sql: "[IcerikDurumu] IN (1, 2, 3, 4)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Dersler_IcerikTutarliligi",
                table: "Dersler",
                sql: "([IcerikDurumu] = 1 AND [Icerik] IS NULL AND [IcerikKaynagi] IS NULL AND [IcerikAlinmaZamani] IS NULL) OR ([IcerikDurumu] IN (2, 3) AND [Icerik] IS NOT NULL AND [IcerikKaynagi] IS NOT NULL AND [IcerikAlinmaZamani] IS NOT NULL) OR ([IcerikDurumu] = 4 AND [Icerik] IS NULL AND [IcerikKaynagi] IS NOT NULL AND [IcerikAlinmaZamani] IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Dersler_Yariyil",
                table: "Dersler",
                sql: "[Yariyil] IS NULL OR [Yariyil] BETWEEN 1 AND 8");

            migrationBuilder.CreateIndex(
                name: "IX_DersKaynakFarklari_DersId_Alan_KarsiKaynak",
                table: "DersKaynakFarklari",
                columns: new[] { "DersId", "Alan", "KarsiKaynak" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DersKaynakFarklari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_HavuzSecimKurallari_Yariyil",
                table: "HavuzSecimKurallari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Dersler_IcerikDurumu",
                table: "Dersler");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Dersler_IcerikTutarliligi",
                table: "Dersler");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Dersler_Yariyil",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "IcerikAlinmaZamani",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "IcerikDurumu",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "IcerikKaynagi",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "TeorikSaat",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "UygulamaSaat",
                table: "Dersler");

            migrationBuilder.AddCheckConstraint(
                name: "CK_HavuzSecimKurallari_Yariyil",
                table: "HavuzSecimKurallari",
                sql: "[Yariyil] >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Dersler_Yariyil",
                table: "Dersler",
                sql: "[Yariyil] IS NULL OR [Yariyil] >= 1");
        }
    }
}
