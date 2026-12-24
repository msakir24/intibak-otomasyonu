using Intibak.Web.Domain;

namespace Intibak.Tests.Domain;

// Enum'lar veritabanında sayı olarak saklanır; CK_Dersler_Tur ve CK_DersYazOkuluDurumlari_Durum kısıtları bu sayılara
// dayanır. Bir değer değişir ya da yeni üye eklenirse kayıtlı verilerin anlamı değişir; bu testler bunu yakalar.
public class EnumDegerleriTestleri
{
    [Fact]
    public void DersTuru_SayisalDegerleri_DegismemisOlmali()
    {
        Assert.Equal(1, (byte)DersTuru.Zorunlu);
        Assert.Equal(2, (byte)DersTuru.OrtakZorunlu);
        Assert.Equal(3, (byte)DersTuru.Secmeli);
        Assert.Equal(3, Enum.GetValues<DersTuru>().Length);
    }

    [Fact]
    public void YazOkuluDurumu_YalnizcaAciliyorVeAcilmiyorOlmali()
    {
        // "Belirtilmedi" bilerek enum'da yok: o yıl için kayıt olmaması bu anlama gelir.
        Assert.Equal(1, (byte)YazOkuluDurumu.Aciliyor);
        Assert.Equal(2, (byte)YazOkuluDurumu.Acilmiyor);
        Assert.Equal(2, Enum.GetValues<YazOkuluDurumu>().Length);
    }
}
