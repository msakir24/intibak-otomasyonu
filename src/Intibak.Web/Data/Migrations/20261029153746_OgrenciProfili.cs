using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class OgrenciProfili : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OgrenciProfilleri",
                columns: table => new
                {
                    KullaniciId = table.Column<string>(type: "nvarchar(450)", nullable: false, collation: "Turkish_CI_AS"),
                    CepTelefonu = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false, collation: "Turkish_CI_AS"),
                    GirisTuru = table.Column<byte>(type: "tinyint", nullable: false),
                    GirisYili = table.Column<short>(type: "smallint", nullable: false),
                    OgretimTuru = table.Column<byte>(type: "tinyint", nullable: false),
                    GuncellenmeZamani = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OgrenciProfilleri", x => x.KullaniciId);
                    table.CheckConstraint("CK_OgrenciProfilleri_CepTelefonu", "LEN([CepTelefonu]) = 10 AND [CepTelefonu] LIKE '5%' AND [CepTelefonu] NOT LIKE '%[^0-9]%'");
                    table.CheckConstraint("CK_OgrenciProfilleri_GirisTuru", "[GirisTuru] IN (1, 2, 3, 4, 5, 6)");
                    table.CheckConstraint("CK_OgrenciProfilleri_OgretimTuru", "[OgretimTuru] IN (1)");
                    table.ForeignKey(
                        name: "FK_OgrenciProfilleri_AspNetUsers_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OgrenciProfilleri");
        }
    }
}
