using Robust.Shared.Configuration;

namespace Content.Shared._Grosse.CCVar;

[CVarDefs]
public sealed partial class CCVars
{
    /// <summary>
    ///     Enable Discord account linking.
    /// </summary>
    public static readonly CVarDef<bool> DiscordAuthEnabled =
        CVarDef.Create("discord_auth.enabled", false, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    ///     URL of the Discord auth server API.
    /// </summary>
    public static readonly CVarDef<string> DiscordAuthApiUrl =
        CVarDef.Create("discord_auth.api_url", "", CVar.SERVERONLY);

    /// <summary>
    ///     Secret key of the Discord auth server API.
    /// </summary>
    public static readonly CVarDef<string> DiscordAuthApiKey =
        CVarDef.Create("discord_auth.api_key", "", CVar.SERVERONLY | CVar.CONFIDENTIAL);

    /// <summary>
    ///     Allow players to skip Discord linking. Roles with discordRequired stay locked.
    /// </summary>
    public static readonly CVarDef<bool> DiscordAuthIsOptional =
        CVarDef.Create("discord_auth.is_opt", false, CVar.SERVER | CVar.REPLICATED);
}
