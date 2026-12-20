using HartsyInference.Engine.Audio;
using Hartsy.Extensions.AudioLab.AudioServices;
using Hartsy.Extensions.AudioLab.AudioServices.Voice;
using HartsyInference.Audio.Io;
using HartsyInference.Audio.Streaming;
using HartsyInference.Core.Exceptions;
using HartsyInference.Engine.Requests;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public class AudioIoCodecTests
{
    [Theory]
    [InlineData(WavSampleFormat.Pcm16)]
    [InlineData(WavSampleFormat.Pcm24)]
    [InlineData(WavSampleFormat.Float32)]
    public void SpeechDownmixesBeforePacking(WavSampleFormat format)
    {
        byte[] wav = WavFile.Encode([[0.75f, -0.5f], [0.25f, 0.5f]], 24000, format);
        float[] samples = Pcm16.ToFloat(AudioIo.SpeechPcm(wav, 24000));
        Assert.Equal(2, samples.Length);
        Assert.Equal(0.5f, samples[0], 3);
        Assert.Equal(0f, samples[1], 3);
    }

    [Fact]
    public async Task StreamingAndBufferedSpeechAgreeAtDeviceRate()
    {
        float[] samples = Enumerable.Repeat(0.25f, 2400).ToArray();
        async IAsyncEnumerable<AudioChunk> Chunks()
        {
            yield return new AudioChunk(samples[..731], 24000, 1, 0);
            await Task.Yield();
            yield return new AudioChunk(samples[731..], 24000, 1, 731);
        }
        byte[] wav = WavFile.Encode([samples], 24000, WavSampleFormat.Float32);
        List<byte> output = [];
        await foreach (byte[] block in AudioIo.SpeechPcm(Chunks(), 16000))
        {
            output.AddRange(block);
        }
        byte[] pcm = [.. output];
        Assert.Equal(3200, pcm.Length);
        Assert.Equal(pcm, AudioIo.SpeechPcm(wav, 16000));
    }

    [Fact]
    public void JoinedChunksPreserveChannelsAndOwnTheirSamples()
    {
        float[] samples = [0.25f, -0.25f];
        AudioBuffer mono = AudioClipCodec.FromChunk(new AudioChunk(samples, 16000, 1, 0));
        AudioBuffer stereo = AudioClipCodec.FromChunk(new AudioChunk(samples, 16000, 2, 0));
        Array.Clear(samples);
        Assert.Equal(0.25f, mono.Channels[0][0]);
        using MemoryStream stream = new(AudioClipCodec.JoinWav([stereo, stereo]));
        WavFile.DecodedAudio decoded = WavFile.Read(stream);
        Assert.Equal(16000, decoded.SampleRate);
        Assert.Equal(2, decoded.Length);
        Assert.Equal(0.25f, decoded.Channels[0][0], 3);
        Assert.Equal(-0.25f, decoded.Channels[1][1], 3);
        Assert.Throws<InvalidDataException>(() => AudioClipCodec.JoinWav([mono, stereo]));
        Assert.Throws<InvalidDataException>(() => AudioClipCodec.JoinWav([mono, mono with { SampleRate = 8000 }]));
        Assert.Throws<HartsyInferenceException>(() => AudioIo.DecodeMono([1, 2, 3], 16000));
    }
}
