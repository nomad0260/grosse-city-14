using Robust.Shared.Audio;
using Robust.Shared.Player;

namespace Content.Server._Grosse.TTS;

public sealed class AnnouncementSpokeEvent : EntityEventArgs
{
    public readonly Filter Source;
    public readonly string AnnouncementSound;
    public readonly AudioParams AnnouncementSoundParams;
    public readonly string Message;

    public AnnouncementSpokeEvent(Filter source, string announcementSound, AudioParams announcementSoundParams, string message)
    {
        Source = source;
        Message = message;
        AnnouncementSound = announcementSound;
        AnnouncementSoundParams = announcementSoundParams;
    }
}
