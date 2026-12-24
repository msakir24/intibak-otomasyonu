using Intibak.Web.Domain;
using Microsoft.AspNetCore.Identity;

namespace Intibak.Web.Services.Yetkilendirme;

/// <summary>
/// Temiz kurulumda ilk sistem yöneticisi hesabını oluşturur. Yalnızca <c>ilk-sistem-yoneticisi</c> komutundan çağrılır;
/// web uç noktası yoktur. Sistemde bir tane bile sistem yöneticisi varsa hiçbir şey yapmaz. Kontrol ve oluşturma tek
/// <see cref="IHesapIslemi"/> işleminde (üretimde Serializable) yapılır; böylece iki komut aynı anda çalışsa da en fazla biri
/// başarılı olur. Yalnızca <see cref="Roller.SistemYoneticisi"/> rolü verilir. Parola Identity kurallarından geçer ve özet
/// olarak saklanır; hiçbir iletiye, günlüğe veya denetim kaydına yazılmaz. Mevcut bir hesap yükseltilmez: aynı numarayla
/// hesap varsa işlem reddedilir.
/// </summary>
public sealed class IlkSistemYoneticisiServisi(UserManager<Kullanici> kullanicilar, IHesapIslemi islem, IDenetimKaydi denetim,
    ILogger<IlkSistemYoneticisiServisi> gunluk)
{
    /// <summary>Hızlı ön kontrol (parola istemeden önce). Bağlayıcı kontrol <see cref="OlusturAsync"/> içindeki işlemdedir.</summary>
    public async Task<bool> YoneticiVarMiAsync() =>
        (await kullanicilar.GetUsersInRoleAsync(IlkSistemYoneticisiKurallari.VerilenRol)).Count > 0;

    public async Task<HesapSonucu> OlusturAsync(string kullaniciAdi, string adSoyad, string parola, DenetimAktoru? aktor = null)
    {
        var hatalar = IlkSistemYoneticisiKurallari.GirdiHatalari(kullaniciAdi, adSoyad).ToList();
        if (IlkSistemYoneticisiKurallari.ParolaHatasi(parola) is { } parolaHatasi) hatalar.Add(parolaHatasi);
        if (hatalar.Count > 0) return new HesapSonucu(false, hatalar);

        var iletiler = new List<string>();
        var yoneticiVar = false;
        var basarili = await islem.CalistirAsync(async () =>
        {
            // Kontrol, oluşturma ile aynı işlemin içindedir (yarış önlenir).
            if ((await kullanicilar.GetUsersInRoleAsync(IlkSistemYoneticisiKurallari.VerilenRol)).Count > 0)
            {
                yoneticiVar = true;
                return false;
            }
            if (await kullanicilar.FindByNameAsync(kullaniciAdi) is not null)
            {
                iletiler.Add($"{kullaniciAdi} numarasıyla bir hesap zaten var; mevcut hesap bu komutla yükseltilmez. Başka bir numara kullanın.");
                return false;
            }

            var kullanici = new Kullanici { UserName = kullaniciAdi, AdSoyad = adSoyad.Trim() };
            if (!Topla(await kullanicilar.CreateAsync(kullanici, parola), iletiler)
                || !Topla(await kullanicilar.AddToRoleAsync(kullanici, IlkSistemYoneticisiKurallari.VerilenRol), iletiler)) return false;

            // Parola ayrıntıya girmez.
            await denetim.YazAsync(IslemTuru.PersonelHesabiOlusturuldu, aktor ?? DenetimAktoru.Konsol(),
                new { hedefId = kullanici.Id, rol = IlkSistemYoneticisiKurallari.VerilenRol, kaynak = IlkSistemYoneticisiKurallari.Kaynak });
            return true;
        });

        if (yoneticiVar)
        {
            gunluk.LogWarning("İlk sistem yöneticisi komutu reddedildi: sistemde zaten sistem yöneticisi var.");
            return new HesapSonucu(false, [IlkSistemYoneticisiKurallari.YoneticiVarIletisi]);
        }
        if (!basarili) return new HesapSonucu(false, iletiler);

        gunluk.LogInformation("İlk sistem yöneticisi hesabı oluşturuldu: {KullaniciAdi}.", kullaniciAdi);
        return new HesapSonucu(true, [$"İlk sistem yöneticisi hesabı oluşturuldu: {kullaniciAdi}."]);
    }

    // Identity'nin hata açıklamaları parolayı içermez (yalnızca kuralı söyler).
    private static bool Topla(IdentityResult sonuc, List<string> iletiler)
    {
        iletiler.AddRange(sonuc.Errors.Select(e => e.Description));
        return sonuc.Succeeded;
    }
}
