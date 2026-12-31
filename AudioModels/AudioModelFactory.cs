using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using SwarmUI.Text2Image;
using SwarmUI.Utils;

namespace Hartsy.Extensions.AudioLab.AudioModels;

/// <summary>Factory for creating T2IModel instances from AudioProviderDefinition objects.
/// Mirrors the pattern from SwarmUI-API-Backends/Models/ModelFactory.cs.</summary>
public static class AudioModelFactory
{
    private static readonly Dictionary<string, T2IModelClass> _modelClasses = [];

    /// <summary>Creates a T2IModel from an AudioModelDefinition and AudioProviderDefinition.</summary>
    public static T2IModel Create(AudioModelDefinition model, AudioProviderDefinition provider)
        => Create(model, provider, null);

    // Keep the writable path on AudioArtifact, not the virtual selector alias. Otherwise Swarm's
    // automatic hash save can replace the identity sidecar and rewrite the entire checkpoint. Core serializes
    // Metadata.Title and Description from different objects. Populate both from the same row.
    private static T2IModel Create(AudioModelDefinition model, AudioProviderDefinition provider, T2IModel scanned)
    {
        AudioCard card = AudioCard.For(provider.Id, model.Id);
        T2IModelHandler.ModelMetadataStore source = scanned?.Metadata;
        string previewImage = scanned?.PreviewImage;
        if (string.IsNullOrWhiteSpace(previewImage) || previewImage == "imgs/model_placeholder.jpg")
        {
            previewImage = card?.Preview ?? "imgs/model_placeholder.jpg";
        }
        string fullName = provider.GetFullModelName(model.Id);
        T2IModelClass modelClass = ResolveModelClass(model.ModelClassId, model.ModelClassName, provider);
        HashSet<string> allTags = ["audiolab", provider.Category.ToString().ToLowerInvariant(), provider.EngineGroup];
        allTags.UnionWith(source?.Tags ?? []);
        return new T2IModel(scanned?.Handler, scanned?.OriginatingFolderPath, null, fullName)
        {
            Title = model.Name,
            Description = model.Description,
            ModelClass = modelClass,
            StandardWidth = 0,
            StandardHeight = 0,
            IsSupportedModelType = true,
            PreviewImage = previewImage,
            Metadata = new T2IModelHandler.ModelMetadataStore
            {
                ModelName = fullName,
                Title = model.Name,
                Author = card?.Author ?? source?.Author ?? provider.Name,
                Description = model.Description,
                PreviewImage = previewImage,
                StandardWidth = 0,
                StandardHeight = 0,
                License = string.IsNullOrEmpty(model.License) ? "Open Source" : model.License,
                UsageHint = card?.Details(model) ?? $"Audio processing via {provider.Name}",
                ModelClassType = modelClass.ID,
                Tags = [.. allTags],
                Hash = source?.Hash,
                SpecialFormat = source?.SpecialFormat,
                Date = source?.Date,
                MergedFrom = source?.MergedFrom,
                TriggerPhrase = source?.TriggerPhrase,
                PredictionType = source?.PredictionType,
                TextEncoders = source?.TextEncoders,
                Preprocessor = source?.Preprocessor,
                TimeCreated = source?.TimeCreated ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                TimeModified = source?.TimeModified ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            }
        };
    }

    /// <summary>Builds the selector entries for a file-backed provider from artifacts actually on disk.
    ///
    /// <para>Unlike <see cref="CreateAllModels"/> these are not invented: a catalog row appears only when
    /// <see cref="AudioArtifactIndex"/> admitted a validated artifact for it, so an uninstalled or
    /// half-downloaded model has no entry at all.</para></summary>
    public static Dictionary<string, T2IModel> ProjectScannedModels(AudioProviderDefinition provider)
    {
        Dictionary<string, T2IModel> models = [];
        foreach (AudioArtifact artifact in AudioArtifactIndex.Admitted.Values)
        {
            if (artifact.ProviderId != provider.Id)
            {
                continue;
            }
            AudioModelDefinition row = provider.Models.FirstOrDefault(candidate => candidate.Id == artifact.ModelId);
            if (row is not null)
            {
                models[artifact.DisplayName] = Create(row, provider, artifact.ScannedModel);
            }
        }
        return models;
    }

    /// <summary>Creates all T2IModel instances for a provider.</summary>
    public static Dictionary<string, T2IModel> CreateAllModels(AudioProviderDefinition provider)
    {
        Dictionary<string, T2IModel> models = [];
        foreach (AudioModelDefinition modelDef in provider.Models)
        {
            string fullName = provider.GetFullModelName(modelDef.Id);
            models[fullName] = Create(modelDef, provider);
            Logs.Debug($"[AudioModelFactory] Created model: {fullName}");
        }
        return models;
    }

    /// <summary>Class ids these providers used before they adopted core's own, mapped to what core calls them.
    ///
    /// <para>A stamped artifact carries its class id in <c>modelspec.architecture</c>, so weights installed before
    /// the switch still name the old id on disk. Core resolves that through
    /// <see cref="T2IModelClassSorter.Remaps"/> before it looks a class up, which is exactly this case — without
    /// it an already-installed ACE-Step or YuE2 model would come back unclassified and show no audio params at
    /// all. Re-stamping happens naturally on the next install; these entries keep the old ones working forever.</para></summary>
    private static readonly Dictionary<string, string> LegacyClassRemaps = new()
    {
        ["acestep_music"] = "ace-step-1_5",
        ["minimax_music3"] = "minimax-music-3",
        ["yue2_music"] = "yue-2",
    };

