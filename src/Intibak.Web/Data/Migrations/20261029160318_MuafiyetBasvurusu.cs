using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class MuafiyetBasvurusu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Donemler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AkademikYil = table.Column<short>(type: "smallint", nullable: false),
                    Tur = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Donemler", x => x.Id);
                    table.CheckConstraint("CK_Donemler_Tur", "[Tur] IN (1, 2)");
                });

            migrationBuilder.CreateTable(
                name: "MuafiyetBasvurulari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BasvuruNo = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false, collation: "Turkish_CI_AS"),
                    OgrenciKullaniciId = table.Column<string>(type: "nvarchar(450)", nullable: false, collation: "Turkish_CI_AS"),
                    Durum = table.Column<byte>(type: "tinyint", nullable: false),
                    DonemId = table.Column<int>(type: "int", nullable: true),
                    GeldigiUniversite = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, collation: "Turkish_CI_AS"),
                    GeldigiFakulteProgram = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, collation: "Turkish_CI_AS"),
                    KayitSekli = table.Column<byte>(type: "tinyint", nullable: true),
                    OgretimTuru = table.Column<byte>(type: "tinyint", nullable: true),
                    OlusturulmaZamani = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    GuncellenmeZamani = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    GonderilmeZamani = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MuafiyetBasvurulari", x => x.Id);
                    table.CheckConstraint("CK_MuafiyetBasvurulari_Durum", "[Durum] IN (1, 2, 3, 4, 5, 6)");
                    table.CheckConstraint("CK_MuafiyetBasvurulari_Gonderim", "([Durum] = 1 AND [DonemId] IS NULL AND [GonderilmeZamani] IS NULL) OR ([Durum] <> 1 AND [DonemId] IS NOT NULL AND [GonderilmeZamani] IS NOT NULL AND [GeldigiUniversite] IS NOT NULL AND [GeldigiFakulteProgram] IS NOT NULL AND [KayitSekli] IS NOT NULL AND [OgretimTuru] IS NOT NULL)");
                    table.CheckConstraint("CK_MuafiyetBasvurulari_KayitSekli", "[KayitSekli] IS NULL OR [KayitSekli] IN (1, 2, 3, 4, 5, 6)");
                    table.CheckConstraint("CK_MuafiyetBasvurulari_OgretimTuru", "[OgretimTuru] IS NULL OR [OgretimTuru] IN (1)");
                    table.ForeignKey(
                        name: "FK_MuafiyetBasvurulari_AspNetUsers_OgrenciKullaniciId",
                        column: x => x.OgrenciKullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MuafiyetBasvurulari_Donemler_DonemId",
                        column: x => x.DonemId,
                        principalTable: "Donemler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Donemler_AkademikYil_Tur",
                table: "Donemler",
                columns: new[] { "AkademikYil", "Tur" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MuafiyetBasvurulari_BasvuruNo",
                table: "MuafiyetBasvurulari",
                column: "BasvuruNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MuafiyetBasvurulari_DonemId",
                table: "MuafiyetBasvurulari",
                column: "DonemId");

            migrationBuilder.CreateIndex(
                name: "IX_MuafiyetBasvurulari_OgrenciKullaniciId",
                table: "MuafiyetBasvurulari",
                column: "OgrenciKullaniciId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MuafiyetBasvurulari");

            migrationBuilder.DropTable(
                name: "Donemler");
        }
    }
}
