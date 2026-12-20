using Hartsy.Extensions.AudioLab.AudioProviders;

namespace Hartsy.Extensions.AudioLab.AudioProviderTypes;

/// <summary>Interface for provider sources that supply audio provider definitions.</summary>
public interface IAudioProviderSource
{
    /// <summary>Gets the provider definition for this source.</summary>
    AudioProviderDefinition GetProvider();
}

/// <summary>Registry that aggregates all audio provider sources.</summary>
public static class AudioProviderRegistry
{
    public static IReadOnlyList<AudioProviderDefinition> All { get; } =
        Array.AsReadOnly(AudioProviderDefinitions.All.Select(source => source.GetProvider()).ToArray());

    private static readonly Dictionary<string, AudioProviderDefinition> ById =
        All.ToDictionary(provider => provider.Id, StringComparer.Ordinal);

    public static IEnumerable<AudioProviderDefinition> GetByCategory(AudioCategory category)
        => All.Where(provider => provider.Category == category);

    public static AudioProviderDefinition GetById(string id)
        => id is null ? null : ById.GetValueOrDefault(id);
}