    /// <summary>Teaches core's sorter the pre-adoption class ids. Call before the first model scan.</summary>
    public static void RegisterLegacyClassRemaps()
    {
        foreach ((string old, string now) in LegacyClassRemaps)
        {
            T2IModelClassSorter.Remaps[old] = now;
        }
    }

    /// <summary>Teach the first file scan how to classify stamped providers and their variant overrides.
    /// Backend startup can happen later. Registering a class does not publish a model or enable a provider.</summary>
    internal static void RegisterFileBackedClasses()
    {
        foreach (AudioProviderDefinition provider in AudioProviderRegistry.All)
        {
            if (!provider.FileBacked)
            {
                continue;
            }
            GetOrCreateModelClass(provider);
            foreach (AudioModelDefinition row in provider.Models)
            {
                if (!string.IsNullOrWhiteSpace(row.ModelClassId))
                {
                    ResolveModelClass(row.ModelClassId, row.ModelClassName, provider);
                }
            }
        }
    }

    /// <summary>Gets or creates a T2IModelClass for the provider. Registers compat class with IsAudioModel = true.</summary>
    public static T2IModelClass GetOrCreateModelClass(AudioProviderDefinition provider)
        => GetOrCreateModelClass(provider.ModelClassId, provider.ModelClassName, provider.Category);

    /// <summary>Resolves the class for one catalog row: the provider's class, or the row's own override attached
    /// to the provider's compat class. Keeping the override under the provider's compat is what lets a variant
    /// (ACE-Step Turbo) gate its own params without losing the family's core compat class — and therefore
    /// without losing the core param group core grants to that compat class.</summary>
    private static T2IModelClass ResolveModelClass(string rowClassId, string rowClassName, AudioProviderDefinition provider)
    {
        T2IModelClass providerClass = GetOrCreateModelClass(provider);
        if (string.IsNullOrEmpty(rowClassId) || rowClassId == provider.ModelClassId)
        {
            return providerClass;
        }
        return GetOrCreateModelClass(rowClassId, rowClassName ?? provider.ModelClassName, provider.Category, providerClass.CompatClass);
    }

    /// <summary>Gets or creates a T2IModelClass by explicit ID and name. Registers compat class with IsAudioModel = true.
    ///
    /// <para><paramref name="compatOverride"/> attaches a new model class to an EXISTING compat class rather than
    /// minting a parallel one. That is how a per-variant class (ACE-Step Turbo) keeps its own <c>curArch</c> for
    /// param gating while still reporting core's <c>curCompatClass</c> — the same shape
    /// SwarmUI-HartsyInference-Backend uses for its <c>ace-step-v1</c> class.</para></summary>
    public static T2IModelClass GetOrCreateModelClass(string id, string name, AudioCategory category, T2IModelCompatClass compatOverride = null)
    {
        if (!_modelClasses.TryGetValue(id, out T2IModelClass modelClass))
        {
            // Both sorter registries are Dictionary.Add and throw on a duplicate id. Core owns the audio classes
            // we care about (ace-step-1_5, minimax-music-3, yue-2), so adopt an existing class instead of
            // colliding — that is the path every family core knows about now takes.
            string key = id.ToLowerInvariant();
            if (T2IModelClassSorter.ModelClasses.TryGetValue(key, out T2IModelClass existing))
            {
                _modelClasses[id] = existing;
                Logs.Debug($"[AudioModelFactory] Reusing already-registered model class: {id}");
                return existing;
            }
            T2IModelCompatClass compat = compatOverride;
            if (compat is null && !T2IModelClassSorter.CompatClasses.TryGetValue(key, out compat))
            {
                compat = T2IModelClassSorter.RegisterCompat(new()
                {
                    ID = id,
                    ShortCode = GetShortCode(category),
                    IsAudioModel = true
                });
            }
            modelClass = new T2IModelClass
            {
                ID = id,
                Name = name,
                CompatClass = compat,
                StandardWidth = 0,
                StandardHeight = 0,
                // Deliberately never matches by heuristic: a scanned audio artifact is classified from its
                // embedded modelspec.architecture, which the sorter checks before it consults any predicate.
                // A predicate here would only let one audio class steal another's files.
                IsThisModelOfClass = (model, header) => false
            };
            _modelClasses[id] = modelClass;
            T2IModelClassSorter.Register(modelClass);
            Logs.Debug($"[AudioModelFactory] Registered model class: {id} ({name})");
        }
        return modelClass;
    }

    private static string GetShortCode(AudioCategory cat) => cat switch
    {
        AudioCategory.TTS => "TTS",
        AudioCategory.STT => "STT",
        AudioCategory.AudioGeneration => "Gen",
        AudioCategory.VoiceConversion => "Clone",
        AudioCategory.AudioProcessing => "Proc",
        AudioCategory.SpeechToSpeech => "S2S",
        _ => "Audio"
    };
}
