using Intibak.Web.Domain;

namespace Intibak.Web.Services.Yetkilendirme;

/// <summary>
/// Personel hesaplarının deterministik kuralları; veritabanına bağlı değildir. Hesaplar sunucuda çalışan
/// <c>personel-hesap</c> komutuyla ya da yalnızca sistem yöneticisinin açabildiği yönetim ekranıyla
/// (<c>Areas/Yonetim</c>, <c>Politikalar.SistemYonetimi</c>) yönetilir; herkese açık kayıt veya rol atayan bir web uç noktası yoktur.
/// </summary>
public static class PersonelHesapKurallari
{
    /// <summary>Web formundan gelen parolanın en uzun hâli; Identity'nin üst sınırı yoktur, çok uzun girdi özetleme maliyeti yaratır.</summary>
    public const int ParolaEnUzun = 128;

    /// <summary>Program.cs'teki Identity <c>Password.RequiredLength</c> ile aynı olmalıdır (testle doğrulanır); son sözü Identity söyler.</summary>
    public const int ParolaEnAz = 10;

    /// <summary>
    /// Ekrandaki parolayı Identity'nin kurallarından önce Türkçe bir iletiyle denetler (Identity'nin açıklamaları İngilizcedir).
    /// Kurallar Identity varsayılanlarıdır: en az <see cref="ParolaEnAz"/> karakter, büyük ve küçük harf (A-Z, a-z), rakam ve
    /// harf/rakam dışı bir karakter. Parola iletiye yazılmaz.
    /// </summary>
    public static string? ParolaHatasi(string parola) =>
        parola.Length >= ParolaEnAz
        && parola.Any(c => c is >= 'A' and <= 'Z')
        && parola.Any(c => c is >= 'a' and <= 'z')
        && parola.Any(c => c is >= '0' and <= '9')
        && parola.Any(c => !char.IsLetterOrDigit(c))
            ? null
            : $"Parola en az {ParolaEnAz} karakter olmalı; büyük harf (A-Z), küçük harf (a-z), rakam ve harf ya da rakam olmayan bir karakter içermeli.";

    /// <summary>
    /// Yönetim ekranında bir hesabın rolünü değiştirme isteğinin kural engeli; yoksa <c>null</c>. Sistem yöneticisi kendi
    /// hesabına dokunamaz (yetkisini düşüremez, kendini kilitleyemez). Sistem yöneticisi ve öğrenci hesapları ayrıca
    /// <see cref="PersonelHesabiMi"/> ile dışarıda bırakıldığından, son sistem yöneticisi bu yoldan hiçbir zaman kaldırılamaz.
    /// </summary>
    public static string? DegisiklikEngeli(string? islemYapanKullaniciId, string hedefKullaniciId) =>
        islemYapanKullaniciId is not null && islemYapanKullaniciId == hedefKullaniciId
            ? "Kendi hesabınızın rolü bu ekrandan değiştirilemez."
            : null;

    /// <summary>
    /// Yönetim ekranında bir hesabı kapatma/açma isteğinin kural engeli; yoksa <c>null</c>. Sistem yöneticisi kendi hesabını
    /// kapatamaz (kendini dışarıda bırakamaz) ve açamaz; öğrenci ve sistem yöneticisi hesapları ayrıca
    /// <see cref="PersonelHesabiMi"/> ile dışarıda bırakılır.
    /// </summary>
    public static string? KapatmaAcmaEngeli(string? islemYapanKullaniciId, string hedefKullaniciId, bool kapatma) =>
        islemYapanKullaniciId is not null && islemYapanKullaniciId == hedefKullaniciId
            ? $"Kendi hesabınız bu ekrandan {(kapatma ? "kapatılamaz" : "açılamaz")}."
            : null;

