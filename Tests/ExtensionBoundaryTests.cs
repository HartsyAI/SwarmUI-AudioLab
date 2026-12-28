using Hartsy.Extensions.AudioLab.AudioAPI;
using System.Reflection;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public sealed class ExtensionBoundaryTests
{
    [Fact]
    public void RegisteredBrowserAssetsAreCompleteAndLoadInDependencyOrder()
    {
        AudioLab extension = new();
        extension.RegisterWebAssets();

        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string[] assets = extension.ScriptFiles.Concat(extension.StyleSheetFiles).Concat(extension.OtherAssets).ToArray();
        string[] files = Directory.EnumerateFiles(Path.Combine(root, "Assets"), "*", SearchOption.AllDirectories)
            .Where(path => Path.GetExtension(path) is ".js" or ".css" or ".webp")
            .Select(path => Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/')).ToArray();
        Assert.Equal(files.Order(), assets.Order());
        Assert.Contains("Assets/audio-integration.js", extension.ScriptFiles);
        Assert.Contains("Assets/audio-wakeword.js", extension.ScriptFiles);
        Assert.Contains("Assets/audio-voice-worklet.js", extension.OtherAssets);
        Assert.Contains("Assets/audio-voice-state.js", extension.ScriptFiles);
        Assert.True(extension.ScriptFiles.IndexOf("Assets/audio-voice-state.js") < extension.ScriptFiles.IndexOf("Assets/audio-voice.js"));
        Assert.DoesNotContain(assets, name => name.StartsWith("Assets/audio-daw", StringComparison.OrdinalIgnoreCase));
        string tabs = Path.Combine(root, "Tabs", "Text2Image");
        Assert.Contains("audio-voice-host", File.ReadAllText(Path.Combine(tabs, "Voice Agent.html")));
        foreach (string tab in Directory.EnumerateFiles(tabs, "*.html"))
        {
            Assert.DoesNotContain("daw_container", File.ReadAllText(tab));
        }
    }

    [Fact]
    public void ExtensionExposesProcessingWithoutEditorOrProjectStorage()
    {
        string[] methods = typeof(AudioLabAPI).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Select(method => method.Name).ToArray();
        Assert.Contains("ProcessAudio", methods);
        Assert.Contains("AudioLabPlanScore", methods);
        Assert.Contains("AudioLabTranscribeScore", methods);
        Assert.DoesNotContain(methods, name => name.Contains("Project", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("AudioLabScoreCapabilities", methods);
        Assert.DoesNotContain("AudioLabFetchSoundfont", methods);
    }
}
