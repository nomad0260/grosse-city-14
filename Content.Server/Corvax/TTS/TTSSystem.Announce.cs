using System.Threading.Tasks;
using Content.Server._Grosse.TTS;
using Content.Shared._Grosse.TTS;
using Content.Shared.Corvax.TTS;

namespace Content.Server.Corvax.TTS;

// ReSharper disable once InconsistentNaming
public sealed partial class TTSSystem // Grosse-edit
{
    private string _voiceId = "Announcer";

    private async void OnAnnouncementSpoke(AnnouncementSpokeEvent args)
    {
        if (!_isEnabled ||
            args.Message.Length > MaxMessageChars * 2 ||
            !_prototypeManager.TryIndex<TTSVoicePrototype>(_voiceId, out var protoVoice))
        {
            RaiseNetworkEvent(new AnnounceTTSEvent([], args.AnnouncementSound, args.AnnouncementSoundParams), args.Source);
            return;
        }

        byte[]? soundData = null;
        try
        {
            soundData = await GenerateTtsAnnouncement(args.Message, protoVoice.Speaker);
        }
        catch (Exception)
        {
            // skip
        }

        soundData ??= [];
        RaiseNetworkEvent(new AnnounceTTSEvent(soundData, args.AnnouncementSound, args.AnnouncementSoundParams), args.Source);
    }

    private async Task<byte[]?> GenerateTtsAnnouncement(string text, string speaker)
    {
        var textSanitized = Sanitize(text);
        if (textSanitized == "")
            return null;
        if (char.IsLetter(textSanitized[^1]))
            textSanitized += ".";

        var textSsml = ToSsmlText(textSanitized, SoundTraits.RateFast);

        var position = textSsml.LastIndexOf("Отправитель", StringComparison.InvariantCulture);
        if (position != -1)
            textSsml = textSsml[..position] + "<break time='33ms'/>" + textSsml[position..];

        return await _ttsManager.ConvertTextToSpeech(speaker, textSsml, "Echo");
    }
}
