using System.IO;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using Newtonsoft.Json.Linq;
using SwarmUI.Utils;

namespace Hartsy.Extensions.AudioLab.AudioModels;

/// <summary>Stamps a freshly installed artifact with the identity <see cref="AudioArtifactIndex"/> admits on.
///
/// <para>Weights fetched from an upstream repo carry no identity of their own — an OpenAI Whisper checkpoint
/// has no idea it is AudioLab's <c>Audio Models/Whisper/base</c>. Without this the whole flow stops one step
/// short: the install succeeds, the files land, the scanner sees them, and nothing becomes selectable.</para>
///
/// <para>Written as a <c>.swarm.json</c> sidecar rather than into the header: the file belongs to whoever
/// published it, rewriting a multi-gigabyte header to add metadata would cost a full copy, and core reads the
/// sidecar first anyway. Artifacts republished by Hartsy carry the same keys embedded, at which point the
/// sidecar is redundant rather than wrong.</para></summary>
public static class AudioArtifactIdentity
{
    /// <summary>Writes the identity sidecar next to <paramref name="primaryPath"/>. No-ops when the path is
    /// missing or the provider is unknown, since a missing sidecar means "not selectable", which is the safe
    /// outcome.</summary>
    public static void WriteSidecar(string primaryPath, string providerId, string modelId, string engineId)
    {
        if (string.IsNullOrEmpty(primaryPath) || !File.Exists(primaryPath))
        {
            Logs.Debug($"[AudioLab] No primary artifact to stamp for '{providerId}/{modelId}'.");
            return;
        }
        AudioProviderDefinition provider = AudioProviderRegistry.GetById(providerId);
        if (provider is null)
        {
            Logs.Warning($"[AudioLab] Cannot stamp '{primaryPath}': no provider '{providerId}'.");
            return;
        }
        AudioModelDefinition row = null;
        foreach (AudioModelDefinition candidate in provider.Models)
        {
            if (candidate.Id == modelId)
            {
                row = candidate;
                break;
            }
        }
        // Per-variant class overrides are the whole reason this reads the row rather than the provider: the
        // JS parameter-gating map is keyed on class id, and several families override it per variant.
        string classId = row?.ModelClassId ?? provider.ModelClassId;
        JObject identity = new()
        {
            ["modelspec.sai_model_spec"] = "1.0.1",
            ["modelspec.architecture"] = classId,
            ["modelspec.implementation"] = "https://github.com/HartsyAI/HartsyInference",
            ["modelspec.title"] = row?.Name ?? $"{provider.Name} {modelId}",
            ["modelspec.author"] = ResolveAuthor(row, provider),
            ["modelspec.description"] = row?.Description ?? "",
            ["modelspec.license"] = string.IsNullOrEmpty(row?.License) ? "Open Source" : row.License,
            ["modelspec.usage_hint"] = $"Audio processing via {provider.Name}",
            ["modelspec.tags"] = $"audiolab,{provider.Category.ToString().ToLowerInvariant()},{provider.EngineGroup}",
            [AudioArtifactIndex.ArtifactSchemaKey] = "1",
            [AudioArtifactIndex.ProviderKey] = providerId,
            [AudioArtifactIndex.ModelKey] = modelId ?? "",
            [AudioArtifactIndex.EngineKey] = engineId,
            [AudioArtifactIndex.ComponentKey] = AudioArtifactIndex.PrimaryComponent,
        };
        // modelspec.resolution is deliberately absent — a value disagreeing with the class's declared standard
        // makes SwarmUI clone the class with its matcher disabled.
        string sidecarPath = Path.ChangeExtension(primaryPath, ".swarm.json");
        try
        {
            File.WriteAllText(sidecarPath, identity.ToString());
            // Core caches model metadata keyed on the WEIGHTS file's write time, so a sidecar appearing beside
            // an unchanged file would be read for identity but never for title/author/license. The model's
            // metadata really did just change, so say so. Core offers no way to invalidate one cache entry —
            // ResetMetadataFrom upserts from a T2IModel we do not have yet at stamp time, and
            // MassRemoveMetadata would drop every model's — so the file's own timestamp is the only lever.
            File.SetLastWriteTimeUtc(primaryPath, DateTime.UtcNow);
            Logs.Info($"[AudioLab] Stamped '{Path.GetFileName(primaryPath)}' as {classId} ({providerId}/{modelId}).");
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Could not write '{sidecarPath}': {ex.Message}");
        }
    }

