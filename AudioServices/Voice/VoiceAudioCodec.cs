using HartsyInference.Audio.Io;
using System.Buffers.Binary;
using HartsyInference.Audio.Streaming;

namespace Hartsy.Extensions.AudioLab.AudioServices.Voice;

/// <summary>The outbound reply-audio frame: a 4-byte little-endian turn id, then PCM16 mono at
/// <c>OutboundSampleRate</c> (24 kHz). The turn id is what lets the browser's per-turn playback queue, and the
/// server's own outbound pump (<c>VoiceSessionEndpoints.PumpOutboundAsync</c>), drop audio for a turn a
/// <c>bargein</c> event named, per <c>VoiceAgentSession.ReadOutbound(Span{float}, out int turnId)</c>'s own "one
/// turn's audio at most per call, stopping where the turn changes" contract.</summary>
internal static class VoiceOutboundFrame
{
    public const int HeaderBytes = 4;

    public static byte[] Encode(int turnId, ReadOnlySpan<float> samples)
    {
        byte[] frame = new byte[HeaderBytes + (samples.Length * 2)];
        BinaryPrimitives.WriteInt32LittleEndian(frame, turnId);
        Pcm16.ToBytes(samples).CopyTo(frame, HeaderBytes);
        return frame;
    }

    /// <summary>Decodes a frame <see cref="Encode"/> produced. Test/documentation support only -- production code
    /// here never decodes its own outbound frames; the browser does that half in JS.</summary>
    public static (int TurnId, float[] Samples) Decode(ReadOnlySpan<byte> frame)
    {
        int turnId = BinaryPrimitives.ReadInt32LittleEndian(frame);
        return (turnId, Pcm16.ToFloat(frame[HeaderBytes..]));
    }
}

/// <summary>Buffers inbound mono float audio at an arbitrary rate and emits it resampled to 16 kHz in whatever
/// whole frames are ready, carrying leftover samples to the next call. At exactly 16 kHz this is a passthrough --
/// running <see cref="StreamingResampler"/>'s filter on audio that needs no resampling would only dampen it.</summary>
internal sealed class VoiceInboundResampler
{
    /// <summary>How many taps <see cref="StreamingResampler"/> builds its filter with; see <see cref="StreamingResampler"/>.</summary>
    public const int NumTaps = 64;

    /// <summary>Target frame length in milliseconds when a rate needs resampling (the actual frame can be longer;
    /// see <see cref="StreamingResampler.TryComputeFrameSize"/>).</summary>
    public const int TargetFrameMs = 20;

    /// <summary>Hard cap on the computed input frame size; see <see cref="StreamingResampler.TryComputeFrameSize"/>.</summary>
    public const int MaxFrameSamples = 8192;

    private const int OutputRate = 16000;

    private readonly ChunkResampler _resampler;

    private VoiceInboundResampler(ChunkResampler resampler) => _resampler = resampler;

    public int OutputFrameSize => _resampler?.OutputFrameSize ?? 0;

    public static bool TryCreate(int inputRate, out VoiceInboundResampler resampler, out string error)
    {
        if (inputRate == OutputRate)
        {
            resampler = new VoiceInboundResampler(null);
            error = null;
            return true;
        }
        if (!StreamingResampler.TryComputeFrameSize(inputRate, OutputRate, NumTaps, TargetFrameMs, MaxFrameSamples, out _, out error))
        {
            resampler = null;
            return false;
        }
        resampler = new VoiceInboundResampler(new ChunkResampler(inputRate, OutputRate));
        return true;
    }

    public float[] Push(ReadOnlySpan<float> input) => _resampler?.Push(input) ?? input.ToArray();
}
