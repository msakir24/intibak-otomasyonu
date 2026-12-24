using System.Data;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.Json;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.Hesap;

public sealed record OgrenciKayitSonucu(bool Basarili, IReadOnlyList<string> Hatalar);

public sealed class OgrenciKayitServisi(
    IntibakDbContext db, OgrenciListesiServisi liste, UserManager<Kullanici> kullanicilar,
    IDataProtectionProvider koruma, IHesapPostasi posta, IDenetimKaydi denetim,
    IConfiguration ayarlar, IWebHostEnvironment ortam, ILogger<OgrenciKayitServisi> gunluk)
{
    public const string HizPolitikasi = "OgrenciKaydi";
    private const string Gecersiz = "Doğrulama bağlantısı geçersiz, süresi dolmuş veya kullanılmış. Yeni bağlantı isteyin.";

    private readonly ITimeLimitedDataProtector _kodKoruyucu =
        koruma.CreateProtector("Intibak.OgrenciKaydi.v1").ToTimeLimitedDataProtector();

    private readonly Uri? _uygulamaKoku = HesapBaglantisi.Kok(ayarlar["Hesap:GenelAdres"], ortam);
    private sealed record KayitKimligi(string Eposta, string OgrenciNo);

    public bool Kullanilabilir => posta.Hazir && _uygulamaKoku is not null
        && !string.IsNullOrWhiteSpace(ayarlar["Hesap:OgrenciEpostaAlanAdi"]);

    public async Task BaglantiGonderAsync(string? eposta)
    {
        if (!Kullanilabilir || await liste.EpostaIleBulAsync(eposta) is not { } ogrenci
            || await HesapVarMiAsync(ogrenci)) return;

        var kod = _kodKoruyucu.Protect(JsonSerializer.Serialize(new KayitKimligi(ogrenci.Eposta, ogrenci.OgrenciNo)),
            TimeSpan.FromHours(1));
        var baglanti = HesapBaglantisi.Olustur(_uygulamaKoku!, "OgrenciKayit/Dogrula", new() { ["kod"] = kod });
        try { await posta.GonderAsync(ogrenci.Eposta, baglanti, HesapPostaTuru.OgrenciKaydi); }
        catch (Exception hata) when (hata is SmtpException or OperationCanceledException)
        {
            // Adres, gönderim hatasının sunucu metni ve doğrulama belirteci günlüğe yazılmaz.
            gunluk.LogWarning("Öğrenci kayıt doğrulama e-postası gönderilemedi.");
        }
    }

    public async Task<bool> BaglantiGecerliMiAsync(string? kod) => await UygunOgrenciyiBulAsync(kod) is not null;

    public async Task<OgrenciKayitSonucu> TamamlaAsync(string? kod, string parola)
    {
        try
        {
            await using var islem = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (await UygunOgrenciyiBulAsync(kod) is not { } ogrenci) return new(false, [Gecersiz]);

            var kullanici = new Kullanici
            {
                UserName = ogrenci.OgrenciNo,
                AdSoyad = ogrenci.AdSoyad,
                Email = ogrenci.Eposta,
                EmailConfirmed = true,
            };
            var olusturma = await kullanicilar.CreateAsync(kullanici, parola);
            if (!olusturma.Succeeded)
            {
                if (olusturma.Errors.All(h => h.Code.StartsWith("Password", StringComparison.Ordinal)))
                    return new(false, ["Parolanız en az 10 karakter olmalı ve büyük harf, küçük harf, rakam ve özel karakter içermelidir."]);
                return new(false, [Gecersiz]);
            }
            if (!(await kullanicilar.AddToRoleAsync(kullanici, Roller.Ogrenci)).Succeeded)
                return new(false, ["Hesap oluşturulamadı. Lütfen yeniden deneyin."]);

            await denetim.YazAsync(IslemTuru.OgrenciHesabiOlusturuldu,
                new DenetimAktoru(kullanici.Id, ogrenci.OgrenciNo, Roller.Ogrenci), new { epostaDogrulandi = true });
            await islem.CommitAsync();
            return new(true, []);
        }
        catch (DbUpdateException hata) when (hata.InnerException is Microsoft.Data.SqlClient.SqlException
            { Number: 1205 or 2601 or 2627 })
        {
            return new(false, ["Hesap açılamadı. Bağlantıyı yeniden açıp tekrar deneyin."]);
        }
        catch (Microsoft.Data.SqlClient.SqlException hata) when (hata.Number == 1205)
        {
            return new(false, ["Hesap açılamadı. Bağlantıyı yeniden açıp tekrar deneyin."]);
        }
    }

    private async Task<KaydaUygunOgrenci?> UygunOgrenciyiBulAsync(string? kod)
    {
        if (string.IsNullOrWhiteSpace(kod) || kod.Length > 4096) return null;
        KayitKimligi? kimlik;
        try { kimlik = JsonSerializer.Deserialize<KayitKimligi>(_kodKoruyucu.Unprotect(kod)); }
        catch (Exception hata) when (hata is CryptographicException or FormatException or JsonException) { return null; }

        if (kimlik is null || await liste.EpostaIleBulAsync(kimlik.Eposta) is not { } ogrenci
            || ogrenci.OgrenciNo != kimlik.OgrenciNo || await HesapVarMiAsync(ogrenci)) return null;
        return ogrenci;
    }

    private Task<bool> HesapVarMiAsync(KaydaUygunOgrenci ogrenci)
    {
        var ad = kullanicilar.NormalizeName(ogrenci.OgrenciNo);
        var eposta = kullanicilar.NormalizeEmail(ogrenci.Eposta);
        return db.Users.AnyAsync(k => k.NormalizedUserName == ad || k.NormalizedEmail == eposta);
    }

}
