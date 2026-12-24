using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class BasvuruNoSayaci : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BasvuruNoSayaclari",
                columns: table => new
                {
                    Yil = table.Column<short>(type: "smallint", nullable: false),
                    SonSira = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BasvuruNoSayaclari", x => x.Yil);
                    table.CheckConstraint("CK_BasvuruNoSayaclari_SonSira", "[SonSira] >= 1");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BasvuruNoSayaclari");
        }
    }
}
