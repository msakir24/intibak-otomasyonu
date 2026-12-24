using System.Data;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.Yetkilendirme;

/// <summary>Hesap değişikliklerini tek bir veritabanı işleminde çalıştırır; iş <c>false</c> dönerse hepsi geri alınır.</summary>
public interface IHesapIslemi
{
    Task<bool> CalistirAsync(Func<Task<bool>> islem);
}

/// <summary>
/// Serializable işlem: başkan rolündeki kişiler okunup değiştirilirken başka bir komut aynı anda ikinci bir başkan
/// ekleyemez (biri bekler ya da hata alıp geri alınır). Identity aynı DbContext'i kullandığından onun yazdıkları da
/// bu işlemin içindedir.
/// </summary>
public sealed class EfHesapIslemi(IntibakDbContext db) : IHesapIslemi
{
    public async Task<bool> CalistirAsync(Func<Task<bool>> islem)
    {
        await using var veritabaniIslemi = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await islem())
        {
            await veritabaniIslemi.RollbackAsync();
            return false;
        }
        await veritabaniIslemi.CommitAsync();
        return true;
    }
}

public sealed record HesapSonucu(bool Basarili, IReadOnlyList<string> Iletiler);

/// <summary>Yönetim ekranındaki bir personel hesabı satırı. Parola özeti ve güvenlik damgası taşınmaz.</summary>
public sealed record PersonelHesapSatiri(string Id, string KullaniciAdi, string AdSoyad, IReadOnlyList<string> Roller,
    DateTimeOffset? KilitBitisi, bool Kilitli)
{
    /// <summary>Ekrandan rolü değiştirilebilir mi: yalnızca tek personel rolü olan hesaplar (öğrenci ve sistem yöneticisi değil).</summary>
    public bool RoluDegistirilebilir => PersonelHesapKurallari.PersonelHesabiMi(Roller.ToList());

    /// <summary>Yönetici tarafından süresiz kapatılmış (geçici, yanlış parola kilidi değil) ve kilidi hâlâ süren hesap.</summary>
    public bool Kapali => Kilitli && PersonelHesapKurallari.KapaliMi(KilitBitisi);
}

