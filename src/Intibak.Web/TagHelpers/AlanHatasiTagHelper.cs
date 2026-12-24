using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Mvc.ViewFeatures.Infrastructure;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace Intibak.Web.TagHelpers;

/// <summary>
/// Sunucu doğrulama hatasını alanla ilişkilendirir (WCAG 3.3.1): hatalı alana <c>aria-invalid</c> ve
/// <c>aria-describedby</c>, o alanın hata iletisine eşleşen <c>id</c> ekler. Görünümü değiştirmez; hata yoksa
/// hiçbir öznitelik eklenmez.
/// </summary>
[HtmlTargetElement("input", Attributes = "asp-for")]
[HtmlTargetElement("select", Attributes = "asp-for")]
[HtmlTargetElement("textarea", Attributes = "asp-for")]
[HtmlTargetElement("span", Attributes = "asp-validation-for")]
public sealed class AlanHatasiTagHelper : TagHelper
{
    [HtmlAttributeName("asp-for")]
    public ModelExpression? Alan { get; set; }

    [HtmlAttributeName("asp-validation-for")]
    public ModelExpression? Ileti { get; set; }

    [HtmlAttributeNotBound, ViewContext]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if ((Ileti ?? Alan) is not { } ifade)
        {
            return;
        }

        var ad = ViewContext.ViewData.TemplateInfo.GetFullHtmlFieldName(ifade.Name);
        if (!ViewContext.ViewData.ModelState.TryGetValue(ad, out var durum)
            || durum.ValidationState != ModelValidationState.Invalid)
        {
            return;
        }

        var iletiKimligi = TagBuilder.CreateSanitizedId(ad, "_") + "-hata";
        if (Ileti is not null)
        {
            output.Attributes.SetAttribute("id", iletiKimligi);
            return;
        }

        output.Attributes.SetAttribute("aria-invalid", "true");
        var mevcut = output.Attributes["aria-describedby"]?.Value?.ToString();
        output.Attributes.SetAttribute("aria-describedby",
            string.IsNullOrEmpty(mevcut) ? iletiKimligi : $"{mevcut} {iletiKimligi}");
    }
}