    /// <summary>
    /// Yıl, bundan itibaren bir kilit bitişi "süresiz" sayılır. Kapatma <see cref="DateTimeOffset.MaxValue"/> yazar
    /// (SQL Server <c>datetimeoffset</c> ile aynı üst sınır); yanlış parolayla konan kilit ise en fazla dakikalar sürer.
    /// </summary>
    private const int KapaliYili = 9999;

    /// <summary>Yönetici tarafından süresiz kapatılmış hesap: kilit bitişi en uç değerdedir (geçici kilit değildir).</summary>
    public static bool KapaliMi(DateTimeOffset? kilitBitisi) =>
        kilitBitisi is { } bitis && bitis.UtcDateTime.Year >= KapaliYili;

    /// <summary>
    /// Kapalı hesaba komisyon başkanlığı verilmez: atama önceki başkanı üyeye düşürür ve giriş yapabilen başkan kalmaz
    /// (Md. 24). Geçici (yanlış parola) kilidi engel değildir; kendiliğinden kalkar.
    /// </summary>
    public static string? BaskanlikEngeli(string rol, DateTimeOffset? kilitBitisi) =>
        rol == Roller.KomisyonBaskani && KapaliMi(kilitBitisi)
            ? "Kapalı hesap komisyon başkanı yapılamaz. Önce hesabı açın."
            : null;

    /// <summary>Komutla atanabilen roller. Öğrenci ve sistem yöneticisi rolleri bu yolla verilemez.</summary>
    public static IReadOnlyList<string> AtanabilirRoller { get; } = [Roller.KomisyonUyesi, Roller.KomisyonBaskani, Roller.BolumBaskani];

    /// <summary>Identity'nin kullanıcı adı sütunu 256 karakterdir.</summary>
    public const int KullaniciAdiEnUzun = 256;

    /// <summary>AspNetUsers.AdSoyad (KullaniciConfiguration).</summary>
    public const int AdSoyadEnUzun = 150;

    public static bool AtanabilirMi(string? rol) => rol is not null && AtanabilirRoller.Contains(rol);

    /// <summary>
    /// Bir hesap tek role sahiptir: öğrenci rolü personel rolleriyle, komisyon üyeliği başkanlıkla birleşmez (başkan üyenin
    /// yetkilerini zaten içerir). Rolsüz hesap tutarlı değildir.
    /// </summary>
    public static bool RollerTutarliMi(IReadOnlyCollection<string> roller) =>
        roller.Count == 1 && Roller.Tumu.Contains(roller.First());

    /// <summary>Komutun değiştirebileceği hesap: yalnızca personel rolündeki hesaplar (öğrenci ve sistem yöneticisi hesabına dokunulmaz).</summary>
    public static bool PersonelHesabiMi(IReadOnlyCollection<string> roller) =>
        roller.Count == 1 && AtanabilirMi(roller.First());

    public static IReadOnlyList<string> EklemeHatalari(string? kullaniciAdi, string? adSoyad, string? rol)
    {
        var hatalar = new List<string>();
        if (string.IsNullOrWhiteSpace(kullaniciAdi))
        {
            hatalar.Add("Personel numarası boş olamaz.");
        }
        else if (kullaniciAdi.Any(char.IsWhiteSpace) || kullaniciAdi.Length > KullaniciAdiEnUzun)
        {
            hatalar.Add($"Personel numarası boşluk içeremez ve en fazla {KullaniciAdiEnUzun} karakter olabilir.");
        }

        if (string.IsNullOrWhiteSpace(adSoyad))
        {
            hatalar.Add("Ad soyad boş olamaz.");
        }
        else if (adSoyad.Trim().Length > AdSoyadEnUzun)
        {
            hatalar.Add($"Ad soyad en fazla {AdSoyadEnUzun} karakter olabilir.");
        }

        if (!AtanabilirMi(rol)) hatalar.Add(RolHatasi(rol));
        return hatalar;
    }

    public static string RolHatasi(string? rol) =>
        $"'{rol}' bu komutla atanamaz. Atanabilir roller: {string.Join(", ", AtanabilirRoller)}.";
}
