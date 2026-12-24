using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class KomisyonDegerlendirmesi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TranskriptDersleri_BasvuruId",
                table: "TranskriptDersleri");

            migrationBuilder.AddColumn<decimal>(
                name: "ProgramAkts",
                table: "Mufredatlar",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "IntibakSinifi",
                table: "MuafiyetBasvurulari",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "IntibakYariyili",
                table: "MuafiyetBasvurulari",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "KararTamamlanmaZamani",
                table: "MuafiyetBasvurulari",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KararTamamlayanKullaniciId",
                table: "MuafiyetBasvurulari",
                type: "nvarchar(450)",
                nullable: true,
                collation: "Turkish_CI_AS");

            migrationBuilder.AddColumn<string>(
                name: "KomisyonNotu",
                table: "MuafiyetBasvurulari",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true,
                collation: "Turkish_CI_AS");

            migrationBuilder.AddColumn<decimal>(
                name: "MuafAkts",
                table: "MuafiyetBasvurulari",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MuafiyetSiniri",
                table: "MuafiyetBasvurulari",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MufredatId",
                table: "MuafiyetBasvurulari",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SinifElleGirildi",
                table: "MuafiyetBasvurulari",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "SurumDamgasi",
                table: "MuafiyetBasvurulari",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_TranskriptDersleri_BasvuruId_Id",
                table: "TranskriptDersleri",
                columns: new[] { "BasvuruId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Dersler_MufredatId_Id",
                table: "Dersler",
                columns: new[] { "MufredatId", "Id" });

            migrationBuilder.CreateTable(
                name: "Eslestirmeler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BasvuruId = table.Column<int>(type: "int", nullable: false),
                    Karar = table.Column<byte>(type: "tinyint", nullable: true),
                    Sira = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Eslestirmeler", x => x.Id);
                    table.UniqueConstraint("AK_Eslestirmeler_BasvuruId_Id", x => new { x.BasvuruId, x.Id });
                    table.CheckConstraint("CK_Eslestirmeler_Karar", "[Karar] IS NULL OR [Karar] IN (1, 2, 3, 4, 5, 6, 7)");
                    table.CheckConstraint("CK_Eslestirmeler_Sira", "[Sira] >= 1");
                    table.ForeignKey(
                        name: "FK_Eslestirmeler_MuafiyetBasvurulari_BasvuruId",
                        column: x => x.BasvuruId,
                        principalTable: "MuafiyetBasvurulari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IslemKayitlari",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    KullaniciId = table.Column<string>(type: "nvarchar(450)", nullable: false, collation: "Turkish_CI_AS"),
                    KullaniciAdi = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "Turkish_CI_AS"),
                    Rol = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, collation: "Turkish_CI_AS"),
                    Tur = table.Column<byte>(type: "tinyint", nullable: false),
                    BasvuruId = table.Column<int>(type: "int", nullable: true),
                    Ayrinti = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Turkish_CI_AS")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IslemKayitlari", x => x.Id);
                    table.CheckConstraint("CK_IslemKayitlari_Ayrinti", "ISJSON([Ayrinti]) = 1");
                    table.CheckConstraint("CK_IslemKayitlari_Tur", "[Tur] IN (1, 2, 3, 4, 5, 6, 7)");
                    table.ForeignKey(
                        name: "FK_IslemKayitlari_AspNetUsers_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IslemKayitlari_MuafiyetBasvurulari_BasvuruId",
                        column: x => x.BasvuruId,
                        principalTable: "MuafiyetBasvurulari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EslestirmeHedefleri",
                columns: table => new
                {
                    EslestirmeId = table.Column<int>(type: "int", nullable: false),
                    DersId = table.Column<int>(type: "int", nullable: false),
                    BasvuruId = table.Column<int>(type: "int", nullable: false),
                    MufredatId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EslestirmeHedefleri", x => new { x.EslestirmeId, x.DersId });
                    table.ForeignKey(
                        name: "FK_EslestirmeHedefleri_Dersler_MufredatId_DersId",
                        columns: x => new { x.MufredatId, x.DersId },
                        principalTable: "Dersler",
                        principalColumns: new[] { "MufredatId", "Id" });
                    table.ForeignKey(
                        name: "FK_EslestirmeHedefleri_Eslestirmeler_BasvuruId_EslestirmeId",
                        columns: x => new { x.BasvuruId, x.EslestirmeId },
                        principalTable: "Eslestirmeler",
                        principalColumns: new[] { "BasvuruId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EslestirmeKaynaklari",
                columns: table => new
                {
                    EslestirmeId = table.Column<int>(type: "int", nullable: false),
                    TranskriptDersiId = table.Column<int>(type: "int", nullable: false),
                    BasvuruId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EslestirmeKaynaklari", x => new { x.EslestirmeId, x.TranskriptDersiId });
                    table.ForeignKey(
                        name: "FK_EslestirmeKaynaklari_Eslestirmeler_BasvuruId_EslestirmeId",
                        columns: x => new { x.BasvuruId, x.EslestirmeId },
                        principalTable: "Eslestirmeler",
                        principalColumns: new[] { "BasvuruId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EslestirmeKaynaklari_TranskriptDersleri_BasvuruId_TranskriptDersiId",
                        columns: x => new { x.BasvuruId, x.TranskriptDersiId },
                        principalTable: "TranskriptDersleri",
                        principalColumns: new[] { "BasvuruId", "Id" });
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Mufredatlar_ProgramAkts",
                table: "Mufredatlar",
                sql: "[ProgramAkts] IS NULL OR [ProgramAkts] > 0");

            migrationBuilder.CreateIndex(
                name: "IX_MuafiyetBasvurulari_KararTamamlayanKullaniciId",
                table: "MuafiyetBasvurulari",
                column: "KararTamamlayanKullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_MuafiyetBasvurulari_MufredatId",
                table: "MuafiyetBasvurulari",
                column: "MufredatId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MuafiyetBasvurulari_IntibakSinifi",
                table: "MuafiyetBasvurulari",
                sql: "[IntibakSinifi] IS NULL OR [IntibakSinifi] BETWEEN 1 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MuafiyetBasvurulari_IntibakYariyili",
                table: "MuafiyetBasvurulari",
                sql: "[IntibakYariyili] IS NULL OR [IntibakYariyili] IN ([IntibakSinifi] * 2 - 1, [IntibakSinifi] * 2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MuafiyetBasvurulari_KararSonucu",
                table: "MuafiyetBasvurulari",
                sql: "([KararTamamlanmaZamani] IS NULL AND [KararTamamlayanKullaniciId] IS NULL AND [MuafAkts] IS NULL AND [IntibakSinifi] IS NULL AND [SinifElleGirildi] IS NULL AND [IntibakYariyili] IS NULL AND [MuafiyetSiniri] IS NULL AND [Durum] NOT IN (4, 5, 6)) OR ([KararTamamlanmaZamani] IS NOT NULL AND [KararTamamlayanKullaniciId] IS NOT NULL AND [MuafAkts] IS NOT NULL AND [IntibakSinifi] IS NOT NULL AND [SinifElleGirildi] IS NOT NULL AND [IntibakYariyili] IS NOT NULL AND [Durum] IN (4, 5, 6))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MuafiyetBasvurulari_MuafAkts",
                table: "MuafiyetBasvurulari",
                sql: "[MuafAkts] IS NULL OR [MuafAkts] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MuafiyetBasvurulari_MuafiyetSiniri",
                table: "MuafiyetBasvurulari",
                sql: "[MuafiyetSiniri] IS NULL OR [MuafiyetSiniri] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MuafiyetBasvurulari_SinifElleGirildi",
                table: "MuafiyetBasvurulari",
                sql: "[SinifElleGirildi] IS NULL OR ([SinifElleGirildi] = 1 AND [MuafAkts] > 120) OR ([SinifElleGirildi] = 0 AND [MuafAkts] <= 120)");

            migrationBuilder.CreateIndex(
                name: "IX_EslestirmeHedefleri_BasvuruId_EslestirmeId",
                table: "EslestirmeHedefleri",
                columns: new[] { "BasvuruId", "EslestirmeId" });

            migrationBuilder.CreateIndex(
                name: "IX_EslestirmeHedefleri_MufredatId_DersId",
                table: "EslestirmeHedefleri",
                columns: new[] { "MufredatId", "DersId" });

            migrationBuilder.CreateIndex(
                name: "UX_EslestirmeHedefleri_Ders",
                table: "EslestirmeHedefleri",
                columns: new[] { "BasvuruId", "DersId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EslestirmeKaynaklari_BasvuruId_EslestirmeId",
                table: "EslestirmeKaynaklari",
                columns: new[] { "BasvuruId", "EslestirmeId" });

            migrationBuilder.CreateIndex(
                name: "UX_EslestirmeKaynaklari_TranskriptDersi",
                table: "EslestirmeKaynaklari",
                columns: new[] { "BasvuruId", "TranskriptDersiId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IslemKayitlari_BasvuruId_Zaman",
                table: "IslemKayitlari",
                columns: new[] { "BasvuruId", "Zaman" });

            migrationBuilder.CreateIndex(
                name: "IX_IslemKayitlari_KullaniciId",
                table: "IslemKayitlari",
                column: "KullaniciId");

            migrationBuilder.AddForeignKey(
                name: "FK_MuafiyetBasvurulari_AspNetUsers_KararTamamlayanKullaniciId",
                table: "MuafiyetBasvurulari",
                column: "KararTamamlayanKullaniciId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MuafiyetBasvurulari_Mufredatlar_MufredatId",
                table: "MuafiyetBasvurulari",
                column: "MufredatId",
                principalTable: "Mufredatlar",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // ---- Elle yazılan kısım (EF modelinde yok) ----

            // K14: hedef satırındaki müfredat başvurunun müfredatıdır. (Id, MufredatId) benzersiz indeksi yabancı anahtarın
            // hedefidir; MufredatId boş olabildiği için EF bunu alternatif anahtar olarak kuramaz (EslestirmeHedefiConfiguration).
            migrationBuilder.CreateIndex(
                name: "UX_MuafiyetBasvurulari_Id_MufredatId",
                table: "MuafiyetBasvurulari",
                columns: new[] { "Id", "MufredatId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_EslestirmeHedefleri_MuafiyetBasvurulari_BasvuruMufredati",
                table: "EslestirmeHedefleri",
                columns: new[] { "BasvuruId", "MufredatId" },
                principalTable: "MuafiyetBasvurulari",
                principalColumns: new[] { "Id", "MufredatId" },
                onDelete: ReferentialAction.NoAction);

            // İşlem kaydı yalnızca eklenir (B6 kararı 23). AFTER tetikleyicisindeki THROW deyimi durdurur ve transaction'ı
            // geri alır. EF'ye IslemKaydiConfiguration'da HasTrigger ile bildirilmiştir. CREATE TRIGGER kendi toplu işinin ilk
            // deyimi olmalıdır; EXEC ile sarıldığı için üretilen betik sqlcmd ile çalıştırıldığında da doğru çalışır.
            migrationBuilder.Sql(
                """
                EXEC(N'CREATE TRIGGER [TR_IslemKayitlari_Guncellenemez] ON [IslemKayitlari] AFTER UPDATE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM deleted)
                        THROW 51000, N''İşlem kaydı değiştirilemez.'', 1;
                END');
                """);

            migrationBuilder.Sql(
                """
                EXEC(N'CREATE TRIGGER [TR_IslemKayitlari_Silinemez] ON [IslemKayitlari] AFTER DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM deleted)
                        THROW 51000, N''İşlem kaydı silinemez.'', 1;
                END');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Elle yazılan kısım önce kaldırılır: MufredatId sütunu indeksteyken düşürülemez.
            migrationBuilder.Sql("DROP TRIGGER [TR_IslemKayitlari_Silinemez];");
            migrationBuilder.Sql("DROP TRIGGER [TR_IslemKayitlari_Guncellenemez];");

            migrationBuilder.DropForeignKey(
                name: "FK_EslestirmeHedefleri_MuafiyetBasvurulari_BasvuruMufredati",
                table: "EslestirmeHedefleri");

            migrationBuilder.DropIndex(
                name: "UX_MuafiyetBasvurulari_Id_MufredatId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropForeignKey(
                name: "FK_MuafiyetBasvurulari_AspNetUsers_KararTamamlayanKullaniciId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropForeignKey(
                name: "FK_MuafiyetBasvurulari_Mufredatlar_MufredatId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropTable(
                name: "EslestirmeHedefleri");

            migrationBuilder.DropTable(
                name: "EslestirmeKaynaklari");

            migrationBuilder.DropTable(
                name: "IslemKayitlari");

            migrationBuilder.DropTable(
                name: "Eslestirmeler");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_TranskriptDersleri_BasvuruId_Id",
                table: "TranskriptDersleri");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Mufredatlar_ProgramAkts",
                table: "Mufredatlar");

            migrationBuilder.DropIndex(
                name: "IX_MuafiyetBasvurulari_KararTamamlayanKullaniciId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropIndex(
                name: "IX_MuafiyetBasvurulari_MufredatId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MuafiyetBasvurulari_IntibakSinifi",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MuafiyetBasvurulari_IntibakYariyili",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MuafiyetBasvurulari_KararSonucu",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MuafiyetBasvurulari_MuafAkts",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MuafiyetBasvurulari_MuafiyetSiniri",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MuafiyetBasvurulari_SinifElleGirildi",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Dersler_MufredatId_Id",
                table: "Dersler");

            migrationBuilder.DropColumn(
                name: "ProgramAkts",
                table: "Mufredatlar");

            migrationBuilder.DropColumn(
                name: "IntibakSinifi",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropColumn(
                name: "IntibakYariyili",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropColumn(
                name: "KararTamamlanmaZamani",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropColumn(
                name: "KararTamamlayanKullaniciId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropColumn(
                name: "KomisyonNotu",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropColumn(
                name: "MuafAkts",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropColumn(
                name: "MuafiyetSiniri",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropColumn(
                name: "MufredatId",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropColumn(
                name: "SinifElleGirildi",
                table: "MuafiyetBasvurulari");

            migrationBuilder.DropColumn(
                name: "SurumDamgasi",
                table: "MuafiyetBasvurulari");

            migrationBuilder.CreateIndex(
                name: "IX_TranskriptDersleri_BasvuruId",
                table: "TranskriptDersleri",
                column: "BasvuruId");
        }
    }
}
