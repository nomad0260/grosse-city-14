namespace Content.Shared._Grosse.Store;

/// <summary>
/// Purchases take currency out of the buyer's hands. The store balance stays empty,
/// and the catalog is whatever <c>Store.categories</c> lists.
/// </summary>
[RegisterComponent]
public sealed partial class StorePayFromHandsComponent : Component;
