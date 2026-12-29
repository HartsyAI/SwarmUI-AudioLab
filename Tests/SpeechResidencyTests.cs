using DispatchModelSpec = HartsyInference.Engine.Dispatch.ModelSpec;
using System.Runtime.CompilerServices;
using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Audio.Streaming;
using HartsyInference.Core.Exceptions;
using HartsyInference.Engine;
using HartsyInference.Engine.Dispatch;
using HartsyInference.Engine.Requests;
using HartsyInference.Engine.Services;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

/// <summary>Drive the real pin replacement path with an in-memory speech service.</summary>
public sealed class SpeechResidencyTests : IDisposable
{
    private sealed class Lease(string model) : ISynthesizerLease
    {
        public string Model => model;
        public bool Disposed { get; private set; }
        public int SampleRate => 24000;
        public float[] Synthesize(string text, SpeechRequest options) => throw new InvalidOperationException("Pin used for synthesis");
        public void Dispose() => Disposed = true;
    }

    private sealed class Speech : ISpeechService
    {
        public List<Lease> Opened { get; } = [];
        public Exception Refusal;
        public bool Streaming;
        public bool OpenedDuringStream;

        public Task<AudioResult> SynthesizeAsync(DispatchModelSpec spec, SpeechRequest request, CancellationToken cancel = default) =>
            Refusal is null ? Task.FromResult(new AudioResult { Data = [1] }) : Task.FromException<AudioResult>(Refusal);

        public async IAsyncEnumerable<AudioChunk> SynthesizeStreamAsync(DispatchModelSpec spec, SpeechRequest request,
            [EnumeratorCancellation] CancellationToken cancel = default)
        {
            Streaming = true;
            try
            {
                await Task.Yield();
                cancel.ThrowIfCancellationRequested();
                if (Refusal is not null) throw Refusal;
                yield return new AudioChunk([0.25f], 24000, 1, 0);
                if (Refusal is not null) throw Refusal;
            }
            finally
            {
                Streaming = false;
            }
        }

        public Task<ISynthesizerLease> OpenSynthesizerAsync(DispatchModelSpec spec, CancellationToken cancel = default)
        {
            OpenedDuringStream |= Streaming;
            Lease lease = new(spec.Requested);
            Opened.Add(lease);
            return Task.FromResult<ISynthesizerLease>(lease);
        }
    }

    private readonly Speech _speech = new();

    public SpeechResidencyTests() => AudioEngineBridge.ConfigureResidency(true, 0, 0);
    public void Dispose() => AudioEngineBridge.ConfigureResidency(false, 0, 0);

    private static Task<AudioEngineBridge.PreparedSpeech> Prepare(string model, string voice = "default") =>
        AudioEngineBridge.PrepareSpeechAsync(new DispatchModelSpec { Requested = model, Modality = Modality.Speech },
            new Dictionary<string, object> { ["text"] = "Ready.", ["voice"] = voice }, CancellationToken.None);

    private async Task<Lease> PinPreviousAsync()
    {
        AudioEngineBridge.PreparedSpeech previous = await Prepare("piper", "en_US-joe-medium");
        await previous.SynthesizeAsync(_speech, default);
        Lease lease = Assert.Single(_speech.Opened);
        Assert.Equal("piper:en_US-joe-medium", lease.Model);
        return lease;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefusalKeepsThePreviousPinUntilARequestSucceeds(bool streaming)
    {
        Lease previous = await PinPreviousAsync();
        AudioEngineBridge.PreparedSpeech next = await Prepare("kyutaitts:1.6b-en-fr", "voice-donations/0a67_enhanced.wav");
        async Task RunAsync()
        {
            if (streaming)
            {
                await foreach (AudioChunk _ in next.StreamAsync(_speech, null, default))
                {
                    Assert.False(previous.Disposed);
                    Assert.Single(_speech.Opened);
                }
            }
            else
            {
                await next.SynthesizeAsync(_speech, default);
            }
        }

        _speech.Refusal = new OutOfHostMemoryException("insufficient room", 100, 1000, 99);
        Assert.Same(_speech.Refusal, await Assert.ThrowsAsync<OutOfHostMemoryException>(RunAsync));
        Assert.Same(previous, Assert.Single(_speech.Opened));
        Assert.False(previous.Disposed);

        _speech.Refusal = null;
        await RunAsync();
        Assert.True(previous.Disposed);
        Assert.False(_speech.OpenedDuringStream);
        Assert.Equal("kyutaitts:1.6b-en-fr", _speech.Opened[1].Model);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task APartialStreamDoesNotReplaceThePreviousPin(bool failAfterFirstChunk)
    {
        Lease previous = await PinPreviousAsync();
        AudioEngineBridge.PreparedSpeech next = await Prepare("kyutaitts");
        await using (IAsyncEnumerator<AudioChunk> chunks = next.StreamAsync(_speech, null, default).GetAsyncEnumerator())
        {
            Assert.True(await chunks.MoveNextAsync());
            if (failAfterFirstChunk)
            {
                _speech.Refusal = new InvalidDataException("decode failed");
                await Assert.ThrowsAsync<InvalidDataException>(() => chunks.MoveNextAsync().AsTask());
            }
        }
        Assert.False(_speech.Streaming);
        Assert.Same(previous, Assert.Single(_speech.Opened));
        Assert.False(previous.Disposed);
    }
}
