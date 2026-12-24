using System.Net;
using Microsoft.AspNetCore.Builder;
using AgAraligi = System.Net.IPNetwork; // Microsoft.AspNetCore.HttpOverrides.IPNetwork kullanımdan kalktı (.NET 10)
using ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders;

namespace Intibak.Web.Services.Yayin;

/// <summary>
/// Ters vekil (IIS/ARR, nginx, kurum yük dengeleyicisi) arkasında gerçek istemci adresini ve https şemasını
/// okumak için <c>ForwardedHeaders</c> ayarları (AŞ8). Yalnızca yapılandırmada <b>açıkça</b> bilinen vekil
/// veya ağ varsa etkinleşir; liste boşsa ara katman hiç eklenmez (güvenli varsayılan: <c>X-Forwarded-*</c>
/// üstbilgilerine güvenilmez, istemci kendi adresini sahteleyemez). Joker (tüm adresler) kabul edilmez.
/// <code>
/// "ForwardedHeaders": { "KnownProxies": [ "10.0.0.5" ], "KnownNetworks": [ "10.0.1.0/24" ], "ForwardLimit": 1 }
/// </code>
/// Ortam değişkeni olarak da verilebilir (<c>ForwardedHeaders__KnownProxies=10.0.0.5;10.0.0.6</c>).
/// Yalnızca <c>X-Forwarded-For</c> ve <c>X-Forwarded-Proto</c> işlenir; <c>X-Forwarded-Host</c> işlenmez
/// (Host üstbilgisi <c>AllowedHosts</c> ile denetlenir).
/// </summary>
public sealed class VekilAyarlari
{
    public const string Bolum = "ForwardedHeaders";
    public const int EnFazlaSinir = 5;

    public IReadOnlyList<IPAddress> Vekiller { get; }
    public IReadOnlyList<AgAraligi> Aglar { get; }

    /// <summary>İşlenecek en fazla vekil sayısı (zincirdeki atlama sayısı). Tek vekil için 1.</summary>
    public int SinirSayisi { get; }

    private VekilAyarlari(IReadOnlyList<IPAddress> vekiller, IReadOnlyList<AgAraligi> aglar, int sinirSayisi)
    {
        Vekiller = vekiller;
        Aglar = aglar;
        SinirSayisi = sinirSayisi;
    }

    /// <summary>Yapılandırmadan okur; bilinen vekil/ağ yoksa <c>null</c> (özellik kapalı). Geçersiz değer açılışta hata verir.</summary>
    public static VekilAyarlari? Oku(IConfiguration yapilandirma)
    {
        var bolum = yapilandirma.GetSection(Bolum);
        var vekiller = Girdiler(bolum.GetSection("KnownProxies")).Select(Vekil).Distinct().ToList();
        var aglar = Girdiler(bolum.GetSection("KnownNetworks")).Select(Ag).ToList();
        if (vekiller.Count == 0 && aglar.Count == 0) return null;

        var sinirMetni = bolum["ForwardLimit"];
        var sinir = 1;
        if (!string.IsNullOrWhiteSpace(sinirMetni) &&
            (!int.TryParse(sinirMetni, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out sinir)
             || sinir < 1 || sinir > EnFazlaSinir))
        {
            throw new InvalidOperationException($"{Bolum}:ForwardLimit 1 ile {EnFazlaSinir} arasında bir tam sayı olmalı.");
        }

        return new VekilAyarlari(vekiller, aglar, sinir);
    }

    /// <summary>Ara katman seçeneklerini yalnızca bu yapılandırmadaki vekil/ağlara güvenecek biçimde ayarlar.</summary>
    public void Uygula(ForwardedHeadersOptions secenekler)
    {
        secenekler.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        secenekler.ForwardLimit = SinirSayisi;

        // Varsayılan liste yalnızca geri döngü adresini içerir; burada açıkça verilenler dışında kimseye güvenilmez.
        secenekler.KnownProxies.Clear();
        secenekler.KnownIPNetworks.Clear();
        foreach (var vekil in Vekiller) secenekler.KnownProxies.Add(vekil);
        foreach (var ag in Aglar) secenekler.KnownIPNetworks.Add(ag);
    }

    // Dizi (KnownProxies:0, :1 ...) ya da tek metin (ortam değişkeni: "a;b" veya "a,b") biçimini okur; boş girdiler atlanır.
    private static IEnumerable<string> Girdiler(IConfigurationSection bolum)
    {
        var tekMetin = bolum.Value;
        var metinler = !string.IsNullOrWhiteSpace(tekMetin)
            ? tekMetin.Split([';', ','])
            : bolum.GetChildren().Select(c => c.Value ?? "");
        return metinler.Select(m => m.Trim()).Where(m => m.Length > 0);
    }

    private static IPAddress Vekil(string metin)
    {
        if (!IPAddress.TryParse(metin, out var adres) || adres.Equals(IPAddress.Any) || adres.Equals(IPAddress.IPv6Any))
            throw new InvalidOperationException($"{Bolum}:KnownProxies içindeki '{metin}' geçerli bir tekil IP adresi değil (joker kabul edilmez).");
        return adres;
    }

    private static AgAraligi Ag(string metin)
    {
        // "10.0.1.0/24" biçimi; önek uzunluğu 0 olan ağ bütün adreslere güvenmek demektir ve reddedilir.
        if (!AgAraligi.TryParse(metin, out var ag) || ag.PrefixLength == 0)
            throw new InvalidOperationException($"{Bolum}:KnownNetworks içindeki '{metin}' geçerli bir CIDR ağı değil (örn. 10.0.1.0/24; tüm adresleri kapsayan ağ kabul edilmez).");
        return ag;
    }
}
