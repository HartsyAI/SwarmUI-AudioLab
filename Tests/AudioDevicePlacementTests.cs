using Hartsy.Extensions.AudioLab.AudioBackends;
using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Core.Backends;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public class AudioDevicePlacementTests
{
    [Fact]
    public void SingleDeviceDoesNotEnableSharding()
    {
        (string primary, PlacementConfig placement) = AudioEngineBridge.ParseDeviceSelection("cuda:1");
        Assert.Equal("cuda:1", primary);
        Assert.Null(placement);
    }

    [Fact]
    public void SplitKeepsTheFirstDevicePrimaryAndPreservesOrder()
    {
        (string primary, PlacementConfig placement) = AudioEngineBridge.ParseDeviceSelection("cuda:1 + cuda:0");
        Assert.Equal("cuda:1", primary);
        Assert.Equal(new[] { "cuda:1", "cuda:0" }, placement.ShardDevices);
    }

    [Theory]
    [InlineData("cuda:0+cuda")]
    [InlineData("cuda:0+cpu")]
    [InlineData("cuda:0+auto")]
    [InlineData("cuda:0+cuda:1+cuda:2")]
    [InlineData("cuda:0+")]
    public void InvalidPairsAreRejected(string selection)
    {
        Assert.Throws<ArgumentException>(() => AudioEngineBridge.ParseDeviceSelection(selection));
    }

    [Fact]
    public void DropdownOffersBothOrdersOnlyForUsableCards()
    {
        List<string> values = ["cuda:0", "cuda:1"];
        List<string> names = ["first", "second"];
        (int Ordinal, string Label)[] devices = [(0, "first"), (1, "second"), (2, "unavailable")];
        DynamicAudioBackend.AudioDeviceOptions.AddCudaPairs(values, names, devices);
        Assert.Equal(new[] { "cuda:0", "cuda:1", "cuda:0+cuda:1", "cuda:1+cuda:0" }, values);
        Assert.Equal(values.Count, names.Count);
        Assert.Contains("primary: GPU 0", names[2]);
        Assert.Contains("primary: GPU 1", names[3]);
    }
}
