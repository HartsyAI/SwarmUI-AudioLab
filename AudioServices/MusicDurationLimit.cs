using System.Globalization;
using Newtonsoft.Json.Linq;
using HartsyInference.Engine.Recipes;

namespace Hartsy.Extensions.AudioLab.AudioServices;

/// <summary>The length a music request is sent with, and what to tell the user when it was not the length they asked for.</summary>
/// <param name="Seconds">What goes into the request; null when nothing was asked for, so the engine uses the family's own default.</param>
/// <param name="Asked">The length the engine will actually render, for messages that compare against it; null when the family is unknown.</param>
/// <param name="Note">A sentence for the user when the request was capped; empty otherwise.</param>
public readonly record struct MusicDuration(double? Seconds, double? Asked, string Note)
{
    /// <summary>Adds the note and the resolved length to a result, so the caller that shows the take can say what happened.</summary>
    public void AddTo(JObject result)
    {
        if (Asked is double asked)
        {
            result["duration_asked"] = asked;
        }
        if (!string.IsNullOrEmpty(Note))
        {
            result["duration_note"] = Note;
        }
    }
}

/// <summary>Caps a music request's length at what the model can render, so a slider never reaches the engine's refusal.
/// The limit is read from the engine's own recipe for the family; nothing here copies a per-model number.</summary>
public static class MusicDurationLimit
{
    /// <summary>Limits the extension sets below the engine's own, per AudioLab provider id. Stable Audio Open Small's DiT
    /// renders 11.89 s but is documented for 11, and ControlFoley has no engine limit but is trained on 8.</summary>
    private static readonly Dictionary<string, double> _providerCeilings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["controlfoley_sfx"] = 8.0,
        ["stableaudio_music"] = 11.0,
    };

    /// <summary>The extension's own ceiling for <paramref name="providerId"/>, or null when it adds none.</summary>
    public static double? CeilingFor(string providerId)
        => providerId is not null && _providerCeilings.TryGetValue(providerId, out double ceiling) ? ceiling : null;

    /// <summary>Applies the family's limit (and <paramref name="ceiling"/>, when lower) to <paramref name="requested"/>.</summary>
    /// <param name="familyId">The bare engine family id (<c>yue2</c>), not a spec token with a variant after a colon: the recipe registry matches ids exactly.</param>
    /// <param name="name">What the model is called in the note.</param>
    /// <param name="requested">What the user or API caller asked for; null when nothing was sent.</param>
    /// <param name="ceiling">A limit the extension sets below the engine's, or null.</param>
    public static MusicDuration Apply(string familyId, string name, double? requested, double? ceiling = null)
    {
        IMusicRecipe recipe = string.IsNullOrEmpty(familyId) ? null : MusicRecipeRegistry.Resolve(familyId);
        double? limit = Lowest(recipe?.Constraints.MaxDurationSeconds, ceiling);
        double? recipeDefault = recipe?.Defaults.Duration;
        if (requested is not double asked)
        {
            // Nothing sent: the family's own default is right, unless it is longer than a limit the extension sets lower.
            // Nothing was asked for, so nothing was shortened and there is no note.
            if (limit is double cap && recipeDefault is double fallback && fallback > cap)
            {
                return new MusicDuration(cap, cap, "");
            }
            return new MusicDuration(null, recipeDefault, "");
        }
        if (limit is double max && asked > max)
        {
            // The engine refuses a length over the limit by any amount; only the note ignores a difference too small to show.
            string note = asked > max + Tolerance
                ? $"{name} renders at most {Format(max)} s; {Format(asked)} s was requested, so this take is {Format(max)} s."
                : "";
            return new MusicDuration(max, max, note);
        }
        return new MusicDuration(asked, asked, "");
    }

    /// <summary>What a cloud provider gets when no length was sent: it has no recipe to fall back on.</summary>
    public const double CloudDefaultSeconds = 30.0;

    /// <summary>The <c>duration</c> arg for a request: what was sent, else (for a cloud provider) 30 s, else null so an engine
    /// family's own default applies (YuE2 300 s, ACE-Step 120 s) instead of a flat 30 s.</summary>
    public static double? ArgFor(double? sent, string providerId)
        => sent ?? (string.IsNullOrEmpty(AudioEngineBridge.EngineIdFor(providerId)) ? CloudDefaultSeconds : null);

    /// <summary>The metadata key core draws as a red row in the metadata panel.</summary>
    public const string WarningsKey = "parser_warnings";

    /// <summary>Adds <paramref name="note"/> to the warnings in <paramref name="meta"/>, once. The list is replaced, never changed: a cloned input
    /// shares its list objects with the other takes of the batch, which run on several threads.</summary>
    public static void AddWarning(IDictionary<string, object> meta, string note)
    {
        if (string.IsNullOrEmpty(note))
        {
            return;
        }
        List<string> next = meta.TryGetValue(WarningsKey, out object current) && current is List<string> old ? [.. old] : [];
        if (next.Contains(note))
        {
            return;
        }
        next.Add(note);
        meta[WarningsKey] = next;
    }

    /// <summary>Differences below this are too small to be worth a note.</summary>
    private const double Tolerance = 0.001;

    private static double? Lowest(double? a, double? b) => a is null ? b : b is null ? a : Math.Min(a.Value, b.Value);

    private static string Format(double seconds) => seconds.ToString("0.##", CultureInfo.InvariantCulture);
}
