using Hartsy.Extensions.AudioLab.AudioProviderTypes;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Static aggregator of all built-in audio providers.</summary>
public static class AudioProviderDefinitions
{
    /// <summary>All built-in provider sources that should be registered at startup.</summary>
    public static IReadOnlyList<IAudioProviderSource> All =>
    [
        // Local TTS providers
        ChatterboxProvider.Instance,
        BarkProvider.Instance,
        VibeVoiceProvider.Instance,
        OrpheusTTSProvider.Instance,
        HurstonTTSProvider.Instance,
        KokoroProvider.Instance,
        DiaTTSProvider.Instance,
        F5TTSProvider.Instance,
        CSMProvider.Instance,
        ZonosProvider.Instance,
        CosyVoiceProvider.Instance,
        ZipVoiceProvider.Instance,
        AukProvider.Instance,
        IndexTtsProvider.Instance,
        IndexTts2Provider.Instance,
        NeuTTSProvider.Instance,
        PocketTTSProvider.Instance,
        KyutaiTTSProvider.Instance,
        FishSpeechProvider.Instance,
        FishAudioS2Provider.Instance,
        FishAudioDrama3Provider.Instance,
        HaruProvider.Instance,
        BreezeProvider.Instance,
        Qwen3TTSProvider.Instance,
        PiperProvider.Instance,
        MeloTTSProvider.Instance,
        SparkTTSProvider.Instance,
        StyleTTS2Provider.Instance,
        // Local STT providers
        WhisperProvider.Instance,
        KyutaiSTTProvider.Instance,
        RealtimeSTTProvider.Instance,
        WhisperStreamingProvider.Instance,
        MoonshineProvider.Instance,
        MoonshineStreamingProvider.Instance,
        DistilWhisperProvider.Instance,
        SheetSage2Provider.Instance,
        // Local audio generation providers
        AceStepProvider.Instance,
        StableAudioProvider.Instance,
        ControlFoleyProvider.Instance,
        MusicGenProvider.Instance,
        AudioGenProvider.Instance,
        YuEProvider.Instance,
        YuE2Provider.Instance,
        AceMusicFlashProvider.Instance,
        // Local voice conversion providers
        OpenVoiceProvider.Instance,
        RVCProvider.Instance,
        GPTSoVITSProvider.Instance,
        // Local audio processing providers
        DemucsProvider.Instance,
        ResembleEnhanceProvider.Instance,
        HeartLibProvider.Instance,
        MiniMaxMusic3Provider.Instance,
        // API TTS providers
        ElevenLabsTTSProvider.Instance,
        OpenAITTSProvider.Instance,
        GoogleCloudTTSProvider.Instance,
        AzureTTSProvider.Instance,
        AmazonPollyProvider.Instance,
        DeepgramTTSProvider.Instance,
        CartesiaTTSProvider.Instance,
        PlayHTProvider.Instance,
        // API STT providers
        OpenAISTTProvider.Instance,
        GoogleCloudSTTProvider.Instance,
        AzureSTTProvider.Instance,
        AWSTranscribeProvider.Instance,
        AssemblyAIProvider.Instance,
        DeepgramSTTProvider.Instance,
        // API audio generation providers
        ElevenLabsSFXProvider.Instance,
        SunoMusicProvider.Instance,
        UdioMusicProvider.Instance,
        // API voice conversion providers
        ElevenLabsVoiceChangerProvider.Instance,
        // API audio processing providers
        ElevenLabsVoiceIsolatorProvider.Instance,
        DolbyIOProvider.Instance
    ];

    /// <summary>Registers all built-in providers with the AudioProviderRegistry.</summary>
    public static void RegisterAll()
    {
        foreach (IAudioProviderSource source in All)
        {
            AudioProviderRegistry.Register(source);
        }
    }
}