/// <summary>
/// Personel hesabı oluşturma ve rol değiştirme (B6.2). İki yoldan çağrılır: <c>personel-hesap</c> yönetim komutu ve
/// yalnızca sistem yöneticisinin açabildiği yönetim ekranı (<c>Areas/Yonetim</c>); herkese açık uç nokta yoktur. Parola
/// Identity'nin parola kurallarından geçer ve özet olarak saklanır; hiçbir iletiye, denetim kaydına veya günlüğe
/// yazılmaz. Komisyonun tek başkanı olur (Md. 24): yeni başkan atandığında önceki başkan komisyon üyesi olur. Rol
/// değişen hesabın güvenlik damgası yenilenir; açık oturumu en geç damga kontrol aralığında yeni rolü alır.
/// İşlem yapanı denetim kaydına yazmak için <see cref="DenetimAktoru"/> verilir; verilmezse konsol aktörü kullanılır.
/// Hesap kapatma: süresiz kilit (<c>LockoutEnd = MaxValue</c>) ve güvenlik damgası yenilenir; kapalı hesap doğru parolayla
/// bile giriş yapamaz, parola yenileme kilidi kaldırmaz. Açma kilidi ve hatalı deneme sayacını sıfırlar. Kapatma ve açma
/// yalnızca personel hesaplarında ve yöneticinin kendi hesabı dışında çalışır; her ikisi de denetim kaydı bırakır.
/// </summary>
public sealed class PersonelHesapServisi(UserManager<Kullanici> kullanicilar, IHesapIslemi islem,
    ILogger<PersonelHesapServisi> gunluk, IDenetimKaydi denetim, TimeProvider zaman)
{
    private static readonly string[] ListelenenRoller =
        [Roller.SistemYoneticisi, Roller.BolumBaskani, Roller.KomisyonBaskani, Roller.KomisyonUyesi];

    /// <summary>
    /// Personel ve sistem yöneticisi hesapları (öğrenci hesapları listelenmez). Hesap sırası: önce rol sırasına göre, sonra
    /// personel numarasına göre. <paramref name="simdi"/> kilidin hâlâ sürüp sürmediğini belirler.
    /// </summary>
    public async Task<IReadOnlyList<PersonelHesapSatiri>> ListeleAsync(DateTimeOffset simdi)
    {
        var hesaplar = new Dictionary<string, (Kullanici Kullanici, List<string> Roller)>();
        foreach (var rol in ListelenenRoller)
        {
            foreach (var kullanici in await kullanicilar.GetUsersInRoleAsync(rol))
            {
                if (!hesaplar.TryGetValue(kullanici.Id, out var kayit)) hesaplar[kullanici.Id] = kayit = (kullanici, []);
                kayit.Roller.Add(rol);
            }
        }

        return hesaplar.Values
            .OrderBy(h => Array.IndexOf(ListelenenRoller, h.Roller[0]))
            .ThenBy(h => h.Kullanici.UserName, StringComparer.Ordinal)
            .Select(h => new PersonelHesapSatiri(h.Kullanici.Id, h.Kullanici.UserName ?? "", h.Kullanici.AdSoyad, h.Roller,
                h.Kullanici.LockoutEnd, h.Kullanici.LockoutEnd is { } bitis && bitis > simdi))
            .ToList();
    }

    public async Task<HesapSonucu> EkleAsync(string kullaniciAdi, string adSoyad, string rol, string parola, DenetimAktoru? aktor = null)
    {
        var hatalar = PersonelHesapKurallari.EklemeHatalari(kullaniciAdi, adSoyad, rol);
        if (hatalar.Count > 0) return new HesapSonucu(false, hatalar);
        if (string.IsNullOrEmpty(parola)) return new HesapSonucu(false, ["Parola boş olamaz."]);

        if (await kullanicilar.FindByNameAsync(kullaniciAdi) is not null)
        {
            return new HesapSonucu(false, [$"{kullaniciAdi} numarasıyla bir hesap zaten var. Rol değiştirmek için 'rol' komutunu kullanın."]);
        }

        var iletiler = new List<string>();
        var basarili = await islem.CalistirAsync(async () =>
        {
            var kullanici = new Kullanici { UserName = kullaniciAdi, AdSoyad = adSoyad.Trim() };
            if (!Topla(await kullanicilar.CreateAsync(kullanici, parola), iletiler)
                || !Topla(await kullanicilar.AddToRoleAsync(kullanici, rol), iletiler)
                || !await OncekiBaskaniUyeYapAsync(kullanici, rol, iletiler, aktor)) return false;

            await denetim.YazAsync(IslemTuru.PersonelHesabiOlusturuldu, aktor ?? DenetimAktoru.Konsol(),
                new { hedefId = kullanici.Id, rol });
            return true;
        });

        if (!basarili) return new HesapSonucu(false, iletiler);
        gunluk.LogInformation("Personel hesabı oluşturuldu: {KullaniciAdi} ({Rol}).", kullaniciAdi, rol);
        iletiler.Insert(0, $"Hesap oluşturuldu: {kullaniciAdi} ({rol}).");
        return new HesapSonucu(true, iletiler);
    }

    public async Task<HesapSonucu> RolDegistirAsync(string kullaniciAdi, string rol, DenetimAktoru? aktor = null)
    {
        if (!PersonelHesapKurallari.AtanabilirMi(rol)) return new HesapSonucu(false, [PersonelHesapKurallari.RolHatasi(rol)]);

        // Hesabın var olmadığı ile personel hesabı olmadığı ayrı söylenmez.
        var kullanici = await kullanicilar.FindByNameAsync(kullaniciAdi);
        if (kullanici is not null && PersonelHesapKurallari.DegisiklikEngeli(aktor?.Id, kullanici.Id) is { } engel)
        {
            return new HesapSonucu(false, [engel]);
        }
        IList<string> mevcut = kullanici is null ? [] : await kullanicilar.GetRolesAsync(kullanici);
        if (kullanici is null || !PersonelHesapKurallari.PersonelHesabiMi(mevcut.ToList()))
        {
            return new HesapSonucu(false, [$"{kullaniciAdi} numarasıyla bir personel hesabı yok. Bu komut öğrenci ve sistem yöneticisi hesaplarını değiştirmez."]);
        }
        if (mevcut.Contains(rol)) return new HesapSonucu(true, [$"{kullaniciAdi} zaten {rol}; değişiklik yapılmadı."]);
        if (PersonelHesapKurallari.BaskanlikEngeli(rol, kullanici.LockoutEnd) is { } baskanlikEngeli)
        {
            return new HesapSonucu(false, [baskanlikEngeli]);
        }

        var iletiler = new List<string>();
        var basarili = await islem.CalistirAsync(async () =>
        {
            if (!Topla(await kullanicilar.RemoveFromRolesAsync(kullanici, mevcut), iletiler)
                || !Topla(await kullanicilar.AddToRoleAsync(kullanici, rol), iletiler)
                || !Topla(await kullanicilar.UpdateSecurityStampAsync(kullanici), iletiler)
                || !await OncekiBaskaniUyeYapAsync(kullanici, rol, iletiler, aktor)) return false;

            await denetim.YazAsync(IslemTuru.PersonelRoluDegistirildi, aktor ?? DenetimAktoru.Konsol(),
                new { hedefId = kullanici.Id, eskiRoller = mevcut, yeniRol = rol });
            return true;
        });

        if (!basarili) return new HesapSonucu(false, iletiler);
        gunluk.LogInformation("Personel rolü değiştirildi: {KullaniciAdi} {Eski} → {Yeni}.", kullaniciAdi, string.Join(",", mevcut), rol);
        iletiler.Insert(0, $"Rol değiştirildi: {kullaniciAdi} ({string.Join(", ", mevcut)} → {rol}).");
        return new HesapSonucu(true, iletiler);
    }

    /// <summary>Personel hesabını süresiz kapatır: giriş kapanır, açık oturumlar güvenlik damgası kontrolünde düşer.</summary>
    public Task<HesapSonucu> KapatAsync(string kullaniciAdi, DenetimAktoru? aktor = null) => KapatAcAsync(kullaniciAdi, kapatma: true, aktor);

    /// <summary>Kapalı veya geçici kilitli personel hesabını açar: kilit ve hatalı deneme sayacı sıfırlanır.</summary>
    public Task<HesapSonucu> AcAsync(string kullaniciAdi, DenetimAktoru? aktor = null) => KapatAcAsync(kullaniciAdi, kapatma: false, aktor);

    private async Task<HesapSonucu> KapatAcAsync(string kullaniciAdi, bool kapatma, DenetimAktoru? aktor)
    {
        // Hesabın var olmadığı ile personel hesabı olmadığı ayrı söylenmez.
        var kullanici = string.IsNullOrWhiteSpace(kullaniciAdi) ? null : await kullanicilar.FindByNameAsync(kullaniciAdi.Trim());
        if (kullanici is not null && PersonelHesapKurallari.KapatmaAcmaEngeli(aktor?.Id, kullanici.Id, kapatma) is { } engel)
        {
            return new HesapSonucu(false, [engel]);
        }
        IList<string> mevcut = kullanici is null ? [] : await kullanicilar.GetRolesAsync(kullanici);
        if (kullanici is null || !PersonelHesapKurallari.PersonelHesabiMi(mevcut.ToList()))
        {
            return new HesapSonucu(false, [$"{kullaniciAdi} numarasıyla bir personel hesabı yok. Bu işlem öğrenci ve sistem yöneticisi hesaplarını değiştirmez."]);
        }

        var simdi = zaman.GetUtcNow();
        var kapali = PersonelHesapKurallari.KapaliMi(kullanici.LockoutEnd);
        var geciciKilitli = !kapali && kullanici.LockoutEnd is { } bitis && bitis > simdi;
        if (kapatma && kapali) return new HesapSonucu(false, [$"{kullanici.UserName} numaralı hesap zaten kapalı; değişiklik yapılmadı."]);
        if (!kapatma && !kapali && !geciciKilitli) return new HesapSonucu(false, [$"{kullanici.UserName} numaralı hesap zaten açık; değişiklik yapılmadı."]);

        var oncekiDurum = kapali ? "kapali" : geciciKilitli ? "geciciKilit" : "acik";
        var iletiler = new List<string>();
        var basarili = await islem.CalistirAsync(async () =>
        {
            if (kapatma)
            {
                // Kilit yalnızca LockoutEnabled iken uygulanır; damga yenilenince açık oturumlar bir sonraki kontrolde düşer.
                if (!Topla(await kullanicilar.SetLockoutEnabledAsync(kullanici, true), iletiler)
                    || !Topla(await kullanicilar.SetLockoutEndDateAsync(kullanici, DateTimeOffset.MaxValue), iletiler)
                    || !Topla(await kullanicilar.UpdateSecurityStampAsync(kullanici), iletiler)) return false;
            }
            else if (!Topla(await kullanicilar.SetLockoutEndDateAsync(kullanici, null), iletiler)
                     || !Topla(await kullanicilar.ResetAccessFailedCountAsync(kullanici), iletiler))
            {
                return false;
            }

            await denetim.YazAsync(kapatma ? IslemTuru.PersonelHesabiKapatildi : IslemTuru.PersonelHesabiAcildi,
                aktor ?? DenetimAktoru.Konsol(), new { hedefId = kullanici.Id, oncekiDurum });
            return true;
        });

        if (!basarili) return new HesapSonucu(false, iletiler);
        gunluk.LogInformation("Personel hesabı {Islem}: {KullaniciAdi}.", kapatma ? "kapatıldı" : "açıldı", kullanici.UserName);
        return new HesapSonucu(true, [kapatma
            ? $"Hesap kapatıldı: {kullanici.UserName}. Açık oturumları en geç 5 dakika içinde düşer."
            : $"Hesap açıldı: {kullanici.UserName}."]);
    }

    // Md. 24: tek başkan. Yeni başkan dışındaki başkanlar komisyon üyesi olur.
    private async Task<bool> OncekiBaskaniUyeYapAsync(Kullanici yeniBaskan, string rol, List<string> iletiler, DenetimAktoru? aktor)
    {
        if (rol != Roller.KomisyonBaskani) return true;

        foreach (var onceki in (await kullanicilar.GetUsersInRoleAsync(Roller.KomisyonBaskani)).Where(k => k.Id != yeniBaskan.Id))
        {
            if (!Topla(await kullanicilar.RemoveFromRoleAsync(onceki, Roller.KomisyonBaskani), iletiler)
                || !Topla(await kullanicilar.AddToRoleAsync(onceki, Roller.KomisyonUyesi), iletiler)
                || !Topla(await kullanicilar.UpdateSecurityStampAsync(onceki), iletiler))
            {
                return false;
            }
            await denetim.YazAsync(IslemTuru.PersonelRoluDegistirildi, aktor ?? DenetimAktoru.Konsol(),
                new { hedefId = onceki.Id, eskiRoller = new[] { Roller.KomisyonBaskani }, yeniRol = Roller.KomisyonUyesi });
            gunluk.LogInformation("Önceki komisyon başkanı üye yapıldı: {KullaniciAdi}.", onceki.UserName);
            iletiler.Add($"Önceki komisyon başkanı {onceki.UserName} komisyon üyesi yapıldı.");
        }
        return true;
    }

    // Identity'nin hata açıklamaları parolayı içermez (yalnızca kuralı söyler).
    private static bool Topla(IdentityResult sonuc, List<string> iletiler)
    {
        iletiler.AddRange(sonuc.Errors.Select(e => e.Description));
        return sonuc.Succeeded;
    }
}
