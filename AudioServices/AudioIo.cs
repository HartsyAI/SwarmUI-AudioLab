using System.IO;
using HartsyInference.Audio.Io;
using HartsyInference.Audio.Streaming;
using HartsyInference.Engine.Audio;
using Newtonsoft.Json.Linq;
using HartsyInference.Engine.Requests;

namespace Hartsy.Extensions.AudioLab.AudioServices;

/// <summary>Audio response mapping and WAV helpers for SwarmUI.</summary>
public static class AudioIo
{
    /// <summary>Success result for a stem-separation request: a <c>stems</c> map (name → base64 WAV) plus the
    /// ordered <c>stem_names</c> in metadata.</summary>
    public static JObject StemsResult(IReadOnlyList<(string Name, string Base64)> stems)
    {
        JObject stemObj = [];
        JArray names = [];
        foreach ((string name, string b64) in stems)
        {
            stemObj[name] = b64;
            names.Add(name);
        }
        return new JObject
        {
            ["success"] = true,
            ["stems"] = stemObj,
            ["output_format"] = "wav",
            ["metadata"] = new JObject { ["stem_names"] = names },
        };
    }

    internal static float[] DecodeMono(byte[] wav, int rate) =>
        AudioClipCodec.DecodeMono(new AudioClip { Data = wav }, rate);

    internal static byte[] SpeechPcm(byte[] wav, int rate) => Pcm16.ToBytes(DecodeMono(wav, rate));

    /// <summary>Keep filter state across chunks. Interruption drops the tail with the rest of the reply.</summary>
    internal static async IAsyncEnumerable<byte[]> SpeechPcm(IAsyncEnumerable<AudioChunk> chunks, int rate)
    {
        ChunkResampler converter = null;
        int sourceRate = 0;
        await foreach (AudioChunk chunk in chunks.ConfigureAwait(false))
        {
            if (chunk.Samples is null || chunk.Samples.Length == 0)
            {
                continue;
            }
            float[] mono = AudioClipCodec.FromChunk(chunk).ToMono();
            if (sourceRate == 0)
            {
                sourceRate = chunk.SampleRate;
                converter = sourceRate == rate ? null : new ChunkResampler(sourceRate, rate);
            }
            if (sourceRate != chunk.SampleRate)
            {
                throw new InvalidDataException("Speech sample rate changed within a stream.");
            }
            float[] samples = converter?.Push(mono) ?? mono;
            if (samples.Length > 0)
            {
                yield return Pcm16.ToBytes(samples);
            }
        }
        if (converter?.Complete() is { Length: > 0 } tail)
        {
            yield return Pcm16.ToBytes(tail);
        }
    }

    public static JObject AudioResult(string audioBase64, string outputFormat, double durationSeconds,
        IReadOnlyDictionary<string, string> meta = null)
    {
        JObject result = new()
        {
            ["success"] = true,
            ["audio_data"] = audioBase64,
            ["output_format"] = outputFormat,
            ["duration"] = durationSeconds,
        };
        // Whatever the engine chose to say about how the take came out (seed, channels, and for YuE2 whether the
        // song ran out of token budget). Carried verbatim so a new key needs no change here.
        if (meta is { Count: > 0 })
        {
            JObject carried = [];
            foreach ((string key, string value) in meta) { carried[key] = value; }
            result["meta"] = carried;
        }
        return result;
    }

    /// <summary>Success result for a score-planning request: the ABC the model wrote, plus what the context
    /// left for audio behind it. No audio is produced, so there is nothing to encode.</summary>
    public static JObject ScorePlan(ScorePlanResult plan) => new()
    {
        ["success"] = true,
        ["abc"] = plan.Abc,
        ["truncated"] = plan.Truncated,
        ["score_tokens"] = plan.ScoreTokens,
        ["prefix_tokens"] = plan.PrefixTokens,
        ["budget_tokens"] = plan.BudgetTokens,
        ["budget_seconds"] = plan.BudgetSeconds,
    };

    /// <summary>Success result for transcribing music into a score. Both renderings come from one decode, and
    /// neither is derivable from the other — stripping the chord symbols out of the full one does not spell the
    /// melody one.</summary>
    public static JObject ScoreTranscript(ScoreTranscriptResult score) => new()
    {
        ["success"] = true,
        ["full_abc"] = score.FullAbc,
        ["melody_abc"] = score.MelodyAbc,
        ["duration"] = score.Duration,
        ["window_count"] = score.WindowCount,
        ["truncated"] = score.Truncated,
    };

    /// <summary>Success result for a transcription (STT) request.</summary>
    public static JObject TranscriptionResult(string text, string language, IReadOnlyList<WordSegment> words = null, double duration = 0) => new()
    {
        ["success"] = true,
        ["text"] = text ?? "",
        ["language"] = language,
        ["duration"] = duration,
        ["words"] = Words(words),
    };

    /// <summary>Reads a boolean request field leniently: a JSON bool, a number (non-zero is true), or the strings
    /// "true"/"false"/"1"/"0". Missing, null or anything unreadable is false, never an exception.</summary>
    public static bool ReadFlag(JToken token)
    {
        return token?.Type switch
        {
            JTokenType.Boolean => (bool)token,
            JTokenType.Integer or JTokenType.Float => (double)token != 0,
            JTokenType.String => bool.TryParse((string)token, out bool parsed) ? parsed : (string)token == "1",
            _ => false,
        };
    }

    /// <summary>The per-word spans as <c>[{word, start, end}]</c> in seconds from the start of the audio; an empty
    /// array when the model produced none (a model with no word timing, or no speech).</summary>
    public static JArray Words(IReadOnlyList<WordSegment> words)
    {
        JArray array = [];
        if (words is null)
        {
            return array;
        }
        foreach (WordSegment word in words)
        {
            array.Add(new JObject { ["word"] = word.Word, ["start"] = word.Start, ["end"] = word.End });
        }
        return array;
    }

    /// <summary>Failure result. AudioLab surfaces <c>error</c> to the user.</summary>
    public static JObject Error(string message) => new()
    {
        ["success"] = false,
        ["error"] = message,
    };

    /// <summary>Cancellation result — AudioLab treats this as a clean stop, not a failure.</summary>
    public static JObject Cancelled() => new()
    {
        ["success"] = false,
        ["cancelled"] = true,
    };

    /// <summary>Reads a string arg (the boxed values AudioLab passes are strings/doubles/ints).</summary>
    public static string Str(IReadOnlyDictionary<string, object> args, string key, string fallback = "")
        => args.TryGetValue(key, out object v) && v is not null ? v.ToString() : fallback;
}
