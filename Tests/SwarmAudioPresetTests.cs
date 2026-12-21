using SwarmUI.Text2Image;
using SwarmUI.Utils;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public class SwarmAudioPresetTests
{
    [Fact]
    public void SwarmAppliesTheTwoSileroSettingsIndependently()
    {
        AudioLabParams.RegisterEndpointing();
        T2IParamInput input = new(null);
        T2IPreset preset = new() { ParamMap = new() { ["wakesilencems"] = "450", ["voicesilencems"] = "900" } };
        preset.ApplyTo(input);
        Assert.Equal(450, input.Get(AudioLabParams.WakeSilence, -1));
        Assert.Equal(900, input.Get(AudioLabParams.VoiceSilence, -1));
        Assert.ThrowsAny<SwarmReadableErrorException>(() => T2IParamTypes.ApplyParameter("voicesilencems", "10001", input));
        Assert.ThrowsAny<SwarmReadableErrorException>(() => T2IParamTypes.ApplyParameter("wakesilencems", "99", input));
        Assert.ThrowsAny<SwarmReadableErrorException>(() => T2IParamTypes.ApplyParameter("wakesilencems", "text", input));
    }
}
