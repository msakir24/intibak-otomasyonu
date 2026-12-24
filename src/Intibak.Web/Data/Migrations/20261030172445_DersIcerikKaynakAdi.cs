using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class DersIcerikKaynakAdi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IcerikKaynakAdi",
                table: "Dersler",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                collation: "Turkish_CI_AS");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Dersler_IcerikKaynakAdi",
                table: "Dersler",
                sql: "[IcerikKaynagi] IS NULL OR [IcerikKaynakAdi] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Dersler_IcerikKaynakAdi",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "IcerikKaynakAdi",
                table: "Dersler");
        }
    }
}
