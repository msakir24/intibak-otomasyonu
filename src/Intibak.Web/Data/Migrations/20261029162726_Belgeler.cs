using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Belgeler : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Belgeler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BasvuruId = table.Column<int>(type: "int", nullable: false),
                    Tur = table.Column<byte>(type: "tinyint", nullable: false),
                    OrijinalAd = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false, collation: "Turkish_CI_AS"),
                    DepoAdi = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false, collation: "Turkish_CI_AS"),
                    Boyut = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false, collation: "Turkish_CI_AS"),
                    YuklenmeZamani = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    KontrolDurumu = table.Column<byte>(type: "tinyint", nullable: false),
                    KontrolNotu = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true, collation: "Turkish_CI_AS")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Belgeler", x => x.Id);
                    table.CheckConstraint("CK_Belgeler_Boyut", "[Boyut] > 0");
                    table.CheckConstraint("CK_Belgeler_KontrolDurumu", "[KontrolDurumu] IN (1, 2, 3)");
                    table.CheckConstraint("CK_Belgeler_Sha256", "LEN([Sha256]) = 64");
                    table.CheckConstraint("CK_Belgeler_Tur", "[Tur] IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_Belgeler_MuafiyetBasvurulari_BasvuruId",
                        column: x => x.BasvuruId,
                        principalTable: "MuafiyetBasvurulari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Belgeler_BasvuruId",
                table: "Belgeler",
                column: "BasvuruId");

            migrationBuilder.CreateIndex(
                name: "IX_Belgeler_DepoAdi",
                table: "Belgeler",
                column: "DepoAdi",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Belgeler");
        }
    }
}
