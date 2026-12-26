using System.Linq;
using Content.Shared._Grosse.Cars;
using Robust.Client.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Utility;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client._Grosse.Cars;

/// <summary>
/// Draws <see cref="GrosseCarRideConfig.CoverLayer"/> above the rider.
/// Sprite layers share the hull draw depth, so the cover state is moved onto a child sprite.
/// </summary>
public sealed partial class GrosseCarRideVisualSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    private readonly Dictionary<EntityUid, EntityUid> _overlays = new();

    public override void FrameUpdate(float frameTime)
    {
        var seen = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<GrosseCarComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var car, out var sprite))
        {
            if (string.IsNullOrEmpty(car.Ride.CoverLayer))
            {
                RemoveOverlay(uid);
                continue;
            }

            seen.Add(uid);
            HideCoverLayer((uid, sprite), car.Ride.CoverLayer);
            EnsureOverlay(uid, sprite, car.Ride.CoverLayer);
        }

        foreach (var uid in _overlays.Keys.ToArray())
        {
            if (!seen.Contains(uid) || TerminatingOrDeleted(uid))
                RemoveOverlay(uid);
        }
    }

    private void HideCoverLayer(Entity<SpriteComponent> sprite, string coverLayer)
    {
        var index = 0;
        foreach (var layer in sprite.Comp.AllLayers)
        {
            if (layer.RsiState.Name == coverLayer && layer.Visible)
                _sprite.LayerSetVisible(sprite.AsNullable(), index, false);

            index++;
        }
    }

    private void EnsureOverlay(EntityUid uid, SpriteComponent hullSprite, string coverLayer)
    {
        if (!_overlays.TryGetValue(uid, out var overlay) || TerminatingOrDeleted(overlay))
        {
            overlay = Spawn(null, new EntityCoordinates(uid, default));
            _overlays[uid] = overlay;
        }

        var overlaySprite = EnsureComp<SpriteComponent>(overlay);
        var rsiPath = hullSprite.BaseRSI?.Path;
        if (rsiPath == null)
            return;

        var needsLayer = true;
        foreach (var layer in overlaySprite.AllLayers)
        {
            if (layer.RsiState.Name == coverLayer)
            {
                needsLayer = false;
                break;
            }
        }

        if (needsLayer)
        {
            while (overlaySprite.AllLayers.Any())
                _sprite.RemoveLayer((overlay, overlaySprite), 0);

            _sprite.AddLayer((overlay, overlaySprite), new SpriteSpecifier.Rsi(rsiPath.Value, coverLayer));
        }

        overlaySprite.NoRotation = hullSprite.NoRotation;
        _sprite.SetScale((overlay, overlaySprite), hullSprite.Scale);
        _sprite.SetDrawDepth((overlay, overlaySprite), (int) DrawDepth.OverMobs);
        _sprite.SetVisible((overlay, overlaySprite), hullSprite.Visible);
    }

    private void RemoveOverlay(EntityUid uid)
    {
        if (!_overlays.Remove(uid, out var overlay))
            return;

        if (!TerminatingOrDeleted(overlay))
            Del(overlay);
    }
}
