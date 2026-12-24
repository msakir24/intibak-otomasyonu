namespace Intibak.Web.Domain;

/// <summary>
/// Denetim kaydı (Yönerge Md. 30–31). Yalnızca eklenir: uygulamada <c>IslemKaydiKorumasi</c>, veritabanında
/// <c>AFTER UPDATE</c> / <c>AFTER DELETE</c> tetikleyicileri değiştirme ve silmeyi reddeder. Kaydı oluşturan değişiklikle
/// aynı transaction'da yazılır. Kişisel veri en az düzeydedir: T.C. kimlik no, telefon ve belge içeriği yazılmaz.
/// </summary>
public class IslemKaydi
{
    public long Id { get; set; }

    /// <summary>İşlemin yapıldığı an (UTC).</summary>
    public DateTime Zaman { get; set; }

    /// <summary>Uygulama hesabı olmayan konsol aktöründe ve anonim giriş denemesinde boştur.</summary>
    public string? KullaniciId { get; set; }

    /// <summary>İşlem anındaki kullanıcı adı (öğrenci/personel no); sonradan değişse de kayıt aynı kalır.</summary>
    public required string KullaniciAdi { get; set; }

    /// <summary>İşlem anındaki rol (ör. KomisyonUyesi).</summary>
    public required string Rol { get; set; }

    public IslemTuru Tur { get; set; }

    /// <summary>İşlemin ilgili olduğu başvuru; başvuruya bağlı olmayan işlemlerde boştur.</summary>
    public int? BasvuruId { get; set; }

    /// <summary>JSON: kimlikler, ders kodları, eski/yeni değerler.</summary>
    public required string Ayrinti { get; set; }
}

/// <summary>İşlem kaydının türü. Sayısal saklanır; değerler değiştirilmez, yeni tür ancak sona eklenir.</summary>
public enum IslemTuru : byte
{
    EslestirmeEklendi = 1,
    EslestirmeDegistirildi = 2,
    EslestirmeKaldirildi = 3,
    KararGirildi = 4,
    KomisyonNotuGirildi = 5,
    KararTamamlandi = 6,
    KararYenidenAcildi = 7,
    GirisBasarili = 8,
    GirisBasarisiz = 9,
    Cikis = 10,
    BasvuruGonderildi = 11,
    BelgeIndirildi = 12,
    PersonelHesabiOlusturuldu = 13,
    PersonelRoluDegistirildi = 14,
    TaslakSilindi = 15,
    OgrenciListesiGuncellendi = 16,
    OgrenciHesabiOlusturuldu = 17,
    ParolaYenilendi = 18,
    GelenYaziKaydedildi = 19,
    UstYaziHazirlandi = 20,
    DekanligaGonderildi = 21,
    BelgeAyarlariDegistirildi = 22,
    MufredatEtkinlestirildi = 23,
    PersonelHesabiKapatildi = 24,
    PersonelHesabiAcildi = 25,
    YazOkuluDonemiAcildi = 26,
    YazOkuluDonemiKapatildi = 27,
    YazOkuluBasvurusuGonderildi = 28,
    YazOkuluGorusuGirildi = 29,
    YazOkuluGorusuTamamlandi = 30,
    YazOkuluGorusuYenidenAcildi = 31,
    YazOkuluSonuclariYayinlandi = 32,
    YazOkuluListesiIndirildi = 33,
    OsymTablosuYuklendi = 34,
    DersYazOkuluDurumuDegistirildi = 35,
    MufredatIceAktarildi = 36,
    SonucEpostalariElleYenidenGonderildi = 37,
}
