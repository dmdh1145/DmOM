using System.Runtime.CompilerServices;

namespace DmOM.Tests;

internal static class TestLanguage
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        // Assertions compare Chinese source text; force the Chinese table for tests.
        DmOM.Core.Localization.Loc.I.SetLanguage("zh");
    }
}
