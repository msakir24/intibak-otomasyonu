using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Tests.MufredatAktarimi;

// Beklenen sonuçlar veritabanındaki Turkish_CI_AS davranışıdır (A9'da gerçek SQL Server'da İ/i eşleşmesi doğrulandı).
public class TurkceKarsilastirmaTestleri
{
    [Theory]
    [InlineData("İngilizce", "ingilizce")]
    [InlineData("TÜRKÇE", "Türkçe")]
    [InlineData("TEKNİK", "Teknik")]
    [InlineData("I", "ı")]
    [InlineData("İ", "i")]
    [InlineData("IŞIK", "ışık")]
    [InlineData("Ａ", "A")] // tam genişlikli harf: Turkish_CI_AS genişliğe duyarsızdır
    public void Esit_TurkceKurallarlaBuyukKucukHarfeDuyarsiz(string a, string b)
    {
        Assert.True(TurkceKarsilastirma.Esit(a, b));
        Assert.Equal(TurkceKarsilastirma.Karsilastirici.GetHashCode(a), TurkceKarsilastirma.Karsilastirici.GetHashCode(b));
    }

    [Theory]
    [InlineData("INGILIZCE", "İngilizce")] // noktasız I, Türkçede ı'nın büyüğüdür
    [InlineData("I", "i")]
    [InlineData("ı", "i")]
    [InlineData("Secmeli", "Seçmeli")] // aksana duyarlı
    [InlineData("Acilmiyor", "Açılmıyor")]
    [InlineData("BİL 101", "BİL101")] // aradaki boşluk korunur
    [InlineData("BİL101 ", "BİL101")] // Esit kırpmaz; kırpma ayrı bir adımdır
    public void Esit_FarkliMetinleriAyirir(string a, string b)
    {
        Assert.False(TurkceKarsilastirma.Esit(a, b));
    }

    [Fact]
    public void Karsilastirici_KumeTekrariniTurkceKurallarlaYakalar()
    {
        var kodlar = new HashSet<string>(TurkceKarsilastirma.Karsilastirici) { "TİK101" };

        Assert.False(kodlar.Add("tik101"));
        Assert.True(kodlar.Add("TIK101")); // noktasız I: farklı kod
    }

    [Fact]
    public void Esit_NullDegerleri()
    {
        Assert.True(TurkceKarsilastirma.Esit(null, null));
        Assert.False(TurkceKarsilastirma.Esit(null, ""));
    }

    [Theory]
    [InlineData("  Ders kodu ", "ders kodu")]
    [InlineData("SEÇİM KURALLARI", "Seçim Kuralları")]
    [InlineData("\tMüfredat ", "MÜFREDAT")] // sekme ve bölünmez boşluk da kırpılır
    public void AdEsit_KirpilmisAdlariEslestirir(string a, string b)
    {
        Assert.True(TurkceKarsilastirma.AdEsit(a, b));
    }

    [Fact]
    public void AdEsit_AradakiBosluguKorur()
    {
        Assert.False(TurkceKarsilastirma.AdEsit("Havuz kodu", "Havuzkodu"));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    [InlineData("  BİL 101  ", "BİL 101")]
    public void Kirp_YalnizcaBastakiVeSondakiBosluguKaldirir(string? girdi, string beklenen)
    {
        Assert.Equal(beklenen, TurkceKarsilastirma.Kirp(girdi));
    }

    // Uygulama "invariant globalization" moduna geçerse Türkçe kurallar sessizce kaybolur ve "i" ile "I" eşit sayılır.
    // Bu test o durumu yakalar.
    [Fact]
    public void Kultur_TurkceKurallarGercektenEtkin()
    {
        Assert.False(TurkceKarsilastirma.Esit("i", "I"));
        Assert.True(TurkceKarsilastirma.Esit("i", "İ"));
    }
}
