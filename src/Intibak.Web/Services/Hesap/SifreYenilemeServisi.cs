using System.Net.Mail;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.Hesap;

public sealed record SifreYenilemeSonucu(bool Basarili, IReadOnlyList<string> Hatalar);

public sealed class SifreYenilemeServisi(IntibakDbContext db, UserManager<Kullanici> kullanicilar,
    IHesapPostasi posta, IDenetimKaydi denetim, IConfiguration ayarlar, IWebHostEnvironment ortam,
    ILogger<SifreYenilemeServisi> gunluk)
{
    public const string HizPolitikasi = "SifreYenileme";
    private const string Gecersiz = "Bağlantı geçersiz, süresi dolmuş veya kullanılmış. Yeni bağlantı isteyin.";
    private readonly Uri? _kok = HesapBaglantisi.Kok(ayarlar["Hesap:GenelAdres"], ortam);

    public bool Kullanilabilir => posta.Hazir && _kok is not null;

    public async Task BaglantiGonderAsync(string? eposta)
    {
        var adres = OgrenciListesiCsv.EpostaNormalestir(eposta);
        if (!Kullanilabilir || adres is null) return;

        var normal = kullanicilar.NormalizeEmail(adres);
        var adaylar = await db.Users.Where(u => u.NormalizedEmail == normal).Take(2).ToListAsync();
        if (adaylar is not [var kullanici] || !kullanici.EmailConfirmed || kullanici.Email is null
            || await RolAsync(kullanici) is null) return;

        var kod = await kullanicilar.GeneratePasswordResetTokenAsync(kullanici);
        var baglanti = HesapBaglantisi.Olustur(_kok!, "Hesap/SifreYenile",
            new() { ["id"] = kullanici.Id, ["kod"] = kod });
        try { await posta.GonderAsync(kullanici.Email, baglanti, HesapPostaTuru.ParolaYenileme); }
        catch (Exception hata) when (hata is SmtpException or OperationCanceledException)
        {
            gunluk.LogWarning("Parola yenileme e-postası gönderilemedi.");
        }
    }

    public async Task<bool> BaglantiGecerliMiAsync(string? id, string? kod)
    {
        if (await HesabiBulAsync(id, kod) is not { } hesap) return false;
        return await kullanicilar.VerifyUserTokenAsync(hesap.Kullanici,
            kullanicilar.Options.Tokens.PasswordResetTokenProvider, UserManager<Kullanici>.ResetPasswordTokenPurpose, kod!);
    }

    public async Task<SifreYenilemeSonucu> TamamlaAsync(string? id, string? kod, string parola)
    {
        await using var islem = await db.Database.BeginTransactionAsync();
        if (await HesabiBulAsync(id, kod) is not { } hesap) return new(false, [Gecersiz]);

        // Identity token'ı doğrular ve güvenlik damgasını değiştirir. Aynı token sonraki istekte geçersizdir.
        var sonuc = await kullanicilar.ResetPasswordAsync(hesap.Kullanici, kod!, parola);
        if (!sonuc.Succeeded)
        {
            if (sonuc.Errors.All(h => h.Code.StartsWith("Password", StringComparison.Ordinal)))
                return new(false, ["Parolanız en az 10 karakter olmalı ve büyük harf, küçük harf, rakam ve özel karakter içermelidir."]);
            return new(false, [Gecersiz]);
        }

        // Yeni parola eski başarısız denemelerin sayacını taşımamalı: aksi hâlde hesap sahibi yeni parolayla girerken
        // tek bir yanlış denemede kilitlenebilir. Kilit süresi (LockoutEnd) bilerek değiştirilmez; yalnızca sayaç sıfırlanır.
        // Başarısız olursa işlem tamamlanmadan çıkılır ve parola değişikliği de geri alınır.
        if (!(await kullanicilar.ResetAccessFailedCountAsync(hesap.Kullanici)).Succeeded)
            return new(false, [Gecersiz]);

        await denetim.YazAsync(IslemTuru.ParolaYenilendi,
            new DenetimAktoru(hesap.Kullanici.Id, hesap.Kullanici.UserName ?? "", hesap.Rol), new { });
        await islem.CommitAsync();
        return new(true, []);
    }

    private async Task<(Kullanici Kullanici, string Rol)?> HesabiBulAsync(string? id, string? kod)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 450 || string.IsNullOrWhiteSpace(kod) || kod.Length > 4096)
            return null;
        var kullanici = await kullanicilar.FindByIdAsync(id);
        if (kullanici is null || !kullanici.EmailConfirmed || kullanici.Email is null
            || await RolAsync(kullanici) is not { } rol) return null;
        return (kullanici, rol);
    }

    private async Task<string?> RolAsync(Kullanici kullanici)
    {
        var roller = await kullanicilar.GetRolesAsync(kullanici);
        return GirisYonlendirmesi.Alan(roller) == KullaniciAlani.Yok ? null : string.Join(",", roller);
    }
}
