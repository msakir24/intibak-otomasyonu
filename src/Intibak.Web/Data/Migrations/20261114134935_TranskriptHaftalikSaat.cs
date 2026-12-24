using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class TranskriptHaftalikSaat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "HaftalikSaat",
                table: "TranskriptDersleri",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_TranskriptDersleri_HaftalikSaat",
                table: "TranskriptDersleri",
                sql: "[HaftalikSaat] IS NULL OR [HaftalikSaat] >= 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TranskriptDersleri_HaftalikSaat",
                table: "TranskriptDersleri");

            migrationBuilder.DropColumn(
                name: "HaftalikSaat",
                table: "TranskriptDersleri");
        }
    }
}
