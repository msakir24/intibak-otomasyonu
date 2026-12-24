using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>
/// Hatasız doğrulanmış ve onay bekleyen dosya. Onayda dosya yeniden istenmez; önizlenen içeriğin aynısı kaydedilir.
/// </summary>
public sealed record MufredatOnizlemesi(string Belirtec, string DosyaAdi, string DosyaOzeti, AktarimDosyasi Dosya,
    AktarilacakMufredat Mufredat, IReadOnlyList<AktarimBildirimi> Uyarilar);

/// <summary>Önizleme sonucu: ya genel hata, ya doğrulama hataları (uyarılarla birlikte), ya da onaylanabilir önizleme.</summary>
public sealed record OnizlemeSonucu(string? Hata, IReadOnlyList<AktarimBildirimi> Bildirimler, MufredatOnizlemesi? Onizleme);

public sealed record IceAktarmaSonucu(string? Hata, IReadOnlyList<AktarimBildirimi> Bildirimler, int? MufredatId, string? Ad)
{
    public bool Basarili => MufredatId is not null;
}

/// <summary>
/// Onay bekleyen önizlemeler; sunucu belleğinde, kullanıcı başına en fazla bir tane ve sınırlı süreyle tutulur. Belirteç
/// yalnızca dosyayı yükleyen kullanıcı için geçerlidir ve bir kez kullanılır (çift tıklama iki kayıt oluşturmaz). Uygulama
/// yeniden başlarsa önizleme kaybolur; kullanıcı dosyayı yeniden yükler, veri kaybı olmaz.
/// </summary>
public sealed class MufredatOnizlemeDeposu(TimeProvider zaman)
{
    public static readonly TimeSpan Sure = TimeSpan.FromMinutes(20);

    private sealed record Kayit(MufredatOnizlemesi Onizleme, DateTimeOffset Bitis);

    private readonly ConcurrentDictionary<string, Kayit> _kayitlar = new(StringComparer.Ordinal);

    public void Sakla(string kullaniciId, MufredatOnizlemesi onizleme)
    {
        var simdi = zaman.GetUtcNow();
        foreach (var eski in _kayitlar.Where(k => k.Value.Bitis <= simdi)) _kayitlar.TryRemove(eski);
        _kayitlar[kullaniciId] = new Kayit(onizleme, simdi + Sure);
    }

    public void Sil(string kullaniciId) => _kayitlar.TryRemove(kullaniciId, out _);

    /// <summary>Önizlemeyi tüketmeden döner (ör. onay kutusu işaretlenmemişse sayfa yeniden gösterilir).</summary>
    public MufredatOnizlemesi? Bul(string kullaniciId, string? belirtec) => Gecerli(kullaniciId, belirtec)?.Onizleme;

    public MufredatOnizlemesi? Al(string kullaniciId, string? belirtec) =>
        Gecerli(kullaniciId, belirtec) is { } kayit && _kayitlar.TryRemove(KeyValuePair.Create(kullaniciId, kayit)) ? kayit.Onizleme : null;

    private Kayit? Gecerli(string kullaniciId, string? belirtec) =>
        _kayitlar.TryGetValue(kullaniciId, out var kayit) && kayit.Onizleme.Belirtec == belirtec && kayit.Bitis > zaman.GetUtcNow() ? kayit : null;
}

