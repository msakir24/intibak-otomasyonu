using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class MuafiyetTalebi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TranskriptDersleri_HarfNotu",
                table: "TranskriptDersleri");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MuafiyetBasvurulari_Gonderim",
                table: "MuafiyetBasvurulari");

            migrationBuilder.AddColumn<bool>(
                name: "MuafiyetIsteniyor",
                table: "TranskriptDersleri",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "TalepGerekcesi",
                table: "MuafiyetBasvurulari",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true,
                collation: "Turkish_CI_AS");

            migrationBuilder.AddColumn<byte>(
                name: "TalepTuru",
                table: "MuafiyetBasvurulari",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_TranskriptDersleri_HarfNotu",
                table: "TranskriptDersleri",
                sql: "[HarfNotu] IN (1, 2, 3, 4, 5, 6, 7, 8, 9)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MuafiyetBasvurulari_Gonderim",
                table: "MuafiyetBasvurulari",
                sql: "([Durum] = 1 AND [DonemId] IS NULL AND [GonderilmeZamani] IS NULL) OR ([Durum] <> 1 AND [DonemId] IS NOT NULL AND [GonderilmeZamani] IS NOT NULL AND [GeldigiUniversite] IS NOT NULL AND [GeldigiFakulteProgram] IS NOT NULL AND [KayitSekli] IS NOT NULL AND [OgretimTuru] IS NOT NULL AND [TalepTuru] IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MuafiyetBasvurulari_TalepTuru",
                table: "MuafiyetBasvurulari",
                sql: "[TalepTuru] IS NULL OR [TalepTuru] IN (1, 2)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TranskriptDersleri_HarfNotu",
                table: "TranskriptDersleri");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MuafiyetBasvurulari_Gonderim",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MuafiyetBasvurulari_TalepTuru",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropColumn(
                name: "MuafiyetIsteniyor",
                table: "TranskriptDersleri");

            migrationBuilder.DropColumn(
                name: "TalepGerekcesi",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropColumn(
                name: "TalepTuru",
                table: "MuafiyetBasvurulari");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TranskriptDersleri_HarfNotu",
                table: "TranskriptDersleri",
                sql: "[HarfNotu] IN (1, 2, 3, 4, 5, 6, 7, 8)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MuafiyetBasvurulari_Gonderim",
                table: "MuafiyetBasvurulari",
                sql: "([Durum] = 1 AND [DonemId] IS NULL AND [GonderilmeZamani] IS NULL) OR ([Durum] <> 1 AND [DonemId] IS NOT NULL AND [GonderilmeZamani] IS NOT NULL AND [GeldigiUniversite] IS NOT NULL AND [GeldigiFakulteProgram] IS NOT NULL AND [KayitSekli] IS NOT NULL AND [OgretimTuru] IS NOT NULL)");
        }
    }
}
