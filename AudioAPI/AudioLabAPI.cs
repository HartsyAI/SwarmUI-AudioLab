using System.IO;
using System.Net.WebSockets;
using Hartsy.Extensions.AudioLab.AudioBackends;
using Hartsy.Extensions.AudioLab.AudioModels;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using Hartsy.Extensions.AudioLab.WebAPI.Models;
using Newtonsoft.Json.Linq;
using SwarmUI.Accounts;
using SwarmUI.Backends;
using SwarmUI.Core;
using SwarmUI.Utils;
using SwarmUI.WebAPI;

namespace Hartsy.Extensions.AudioLab.AudioAPI;

/// <summary>Permission definitions for the AudioLab API endpoints.</summary>
public static class AudioLabPermissions
{
    /// <summary>Permission group for all AudioLab API operations.</summary>
    public static readonly PermInfoGroup AudioLabPermGroup = new("AudioLab", "Permissions related to AudioLab functionality for API calls and voice processing.");

    /// <summary>Permission for processing audio through any provider.</summary>
    public static readonly PermInfo PermProcessAudio = Permissions.Register(new("audio_process", "Process Audio", "Allows processing of audio through any audio provider.", PermissionDefault.POWERUSERS, AudioLabPermGroup));

    /// <summary>Permission for managing audio backend providers.</summary>
    public static readonly PermInfo PermManageBackends = Permissions.Register(new("audio_manage_backends", "Manage Audio Backends", "Allows managing audio backend providers.", PermissionDefault.POWERUSERS, AudioLabPermGroup));

    /// <summary>Permission for checking audio provider status.</summary>
    public static readonly PermInfo PermCheckStatus = Permissions.Register(new("audio_check_status", "Check Audio Status", "Allows checking the status of audio providers.", PermissionDefault.POWERUSERS, AudioLabPermGroup));
}

/// <summary>AudioLab API endpoints — provider-aware audio processing.</summary>
[API.APIClass("AudioLab API with provider-based audio processing")]
public static class AudioLabAPI
{
    /// <summary>Cap on any single string arg to ProcessAudio: 64 MB of base64 (~48 MB decoded), well above any
    /// realistic reference clip while still rejecting a runaway payload.</summary>
    public const int MaxArgStringLength = 64 * 1024 * 1024;

    /// <summary>Cap on the known text handed to a word aligner (lyrics, a script): the clip it is timed against
    /// has to fit a single 30-second model window, so anything near this is already far past useful.</summary>
    public const int MaxAlignTextLength = 20_000;