    /// <summary>Stamps the primary file of a model installed from its upstream source. Weights fetched from upstream
    /// carry no identity, so without this an install that fell back from its Hartsy card would never be admitted.
    /// A Hartsy install needs no stamp: its card's sidecar already names the model.</summary>
    public static void StampInstalled(AudioProviderDefinition provider, string modelId)
    {
        if (string.IsNullOrEmpty(modelId))
        {
            return;
        }
        AudioWeightsRegistry.DownloadSpec[] specs = AudioWeightsRegistry.SpecsFor(provider.Id, modelId);
        if (specs.Length == 0)
        {
            return;
        }
        WriteSidecar(AudioWeights.FindPlacedFile(provider, specs[0]), provider.Id, modelId, AudioEngineBridge.EngineIdFor(provider.Id));
    }

    /// <summary>Stamps weights a provider placed before it became file-backed, so an existing install stays selectable
    /// instead of vanishing until it is reinstalled. Two kinds of install count: a registry provider's spec file in its
    /// own folder, and an engine-managed model's primary file in the engine's own location for it
    /// (<see cref="AudioEngineBridge.FindEnginePrimaryFile"/>). A file that already has a sidecar or is already admitted is
    /// left alone, so no identity is ever overwritten, and an engine-managed file that more than one model row resolves to
    /// is left unstamped, because a stamp names exactly one model.</summary>
    /// <param name="enginePrimary">Resolves an engine-managed row to its primary file; the engine's own locations when omitted.</param>
    /// <returns>How many files were stamped; a caller rescans the Audio handler when any were.</returns>
    public static int AdoptPlacedInstalls(IEnumerable<AudioProviderDefinition> fileBackedProviders,
        Func<AudioProviderDefinition, AudioModelDefinition, string> enginePrimary = null)
    {
        enginePrimary ??= (provider, model) => AudioEngineBridge.FindEnginePrimaryFile(provider.Id, model.Id);
        List<AudioProviderDefinition> providers = [.. fileBackedProviders];
        Dictionary<string, int> owners = new(StringComparer.OrdinalIgnoreCase);
        foreach (AudioProviderDefinition provider in providers)
        {
            foreach (AudioModelDefinition model in provider.Models.Where(m => AudioWeightsRegistry.SpecsFor(provider.Id, m.Id).Length == 0))
            {
                if (enginePrimary(provider, model) is string primary)
                {
                    owners[primary] = owners.GetValueOrDefault(primary) + 1;
                }
            }
        }
        int adopted = 0;
        foreach (AudioProviderDefinition provider in providers)
        {
            foreach (AudioModelDefinition model in provider.Models)
            {
                if (AudioArtifactIndex.IsInstalled(provider.Id, model.Id))
                {
                    continue;
                }
                AudioWeightsRegistry.DownloadSpec[] specs = AudioWeightsRegistry.SpecsFor(provider.Id, model.Id);
                string placed = specs.Length > 0 ? AudioWeights.FindPlacedFile(provider, specs[0]) : enginePrimary(provider, model);
                if (placed is null || File.Exists(Path.ChangeExtension(placed, ".swarm.json")))
                {
                    continue;
                }
                if (specs.Length == 0 && owners.GetValueOrDefault(placed) != 1)
                {
                    Logs.Debug($"[AudioLab] Not stamping '{placed}': {owners.GetValueOrDefault(placed)} models resolve to it.");
                    continue;
                }
                WriteSidecar(placed, provider.Id, model.Id, AudioEngineBridge.EngineIdFor(provider.Id));
                adopted++;
            }
        }
        return adopted;
    }

    /// <summary>Who published the weights, taken from the source repo's owner rather than the provider name.
    ///
    /// <para>A provider is AudioLab's integration ("Whisper STT"); the author is whoever released the model
    /// ("openai"). Getting this from the URL keeps a stamp written here agreeing with the one the repack tool
    /// embeds, instead of the two disagreeing about the same artifact.</para></summary>
    private static string ResolveAuthor(AudioModelDefinition row, AudioProviderDefinition provider)
    {
        string url = row?.SourceUrl ?? "";
        const string HfPrefix = "https://huggingface.co/";
        if (url.StartsWith(HfPrefix, StringComparison.OrdinalIgnoreCase))
        {
            string owner = url[HfPrefix.Length..].Split('/')[0];
            if (!string.IsNullOrWhiteSpace(owner))
            {
                return owner;
            }
        }
        return provider.Name;
    }

    /// <summary>Removes the identity sidecar, so an uninstalled model stops being admitted even if some other
    /// file of its bundle survives.</summary>
    public static void RemoveSidecar(string primaryPath)
    {
        if (string.IsNullOrEmpty(primaryPath))
        {
            return;
        }
        string sidecarPath = Path.ChangeExtension(primaryPath, ".swarm.json");
        try
        {
            if (File.Exists(sidecarPath))
            {
                File.Delete(sidecarPath);
            }
        }
        catch (Exception ex)
        {
            Logs.Warning($"[AudioLab] Could not delete '{sidecarPath}': {ex.Message}");
        }
    }
}
