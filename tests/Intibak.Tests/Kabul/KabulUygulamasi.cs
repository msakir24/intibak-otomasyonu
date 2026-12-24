using System.Net;
using System.Text.RegularExpressions;
using Intibak.Tests.Panel;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Kabul;

/// <summary>
/// Yönerge Md. 33 kabul testleri için ortak, SQL Server'sız uygulama: gerçek Identity, çerez, politikalar ve
/// controller'lar; kullanıcı deposu ve panel verisi bellekte. Saat sabittir (20.12.2026, Türkiye saatiyle öğleden önce):
/// güncel dönem 2026–2027 Güz, arşiv dönemi 2025–2026 Bahar. Böylece "güncel/arşiv" ayrımı testin çalıştığı güne bağlı olmaz.
/// Veriler sentetiktir; hiçbir gerçek kişiye ait değildir.
/// </summary>
public sealed class KabulUygulamasi : IDisposable
{
    public static readonly DateTimeOffset SabitAn = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Arşiv dönemine (Bahar2025) eklenen, gönderilmiş sentetik başvuru.</summary>
    public const int ArsivBasvuruId = 3;
    public const int ArsivBelgeId = 13;
    public const string ArsivBasvuruNo = "M-2025-90003";

    private readonly BellekKimlikUygulamasi _kok = new();

    public WebApplicationFactory<Program> Uygulama { get; }
    public BellekPanelVerisi Panel => _kok.Panel;
    public BellekKimlikDeposu Depo => _kok.Depo;

    public KabulUygulamasi()
    {
        var ogrenci = new Kullanici { Id = "ogr-arsiv", UserName = "100000203", AdSoyad = "Arşiv Öğrencisi" };
        var arsiv = new MuafiyetBasvurusu
        {
            Id = ArsivBasvuruId, BasvuruNo = ArsivBasvuruNo, OgrenciKullaniciId = ogrenci.Id, Ogrenci = ogrenci,
            Durum = BasvuruDurumu.Yeni, DonemId = BellekPanelVerisi.Bahar2025.Id, Donem = BellekPanelVerisi.Bahar2025,
            GeldigiUniversite = "Sentetik Üniversite", GeldigiFakulteProgram = "Sentetik Program",
            KayitSekli = GirisTuru.Yks, OgretimTuru = OgretimTuru.Normal, TalepTuru = MuafiyetTalebiTuru.TumUygunDersler,
            GonderilmeZamani = new DateTime(2026, 3, 2, 12, 0, 0, DateTimeKind.Utc),
        };
        arsiv.Belgeler.Add(new Belge
        {
            Id = ArsivBelgeId, BasvuruId = ArsivBasvuruId, Basvuru = arsiv, Tur = BelgeTuru.Transkript,
            OrijinalAd = "arsiv-transkript.pdf", DepoAdi = "yok", Sha256 = "yok",
        });
        _kok.Panel.Basvurular.Add(arsiv);

        // Değerlendirme formları yalnızca müfredat bağlı başvuruda çizilir; arşivde kapatıldığı görülebilsin diye
        // iki başvuruya da sentetik bir müfredat bağlanır.
        foreach (var b in _kok.Panel.Basvurular.Where(b => b.Durum == BasvuruDurumu.Yeni))
        {
            b.MufredatId = 1;
            b.Mufredat = new Intibak.Web.Domain.Mufredat { Id = 1, Ad = "Sentetik Müfredat", ProgramAkts = 240m };
        }

        Uygulama = _kok.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            services.AddSingleton<TimeProvider>(new SabitSaat(SabitAn))));
    }

    public HttpClient CerezliIstemci() => Uygulama.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://localhost"),
    });

    /// <summary>Hesabı (yoksa) açar, gerçek giriş formuyla oturum açmış istemci döner.</summary>
    public async Task<HttpClient> OturumAcAsync(string no, string rol)
    {
        if (!Depo.Var(no))
        {
            using var kapsam = Uygulama.Services.CreateScope();
            var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
            var kullanici = new Kullanici { UserName = no, AdSoyad = $"Test {no}" };
            Assert.True((await kullanicilar.CreateAsync(kullanici, BellekKimlikUygulamasi.TestParolasi)).Succeeded);
            Assert.True((await kullanicilar.AddToRoleAsync(kullanici, rol)).Succeeded);
        }

        var istemci = CerezliIstemci();
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, no)).StatusCode);
        return istemci;
    }

    public static string Belirtec(string html) => WebUtility.HtmlDecode(
        Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value);

    public void Dispose()
    {
        Uygulama.Dispose();
        _kok.Dispose();
    }

    private sealed class SabitSaat(DateTimeOffset an) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => an;
    }
}
