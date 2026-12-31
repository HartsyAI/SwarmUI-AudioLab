using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using SwarmUI.Core;

namespace Hartsy.Extensions.AudioLab.AudioModels;

/// <summary>Presentation shared by the selector and scanned models. Rates describe the engine's
/// native audio, before user resampling. Precision describes the main weights, or the named runtime
/// component when one package supplies multiple modes. Preview files are public Hartsy thumbnails.</summary>
internal sealed record AudioCard(string Author, string Format, string Precision, string Cover)
{
    private static readonly Dictionary<string, AudioCard> Catalog = new(StringComparer.OrdinalIgnoreCase)
    {
        ["chatterbox_tts"] = new("Resemble AI", "24 kHz mono", "FP32", "chatterbox_tts"),
        ["bark_tts"] = new("Suno", "24 kHz mono", "FP32", "bark_tts"),
        ["vibevoice_tts"] = new("Microsoft", "24 kHz mono", "BF16", "vibevoice_tts"),
        ["orpheus_tts"] = new("Canopy Labs", "24 kHz mono", "BF16", "orpheus_tts"),
        ["hurston_tts"] = new("Destined AI", "24 kHz mono", "BF16", "hurston_tts"),
        ["kokoro_tts"] = new("hexgrad", "24 kHz mono", "FP32", "kokoro_tts"),
        ["dia_tts"] = new("Nari Labs", "44.1 kHz mono", "FP32", "dia_tts"),
        ["f5_tts"] = new("SWivid", "24 kHz mono", "FP32", "f5_tts"),
        ["csm_tts"] = new("Sesame", "24 kHz mono", "FP16", "csm_tts"),
        ["zonos_tts"] = new("Zyphra", "44.1 kHz mono", "BF16", "zonos_tts"),
        ["cosyvoice_tts"] = new("Alibaba FunAudioLLM", "24 kHz mono", "FP32", "cosyvoice_tts"),
        ["zipvoice_tts"] = new("k2-fsa", "24 kHz mono", "FP32", "zipvoice_tts"),
        ["auk_tts"] = new("Tencent", "24 kHz mono", "BF16", "auk_tts"),
        ["indextts_tts"] = new("Bilibili", "24 kHz mono", "BF16", "indextts_tts"),
        ["indextts2_tts"] = new("Bilibili", "22.05 kHz mono", "FP32", "indextts2_tts"),
        ["neutts_tts"] = new("Neuphonic", "24 kHz mono", "BF16", "neutts_tts"),
        ["pockettts_tts"] = new("Kyutai", "24 kHz mono", "BF16", "pockettts_tts"),
        ["kyutaitts_tts"] = new("Kyutai", "24 kHz mono", "BF16", "kyutaitts_tts"),
        ["fishspeech_tts"] = new("Fish Audio", "44.1 kHz mono", "BF16", "fishspeech_tts"),
        ["fishaudio_tts"] = new("Fish Audio", "44.1 kHz mono", "BF16", "fishaudio_tts"),
        ["fishaudio_drama3_tts/native"] = new("Fish Audio", "44.1 kHz mono", "FP8 to Q8_0", "fishaudio_drama3_tts"),
        ["fishaudio_drama3_tts/q6"] = new("Fish Audio", "44.1 kHz mono", "FP8 to Q6_K", "fishaudio_drama3_tts"),
        ["fishaudio_drama3_tts/int4"] = new("Fish Audio", "44.1 kHz mono", "INT4 to Q4_0", "fishaudio_drama3_tts"),
        ["haru_s2s"] = new("Higurashi AI", "24 kHz mono duplex", "Q8 cache", "haru_s2s"),
        ["breeze_tts"] = new("BreezeBlue", "24 kHz mono", "BF16", "breeze_tts"),
        ["qwen3_tts/1.7B-Base"] = new("Alibaba Qwen", "24 kHz mono", "BF16", "qwen3_tts-1.7b-base"),
        ["qwen3_tts/0.6B-Base"] = new("Alibaba Qwen", "24 kHz mono", "BF16", "qwen3_tts-0.6b-base"),
        ["qwen3_tts/1.7B-CustomVoice"] = new("Alibaba Qwen", "24 kHz mono", "BF16", "qwen3_tts-1.7b-customvoice"),
        ["qwen3_tts/0.6B-CustomVoice"] = new("Alibaba Qwen", "24 kHz mono", "BF16", "qwen3_tts-0.6b-customvoice"),
        ["qwen3_tts/1.7B-VoiceDesign"] = new("Alibaba Qwen", "24 kHz mono", "BF16", "qwen3_tts-1.7b-voicedesign"),
        ["piper_tts"] = new("Piper Voices", "22.05 kHz mono", "FP32", "piper_tts"),
        ["melotts_tts"] = new("MyShell", "44.1 kHz mono", "FP32", "melotts_tts"),
        ["sparktts_tts"] = new("SparkAudio", "16 kHz mono", "FP32", "sparktts_tts"),
        ["styletts2_tts"] = new("yl4579", "24 kHz mono", "FP32", "styletts2_tts"),
        ["whisper_stt/tiny"] = new("OpenAI", "16 kHz mono to text", "FP32", "whisper_stt-tiny"),
        ["whisper_stt/base"] = new("OpenAI", "16 kHz mono to text", "FP32", "whisper_stt-base"),
        ["whisper_stt/small"] = new("OpenAI", "16 kHz mono to text", "FP32", "whisper_stt-small"),
        ["whisper_stt/medium"] = new("OpenAI", "16 kHz mono to text", "FP32", "whisper_stt-medium"),
        ["whisper_stt/large-v2"] = new("OpenAI", "16 kHz mono to text", "FP32", "whisper_stt-large-v2"),
        ["whisper_stt/large-v3"] = new("OpenAI", "16 kHz mono to text", "FP16", "whisper_stt-large-v3"),
        ["whisper_stt/turbo"] = new("OpenAI", "16 kHz mono to text", "FP16", "whisper_stt-turbo"),
        ["whisper_stt/tiny.en"] = new("OpenAI", "16 kHz mono to text", "FP32", "whisper_stt-en"),
        ["whisper_stt/base.en"] = new("OpenAI", "16 kHz mono to text", "FP32", "whisper_stt-en"),
        ["whisper_stt/small.en"] = new("OpenAI", "16 kHz mono to text", "FP32", "whisper_stt-en"),
        ["whisper_stt/medium.en"] = new("OpenAI", "16 kHz mono to text", "FP32", "whisper_stt-en"),
        ["kyutaistt_stt/1b-en-fr"] = new("Kyutai", "24 kHz mono to text", "BF16", "kyutaistt_stt-1b-en-fr"),
        ["kyutaistt_stt/2.6b-en"] = new("Kyutai", "24 kHz mono to text", "BF16", "kyutaistt_stt-2.6b-en"),
        ["moonshine_stt/base"] = new("Useful Sensors", "16 kHz mono to text", "FP32", "moonshine_stt-base"),
        ["moonshine_stt/tiny"] = new("Useful Sensors", "16 kHz mono to text", "FP32", "moonshine_stt-tiny"),
        ["moonshinestreaming_stt/tiny"] = new("Useful Sensors", "16 kHz mono to text", "FP32", "moonshinestreaming_stt-tiny"),
        ["moonshinestreaming_stt/small"] = new("Useful Sensors", "16 kHz mono to text", "FP32", "moonshinestreaming_stt-small"),
        ["moonshinestreaming_stt/medium"] = new("Useful Sensors", "16 kHz mono to text", "FP32", "moonshinestreaming_stt-medium"),
        ["distilwhisper_stt/small.en"] = new("Hugging Face", "16 kHz mono to text", "FP16", "distilwhisper_stt-small.en"),
        ["distilwhisper_stt/large-v3"] = new("Hugging Face", "16 kHz mono to text", "FP16", "distilwhisper_stt-large-v3"),
        ["distilwhisper_stt/large-v3.5"] = new("Hugging Face", "16 kHz mono to text", "FP32", "distilwhisper_stt-large-v3.5"),
        ["sheetsage2_transcribe"] = new("M-A-P", "24 kHz mono to ABC", "BF16", "sheetsage2_transcribe"),
        ["acestep_music/turbo"] = new("ACE Studio", "48 kHz stereo", "BF16", "acestep_music-turbo"),
        ["acestep_music/turbo-shift1"] = new("ACE Studio", "48 kHz stereo", "BF16", "acestep_music-turbo-shift1"),
        ["acestep_music/turbo-shift3"] = new("ACE Studio", "48 kHz stereo", "BF16", "acestep_music-turbo-shift3"),
        ["acestep_music/turbo-continuous"] = new("ACE Studio", "48 kHz stereo", "BF16", "acestep_music-turbo-continuous"),
        ["acestep_music/sft"] = new("ACE Studio", "48 kHz stereo", "BF16", "acestep_music-sft"),
        ["acestep_music/base"] = new("ACE Studio", "48 kHz stereo", "BF16", "acestep_music-base"),
        ["acestep_music/xl-turbo"] = new("ACE Studio", "48 kHz stereo", "BF16", "acestep_music-xl-turbo"),
        ["acestep_music/xl-sft"] = new("ACE Studio", "48 kHz stereo", "BF16", "acestep_music-xl-sft"),
        ["acestep_music/xl-base"] = new("ACE Studio", "48 kHz stereo", "BF16", "acestep_music-xl-base"),
        ["stableaudio_music"] = new("Stability AI", "44.1 kHz stereo", "FP32", "stableaudio_music"),
        ["controlfoley_sfx"] = new("Xiaomi", "44.1 kHz mono", "BF16", "controlfoley_sfx"),
        ["musicgen_music/small"] = new("Meta", "32 kHz mono", "FP32", "musicgen_music-small"),
        ["musicgen_music/medium"] = new("Meta", "32 kHz mono", "FP32", "musicgen_music-medium"),
        ["musicgen_music/large"] = new("Meta", "32 kHz mono", "FP16", "musicgen_music-large"),
        ["audiogen_sfx"] = new("Meta", "16 kHz mono", "FP16", "audiogen_sfx"),
        ["yue_music/en-cot"] = new("M-A-P", "44.1 kHz mono with Vocos, 16 kHz draft", "BF16 weights", "yue_music-en-cot"),
        ["yue_music/en-icl"] = new("M-A-P", "44.1 kHz mono with Vocos, 16 kHz draft", "BF16 weights", "yue_music-en-icl"),
        ["yue_music/zh-cot"] = new("M-A-P", "44.1 kHz mono with Vocos, 16 kHz draft", "BF16 weights", "yue_music-zh-cot"),
        ["yue_music/zh-icl"] = new("M-A-P", "44.1 kHz mono with Vocos, 16 kHz draft", "BF16 weights", "yue_music-zh-icl"),
        ["yue2_music"] = new("M-A-P", "48 kHz stereo", "BF16", "yue2_music"),
        ["groovamusic_music"] = new("inclusionAI", "48 kHz stereo", "Producer", "groovamusic_music"),
        ["acemusicflash_music"] = new("TimeDomain, Inc.", "48 kHz stereo", "INT8", "acemusicflash_music"),
        ["openvoice_clone"] = new("MyShell", "22.05 kHz mono", "FP32", "openvoice_clone"),
        ["rvc_clone"] = new("RVC-Project", "16 kHz input to 48 kHz mono", "FP32", "rvc_clone"),
        ["gptsovits_clone"] = new("RVC-Boss", "32 kHz mono", "FP16", "gptsovits_clone"),
        ["demucs_fx/htdemucs"] = new("Meta", "44.1 kHz stereo stems", "FP16", "demucs_fx-htdemucs"),
        ["demucs_fx/htdemucs_6s"] = new("Meta", "44.1 kHz stereo stems", "FP16", "demucs_fx-htdemucs_6s"),
        ["deformer_fx"] = new("Meta", "44.1 kHz stereo stems", "FP32", "deformer_fx"),
        ["resemble_enhance_fx"] = new("Resemble AI", "44.1 kHz mono", "FP16", "resemble_enhance_fx"),
        ["heartlib_music/3b-hny"] = new("HeartMuLa", "48 kHz mono", "BF16 LM", "heartlib_music-3b-hny"),
        ["heartlib_music/3b-hny-q8"] = new("HeartMuLa", "48 kHz mono", "Q8 LM", "heartlib_music-3b-hny"),
        ["heartlib_music/3b-hny-q4"] = new("HeartMuLa", "48 kHz mono", "Q4 LM", "heartlib_music-3b-hny"),
        ["heartlib_music/3b-base"] = new("HeartMuLa", "48 kHz mono", "BF16 LM", "heartlib_music-3b-base"),
        ["heartlib_music/3b-base-q8"] = new("HeartMuLa", "48 kHz mono", "Q8 LM", "heartlib_music-3b-base"),
        ["heartlib_music/3b-base-q4"] = new("HeartMuLa", "48 kHz mono", "Q4 LM", "heartlib_music-3b-base"),
        ["heartlib_music/3b-rl"] = new("HeartMuLa", "48 kHz mono", "BF16 LM", "heartlib_music-3b-rl"),
        ["heartlib_music/3b-rl-q8"] = new("HeartMuLa", "48 kHz mono", "Q8 LM", "heartlib_music-3b-rl"),
        ["heartlib_music/3b-rl-q4"] = new("HeartMuLa", "48 kHz mono", "Q4 LM", "heartlib_music-3b-rl"),
        ["minimax_music3/base"] = new("MiniMax", "44.1 kHz stereo", "FP32/BF16", "minimax_music3"),
        ["minimax_music3/q8"] = new("MiniMax", "44.1 kHz stereo", "Q8_0 LM", "minimax_music3"),
        ["minimax_music3/q4"] = new("MiniMax", "44.1 kHz stereo", "Q4_K LM", "minimax_music3"),
    };

    private static AudioLab _extension;

    internal static void Register(AudioLab extension)
    {
        foreach (string asset in Catalog.Values.Select(card => card.Asset).Distinct())
        {
            extension.OtherAssets.Add(asset);
        }
        _extension = extension;
    }

    internal string Asset => $"Assets/previews/{Cover}.webp";

    internal string Preview => _extension is null ? "imgs/model_placeholder.jpg" : WebServer.FormatExtensionFileURL(_extension, Asset);

    internal static AudioCard For(string provider, string id)
    {
        // Streaming uses the same OpenAI checkpoint as the matching batch row.
        string source = provider == "whisperstreaming_stt" ? "whisper_stt" : provider;
        return Catalog.GetValueOrDefault($"{source}/{id}") ?? Catalog.GetValueOrDefault(source);
    }

    internal string Details(AudioModelDefinition row)
    {
        string memory = row.EstimatedVram.StartsWith("CPU", StringComparison.Ordinal) ? row.EstimatedVram : $"VRAM {row.EstimatedVram}";
        string size = row.EstimatedSize.Contains("download") ? row.EstimatedSize : $"{row.EstimatedSize} download";
        return $"{Format} | {Precision} | {size} | {memory}";
    }
}
