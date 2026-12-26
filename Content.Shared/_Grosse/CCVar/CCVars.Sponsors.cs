using Robust.Shared.Configuration;

namespace Content.Shared._Grosse.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    ///     URL of the sponsors server API.
    /// </summary>
    public static readonly CVarDef<string> SponsorsApiUrl =
        CVarDef.Create("sponsor.api_url", "", CVar.SERVERONLY);

    /// <summary>
    ///     Client-selected sponsor ghost theme prototype id.
    /// </summary>
    public static readonly CVarDef<string> SponsorsSelectedGhost =
        CVarDef.Create("sponsor.ghost", "", CVar.REPLICATED | CVar.CLIENT | CVar.ARCHIVE);
}