    /// <summary>Registers all API endpoints.</summary>
    public static void Register()
    {
        try
        {
            API.RegisterAPICall(ProcessAudio, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(ProcessSTT, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(AudioLabAlignLyrics, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(ProcessTTS, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(AudioLabSpeakRaw, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(AudioLabListEngines, false, AudioLabPermissions.PermCheckStatus);
            API.RegisterAPICall(AudioLabInstallEngine, true, AudioLabPermissions.PermManageBackends);
            API.RegisterAPICall(AudioLabInstallAllModels, true, AudioLabPermissions.PermManageBackends);
            API.RegisterAPICall(AudioLabUninstallEngine, true, AudioLabPermissions.PermManageBackends);
            API.RegisterAPICall(AudioLabRemoveAllModels, true, AudioLabPermissions.PermManageBackends);
            API.RegisterAPICall(AudioLabPlanScore, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(AudioLabTranscribeScore, false, AudioLabPermissions.PermProcessAudio);
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Failed to register API endpoints: {ex.Message}");
            throw;
        }
    }

    #region Generic Provider Processing

    /// <summary>Process audio through a specific provider. Takes provider_id and routes to the correct engine.</summary>
    public static async Task<JObject> ProcessAudio(Session session, JObject input)
    {
        try
        {
            string providerId = input["provider_id"]?.ToString();
            if (string.IsNullOrEmpty(providerId))
            {
                return AudioLab.CreateErrorResponse("provider_id is required", "missing_provider");
            }

            AudioProviderDefinition provider = AudioProviderRegistry.GetById(providerId);
            if (provider == null)
            {
                return AudioLab.CreateErrorResponse($"Unknown provider: {providerId}", "unknown_provider");
            }

            if (input["args"] is not JObject argsObj || !argsObj.Properties().Any())
            {
                return AudioLab.CreateErrorResponse("args is required and must be a non-empty object", "missing_args");
            }
            Dictionary<string, object> args = [];
            foreach (JProperty prop in argsObj.Properties())
            {
                // This endpoint is a generic passthrough, so it can't validate per-provider shapes — but an
                // oversized base64 blob must be rejected before it reaches a provider or an upstream API, at any
                // depth: a multi-speaker call nests its reference clips in an array of turns.
                IEnumerable<JToken> values = prop.Value is JContainer container ? container.DescendantsAndSelf() : [prop.Value];
                JToken oversized = values.FirstOrDefault(static t => t?.Type == JTokenType.String && ((string)t).Length > MaxArgStringLength);
                if (oversized is not null)
                {
                    return AudioLab.CreateErrorResponse(
                        $"{oversized.Path} is {((string)oversized).Length / (1024 * 1024)} MB, over the {MaxArgStringLength / (1024 * 1024)} MB limit for a single argument.",
                        "arg_too_large");
                }
                args[prop.Name] = prop.Value?.ToObject<object>();
            }

            JObject result = await AudioEngineBridge.ProcessAsync(provider.Id, args, default);
            return result;
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("Audio processing failed", "processing_error", ex);
        }
    }

    #endregion

    #region Speech

    /// <summary>Process Speech-to-Text. <c>word_timestamps</c> adds a time span per word to the response, and
    /// <c>align_text</c> (with it) times that known text instead of transcribing.</summary>
    public static async Task<JObject> ProcessSTT(Session session, JObject input)
    {
        try
        {
            STTRequest request = ParseSTTRequest(input, session.ID);
            long sttStart = Environment.TickCount64;
            JObject result = await TranscribeAsync(session, request.AudioData, request.Language,
                input["task"]?.ToString(), input["provider_id"]?.ToString(), input["model"]?.ToString(),
                AudioIo.ReadFlag(input["word_timestamps"]), input["align_text"]?.ToString());

            if (result["success"]?.Value<bool>() == true)
            {
                STTResponse response = new()
                {
                    Success = true,
                    Transcription = result["text"]?.ToString() ?? "",
                    Confidence = result["confidence"]?.Value<float>() ?? 0f,
                    Words = result["words"] as JArray ?? [],
                    Duration = (double?)result["duration"] ?? 0,
                    Language = request.Language,
                    ProcessingTime = (Environment.TickCount64 - sttStart) / 1000.0,
                    SessionId = session.ID
                };
                return response.ToJObject();
            }
            return result;
        }
        catch (ArgumentException ex)
        {
            return AudioLab.CreateErrorResponse("Invalid STT request parameters", "invalid_request", ex);
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("STT processing failed", "processing_error", ex);
        }
    }

    /// <summary>Times the words of a vocal clip with whichever speech models the caller names: with <c>lyrics</c>
    /// only the aligner (<c>align_provider_id</c>, <c>align_model</c>; Whisper by default) runs; without them
    /// <c>stt_provider_id</c> and <c>stt_model</c> transcribe, and a transcriber that cannot time words has its text
    /// timed by the aligner. See <see cref="LyricsAlignment"/>.</summary>
    public static async Task<JObject> AudioLabAlignLyrics(Session session, JObject input)
    {
        try
        {
            string audio = input["audio_data"]?.ToString() ?? "";
            string language = input["language"]?.ToString() ?? AudioConfiguration.DefaultLanguage;
            if (string.IsNullOrWhiteSpace(audio))
            {
                return AudioLab.CreateErrorResponse("No audio supplied to align", "invalid_request");
            }
            if (audio.Length > MaxArgStringLength)
            {
                return AudioLab.CreateErrorResponse(
                    $"The audio is {audio.Length / (1024 * 1024)} MB encoded, over the {MaxArgStringLength / (1024 * 1024)} MB limit. Align a shorter section.",
                    "arg_too_large");
            }
            if (string.IsNullOrWhiteSpace(language))
            {
                language = AudioConfiguration.DefaultLanguage;
            }
            return await LyricsAlignment.RunAsync(input, call =>
                TranscribeAsync(session, audio, language, null, call.ProviderId, call.Model, call.WordTimestamps, call.AlignText));
        }
        catch (ArgumentException ex)
        {
            return AudioLab.CreateErrorResponse("Invalid lyrics alignment request", "invalid_request", ex);
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("Lyrics alignment failed", "processing_error", ex);
        }
    }

    /// <summary>One speech-to-text call through the provider registry: the named provider (the first STT provider
    /// when none is named) and its model variant, returning the provider's result or an error response.</summary>
    private static async Task<JObject> TranscribeAsync(Session session, string audioData, string language, string task,
        string providerId, string model, bool wordTimestamps, string alignText)
    {
        if (alignText is not null && alignText.Length > MaxAlignTextLength)
        {
            return AudioLab.CreateErrorResponse(
                $"The text to align is {alignText.Length} characters, over the {MaxAlignTextLength} limit. It has to fit one 30-second window anyway.",
                "arg_too_large");
        }
        AudioProviderDefinition sttProvider = !string.IsNullOrEmpty(providerId)
            ? AudioProviderRegistry.GetById(providerId)
            : AudioProviderRegistry.GetByCategory(AudioCategory.STT).FirstOrDefault();

        if (sttProvider == null)
        {
            return AudioLab.CreateErrorResponse("No STT provider available", "no_provider");
        }

        Dictionary<string, object> args = new()
        {
            ["audio_data"] = audioData,
            ["language"] = language
        };
        // Whisper's task (transcribe or translate), under the key the generate path sends it as
        if (!string.IsNullOrWhiteSpace(task))
        {
            args["task"] = task;
        }
        // Known text is only used by the engine alongside word timestamps (it ignores it otherwise and would
        // silently transcribe instead), so asking to align it asks for word timestamps too.
        if (!string.IsNullOrWhiteSpace(alignText))
        {
            args["align_text"] = alignText;
            wordTimestamps = true;
        }
        if (wordTimestamps)
        {
            args["word_timestamps"] = true;
        }
        // A requested model used to be read off the request and then dropped on the floor: whatever the
        // caller asked for, the engine got no variant and loaded the provider's default. Tiny and turbo are
        // a factor of twenty apart in cost, so silently ignoring the choice is not a small thing — it is
        // the difference between a transcription that keeps up with a conversation and one that does not.
        // The variant travels as __model_id, the same key the generate path injects.
        if (!string.IsNullOrWhiteSpace(model))
        {
            AudioModelDefinition chosen = sttProvider.Models
                .FirstOrDefault(m => m.Id.Equals(model, StringComparison.OrdinalIgnoreCase));
            if (chosen is null)
            {
                return AudioLab.CreateErrorResponse(
                    $"'{model}' is not a model of '{sttProvider.Id}'. Available: "
                    + string.Join(", ", sttProvider.Models.Select(m => m.Id)) + ".",
                    "unknown_model");
            }
            args["__model_id"] = chosen.Id;
        }

        return await AudioEngineBridge.ProcessAsync(sttProvider.Id, args, default);
    }

    /// <summary>Process Text-to-Speech (backward compatible).</summary>
    /// <summary>Synthesizes speech and writes it as raw 16 kHz mono 16-bit PCM, returning a URL the caller
    /// fetches with a plain GET.
    ///
    /// <para>Exists for voice satellites. <see cref="ProcessTTS"/> returns a whole WAV base64-encoded inside a
    /// JSON envelope, and never reports the sample rate it synthesized at; a microcontroller with a few hundred
    /// KB of RAM cannot buffer 320 KB of base64 to recover 240 KB of audio, and would have to parse the WAV's
    /// <c>fmt </c> chunk to find out what rate it got. Here the rate is fixed by the server, the container is
    /// gone, and the body is bytes the device can feed straight to its DAC.</para>
    ///
    /// <para>Two steps on purpose: SwarmUI's API layer returns JSON, so this returns a URL under
    /// <c>/Audio/</c>, which serves raw bytes with a <c>Content-Length</c> and needs no session id. That second
    /// request is the one shaped for a small HTTP client.</para>
    ///
    /// <para>Request: <c>{ text (required), provider_id?, voice?, language?, volume?, sample_rate? }</c>.
    /// Response: <c>{ success, url, sample_rate, channels, bits_per_sample, samples, duration }</c>.</para></summary>
    public static async Task<JObject> AudioLabSpeakRaw(Session session, JObject input)
    {
        try
        {
            string text = input["text"]?.ToString();
            if (string.IsNullOrWhiteSpace(text))
            {
                return AudioLab.CreateErrorResponse("text is required.", "invalid_request");
            }
            int targetRate = input["sample_rate"]?.Value<int>() ?? 16000;
            if (targetRate is < 8000 or > 48000)
            {
                return AudioLab.CreateErrorResponse("sample_rate must be between 8000 and 48000.", "invalid_request");
            }
            string requestedProvider = input["provider_id"]?.ToString();
            // Default to Piper: it is the CPU-fastest TTS here, and its native 22.05 kHz is resampled below
            // anyway, so nothing is gained by picking a higher-rate model for a device that wants 16 kHz.
            AudioProviderDefinition provider = !string.IsNullOrEmpty(requestedProvider)
                ? AudioProviderRegistry.GetById(requestedProvider)
                : AudioProviderRegistry.GetById("piper_tts") ?? AudioProviderRegistry.GetByCategory(AudioCategory.TTS).FirstOrDefault();
            if (provider is null)
            {
                return AudioLab.CreateErrorResponse($"No TTS provider available (requested: '{requestedProvider}')", "no_provider");
            }

            // A voice satellite sends text and nothing else, so this route has to produce audio with no
            // parameters at all — and the generic "default" sentinel does not survive the trip for Piper.
            // When no concrete voice is named, the engine model token falls back to AudioLab's model id
            // ("piper"), and since Piper's weights are selected BY the voice, the engine then looks for a
            // voice literally called piper and fails with
            //   HuggingFace file not found: rhasspy/piper-voices/piper.onnx
            // Naming the voice explicitly is what makes an unparameterised request work. Verified against a
            // real install 2026-09-05: with "default" every call failed, with this value the same call
            // returned 1.20s of non-silent 16 kHz mono. Piper only — the zero-shot providers accept the
            // sentinel and pick their own speaker, so leave those alone. AudioConfiguration.ResolveVoice is
            // the one place this substitution happens now (see ProcessTTS, SpeakStreamRoute and
            // VoiceTurnOrchestrator for the other three callers that share it).
            string voice = AudioConfiguration.ResolveVoice(input["voice"]?.ToString(), provider.Id);
            Dictionary<string, object> args = new()
            {
                ["text"] = text,
                ["voice"] = voice,
                ["language"] = input["language"]?.ToString() ?? AudioConfiguration.DefaultLanguage,
                ["volume"] = input["volume"]?.Value<double>() ?? 1.0
            };
            // Hurston-1 steers its accent and voice through "instruction", which only the generate path filled in;
            // the raw route dropped it, so every accent and character voice came out as the default voice.
            if (provider.Id == "hurston_tts" && !string.IsNullOrWhiteSpace(input["voice"]?.ToString()))
            {
                args["instruction"] = input["voice"].ToString();
            }
            JObject result = await AudioEngineBridge.ProcessAsync(provider.Id, args, default);
            if (result["success"]?.Value<bool>() != true)
            {
                return result;
            }
            string base64 = result["audio_data"]?.ToString();
            if (string.IsNullOrEmpty(base64))
            {
                return AudioLab.CreateErrorResponse("The TTS provider returned no audio.", "no_audio");
            }

            byte[] wav = Convert.FromBase64String(base64);
            byte[] pcm = AudioIo.SpeechPcm(wav, targetRate);

            string dir = Path.Combine(Utilities.CombinePathWithAbsolute(Environment.CurrentDirectory, Program.DataDir, "Audio"), "tts");
            Directory.CreateDirectory(dir);
            SweepOldClips(dir);
            string name = $"{Guid.NewGuid():N}.raw";
            await File.WriteAllBytesAsync(Path.Combine(dir, name), pcm);

            return new JObject
            {
                ["success"] = true,
                ["url"] = $"Audio/tts/{name}",
                ["sample_rate"] = targetRate,
                ["channels"] = 1,
                ["bits_per_sample"] = 16,
                ["samples"] = pcm.Length / 2,
                ["duration"] = (double)(pcm.Length / 2) / targetRate
            };
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] SpeakRaw failed: {ex.ReadableString()}");
            return AudioLab.CreateErrorResponse(ex.Message, "tts_error");
        }
    }

    /// <summary>Deletes clips older than an hour. These are one-shot handoffs — the device fetches immediately
    /// and never again — so without this the directory grows without bound for the life of the install.</summary>
    private static void SweepOldClips(string dir)
    {
        try
        {
            DateTime cutoff = DateTime.UtcNow.AddHours(-1);
            foreach (string file in Directory.EnumerateFiles(dir, "*.raw"))
            {
                if (File.GetLastWriteTimeUtc(file) < cutoff) File.Delete(file);
            }
        }
        catch (Exception ex)
        {
            // A clip we failed to delete is clutter, not a reason to fail the request that is about to succeed.
            Logs.Debug($"[AudioLab] Could not sweep old TTS clips: {ex.Message}");
        }
    }

    /// <summary>Generation knobs that <see cref="ProcessTTS"/> forwards when the caller sends them: the scalar keys
    /// <c>AudioEngineRequests.Speech</c> reads. <c>instruction</c> is left to the Hurston branch in ProcessTTS.
    /// <c>references</c> and <c>history</c> are left out: they carry nested base64 clips, and this endpoint has no
    /// size guard for them (ProcessAudio has one).</summary>
    private static readonly string[] TtsKnobKeys =
    [
        "seed", "nfe_step", "cfg_scale", "temperature", "top_p", "top_k", "waveform_temp", "max_new_tokens",
        "speed", "speaker_id", "normalize_loudness", "speaking_rate", "pitch_std", "exaggeration", "emotion",
        "emotion_text", "emotion_alpha", "duration_seconds",
    ];

    /// <summary>Copies the generation knobs a ProcessTTS caller sent into the provider args. A key is forwarded only
    /// when the caller sent a non-null value, so a request that names no knob reaches the provider as it did before.
    /// A top-level <c>speed</c> wins over <c>options.speed</c>, and the option's 1.0 default is never forwarded.</summary>
    internal static void ForwardTtsKnobs(JObject input, IDictionary<string, object> args)
    {
        foreach (string key in TtsKnobKeys)
        {
            if (input[key] is JToken value && value.Type != JTokenType.Null)
            {
                args[key] = value.ToObject<object>();
            }
        }
        if (!args.ContainsKey("speed") && input["options"] is JObject options
            && options["speed"] is JToken optionSpeed && optionSpeed.Type != JTokenType.Null)
        {
            args["speed"] = optionSpeed.ToObject<object>();
        }
    }

    public static async Task<JObject> ProcessTTS(Session session, JObject input)
    {
        try
        {
            TTSRequest request = ParseTTSRequest(input, session.ID);

            string requestedProvider = input["provider_id"]?.ToString();
            Logs.Debug($"[AudioLab] ProcessTTS: requested provider_id='{requestedProvider}'");
            AudioProviderDefinition ttsProvider = !string.IsNullOrEmpty(requestedProvider)
                ? AudioProviderRegistry.GetById(requestedProvider)
                : AudioProviderRegistry.GetByCategory(AudioCategory.TTS).FirstOrDefault();

            if (ttsProvider == null)
            {
                return AudioLab.CreateErrorResponse($"No TTS provider available (requested: '{requestedProvider}')", "no_provider");
            }
            Logs.Info($"[AudioLab] ProcessTTS: routing to provider '{ttsProvider.Id}' ({ttsProvider.Name}).");

            // ParseTTSRequest defaults an unparameterised request's Voice to the generic "default" sentinel
            // (AudioConfiguration.DefaultVoice), which every zero-shot provider is fine receiving -- but Piper's
            // weights ARE the voice, so "default" cannot survive the trip to the Engine: with no real voice
            // named, the Engine's selector falls back to its bare catalog token ("piper") and 404s trying to
            // fetch "piper.onnx" from rhasspy/piper-voices (there is no such file -- every real voice there is
            // "<lang>/<lang_REGION>/<name>/<quality>/<lang_REGION>-<name>-<quality>.onnx"). ResolveVoice is the
            // one place every TTS entry point substitutes a real default for Piper; AudioLabSpeakRaw,
            // SpeakStreamRoute and VoiceTurnOrchestrator already relied on it (or its inline equivalent) --
            // this endpoint was the one call site that forwarded the sentinel unresolved.
            string voice = AudioConfiguration.ResolveVoice(request.Voice, ttsProvider.Id);
            Dictionary<string, object> args = new()
            {
                ["text"] = request.Text,
                ["voice"] = voice,
                ["language"] = request.Language,
                ["volume"] = request.Volume
            };
            // Hurston-1 reads its accent and voice description from "instruction" (see AudioLabSpeakRaw).
            if (ttsProvider.Id == "hurston_tts" && !string.IsNullOrWhiteSpace(request.Voice) && request.Voice != "default")
            {
                args["instruction"] = request.Voice;
            }
            // Forward the zero-shot voice reference so cloning providers (F5, VibeVoice, …) can actually run
            // via the API — the TtsHandler reads args["reference_audio"] (base64 WAV) + args["ref_text"].
            if (input["reference_audio"] is JToken refAudio && refAudio.Type != JTokenType.Null)
                args["reference_audio"] = refAudio.ToString();
            if (input["ref_text"] is JToken refText && refText.Type != JTokenType.Null)
                args["ref_text"] = refText.ToString();
            // Sampling and diffusion knobs (seed, cfg_scale, nfe_step, ...) reach the Engine only if they are forwarded here.
            ForwardTtsKnobs(input, args);

            long ttsStart = Environment.TickCount64;
            JObject result = await AudioEngineBridge.ProcessAsync(ttsProvider.Id, args, default);

            if (result["success"]?.Value<bool>() == true)
            {
                TTSResponse response = new()
                {
                    Success = true,
                    AudioData = result["audio_data"]?.ToString() ?? "",
                    Text = request.Text,
                    Voice = voice,
                    Language = request.Language,
                    Volume = request.Volume,
                    Duration = result["duration"]?.Value<double>() ?? 0,
                    ProcessingTime = (Environment.TickCount64 - ttsStart) / 1000.0,
                    SessionId = session.ID
                };
                return response.ToJObject();
            }
            return result;
        }
        catch (ArgumentException ex)
        {
            return AudioLab.CreateErrorResponse("Invalid TTS request parameters", "invalid_request", ex);
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("TTS processing failed", "processing_error", ex);
        }
    }
    #endregion

    #region Score planning and transcription

    /// <summary>Plans a YuE2 score without rendering it, or reports what the context leaves for audio.
    ///
    /// <para>The model composes in two passes and the score is the only editable artifact it exposes, so
    /// planning alone turns the edit loop from minutes into seconds. Arguments here are ENGINE names, not the
    /// T2I parameter names the Generate path uses: <c>genre</c> carries the style, <c>prompt</c> the lyrics.</para>
    ///
    /// <para>Planning loads a model on the GPU and requires audio processing permission.</para></summary>
    public static async Task<JObject> AudioLabPlanScore(Session session, JObject input)
    {
        try
        {
            string providerId = input["provider_id"]?.ToString();
            if (string.IsNullOrWhiteSpace(providerId))
            {
                providerId = "yue2_music";
            }
            AudioProviderDefinition provider = AudioProviderRegistry.GetById(providerId);
            if (provider is null)
            {
                return AudioLab.CreateErrorResponse($"Unknown audio provider '{providerId}'.", "no_provider");
            }
            string style = input["style"]?.ToString() ?? "";
            string lyrics = input["lyrics"]?.ToString() ?? "";
            if (string.IsNullOrWhiteSpace(style) && string.IsNullOrWhiteSpace(lyrics))
            {
                return AudioLab.CreateErrorResponse(
                    "A style or some lyrics are needed before a score can be planned.", "no_prompt");
            }
            bool budgetOnly = input["budget_only"]?.Value<bool>() == true;
            Dictionary<string, object> args = new()
            {
                ["genre"] = style,
                ["prompt"] = lyrics,
            };
            // No length means the model's own default (the bridge also caps one past its limit).
            if (input["duration"]?.Value<double>() is double duration)
            {
                args["duration"] = duration;
            }
            if (input["seed"]?.Value<long>() is long seed && seed >= 0)
            {
                args["seed"] = seed;
            }
            string cot = input["cot"]?.ToString();
            if (!string.IsNullOrWhiteSpace(cot))
            {
                args["yue2_cot"] = cot;
            }
            // Only the budget question carries a score; asking the planner for one while handing it the answer
            // would skip the planning pass and return the score it was given.
            if (budgetOnly && input["abc"]?.ToString() is string abc && !string.IsNullOrWhiteSpace(abc))
            {
                args["yue2_abc"] = abc;
            }
            string requestedModel = input["model"]?.ToString();
            if (!string.IsNullOrWhiteSpace(requestedModel))
            {
                AudioModelDefinition chosen = provider.Models
                    .FirstOrDefault(m => m.Id.Equals(requestedModel, StringComparison.OrdinalIgnoreCase));
                if (chosen is null)
                {
                    return AudioLab.CreateErrorResponse(
                        $"'{requestedModel}' is not a model of '{provider.Id}'.", "unknown_model");
                }
                args["__model_id"] = chosen.Id;
            }
            return await (budgetOnly ? AudioEngineBridge.ScoreBudgetAsync(provider.Id, args, default)
                : AudioEngineBridge.PlanScoreAsync(provider.Id, args, default));
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Score planning failed: {ex}");
            return AudioLab.CreateErrorResponse(ex.Message, "plan_failed");
        }
    }

    /// <summary>Reads the score out of a recording: melody, chords, key, meter and tempo as ABC.
    ///
    /// <para>Returns both renderings of the one transcription. They are not a substitution apart — a bar
    /// carrying a chord symbol cannot fold into a multi-bar rest, and a chord change inside a held note splits
    /// it into tied parts — so the melody form a cover renders from has to come from the model, not from
    /// deleting quoted text. The decode is the entire cost and serializing is free, so both come back.</para>
    ///
    /// <para>Guarded by the audio-processing permission, like every other endpoint that loads a model and runs
    /// the GPU.</para></summary>
    public static async Task<JObject> AudioLabTranscribeScore(Session session, JObject input)
    {
        try
        {
            string audioData = input["audio_data"]?.ToString() ?? "";
            if (string.IsNullOrWhiteSpace(audioData))
            {
                return AudioLab.CreateErrorResponse("No audio was sent to transcribe.", "no_audio");
            }
            if (audioData.Length > MaxArgStringLength)
            {
                return AudioLab.CreateErrorResponse(
                    $"The audio is {audioData.Length / (1024 * 1024)} MB encoded, over the {MaxArgStringLength / (1024 * 1024)} MB limit. Transcribe a shorter section.",
                    "arg_too_large");
            }
            string providerId = input["provider_id"]?.ToString();
            if (string.IsNullOrWhiteSpace(providerId))
            {
                providerId = "sheetsage2_transcribe";
            }
            AudioProviderDefinition provider = AudioProviderRegistry.GetById(providerId);
            if (provider is null)
            {
                return AudioLab.CreateErrorResponse($"Unknown audio provider '{providerId}'.", "no_provider");
            }
            Dictionary<string, object> args = new()
            {
                ["audio_data"] = audioData,
            };
            string requestedModel = input["model"]?.ToString();
            if (!string.IsNullOrWhiteSpace(requestedModel))
            {
                AudioModelDefinition chosen = provider.Models
                    .FirstOrDefault(m => m.Id.Equals(requestedModel, StringComparison.OrdinalIgnoreCase));
                if (chosen is null)
                {
                    return AudioLab.CreateErrorResponse(
                        $"'{requestedModel}' is not a model of '{provider.Id}'.", "unknown_model");
                }
                args["__model_id"] = chosen.Id;
            }
            JObject result = await AudioEngineBridge.TranscribeScoreAsync(provider.Id, args, default);
            ReleaseAfterScore(input, result, AudioEngineBridge.IdleRelease);
            return result;
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Score transcription failed: {ex}");
            return AudioLab.CreateErrorResponse(ex.Message, "transcribe_failed");
        }
    }

    /// <summary>A refused score request may never have loaded its model. The release affects every
    /// idle audio pipeline, so only attempt it after a successful transcription.</summary>
    internal static void ReleaseAfterScore(JObject input, JObject result, IdleModelReleaser idle)
    {
        if (result["success"]?.Value<bool>() == true && input["unload_after"]?.Value<bool>() == true)
        {
            AudioEngineBridge.FreeMemory(idle);
        }
    }

    #endregion

    #region Engine Management

    /// <summary>Lists all available audio engines with their install status, metadata, and dependencies.
    /// Uses AllBackends instead of RunningBackendsOfType so installed engines are visible
    /// even while the backend is still starting (LOADING state).</summary>
    public static async Task<JObject> AudioLabListEngines(Session session, JObject input)
    {
        try
        {
            DynamicAudioBackend backend = Program.Backends.AllBackends.Values
                .Select(b => b.AbstractBackend as DynamicAudioBackend)
                .FirstOrDefault(b => b is not null);
            IReadOnlySet<string> installedIds = backend?.GetInstalledEngineIds() ?? new HashSet<string>();

            JArray engines = [];
            foreach (AudioProviderDefinition provider in AudioProviderRegistry.All)
            {
                bool available = !provider.NotImplemented;
                string unavailableNote = provider.NotImplemented
                    ? "Not built in the C# engine yet."
                    : "";


                // Build models list
                JArray models = [];
                foreach (AudioModelDefinition modelDef in provider.Models)
                {
                    models.Add(new JObject
                    {
                        ["id"] = modelDef.Id,
                        ["name"] = modelDef.Name,
                        ["description"] = modelDef.Description,
                        ["install_issue"] = HartsyRepacks.InstallIssue(provider.Id, modelDef.Id),
                        ["managed"] = HartsyInstaller.HasRecord(provider.Id, modelDef.Id),
                        ["conditioning"] = provider.Id == "controlfoley_sfx" ? new JArray(HartsyInstaller.FoleyOptions(modelDef.Id)) : null,
                        // The model's Hartsy card, which installs download from; null until one is published.
                        ["hartsy_url"] = HartsyRepacks.PageUrlFor(provider.Id, modelDef.Id),
                        ["license"] = modelDef.License,
                        ["audio_details"] = AudioCard.For(provider.Id, modelDef.Id)?.Details(modelDef),
                        ["estimated_size"] = modelDef.EstimatedSize,
                        ["estimated_vram"] = modelDef.EstimatedVram,
                        // Name in Swarm's model registry, for generating via the core T2I pipeline.
                        ["swarm_model"] = provider.GetFullModelName(modelDef.Id),
                        // Available: the catalogue has this variant and the engine can run it. Installed: its
                        // artifact is on disk and admitted, which is what the selector lists. Kept apart, so a
                        // catalogue row never waits on the disk and an uninstalled variant is still available.
                        ["available"] = available,
                        ["installed"] = InstalledOnDisk(provider, modelDef.Id, available)
                    });
                }

                engines.Add(new JObject
                {
                    ["id"] = provider.Id,
                    ["name"] = provider.Name,
                    ["category"] = provider.Category.ToString(),
                    ["engine_group"] = provider.EngineGroup,
                    // Whether this engine can be installed and used at all in this build.
                    ["available"] = available,
                    ["unavailable_note"] = unavailableNote,
                    ["installed"] = available && installedIds.Contains(provider.Id),
                    // Capability flags (e.g. tts_voice_ref) so the UI only offers what the engine supports.
                    ["features"] = JArray.FromObject(provider.FeatureFlags),
                    ["models"] = models
                });
            }

            return new JObject
            {
                ["success"] = true,
                ["engines"] = engines,
                ["backend_status"] = backend?.Status.ToString() ?? "NOT_FOUND"
            };
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("Failed to list engines", "list_error", ex);
        }
    }

    /// <summary>Whether a variant's artifact is on disk and admitted by <see cref="AudioArtifactIndex"/>.
    ///
    /// <para>A provider not yet file-backed never consults the index, so for it the weights check is the only evidence
    /// and is used instead. An unavailable engine is not probed for weights at all.</para></summary>
    public static bool InstalledOnDisk(AudioProviderDefinition provider, string modelId, bool available)
        => HartsyRepacks.LocalRequirement(provider.Id, AudioConfiguration.ModelRoot, modelId) == null
            && (HartsyInstaller.HasRecord(provider.Id, modelId)
                ? HartsyInstaller.Complete(AudioConfiguration.ModelRoot, provider.Id, modelId)
                : AudioArtifactIndex.IsInstalled(provider.Id, modelId)
                    || (available && !provider.FileBacked && AudioEngineBridge.WeightsPresent(provider.Id, modelId)));

    /// <summary>Why this provider can't be installed in this build, or null when it can. Mirrors the
    /// <c>available</c> flag AudioLabListEngines sends, so the UI's disabled state and the server's refusal
    /// can't drift apart.</summary>
    private static string UnavailableReason(AudioProviderDefinition provider)
    {
        if (provider.NotImplemented)
        {
            return "it is not built in the C# engine yet.";
        }
        return null;
    }

    /// <summary>The only follow-up on an install socket is cancellation or disconnect.</summary>
    private static async Task WatchInstallAsync(WebSocket ws, CancellationTokenSource stop)
    {
        try
        {
            await ws.ReceiveAsync(new ArraySegment<byte>(new byte[128]), stop.Token);
        }
        catch (Exception ex) when (ex is WebSocketException or ObjectDisposedException or OperationCanceledException) { }
        try { stop.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    /// <summary>The user's Hartsy API key, set in User Settings, or null. Only needed for a card their tier unlocks;
    /// open cards download without one.</summary>
    private static string HartsyApiKey(Session session)
        => session?.User?.GetGenericData("hartsy_api", "key");

    /// <summary>Installs an audio engine via WebSocket with streaming progress. Optional
    /// <paramref name="model_id"/> installs one specific model's weights (variants are distinct multi-GB
    /// checkpoints).
    /// Follows the DoModelDownloadWS pattern: WebSocket parameter auto-detected by API framework.</summary>
    public static async Task<JObject> AudioLabInstallEngine(Session session, WebSocket ws, string provider_id, string model_id = null, string conditioning = null)
    {
        try
        {
            if (provider_id == "wake" && model_id is "silero_vad" or "campplus" or "rnnoise" or "openwakeword")
            {
                if (!session.User.HasPermission(WakeWordPermissions.PermManage))
                {
                    await ws.SendJson(new JObject { ["error"] = "Managing wake models requires Manage Wake Words." }, API.WebsocketTimeout);
                    return null;
                }
                using CancellationTokenSource cancel = CancellationTokenSource.CreateLinkedTokenSource(Program.GlobalProgramCancel);
                _ = WatchInstallAsync(ws, cancel);
                await HartsyInstaller.InstallWakeModelAsync(model_id, cancel.Token);
                await ws.SendJson(new JObject { ["success"] = true, ["provider_id"] = provider_id, ["model_id"] = model_id }, API.WebsocketTimeout);
                return null;
            }
            if (string.IsNullOrEmpty(provider_id))
            {
                await ws.SendJson(new JObject { ["error"] = "provider_id is required" }, API.WebsocketTimeout);
                return null;
            }

            AudioProviderDefinition provider = AudioProviderRegistry.GetById(provider_id);
            if (provider == null)
            {
                await ws.SendJson(new JObject { ["error"] = $"Unknown provider: {provider_id}" }, API.WebsocketTimeout);
                return null;
            }

            string unavailable = UnavailableReason(provider);
            if (unavailable is not null)
            {
                await ws.SendJson(new JObject { ["error"] = $"{provider.Name} cannot be installed: {unavailable}" }, API.WebsocketTimeout);
                return null;
            }

            DynamicAudioBackend backend = Program.Backends.RunningBackendsOfType<DynamicAudioBackend>().FirstOrDefault();
            if (backend == null)
            {
                await ws.SendJson(new JObject { ["error"] = "Audio backend is not running. Add and enable the Audio Backend first." }, API.WebsocketTimeout);
                return null;
            }

            if (!provider.Models.Any(m => m.Id == model_id))
            {
                await ws.SendJson(new JObject { ["error"] = "Select a valid model." }, API.WebsocketTimeout);
                return null;
            }
            using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(Program.GlobalProgramCancel);
            _ = WatchInstallAsync(ws, stop);
            string lastMessage = null;
            bool success = await backend.InstallAndRegisterEngine(provider_id, async msg =>
            {
                lastMessage = msg;
                await ws.SendJson(new JObject { ["info"] = msg }, API.WebsocketTimeout);
            }, stop.Token, model_id, HartsyApiKey(session), conditioning);

            if (success)
            {
                await ws.SendJson(new JObject { ["success"] = true, ["provider_id"] = provider_id, ["message"] = $"{provider.Name} installed successfully!" }, API.WebsocketTimeout);
            }
            else
            {
                await ws.SendJson(new JObject { ["error"] = lastMessage ?? $"Failed to install {provider.Name}." }, API.WebsocketTimeout);
            }
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Engine installation failed: {ex}");
            await ws.SendJson(new JObject { ["error"] = $"Engine installation failed: {ex.Message}" }, API.WebsocketTimeout);
        }
        return null;
    }

    /// <summary>Uninstalls an audio engine: removes models from registry and persists the change. When
    /// <paramref name="delete_weights"/> is true, also deletes the provider's downloaded weights from disk
    /// (shared side-model caches are retained). When <paramref name="model_id"/> is given, only that one
    /// variant's weights are deleted — the engine stays installed and its other models are untouched.</summary>
    public static async Task<JObject> AudioLabUninstallEngine(Session session, string provider_id, bool delete_weights = false, string model_id = null)
    {
        try
        {
            if (string.IsNullOrEmpty(provider_id))
            {
                return AudioLab.CreateErrorResponse("provider_id is required", "missing_provider");
            }

            AudioProviderDefinition provider = AudioProviderRegistry.GetById(provider_id);
            if (provider == null)
            {
                return AudioLab.CreateErrorResponse($"Unknown provider: {provider_id}", "unknown_provider");
            }

            if (HartsyRepacks.LocalOnly.ContainsKey(provider.Id))
            {
                return AudioLab.CreateErrorResponse("Local files are managed outside AudioLab.", "local_only");
            }

            DynamicAudioBackend backend = Program.Backends.RunningBackendsOfType<DynamicAudioBackend>().FirstOrDefault();
            if (backend == null)
            {
                return AudioLab.CreateErrorResponse("Audio backend is not running.", "no_backend");
            }

            if (!backend.GetInstalledEngineIds().Contains(provider_id))
            {
                return new JObject
                {
                    ["success"] = true,
                    ["message"] = $"{provider.Name} is not installed."
                };
            }

            // Per-model remove: delete just this variant's weights, leave the engine installed.
            if (!string.IsNullOrEmpty(model_id))
            {
                AudioModelDefinition modelDef = provider.Models.FirstOrDefault(m => string.Equals(m.Id, model_id, StringComparison.OrdinalIgnoreCase));
                if (modelDef == null)
                {
                    return AudioLab.CreateErrorResponse($"Unknown model '{model_id}' for provider {provider.Name}", "unknown_model");
                }
                if (!HartsyInstaller.HasRecord(provider_id, modelDef.Id))
                {
                    return AudioLab.CreateErrorResponse("Local files are managed outside AudioLab.", "local_only");
                }
                backend.DeleteModelWeights(provider_id, modelDef.Id);
                return new JObject
                {
                    ["success"] = true,
                    ["provider_id"] = provider_id,
                    ["model_id"] = model_id,
                    ["deleted_weights"] = true,
                    ["message"] = $"{modelDef.Name} weights removed."
                };
            }

            backend.UnregisterEngine(provider_id, delete_weights);

            return new JObject
            {
                ["success"] = true,
                ["provider_id"] = provider_id,
                ["deleted_weights"] = delete_weights,
                ["message"] = delete_weights
                    ? $"{provider.Name} removed and weights deleted."
                    : $"{provider.Name} removed successfully."
            };
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse($"Engine uninstall failed: {ex.Message}", "uninstall_error", ex);
        }
    }

    /// <summary>Installs every not-yet-present model for a provider, streaming progress over the WebSocket.
    /// Skips models whose weights are already on disk. This is the server-side "Download All" — the UI and
    /// API testers call it instead of looping <see cref="AudioLabInstallEngine"/> per model.</summary>
    public static async Task<JObject> AudioLabInstallAllModels(Session session, WebSocket ws, string provider_id)
    {
        try
        {
            if (string.IsNullOrEmpty(provider_id))
            {
                await ws.SendJson(new JObject { ["error"] = "provider_id is required" }, API.WebsocketTimeout);
                return null;
            }
            AudioProviderDefinition provider = AudioProviderRegistry.GetById(provider_id);
            if (provider == null)
            {
                await ws.SendJson(new JObject { ["error"] = $"Unknown provider: {provider_id}" }, API.WebsocketTimeout);
                return null;
            }
            string unavailable = UnavailableReason(provider);
            if (unavailable is not null)
            {
                await ws.SendJson(new JObject { ["error"] = $"{provider.Name} cannot be installed: {unavailable}" }, API.WebsocketTimeout);
                return null;
            }
            DynamicAudioBackend backend = Program.Backends.RunningBackendsOfType<DynamicAudioBackend>().FirstOrDefault();
            if (backend == null)
            {
                await ws.SendJson(new JObject { ["error"] = "Audio backend is not running. Add and enable the Audio Backend first." }, API.WebsocketTimeout);
                return null;
            }
            List<AudioModelDefinition> pending = provider.Models
                .Where(m => HartsyRepacks.InstallIssue(provider.Id, m.Id) == null && !InstalledOnDisk(provider, m.Id, true))
                .ToList();
            if (pending.Count == 0)
            {
                await ws.SendJson(new JObject { ["success"] = true, ["provider_id"] = provider_id, ["installed"] = 0, ["total"] = 0, ["message"] = $"No remaining Hartsy packages for {provider.Name}." }, API.WebsocketTimeout);
                return null;
            }
            using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(Program.GlobalProgramCancel);
            _ = WatchInstallAsync(ws, stop);
            int ok = 0;
            foreach (AudioModelDefinition model in pending)
            {
                await ws.SendJson(new JObject { ["info"] = $"Installing {model.Name}…" }, API.WebsocketTimeout);
                bool success = await backend.InstallAndRegisterEngine(provider_id,
                    async msg => await ws.SendJson(new JObject { ["info"] = msg }, API.WebsocketTimeout),
                    stop.Token, model.Id, HartsyApiKey(session));
                if (stop.IsCancellationRequested) { break; }
                if (success)
                {
                    ok++;
                    await ws.SendJson(new JObject { ["info"] = $"{model.Name} installed.", ["model_id"] = model.Id, ["model_done"] = true }, API.WebsocketTimeout);
                }
                else
                {
                    await ws.SendJson(new JObject { ["info"] = $"Failed to install {model.Name}.", ["model_id"] = model.Id, ["model_failed"] = true }, API.WebsocketTimeout);
                }
            }
            if (ok != pending.Count)
            {
                await ws.SendJson(new JObject { ["error"] = $"Installed {ok}/{pending.Count} models. Retry the remaining packages." }, API.WebsocketTimeout);
                return null;
            }
            await ws.SendJson(new JObject { ["success"] = true, ["provider_id"] = provider_id, ["installed"] = ok, ["total"] = pending.Count, ["message"] = $"Installed {ok}/{pending.Count} {provider.Name} models." }, API.WebsocketTimeout);
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Install-all failed: {ex}");
            await ws.SendJson(new JObject { ["error"] = $"Install-all failed: {ex.Message}" }, API.WebsocketTimeout);
        }
        return null;
    }

    /// <summary>Deletes the weights of every installed model for a provider (the engine stays installed).
    /// Server-side "Remove All". Fast (disk deletes only), so it's a plain call rather than a WebSocket.</summary>
    public static async Task<JObject> AudioLabRemoveAllModels(Session session, string provider_id)
    {
        try
        {
            if (string.IsNullOrEmpty(provider_id))
            {
                return AudioLab.CreateErrorResponse("provider_id is required", "missing_provider");
            }
            AudioProviderDefinition provider = AudioProviderRegistry.GetById(provider_id);
            if (provider == null)
            {
                return AudioLab.CreateErrorResponse($"Unknown provider: {provider_id}", "unknown_provider");
            }
            DynamicAudioBackend backend = Program.Backends.RunningBackendsOfType<DynamicAudioBackend>().FirstOrDefault();
            if (backend == null)
            {
                return AudioLab.CreateErrorResponse("Audio backend is not running.", "no_backend");
            }
            List<AudioModelDefinition> present = provider.Models
                .Where(m => HartsyInstaller.HasRecord(provider.Id, m.Id))
                .ToList();
            if (present.Count == 0)
            {
                return new JObject { ["success"] = true, ["provider_id"] = provider_id, ["removed"] = 0, ["total"] = 0, ["message"] = $"No {provider.Name} models are installed." };
            }
            JArray removedIds = [];
            foreach (AudioModelDefinition model in present)
            {
                try { backend.DeleteModelWeights(provider_id, model.Id); removedIds.Add(model.Id); }
                catch (Exception ex)
                {
                    Logs.Warning($"[AudioLab] Failed to remove {model.Name}: {ex.Message}");
                    if (removedIds.Count == 0)
                    {
                        return AudioLab.CreateErrorResponse($"Could not remove {model.Name}: {ex.Message}", "remove_all_error", ex);
                    }
                    break;
                }
            }
            return new JObject { ["success"] = true, ["provider_id"] = provider_id, ["removed"] = removedIds.Count, ["total"] = present.Count, ["removed_ids"] = removedIds, ["message"] = $"Removed {removedIds.Count}/{present.Count} {provider.Name} models." };
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse($"Remove-all failed: {ex.Message}", "remove_all_error", ex);
        }
    }

    #endregion

    #region Request Parsing

    /// <summary>Parses and validates an STT request from raw JSON input.</summary>
    private static STTRequest ParseSTTRequest(JObject input, string sessionId)
    {
        STTRequest request = new()
        {
            SessionId = sessionId,
            AudioData = input["audio_data"]?.ToString() ?? "",
            Language = input["language"]?.ToString() ?? AudioConfiguration.DefaultLanguage,
            Options = new STTOptions()
        };
        if (input["options"] is JObject opts)
        {
            request.Options.ReturnConfidence = opts["return_confidence"]?.Value<bool>() ?? true;
            request.Options.ReturnAlternatives = opts["return_alternatives"]?.Value<bool>() ?? false;
            request.Options.ModelPreference = opts["model_preference"]?.ToString() ?? "accuracy";
        }
        request.Validate();
        return request;
    }

    /// <summary>Parses and validates a TTS request from raw JSON input.</summary>
    private static TTSRequest ParseTTSRequest(JObject input, string sessionId)
    {
        TTSRequest request = new()
        {
            SessionId = sessionId,
            Text = input["text"]?.ToString() ?? "",
            Voice = input["voice"]?.ToString() ?? AudioConfiguration.DefaultVoice,
            Language = input["language"]?.ToString() ?? AudioConfiguration.DefaultLanguage,
            Volume = input["volume"]?.Value<float>() ?? AudioConfiguration.DefaultVolume,
            Options = new TTSOptions()
        };
        if (input["options"] is JObject opts)
        {
            request.Options.Speed = opts["speed"]?.Value<float>() ?? 1.0f;
            request.Options.Pitch = opts["pitch"]?.Value<float>() ?? 1.0f;
            request.Options.Format = opts["format"]?.ToString() ?? "wav";
        }
        request.Validate();
        return request;
    }

    #endregion
}
