using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Intibak.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class YazOkulu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.CreateTable(
                name: "OsymTabanPuanTablolari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Yil = table.Column<short>(type: "smallint", nullable: false),
                    Sinav = table.Column<byte>(type: "tinyint", nullable: false),
                    DosyaAdi = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false, collation: "Turkish_CI_AS"),
                    Sha256 = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false, collation: "Turkish_CI_AS"),
                    YuklenmeZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    YukleyenKullaniciId = table.Column<string>(type: "nvarchar(450)", nullable: false, collation: "Turkish_CI_AS"),
                    ProgramSayisi = table.Column<int>(type: "int", nullable: false),
                    Etkin = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OsymTabanPuanTablolari", x => x.Id);
                    table.CheckConstraint("CK_OsymTabanPuanTablolari_ProgramSayisi", "[ProgramSayisi] >= 1");
                    table.CheckConstraint("CK_OsymTabanPuanTablolari_Sha256", "LEN([Sha256]) = 64");
                    table.CheckConstraint("CK_OsymTabanPuanTablolari_Sinav", "[Sinav] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_OsymTabanPuanTablolari_AspNetUsers_YukleyenKullaniciId",
                        column: x => x.YukleyenKullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "YazOkuluDonemleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Yil = table.Column<short>(type: "smallint", nullable: false),
                    Acik = table.Column<bool>(type: "bit", nullable: false),
                    AcilmaZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    KapanmaZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SonucYayinlanmaZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    YayinlayanKullaniciId = table.Column<string>(type: "nvarchar(450)", nullable: true, collation: "Turkish_CI_AS"),
                    SurumDamgasi = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YazOkuluDonemleri", x => x.Id);
                    table.CheckConstraint("CK_YazOkuluDonemleri_Acik", "([Acik] = 1 AND [KapanmaZamani] IS NULL) OR ([Acik] = 0 AND [KapanmaZamani] IS NOT NULL)");
                    table.CheckConstraint("CK_YazOkuluDonemleri_Yayin", "([SonucYayinlanmaZamani] IS NULL AND [YayinlayanKullaniciId] IS NULL) OR ([SonucYayinlanmaZamani] IS NOT NULL AND [YayinlayanKullaniciId] IS NOT NULL AND [Acik] = 0)");
                    table.CheckConstraint("CK_YazOkuluDonemleri_Yil", "[Yil] BETWEEN 1000 AND 9999");
                    table.ForeignKey(
                        name: "FK_YazOkuluDonemleri_AspNetUsers_YayinlayanKullaniciId",
                        column: x => x.YayinlayanKullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "YazOkuluNoSayaclari",
                columns: table => new
                {
                    Yil = table.Column<short>(type: "smallint", nullable: false),
                    SonSira = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YazOkuluNoSayaclari", x => x.Yil);
                    table.CheckConstraint("CK_YazOkuluNoSayaclari_SonSira", "[SonSira] >= 1");
                });

            migrationBuilder.CreateTable(
                name: "OsymProgramPuanlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TabloId = table.Column<int>(type: "int", nullable: false),
                    ProgramKodu = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, collation: "Turkish_CI_AS"),
                    UniversiteAdi = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false, collation: "Turkish_CI_AS"),
                    UniversiteTuru = table.Column<byte>(type: "tinyint", nullable: false),
                    BirimAdi = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true, collation: "Turkish_CI_AS"),
                    ProgramAdi = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false, collation: "Turkish_CI_AS"),
                    PuanTuru = table.Column<byte>(type: "tinyint", nullable: false),
                    OgretimTuru = table.Column<byte>(type: "tinyint", nullable: false),
                    BursDurumu = table.Column<byte>(type: "tinyint", nullable: true),
                    EnKucukPuan = table.Column<decimal>(type: "decimal(9,5)", precision: 9, scale: 5, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OsymProgramPuanlari", x => x.Id);
                    table.CheckConstraint("CK_OsymProgramPuanlari_BursDurumu", "([UniversiteTuru] = 2 AND [BursDurumu] IS NOT NULL AND [BursDurumu] IN (1, 2, 3)) OR ([UniversiteTuru] <> 2 AND [BursDurumu] IS NULL)");
                    table.CheckConstraint("CK_OsymProgramPuanlari_EnKucukPuan", "[EnKucukPuan] IS NULL OR [EnKucukPuan] > 0");
                    table.CheckConstraint("CK_OsymProgramPuanlari_OgretimTuru", "[OgretimTuru] IN (1, 2, 3)");
                    table.CheckConstraint("CK_OsymProgramPuanlari_PuanTuru", "[PuanTuru] IN (1, 2, 3, 4, 5)");
                    table.CheckConstraint("CK_OsymProgramPuanlari_UniversiteTuru", "[UniversiteTuru] IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_OsymProgramPuanlari_OsymTabanPuanTablolari_TabloId",
                        column: x => x.TabloId,
                        principalTable: "OsymTabanPuanTablolari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "YazOkuluBasvurulari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BasvuruNo = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false, collation: "Turkish_CI_AS"),
                    OgrenciKullaniciId = table.Column<string>(type: "nvarchar(450)", nullable: false, collation: "Turkish_CI_AS"),
                    YazOkuluDonemiId = table.Column<int>(type: "int", nullable: false),
                    MufredatId = table.Column<int>(type: "int", nullable: false),
                    Durum = table.Column<byte>(type: "tinyint", nullable: false),
                    GirisTuru = table.Column<byte>(type: "tinyint", nullable: true),
                    OgretimTuru = table.Column<byte>(type: "tinyint", nullable: true),
                    YerlestigiYil = table.Column<short>(type: "smallint", nullable: true),
                    ProfilGirisYili = table.Column<short>(type: "smallint", nullable: true),
                    PuanSinavi = table.Column<byte>(type: "tinyint", nullable: true),
                    KendiTabanPuani = table.Column<decimal>(type: "decimal(9,5)", precision: 9, scale: 5, nullable: true),
                    KendiPuanTabloId = table.Column<int>(type: "int", nullable: true),
                    Gano = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: true),
                    GanoKaynagi = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, collation: "Turkish_CI_AS"),
                    GanoCekilmeZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StajDurumu = table.Column<byte>(type: "tinyint", nullable: true),
                    StajBaslangic = table.Column<DateOnly>(type: "date", nullable: true),
                    StajBitis = table.Column<DateOnly>(type: "date", nullable: true),
                    MezuniyetBeyani = table.Column<bool>(type: "bit", nullable: false),
                    OncekiYazOkuluKredi = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    OncekiYazOkuluAkts = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    SuYazOkuluKredi = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    SuYazOkuluAkts = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    SonIslemYapanKullaniciId = table.Column<string>(type: "nvarchar(450)", nullable: true, collation: "Turkish_CI_AS"),
                    GorusTamamlanmaZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SonucEpostasiZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SonucEpostasiHatasi = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, collation: "Turkish_CI_AS"),
                    SurumDamgasi = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    OlusturulmaZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    GuncellenmeZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    GonderilmeZamani = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YazOkuluBasvurulari", x => x.Id);
                    table.CheckConstraint("CK_YazOkuluBasvurulari_Beyanlar", "([OncekiYazOkuluKredi] IS NULL OR [OncekiYazOkuluKredi] >= 0) AND ([OncekiYazOkuluAkts] IS NULL OR [OncekiYazOkuluAkts] >= 0) AND ([SuYazOkuluKredi] IS NULL OR [SuYazOkuluKredi] >= 0) AND ([SuYazOkuluAkts] IS NULL OR [SuYazOkuluAkts] >= 0)");
                    table.CheckConstraint("CK_YazOkuluBasvurulari_Durum", "[Durum] IN (1, 2, 3)");
                    table.CheckConstraint("CK_YazOkuluBasvurulari_Gano", "([Gano] IS NULL AND [GanoKaynagi] IS NULL AND [GanoCekilmeZamani] IS NULL) OR ([Gano] IS NOT NULL AND [Gano] BETWEEN 0 AND 4 AND [GanoKaynagi] IS NOT NULL AND [GanoCekilmeZamani] IS NOT NULL)");
                    table.CheckConstraint("CK_YazOkuluBasvurulari_GirisTuru", "[GirisTuru] IS NULL OR [GirisTuru] IN (1, 2, 3, 4, 5, 6)");
                    table.CheckConstraint("CK_YazOkuluBasvurulari_Gonderim", "([Durum] = 1 AND [GonderilmeZamani] IS NULL) OR ([Durum] <> 1 AND [GonderilmeZamani] IS NOT NULL AND [GirisTuru] IS NOT NULL AND [OgretimTuru] IS NOT NULL AND [YerlestigiYil] IS NOT NULL AND [PuanSinavi] IS NOT NULL AND [StajDurumu] IS NOT NULL AND [OncekiYazOkuluKredi] IS NOT NULL AND [OncekiYazOkuluAkts] IS NOT NULL)");
                    table.CheckConstraint("CK_YazOkuluBasvurulari_GorusTamamlanma", "([Durum] = 3 AND [GorusTamamlanmaZamani] IS NOT NULL) OR ([Durum] <> 3 AND [GorusTamamlanmaZamani] IS NULL)");
                    table.CheckConstraint("CK_YazOkuluBasvurulari_KendiPuan", "([KendiTabanPuani] IS NULL AND [KendiPuanTabloId] IS NULL) OR ([KendiTabanPuani] IS NOT NULL AND [KendiTabanPuani] > 0 AND [KendiPuanTabloId] IS NOT NULL)");
                    table.CheckConstraint("CK_YazOkuluBasvurulari_OgretimTuru", "[OgretimTuru] IS NULL OR [OgretimTuru] IN (1)");
                    table.CheckConstraint("CK_YazOkuluBasvurulari_PuanSinavi", "[PuanSinavi] IS NULL OR [PuanSinavi] IN (1, 2)");
                    table.CheckConstraint("CK_YazOkuluBasvurulari_StajDurumu", "[StajDurumu] IS NULL OR [StajDurumu] IN (1, 2)");
                    table.CheckConstraint("CK_YazOkuluBasvurulari_StajTarihleri", "(([StajDurumu] IS NOT NULL AND [StajDurumu] = 2) OR ([StajBaslangic] IS NULL AND [StajBitis] IS NULL)) AND ([StajBaslangic] IS NULL OR [StajBitis] IS NULL OR [StajBitis] >= [StajBaslangic])");
                    table.ForeignKey(
                        name: "FK_YazOkuluBasvurulari_AspNetUsers_OgrenciKullaniciId",
                        column: x => x.OgrenciKullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YazOkuluBasvurulari_AspNetUsers_SonIslemYapanKullaniciId",
                        column: x => x.SonIslemYapanKullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YazOkuluBasvurulari_Mufredatlar_MufredatId",
                        column: x => x.MufredatId,
                        principalTable: "Mufredatlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YazOkuluBasvurulari_OsymTabanPuanTablolari_KendiPuanTabloId",
                        column: x => x.KendiPuanTabloId,
                        principalTable: "OsymTabanPuanTablolari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YazOkuluBasvurulari_YazOkuluDonemleri_YazOkuluDonemiId",
                        column: x => x.YazOkuluDonemiId,
                        principalTable: "YazOkuluDonemleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "YazOkuluBelgeleri",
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
                    YuklenmeZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    KontrolDurumu = table.Column<byte>(type: "tinyint", nullable: false),
                    KontrolNotu = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true, collation: "Turkish_CI_AS")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YazOkuluBelgeleri", x => x.Id);
                    table.CheckConstraint("CK_YazOkuluBelgeleri_Boyut", "[Boyut] > 0");
                    table.CheckConstraint("CK_YazOkuluBelgeleri_KontrolDurumu", "[KontrolDurumu] IN (1, 2, 3, 4)");
                    table.CheckConstraint("CK_YazOkuluBelgeleri_Sha256", "LEN([Sha256]) = 64");
                    table.CheckConstraint("CK_YazOkuluBelgeleri_Tur", "[Tur] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_YazOkuluBelgeleri_YazOkuluBasvurulari_BasvuruId",
                        column: x => x.BasvuruId,
                        principalTable: "YazOkuluBasvurulari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "YazOkuluDersKartlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BasvuruId = table.Column<int>(type: "int", nullable: false),
                    Sira = table.Column<int>(type: "int", nullable: false),
                    DersId = table.Column<int>(type: "int", nullable: false),
                    DersKodu = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false, collation: "Turkish_CI_AS"),
                    DersAdi = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Turkish_CI_AS"),
                    DersKredisi = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    DersAktsi = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    DersOgretimDiliId = table.Column<int>(type: "int", nullable: false),
                    DersYariyili = table.Column<byte>(type: "tinyint", nullable: true),
                    DersDurumu = table.Column<byte>(type: "tinyint", nullable: false),
                    MevcutNot = table.Column<byte>(type: "tinyint", nullable: true),
                    OsymProgramPuaniId = table.Column<int>(type: "int", nullable: true),
                    KarsiUniversite = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false, collation: "Turkish_CI_AS"),
                    KarsiProgram = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false, collation: "Turkish_CI_AS"),
                    OgrenciBeyani = table.Column<bool>(type: "bit", nullable: false),
                    KarsiTabanPuani = table.Column<decimal>(type: "decimal(9,5)", precision: 9, scale: 5, nullable: true),
                    KarsiPuanKaynakYili = table.Column<short>(type: "smallint", nullable: true),
                    KarsiPuanKaynagi = table.Column<byte>(type: "tinyint", nullable: false),
                    KarsiDersKodu = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, collation: "Turkish_CI_AS"),
                    KarsiDersAdi = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Turkish_CI_AS"),
                    YerelKredi = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    KarsiAkts = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    KarsiOgretimDiliId = table.Column<int>(type: "int", nullable: false),
                    YazOkuluBaslangic = table.Column<DateOnly>(type: "date", nullable: false),
                    YazOkuluBitis = table.Column<DateOnly>(type: "date", nullable: false),
                    TakvimBaglantisi = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true, collation: "Turkish_CI_AS"),
                    IcerikBaglantisi = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true, collation: "Turkish_CI_AS"),
                    IcerikBelgeId = table.Column<int>(type: "int", nullable: true),
                    Gorus = table.Column<byte>(type: "tinyint", nullable: true),
                    Gerekce = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true, collation: "Turkish_CI_AS"),
                    IcerikEsdegerligiDegerlendirildi = table.Column<bool>(type: "bit", nullable: false),
                    GorusGirenKullaniciId = table.Column<string>(type: "nvarchar(450)", nullable: true, collation: "Turkish_CI_AS"),
                    GorusZamani = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YazOkuluDersKartlari", x => x.Id);
                    table.CheckConstraint("CK_YazOkuluDersKartlari_DersDurumu", "[DersDurumu] IN (1, 2, 3)");
                    table.CheckConstraint("CK_YazOkuluDersKartlari_Gerekce", "[Gorus] IS NULL OR [Gorus] <> 2 OR ([Gerekce] IS NOT NULL AND LEN([Gerekce]) > 0)");
                    table.CheckConstraint("CK_YazOkuluDersKartlari_Gorus", "([Gorus] IS NULL AND [GorusGirenKullaniciId] IS NULL AND [GorusZamani] IS NULL) OR ([Gorus] IS NOT NULL AND [Gorus] IN (1, 2) AND [GorusGirenKullaniciId] IS NOT NULL AND [GorusZamani] IS NOT NULL)");
                    table.CheckConstraint("CK_YazOkuluDersKartlari_KarsiPuan", "([KarsiPuanKaynagi] = 1 AND [KarsiTabanPuani] IS NULL AND [KarsiPuanKaynakYili] IS NULL) OR ([KarsiPuanKaynagi] IN (2, 3) AND [KarsiTabanPuani] IS NOT NULL AND [KarsiTabanPuani] > 0 AND [KarsiPuanKaynakYili] IS NOT NULL)");
                    table.CheckConstraint("CK_YazOkuluDersKartlari_Krediler", "[DersKredisi] >= 0 AND [DersAktsi] >= 0 AND [YerelKredi] >= 0 AND ([KarsiAkts] IS NULL OR [KarsiAkts] >= 0)");
                    table.CheckConstraint("CK_YazOkuluDersKartlari_MevcutNot", "[MevcutNot] IS NULL OR ([MevcutNot] IN (1, 2, 3, 4, 5, 6, 7, 8, 9) AND [DersDurumu] <> 3)");
                    table.CheckConstraint("CK_YazOkuluDersKartlari_OgrenciBeyani", "([OgrenciBeyani] = 1 AND [OsymProgramPuaniId] IS NULL AND [KarsiTabanPuani] IS NULL) OR ([OgrenciBeyani] = 0 AND [OsymProgramPuaniId] IS NOT NULL)");
                    table.CheckConstraint("CK_YazOkuluDersKartlari_Sira", "[Sira] >= 1");
                    table.CheckConstraint("CK_YazOkuluDersKartlari_Tarihler", "[YazOkuluBitis] >= [YazOkuluBaslangic]");
                    table.ForeignKey(
                        name: "FK_YazOkuluDersKartlari_AspNetUsers_GorusGirenKullaniciId",
                        column: x => x.GorusGirenKullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YazOkuluDersKartlari_Dersler_DersId",
                        column: x => x.DersId,
                        principalTable: "Dersler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YazOkuluDersKartlari_OgretimDilleri_DersOgretimDiliId",
                        column: x => x.DersOgretimDiliId,
                        principalTable: "OgretimDilleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YazOkuluDersKartlari_OgretimDilleri_KarsiOgretimDiliId",
                        column: x => x.KarsiOgretimDiliId,
                        principalTable: "OgretimDilleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YazOkuluDersKartlari_OsymProgramPuanlari_OsymProgramPuaniId",
                        column: x => x.OsymProgramPuaniId,
                        principalTable: "OsymProgramPuanlari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YazOkuluDersKartlari_YazOkuluBasvurulari_BasvuruId",
                        column: x => x.BasvuruId,
                        principalTable: "YazOkuluBasvurulari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_YazOkuluDersKartlari_YazOkuluBelgeleri_IcerikBelgeId",
                        column: x => x.IcerikBelgeId,
                        principalTable: "YazOkuluBelgeleri",
                        principalColumn: "Id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35)");

            migrationBuilder.CreateIndex(
                name: "IX_OsymProgramPuanlari_TabloId_ProgramKodu",
                table: "OsymProgramPuanlari",
                columns: new[] { "TabloId", "ProgramKodu" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OsymTabanPuanTablolari_YukleyenKullaniciId",
                table: "OsymTabanPuanTablolari",
                column: "YukleyenKullaniciId");

            migrationBuilder.CreateIndex(
                name: "UX_OsymTabanPuanTablolari_TekEtkin",
                table: "OsymTabanPuanTablolari",
                columns: new[] { "Yil", "Sinav" },
                unique: true,
                filter: "[Etkin] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluBasvurulari_BasvuruNo",
                table: "YazOkuluBasvurulari",
                column: "BasvuruNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluBasvurulari_KendiPuanTabloId",
                table: "YazOkuluBasvurulari",
                column: "KendiPuanTabloId");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluBasvurulari_MufredatId",
                table: "YazOkuluBasvurulari",
                column: "MufredatId");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluBasvurulari_OgrenciKullaniciId_YazOkuluDonemiId",
                table: "YazOkuluBasvurulari",
                columns: new[] { "OgrenciKullaniciId", "YazOkuluDonemiId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluBasvurulari_SonIslemYapanKullaniciId",
                table: "YazOkuluBasvurulari",
                column: "SonIslemYapanKullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluBasvurulari_YazOkuluDonemiId",
                table: "YazOkuluBasvurulari",
                column: "YazOkuluDonemiId");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluBelgeleri_BasvuruId",
                table: "YazOkuluBelgeleri",
                column: "BasvuruId");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluBelgeleri_DepoAdi",
                table: "YazOkuluBelgeleri",
                column: "DepoAdi",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluDersKartlari_BasvuruId_DersId",
                table: "YazOkuluDersKartlari",
                columns: new[] { "BasvuruId", "DersId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluDersKartlari_BasvuruId_Sira",
                table: "YazOkuluDersKartlari",
                columns: new[] { "BasvuruId", "Sira" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluDersKartlari_DersId",
                table: "YazOkuluDersKartlari",
                column: "DersId");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluDersKartlari_DersOgretimDiliId",
                table: "YazOkuluDersKartlari",
                column: "DersOgretimDiliId");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluDersKartlari_GorusGirenKullaniciId",
                table: "YazOkuluDersKartlari",
                column: "GorusGirenKullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluDersKartlari_IcerikBelgeId",
                table: "YazOkuluDersKartlari",
                column: "IcerikBelgeId");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluDersKartlari_KarsiOgretimDiliId",
                table: "YazOkuluDersKartlari",
                column: "KarsiOgretimDiliId");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluDersKartlari_OsymProgramPuaniId",
                table: "YazOkuluDersKartlari",
                column: "OsymProgramPuaniId");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluDonemleri_YayinlayanKullaniciId",
                table: "YazOkuluDonemleri",
                column: "YayinlayanKullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_YazOkuluDonemleri_Yil",
                table: "YazOkuluDonemleri",
                column: "Yil",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_YazOkuluDonemleri_TekAcik",
                table: "YazOkuluDonemleri",
                column: "Acik",
                unique: true,
                filter: "[Acik] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Yaz okulu denetim kayıtları (Tur = 26–35) silinemez; kayıt varsa tablolar düşürülmeden geri alma durdurulur.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [IslemKayitlari] WHERE [Tur] > 25)
                    THROW 51010, N'Yaz okulu denetim kayıtları korunmalıdır. Şema geri alınamaz.', 1;
                """);

            migrationBuilder.DropTable(
                name: "YazOkuluDersKartlari");

            migrationBuilder.DropTable(
                name: "YazOkuluNoSayaclari");

            migrationBuilder.DropTable(
                name: "OsymProgramPuanlari");

            migrationBuilder.DropTable(
                name: "YazOkuluBelgeleri");

            migrationBuilder.DropTable(
                name: "YazOkuluBasvurulari");

            migrationBuilder.DropTable(
                name: "OsymTabanPuanTablolari");

            migrationBuilder.DropTable(
                name: "YazOkuluDonemleri");

            migrationBuilder.DropCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari");

            migrationBuilder.AddCheckConstraint(
                name: "CK_IslemKayitlari_Tur",
                table: "IslemKayitlari",
                sql: "[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25)");
        }
    }
}
