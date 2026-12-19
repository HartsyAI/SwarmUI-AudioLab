using System.Globalization;
using HartsyInference.Engine.Requests;

namespace Hartsy.Extensions.AudioLab.AudioServices;

/// <summary>A recorded full-duplex conversation to run: the engine request, the user's recording, the silence after it and whether to return both channels.</summary>
public sealed record DuplexRespondArgs(DuplexSpeechRequest Request, AudioClip User, double TailSeconds, bool Stereo);

/// <summary>Maps AudioLab's untyped request args (built by <c>DynamicAudioBackend.BuildEngineArgs</c> and by the
/// <c>AudioAPI</c> endpoints) onto the Engine's typed audio requests. This is the ONLY translation layer between
/// AudioLab and HartsyInference — everything past it is Engine-owned.
///
/// <para>The args dict stays as the interchange because the cloud API handlers (<see cref="IApiEngineHandler"/>)
/// consume the exact same dict; only the local-engine branch converts to typed requests.</para></summary>
public static class AudioEngineRequests
{
    /// <summary>Builds the text-to-speech request. Params AudioLab collects but the Engine's
    /// <see cref="SpeechRequest"/> has no field for (volume, sampling knobs, per-model extras like
    /// <c>speaker_id</c>/<c>qwen3_*</c>/<c>emotion</c>) are dropped here exactly as the old handler dropped
    /// them — the pipelines never read them.</summary>
    public static SpeechRequest Speech(IReadOnlyDictionary<string, object> args)
    {
        string text = AudioIo.Str(args, "text");
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("No text supplied to synthesize.");
        }
        string voice = AudioIo.Str(args, "voice");
        return new SpeechRequest
        {
            Text = text,
            RefText = AudioIo.Str(args, "ref_text"),
            Reference = Clip(args, "reference_audio"),
            // Fish Audio Drama 3: more voice references, and earlier turns to revise (a take's returned "turns").
            References = SpeechTurnJson.Parse(args, "references"),
            History = SpeechTurnJson.Parse(args, "history"),
            // "default" is the API layer's placeholder (ProcessTTS's voice default), not a real voice name.
            Voice = string.IsNullOrEmpty(voice) || voice.Equals("default", StringComparison.OrdinalIgnoreCase) ? null : voice,
            Speed = Number(args, "speed"),
            SpeakerId = Integer(args, "speaker_id"),
            NormalizeLoudness = args.ContainsKey("normalize_loudness") ? Flag(args, "normalize_loudness", true) : null,
            Temperature = Number(args, "temperature"),
            WaveformTemperature = Number(args, "waveform_temp"),
            TopP = Number(args, "top_p"),
            TopK = Integer(args, "top_k"),
            MaxTokens = Integer(args, "max_new_tokens"),
            Emotion = ZonosEmotionVector(AudioIo.Str(args, "emotion")),
            SpeakingRate = Number(args, "speaking_rate"),
            PitchStd = Number(args, "pitch_std"),
            Exaggeration = Number(args, "exaggeration"),
            NfeStep = Integer(args, "nfe_step"),
            CfgScale = Number(args, "cfg_scale"),
            // AuK: voice-design instruction and target length. These two fields exist only on the engine release that
            // adds AuK, so this file does not compile against the currently pinned HartsyInference package.
            Instruction = AudioIo.Str(args, "instruction"),
            DurationSeconds = Number(args, "duration_seconds"),
            // IndexTTS-2: free-text emotion (classified by the engine's bundled QwenEmotion model) and its strength.
            EmotionText = AudioIo.Str(args, "emotion_text") is { Length: > 0 } emotionText ? emotionText : null,
            EmotionAlpha = Number(args, "emotion_alpha"),
            Seed = Seed(args),
        };
    }

    /// <summary>Builds the full-duplex request: the character card, the voice reference and how the model samples, plus the user's recording and the silence to
    /// append after it. Every range is the engine's own; an out-of-range value is clamped here so a slider or an API client cannot reach a refusal after a long load.
    /// Args: <c>card</c>, <c>user_audio</c> (base64, required), <c>reference_audio</c>, <c>guidance</c>, <c>temperature</c>, <c>top_k</c>, <c>top_p</c>,
    /// <c>repetition_penalty</c> (bool), <c>eop_bias</c>, <c>speak_first</c>, <c>max_frames</c>, <c>seed</c>, <c>tail_seconds</c>, <c>stereo</c>.</summary>
    public static DuplexRespondArgs DuplexRespond(IReadOnlyDictionary<string, object> args)
    {
        AudioClip user = Clip(args, "user_audio") ?? throw new ArgumentException("No recording of the user was supplied: add the audio the model should answer.");
        DuplexSpeechRequest defaults = new();
        string card = AudioIo.Str(args, "card");
        if (card.Length > MaxCardCharacters)
        {
            throw new ArgumentException($"The character card is {card.Length} characters; the most is {MaxCardCharacters}.");
        }
        AudioClip reference = Clip(args, "reference_audio");
        if (reference is not null && WavSeconds(reference.Data) is double referenceSeconds && referenceSeconds < MinReferenceSeconds)
        {
            // The engine accepts a clip this short and speaks in a voice made from almost nothing; say so before a load and a run.
            throw new ArgumentException($"The reference voice is {referenceSeconds:0.0} seconds long; use {MinReferenceSeconds:0} seconds to 3 minutes of one clean speaker.");
        }
        int seed = Seed(args);
        DuplexSpeechRequest request = new()
        {
            Card = card,
            Reference = reference,
            Guidance = (float)Math.Clamp(Double(args, "guidance", defaults.Guidance), 1.0, 2.0),
            Temperature = (float)Math.Max(0.0, Double(args, "temperature", defaults.Temperature)),
            TopK = Math.Clamp(Integer(args, "top_k") ?? defaults.TopK, 1, 1000),
            TopP = (float)Math.Clamp(Double(args, "top_p", defaults.TopP), 0.0, 1.0),
            RepetitionPenalty = Flag(args, "repetition_penalty", defaults.RepetitionPenalty),
            EopBias = (float)Math.Clamp(Double(args, "eop_bias", defaults.EopBias), -8.0, 8.0),
            SpeakFirst = Flag(args, "speak_first", defaults.SpeakFirst),
            MaxFrames = Math.Clamp(Integer(args, "max_frames") ?? MaxRespondFrames, 1, MaxRespondFrames),
            Seed = seed == 0 ? defaults.Seed : seed,
        };
        double tail = Math.Clamp(Double(args, "tail_seconds", DefaultTailSeconds), 0.0, MaxTailSeconds);
        return new DuplexRespondArgs(request, user, tail, Flag(args, "stereo", false));
    }

    /// <summary>The longest character card, in characters.</summary>
    public const int MaxCardCharacters = 8000;

    /// <summary>The shortest voice reference, in seconds (the model's own guidance: 3 seconds to 3 minutes; the engine uses the last 3 minutes of a longer clip).</summary>
    public const double MinReferenceSeconds = 3;

    /// <summary>The length of a RIFF/WAVE PCM clip in seconds from its header, or null when the bytes are not a WAV the header can be read from (the engine then decides).</summary>
    internal static double? WavSeconds(byte[] data)
    {
        if (data is null || data.Length < 44 || data[0] != 'R' || data[1] != 'I' || data[2] != 'F' || data[3] != 'F')
        {
            return null;
        }
        int byteRate = 0;
        int position = 12;
        while (position + 8 <= data.Length)
        {
            string id = System.Text.Encoding.ASCII.GetString(data, position, 4);
            long size = BitConverter.ToUInt32(data, position + 4);
            if (id == "fmt " && position + 20 <= data.Length)
            {
                byteRate = BitConverter.ToInt32(data, position + 16);
            }
            else if (id == "data")
            {
                // A streamed file can carry 0 or 0xFFFFFFFF here; the bytes that are there are the answer.
                long bytes = size == 0 || size == 0xFFFFFFFF || position + 8 + size > data.Length ? data.Length - position - 8 : size;
                return byteRate > 0 ? bytes / (double)byteRate : null;
            }
            position += 8 + (int)Math.Min(size + (size & 1), int.MaxValue - position - 8);
        }
        return null;
    }

    /// <summary>The most frames one recorded answer may run: 10 minutes at 133.3 ms. The engine also refuses a recording longer than this before playing it, so
    /// the cap bounds the recording as well as the reply.</summary>
    public const int MaxRespondFrames = 4500;

    /// <summary>The silence appended after a recording when none is asked for: the Generate tab's own default, long enough for the model to finish a short answer.</summary>
    public const double DefaultTailSeconds = 10;

    /// <summary>The longest silence appended after a recording, in seconds (the engine's own limit).</summary>
    public const double MaxTailSeconds = 60;

    /// <summary>Builds the transcription request. <c>task</c> comes from the Whisper provider (transcribe |
    /// translate); other STT providers don't set it. <c>word_timestamps</c> asks for a time span per word, and
    /// <c>align_text</c> (with it) times that known text instead of transcribing. Diarization stays off.</summary>
    public static AudioRequest Transcribe(IReadOnlyDictionary<string, object> args)
    {
        AudioClip audio = Clip(args, "audio_data")
            ?? throw new ArgumentException("No audio supplied to transcribe (the STT audio input is empty).");
        string alignText = AudioIo.Str(args, "align_text");
        return new AudioRequest
        {
            Audio = audio,
            Language = AudioIo.Str(args, "language", "en"),
            Translate = AudioIo.Str(args, "task", "transcribe").Equals("translate", StringComparison.OrdinalIgnoreCase),
            WordTimestamps = Flag(args, "word_timestamps", false),
            AlignText = string.IsNullOrWhiteSpace(alignText) ? null : alignText,
        };
    }

    /// <summary>Builds the music request, including the ACE-Step editing modes selected by <c>task_type</c>.
    /// <c>extract</c> and <c>lego</c> are refused by name: the Engine's <see cref="MusicRequest"/> has no
    /// counterpart, and silently generating plain text-to-music would be worse than an error.</summary>
    public static MusicRequest Music(IReadOnlyDictionary<string, object> args)
    {
        string prompt = AudioIo.Str(args, "prompt");
        string genre = AudioIo.Str(args, "genre");
        // ACE-Step puts the style in genre and (optional) lyrics in prompt, so either alone is enough.
        // ControlFoley scores a video or follows a reference clip with no prompt at all (the official demo's default).
        bool conditioned = !string.IsNullOrEmpty(AudioIo.Str(args, "video_data"))
            || !string.IsNullOrEmpty(AudioIo.Str(args, "controlfoley_reference_audio"));
        if (string.IsNullOrWhiteSpace(prompt) && string.IsNullOrWhiteSpace(genre) && !conditioned)
        {
            throw new ArgumentException("No prompt supplied to generate music.");
        }
        string task = AudioIo.Str(args, "task_type", "text2music");
        if (task.Equals("extract", StringComparison.OrdinalIgnoreCase) || task.Equals("lego", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"ACE-Step '{task}' has no Engine counterpart yet (only text2music, "
                + "cover, repaint, and complete are wired). Falling through to plain text2music would silently "
                + "generate the wrong thing. Switch Task Type back to one of those, or to text2music.");
        }
        AudioClip source = Clip(args, "src_audio");
        double shift = Double(args, "shift", 0d);
        double steps = Double(args, "infer_step", 0d);
        return new MusicRequest
        {
            Prompt = prompt,
            Genre = genre,
            // Null when nothing was sent, so the family's own recipe picks the length (and the bridge caps a long one).
            Duration = Number(args, "duration"),
            Seed = Seed(args),
            // Sentinel 0 = "model default" for shift/steps (the per-variant defaults live in the Engine's loaders).
            Shift = shift > 0 ? shift : null,
            InferSteps = steps > 0 ? (int)steps : null,
            // HeartMuLa sends "cfg_scale"; ACE-Step sends "guidance_scale"; the AudioCraft (MusicGen/AudioGen)
            // shared params send "cfg_coef" — one CFG knob per provider.
            // A cfg_coef of 0 asks for the model default, and the engine refuses a guidance of 0.
            CfgScale = args.ContainsKey("cfg_scale") ? Double(args, "cfg_scale", 1.5)
                : args.ContainsKey("guidance_scale") ? Double(args, "guidance_scale", 7.0)
                : Number(args, "cfg_coef") is double cfgCoef and > 0 ? cfgCoef : null,
            Temperature = args.ContainsKey("temperature") ? Double(args, "temperature", 1.0) : null,
            // YuE sends "topk"; the AudioCraft shared params send "top_k".
            TopK = args.ContainsKey("topk") ? (int)Double(args, "topk", 50)
                : args.ContainsKey("top_k") ? (int)Double(args, "top_k", 250) : null,
            // YuE's sampling knobs; the engine falls back to the reference defaults (0.93 / 1.1) when absent.
            TopP = args.ContainsKey("top_p") ? Double(args, "top_p", 0.93) : null,
            RepetitionPenalty = args.ContainsKey("repetition_penalty") ? Double(args, "repetition_penalty", 1.1) : null,
            // ACE-Step prompt-template metas (upstream SFT_GEN_PROMPT "# Metas" block + lyric language header).
            Bpm = args.ContainsKey("bpm") ? (int)Double(args, "bpm", 120) : null,
            KeyScale = AudioIo.Str(args, "key_scale"),
            TimeSignature = AudioIo.Str(args, "time_signature"),
            VocalLanguage = AudioIo.Str(args, "vocal_language"),
            // ACE-Step base/sft CFG controls.
            InferMethod = AudioIo.Str(args, "infer_method"),
            // Null keeps the recipe's blend (APG).
            GuidanceType = Flag(args, "use_adg", false) ? "adg" : null,
            CfgIntervalStart = Double(args, "cfg_interval_start", 0d),
            CfgIntervalEnd = Double(args, "cfg_interval_end", 1d),
            // ACE-Step 5 Hz LM planner controls.
            LmModel = AudioIo.Str(args, "lm_model"),
            Thinking = Flag(args, "thinking", true),
            // Null when not sent: the recipe fills in ACE-Step's defaults, and ACE Music V1 Flash reads the same fields for its
            // own plan, whose defaults are others.
            LmTemperature = Number(args, "lm_temperature"),
            LmCfgScale = Number(args, "lm_cfg_scale"),
            LmTopK = (int?)Number(args, "lm_top_k"),
            LmTopP = Number(args, "lm_top_p"),
            LmNegativePrompt = AudioIo.Str(args, "lm_negative_prompt"),
            // YuE2's own knobs. Its two passes sample very differently, so the shared Temperature/TopK/TopP/
            // RepetitionPenalty above drive the codec-token pass and the yue2_abc_* set drives the score planner.
            // Each stays null when the key is absent so the engine keeps its release default.
            Yue2Cot = AudioIo.Str(args, "yue2_cot"),
            Yue2Abc = AudioIo.Str(args, "yue2_abc"),
            Yue2AbcTemperature = args.ContainsKey("yue2_abc_temperature") ? Double(args, "yue2_abc_temperature", 0.7) : null,
            Yue2AbcTopP = args.ContainsKey("yue2_abc_top_p") ? Double(args, "yue2_abc_top_p", 0.9) : null,
            Yue2AbcTopK = args.ContainsKey("yue2_abc_top_k") ? (int)Double(args, "yue2_abc_top_k", 30) : null,
            Yue2AbcRepetitionPenalty = args.ContainsKey("yue2_abc_repetition_penalty")
                ? Double(args, "yue2_abc_repetition_penalty", 1.005) : null,
            Yue2AbcMaxTokens = args.ContainsKey("yue2_abc_max_tokens") ? (int)Double(args, "yue2_abc_max_tokens", 4096) : null,
            Yue2AbcPenaltyWindow = args.ContainsKey("yue2_abc_penalty_window")
                ? (int)Double(args, "yue2_abc_penalty_window", 100) : null,
            Yue2PenaltyWindow = args.ContainsKey("yue2_penalty_window") ? (int)Double(args, "yue2_penalty_window", 50) : null,
            Yue2MinTokens = args.ContainsKey("yue2_min_tokens") ? (int)Double(args, "yue2_min_tokens", 200) : null,
            // ACE Music V1 Flash: the whole song in one piece instead of in overlapping windows.
            WholeSong = Flag(args, "whole_song", false),
            // Audio-conditioned editing modes. All three are mutually exclusive; the Engine re-validates.
            Continuation = task.Equals("complete", StringComparison.OrdinalIgnoreCase) ? RequireSource(source, task) : null,
            Repaint = task.Equals("repaint", StringComparison.OrdinalIgnoreCase) ? RequireSource(source, task) : null,
            RepaintStart = Double(args, "repaint_start", 0d),
            RepaintEnd = Double(args, "repaint_end", 0d),
            Cover = task.Equals("cover", StringComparison.OrdinalIgnoreCase) ? RequireSource(source, task) : null,
            CoverStrength = Double(args, "cover_strength", 0.5),
            // ControlFoley: video-to-audio and audio-conditioned generation. A separate reference key keeps ACE-Step's
            // "reference_audio" (which the Engine's reference-audio field reads as a YuE prompt) out of it.
            NegativePrompt = AudioIo.Str(args, "negative_prompt"),
            Video = VideoClipFrom(args),
            MaskAwayClip = Flag(args, "mask_away_clip", false),
            ReferenceAudio = Clip(args, "controlfoley_reference_audio"),
        };
    }

    /// <summary>The source video, from base64 <c>video_data</c> and its container extension <c>video_format</c>; null when absent.</summary>
    private static VideoClip VideoClipFrom(IReadOnlyDictionary<string, object> args)
    {
        string base64 = AudioIo.Str(args, "video_data");
        if (string.IsNullOrEmpty(base64))
        {
            return null;
        }
        string format = AudioIo.Str(args, "video_format");
        return new VideoClip { Data = Convert.FromBase64String(base64), Format = string.IsNullOrWhiteSpace(format) ? null : format.TrimStart('.') };
    }

    /// <summary>Builds the voice-conversion request. RVC's remaining retrieval knobs (<c>index_rate</c>,
    /// <c>rms_mix_rate</c>, <c>protect</c>) have no Engine counterpart and are dropped, as they were before —
    /// <c>f0method</c> now has one (<see cref="VoiceConversionRequest.F0Method"/>).</summary>
    public static VoiceConversionRequest VoiceConversion(IReadOnlyDictionary<string, object> args)
    {
        AudioClip source = Clip(args, "source_audio")
            ?? throw new ArgumentException("No source audio supplied to re-voice.");
        return new VoiceConversionRequest
        {
            Source = source,
            Target = Clip(args, "target_voice"),
            PitchShift = Double(args, "pitch_shift", 0d),
            F0Method = AudioIo.Str(args, "f0method"),
        };
    }

    /// <summary>Builds the stem-separation request. <c>model_name</c> comes from the model's EngineConfig
    /// (htdemucs / htdemucs_6s / …). <c>overlap</c> and <c>shifts</c> have no Engine counterpart.</summary>
    public static FxSeparateRequest Separate(IReadOnlyDictionary<string, object> args)
    {
        AudioClip audio = Clip(args, "audio_data") ?? throw new ArgumentException("No audio supplied to separate.");
        string model = AudioIo.Str(args, "model_name");
        return new FxSeparateRequest
        {
            Audio = audio,
            Model = string.IsNullOrWhiteSpace(model) ? null : model,
            Shifts = Integer(args, "shifts") ?? 0,
            Overlap = Number(args, "overlap"),
            Segment = Number(args, "segment"),
            Seed = Integer(args, "seed") ?? 0,
        };
    }

    /// <summary>Builds the speech-enhancement request.</summary>
    public static FxEnhanceRequest Enhance(IReadOnlyDictionary<string, object> args)
    {
        AudioClip audio = Clip(args, "audio_data") ?? throw new ArgumentException("No audio supplied to enhance.");
        return new FxEnhanceRequest
        {
            Audio = audio,
            Lambd = Number(args, "lambd"),
            Tau = Number(args, "tau"),
            Nfe = Integer(args, "nfe"),
            Solver = AudioIo.Str(args, "solver", ""),
            Seed = Seed(args),
            DenoiseOnly = args.TryGetValue("denoise_only", out object denoiseOnly) && denoiseOnly is true,
        };
    }

    /// <summary>Maps an emotion preset name onto Zonos's 8-way vector, in the reference order
    /// (Happiness, Sadness, Disgust, Fear, Surprise, Anger, Other, Neutral). The engine renormalizes it to
    /// sum 1. Null (unknown/empty preset) leaves the model default in place.</summary>
    private static IReadOnlyList<double>? ZonosEmotionVector(string preset) => (preset ?? "").ToLowerInvariant() switch
    {
        //                   happy  sad   disg  fear  surp  ang   other neut
        "happy" =>        [0.80, 0.02, 0.02, 0.02, 0.05, 0.02, 0.05, 0.02],
        "sad" =>          [0.02, 0.80, 0.02, 0.05, 0.02, 0.02, 0.05, 0.02],
        "disgusted" =>    [0.02, 0.05, 0.80, 0.02, 0.02, 0.05, 0.02, 0.02],
        "fearful" =>      [0.02, 0.05, 0.02, 0.80, 0.05, 0.02, 0.02, 0.02],
        "surprised" =>    [0.05, 0.02, 0.02, 0.05, 0.80, 0.02, 0.02, 0.02],
        "angry" =>        [0.02, 0.05, 0.05, 0.02, 0.02, 0.80, 0.02, 0.02],
        // The reference make_cond_dict default, i.e. "no particular emotion".
        "neutral" =>      [0.3077, 0.0256, 0.0256, 0.0256, 0.0256, 0.0256, 0.2564, 0.3077],
        _ => null,
    };

    /// <summary>The source clip an editing task requires, or a precise error naming what is missing.</summary>
    private static AudioClip RequireSource(AudioClip source, string task)
        => source ?? throw new ArgumentException(
            $"The ACE-Step '{task}' task needs a source clip. Set 'ACE Source Audio' (or switch Task Type back to text2music).");

    /// <summary>Decodes a base64 arg into an Engine clip; null when the arg is absent or empty. The Engine
    /// decodes the container itself, so no ffmpeg pass happens here any more.</summary>
    private static AudioClip Clip(IReadOnlyDictionary<string, object> args, string key)
    {
        string base64 = AudioIo.Str(args, key);
        if (string.IsNullOrEmpty(base64))
        {
            return null;
        }
        return new AudioClip { Data = Convert.FromBase64String(base64) };
    }

    /// <summary>Reads an optional numeric arg (boxed double/int/long/float/string); null when absent.</summary>
    private static double? Number(IReadOnlyDictionary<string, object> args, string key)
    {
        if (!args.TryGetValue(key, out object value) || value is null)
        {
            return null;
        }
        return value switch
        {
            double d => d,
            int i => i,
            long l => l,
            float f => f,
            _ => double.TryParse(value.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out double parsed) ? parsed : null,
        };
    }

    /// <summary>Reads a numeric arg with a fallback.</summary>
    private static double Double(IReadOnlyDictionary<string, object> args, string key, double fallback)
        => Number(args, key) ?? fallback;

    /// <summary>Reads an optional integer arg; null when absent or unparseable.</summary>
    private static int? Integer(IReadOnlyDictionary<string, object> args, string key)
    {
        double? value = Number(args, key);
        return value.HasValue ? (int)Math.Round(value.Value) : null;
    }

    /// <summary>Reads a boolean arg. AudioLab sends these as the strings "true"/"false".</summary>
    private static bool Flag(IReadOnlyDictionary<string, object> args, string key, bool fallback)
    {
        if (!args.TryGetValue(key, out object value) || value is null)
        {
            return fallback;
        }
        return value is bool boxed ? boxed
            : bool.TryParse(value.ToString(), out bool parsed) ? parsed : fallback;
    }

    /// <summary>Reads SwarmUI's seed (a long; -1 = "random") as the int the Engine takes, where 0 means
    /// "leave unset" — so a -1 from Swarm becomes 0 rather than a negative seed.</summary>
    private static int Seed(IReadOnlyDictionary<string, object> args)
    {
        double? raw = Number(args, "seed");
        if (!raw.HasValue || raw.Value < 0)
        {
            return 0;
        }
        return unchecked((int)(long)raw.Value);
    }
}