/// <summary>
/// Müfredat .xlsx dosyasının web'den içe aktarılması (Yönerge Md. 27, 32): önce doğrulama ve özet (veritabanına yazmaz),
/// sonra açık onayla <see cref="MufredatKaydedici"/> üzerinden tek transaction'da yeni ve geçersiz müfredat. Onayda dosya,
/// o andaki referans listeleri ve müfredat adlarıyla yeniden doğrulanır.
/// </summary>
public sealed class MufredatIceAktarmaServisi(IMufredatKaydedici kaydedici, MufredatOnizlemeDeposu depo,
    ILogger<MufredatIceAktarmaServisi> gunluk)
{
    private const string ZatenVar = "Sistemde bu adla bir müfredat var; mevcut müfredat değiştirilmez. Dosyadaki müfredat adını değiştirip yeniden yükleyin.";

    public async Task<byte[]> SablonAsync(CancellationToken iptal = default) =>
        MufredatSablonuExcel.Olustur(await kaydedici.ReferanslarAsync(iptal));

    public async Task<OnizlemeSonucu> OnizleAsync(string kullaniciId, string dosyaAdi, byte[] icerik, CancellationToken iptal = default)
    {
        // Yeni yükleme, sonucu ne olursa olsun önceki önizlemenin yerine geçer.
        depo.Sil(kullaniciId);

        if (ExcelOkuyucu.YuklemeHatasi(dosyaAdi, icerik.LongLength) is { } yuklemeHatasi) return new OnizlemeSonucu(yuklemeHatasi, [], null);
        var okuma = ExcelOkuyucu.Oku(icerik);
        if (okuma.Dosya is null)
        {
            gunluk.LogWarning(okuma.Neden, "Müfredat dosyası okunamadı: {Hata}", okuma.Hata);
            return new OnizlemeSonucu(okuma.Hata, [], null);
        }

        var sonuc = await kaydedici.AktarAsync(okuma.Dosya, deneme: true, iptal);
        var bildirimler = sonuc.Bildirimler;
        if (sonuc.Durum == KayitDurumu.ZatenVar)
            bildirimler.HataEkle(MufredatSablonu.MufredatSayfasi, null, MufredatSablonu.MufredatAdiAlani, ZatenVar);
        if (sonuc.Durum != KayitDurumu.Denendi) return new OnizlemeSonucu(null, bildirimler.Tumu, null);

        var mufredat = sonuc.Mufredat!;
        if (mufredat.Dersler.Count == 0)
            bildirimler.UyariEkle(MufredatSablonu.Dersler.Ad, null, null, "Sayfada hiç ders yok; boş bir müfredat oluşur.");

        var onizleme = new MufredatOnizlemesi(Convert.ToHexString(RandomNumberGenerator.GetBytes(16)), GosterilecekAd(dosyaAdi),
            Convert.ToHexString(SHA256.HashData(icerik)), okuma.Dosya, mufredat, bildirimler.Tumu);
        depo.Sakla(kullaniciId, onizleme);
        return new OnizlemeSonucu(null, bildirimler.Tumu, onizleme);
    }

    public MufredatOnizlemesi? OnizlemeBul(string kullaniciId, string? belirtec) => depo.Bul(kullaniciId, belirtec);

    public async Task<IceAktarmaSonucu> KaydetAsync(string kullaniciId, string? belirtec, DenetimAktoru aktor, CancellationToken iptal = default)
    {
        if (depo.Al(kullaniciId, belirtec) is not { } onizleme)
        {
            return Olumsuz("Önizlemenin süresi dolmuş ya da önizleme daha önce kullanılmış. Müfredat listesinde görünmüyorsa dosyayı yeniden yükleyin.");
        }

        KayitSonucu sonuc;
        try
        {
            sonuc = await kaydedici.AktarAsync(onizleme.Dosya, deneme: false, iptal, aktor);
        }
        catch (DbUpdateException hata)
        {
            gunluk.LogError(hata, "Müfredat içe aktarılamadı; işlem geri alındı. Aktör {KullaniciId}, dosya SHA-256 {DosyaOzeti}",
                aktor.Id, onizleme.DosyaOzeti);
            return Olumsuz("Müfredat kaydedilemedi; hiçbir değişiklik yapılmadı. Dosyayı yeniden yükleyip tekrar deneyin.");
        }

        switch (sonuc.Durum)
        {
            case KayitDurumu.Kaydedildi:
                gunluk.LogInformation(
                    "Müfredat içe aktarıldı: müfredat {MufredatId}, {DersSayisi} ders, aktör {KullaniciId} ({Rol}), dosya SHA-256 {DosyaOzeti}",
                    sonuc.MufredatId, onizleme.Mufredat.Dersler.Count, aktor.Id, aktor.Rol, onizleme.DosyaOzeti);
                return new IceAktarmaSonucu(null, [], sonuc.MufredatId, onizleme.Mufredat.Ad);
            case KayitDurumu.ZatenVar:
                return Olumsuz(ZatenVar);
            default:
                return new IceAktarmaSonucu("Dosya onay sırasında yeniden doğrulanamadı; hiçbir şey kaydedilmedi.", sonuc.Bildirimler.Tumu, null, null);
        }
    }

    private static IceAktarmaSonucu Olumsuz(string hata) => new(hata, [], null, null);

    // Tarayıcının gönderdiği ad yalnızca gösterilir: yol ve denetim karakterleri atılır, uzunluğu sınırlanır.
    private static string GosterilecekAd(string dosyaAdi)
    {
        var ad = new string(Path.GetFileName(dosyaAdi).Where(c => !char.IsControl(c)).ToArray());
        return ad.Length <= 120 ? ad : ad[..120] + "…";
    }
}
