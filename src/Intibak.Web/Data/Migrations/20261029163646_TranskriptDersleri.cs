using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class TranskriptDersleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TranskriptDersleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BasvuruId = table.Column<int>(type: "int", nullable: false),
                    Kod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, collation: "Turkish_CI_AS"),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Turkish_CI_AS"),
                    Kredi = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Akts = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    HarfNotu = table.Column<byte>(type: "tinyint", nullable: false),
                    YabanciDil = table.Column<bool>(type: "bit", nullable: false),
                    IcerikBelgeId = table.Column<int>(type: "int", nullable: true),
                    Sira = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TranskriptDersleri", x => x.Id);
                    table.CheckConstraint("CK_TranskriptDersleri_Akts", "[Akts] IS NULL OR [Akts] >= 0");
                    table.CheckConstraint("CK_TranskriptDersleri_HarfNotu", "[HarfNotu] IN (1, 2, 3, 4, 5, 6, 7, 8)");
                    table.CheckConstraint("CK_TranskriptDersleri_Kredi", "[Kredi] >= 0");
                    table.ForeignKey(
                        name: "FK_TranskriptDersleri_Belgeler_IcerikBelgeId",
                        column: x => x.IcerikBelgeId,
                        principalTable: "Belgeler",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TranskriptDersleri_MuafiyetBasvurulari_BasvuruId",
                        column: x => x.BasvuruId,
                        principalTable: "MuafiyetBasvurulari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TranskriptDersleri_BasvuruId",
                table: "TranskriptDersleri",
                column: "BasvuruId");

            migrationBuilder.CreateIndex(
                name: "IX_TranskriptDersleri_IcerikBelgeId",
                table: "TranskriptDersleri",
                column: "IcerikBelgeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TranskriptDersleri");
        }
    }
}
