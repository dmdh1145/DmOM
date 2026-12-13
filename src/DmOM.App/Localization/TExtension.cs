using System.Windows.Data;
using System.Windows.Markup;

namespace DmOM.Core.Localization;

/// <summary>{l:T Key} — live binding to the current language string.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }

    public TExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        return Loc.I[Key];
    }
}
