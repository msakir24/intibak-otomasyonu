using Intibak.Web.TagHelpers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace Intibak.Tests.Yayin;

/// <summary>Sunucu doğrulama hatasının alanla ilişkilendirilmesi (WCAG 3.3.1).</summary>
public class AlanHatasiIliskisiTestleri
{
    private static TagHelperOutput Isle(string etiket, bool iletiMi, bool hatali, string? aciklama = null)
    {
        var durum = new ModelStateDictionary();
        if (hatali) durum.AddModelError("Form.Kredi", "Krediyi girin.");

        var saglayici = new EmptyModelMetadataProvider();
        var ifade = new ModelExpression("Form.Kredi",
            new ModelExplorer(saglayici, saglayici.GetMetadataForType(typeof(string)), null));
        var yardimci = new AlanHatasiTagHelper
        {
            ViewContext = new ViewContext { ViewData = new ViewDataDictionary(saglayici, durum) },
            Alan = iletiMi ? null : ifade,
            Ileti = iletiMi ? ifade : null,
        };

        var oznitelikler = new TagHelperAttributeList();
        if (aciklama is not null) oznitelikler.Add("aria-describedby", aciklama);
        var cikti = new TagHelperOutput(etiket, oznitelikler,
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        yardimci.Process(new TagHelperContext([], new Dictionary<object, object>(), "kimlik"), cikti);
        return cikti;
    }

    [Fact]
    public void HataliAlanIletisiyleIliskilendirilir()
    {
        var alan = Isle("input", iletiMi: false, hatali: true, aciklama: "yardim");
        var ileti = Isle("span", iletiMi: true, hatali: true);

        Assert.Equal("true", alan.Attributes["aria-invalid"].Value);
        Assert.Equal("yardim Form_Kredi-hata", alan.Attributes["aria-describedby"].Value);
        Assert.Equal("Form_Kredi-hata", ileti.Attributes["id"].Value);
    }

    [Theory]
    [InlineData("input", false)]
    [InlineData("span", true)]
    public void HataYokkenOznitelikEklenmez(string etiket, bool iletiMi)
    {
        Assert.Empty(Isle(etiket, iletiMi, hatali: false).Attributes);
    }
}
