using Robust.Shared.Serialization;

namespace Content.Shared.Corvax.TTS;

[Serializable, NetSerializable]
// ReSharper disable once InconsistentNaming
public sealed class PlayTTSEvent : EntityEventArgs
{
    public byte[] Data { get; }
    public NetEntity? SourceUid { get; }
    public bool IsWhisper { get; }
    public bool IsHeadset { get; } // Grosse-edit

    public PlayTTSEvent(byte[] data, NetEntity? sourceUid = null, bool isWhisper = false, bool isHeadset = false) // Grosse-edit
    {
        Data = data;
        SourceUid = sourceUid;
        IsWhisper = isWhisper;
        IsHeadset = isHeadset; // Grosse-edit
    }
}
