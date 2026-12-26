using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace FruitStore.Infrastructure;

/// <summary>Per-request CSP nonce: only scripts rendered by our own views may run.</summary>
public static class CspNonce
{
    private static readonly object Key = new();

    public static string Get(HttpContext context)
    {
        if (context.Items[Key] is string existing) return existing;
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
        context.Items[Key] = nonce;
        return nonce;
    }
}

/// <summary>Adds the request's nonce to every &lt;script&gt; tag in the views.</summary>
[HtmlTargetElement("script")]
public class NonceTagHelper : TagHelper
{
    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output) =>
        output.Attributes.SetAttribute("nonce", CspNonce.Get(ViewContext.HttpContext));
}
