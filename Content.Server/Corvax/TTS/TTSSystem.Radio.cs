using System.Threading;
using System.Threading.Tasks;
using Content.Shared.Chat;
using Content.Shared.Corvax.TTS;
using Content.Shared.Radio;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;

namespace Content.Server.Corvax.TTS;

// ReSharper disable once InconsistentNaming
public sealed partial class TTSSystem // Grosse-edit
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private EntityQuery<TTSComponent> _ttsQuery = default!;

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<string, Task<byte[]?>> _ttsTasks = new();

    private static readonly SoundSpecifier DefaultOnSound =
        new SoundPathSpecifier("/Audio/_Grosse/Radio/common.ogg", AudioParams.Default.WithVolume(-6).WithMaxDistance(2));

    public void InitializeRadio()
    {
        SubscribeLocalEvent<TTSComponent, RequestTtsRadioEvent>(OnRequestRadio);
    }

    private async void OnRequestRadio(EntityUid uid, TTSComponent comp, RequestTtsRadioEvent args)
    {
        if (!_isEnabled ||
            uid == args.MessageSource ||
            !_ttsQuery.TryGetComponent(args.MessageSource, out var sourceTts) ||
            sourceTts.VoicePrototypeId is not { } sourceVoice ||
            !_prototypeManager.TryIndex<TTSVoicePrototype>(sourceVoice, out var protoVoice))
        {
            _audio.PlayPvs(DefaultOnSound, uid);
            return;
        }

        byte[]? soundData = null;
        try
        {
            soundData = await GenerateTtsRadio(args.Msg.Message.Message, protoVoice.Speaker);
        }
        catch (Exception)
        {
            // skip
        }

        if (soundData == null)
        {
            _audio.PlayPvs(DefaultOnSound, uid);
            return;
        }

        RaiseNetworkEvent(new PlayTTSEvent(soundData, null, isHeadset: true), Filter.SinglePlayer(args.Target), false);
    }

    private async Task<byte[]?> GenerateTtsRadio(string text, string speaker)
    {
        var textSanitized = Sanitize(text);
        if (textSanitized == "")
            return null;
        if (char.IsLetter(textSanitized[^1]))
            textSanitized += ".";

        var textSsml = ToSsmlText(textSanitized, SoundTraits.RateFast | SoundTraits.PitchVerylow);
        var taskKey = $"{textSanitized}_{speaker}_radio";

        await _lock.WaitAsync();
        try
        {
            if (_ttsTasks.TryGetValue(taskKey, out var existingTask))
                return await existingTask;

            var newTask = _ttsManager.ConvertTextToSpeech(speaker, textSsml, "Radio");
            _ttsTasks[taskKey] = newTask;
        }
        finally
        {
            _lock.Release();
        }

        try
        {
            return await _ttsTasks[taskKey];
        }
        finally
        {
            await _lock.WaitAsync();
            try
            {
                _ttsTasks.Remove(taskKey);
            }
            finally
            {
                _lock.Release();
            }
        }
    }
}

public sealed class RequestTtsRadioEvent
{
    public ICommonSession Target { get; }
    public RadioChannelPrototype Channel { get; }
    public EntityUid MessageSource { get; }
    public MsgChatMessage Msg { get; }

    public RequestTtsRadioEvent(ICommonSession target, RadioChannelPrototype channel, EntityUid messageSource, MsgChatMessage msg)
    {
        Target = target;
        Channel = channel;
        MessageSource = messageSource;
        Msg = msg;
    }
}
