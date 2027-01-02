using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Robust.Shared.Prototypes;

namespace Content.Shared._Grosse.Prototypes;

public static class GrossePrototypeExtensions
{
    public static bool FilterGrosse = true;

    public static IEnumerable<T> EnumerateGrosse<T>(this IPrototypeManager prototypes) where T : class, IPrototype, IGrosseSpecific
    {
        var protos = prototypes.EnumeratePrototypes<T>();
        if (FilterGrosse)
            protos = protos.Where(p => p.IsGrosse);

        return protos;
    }

    public static bool TryGrosse<T>(this IPrototypeManager prototypes, string id, [NotNullWhen(true)] out T? prototype) where T : class, IPrototype, IGrosseSpecific
    {
        prototype = default;

        if (!prototypes.TryIndex(id, out T? proto))
            return false;

        if (FilterGrosse && !proto.IsGrosse)
            return false;

        prototype = proto;
        return true;
    }
}
