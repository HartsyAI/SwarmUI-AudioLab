using System.IO;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using FreneticUtilities.FreneticExtensions;
using Hartsy.Extensions.AudioLab.AudioBackends;
using Hartsy.Extensions.AudioLab.AudioModels;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using Hartsy.Extensions.AudioLab.WebAPI.Models;
using Newtonsoft.Json.Linq;
using SwarmUI.Accounts;
using SwarmUI.Backends;
using SwarmUI.Core;
using SwarmUI.Utils;
using SwarmUI.WebAPI;
using System.Text;

namespace Hartsy.Extensions.AudioLab.AudioAPI;

/// <summary>Permission definitions for the AudioLab API endpoints.</summary>
public static class AudioLabPermissions
{
    /// <summary>Permission group for all AudioLab API operations.</summary>
    public static readonly PermInfoGroup AudioLabPermGroup = new("AudioLab", "Permissions related to AudioLab functionality for API calls and voice processing.");

    /// <summary>Permission for processing audio through any provider.</summary>
    public static readonly PermInfo PermProcessAudio = Permissions.Register(new("audio_process", "Process Audio", "Allows processing of audio through any audio provider.", PermissionDefault.POWERUSERS, AudioLabPermGroup));

    /// <summary>Permission for managing audio backend providers.</summary>
    public static readonly PermInfo PermManageBackends = Permissions.Register(new("audio_manage_backends", "Manage Audio Backends", "Allows managing audio backend providers.", PermissionDefault.POWERUSERS, AudioLabPermGroup));

    /// <summary>Permission for checking audio provider status.</summary>
    public static readonly PermInfo PermCheckStatus = Permissions.Register(new("audio_check_status", "Check Audio Status", "Allows checking the status of audio providers.", PermissionDefault.POWERUSERS, AudioLabPermGroup));

    /// <summary>Permission for saving/loading DAW projects (per-user data).</summary>
    public static readonly PermInfo PermDawProjects = Permissions.Register(new("audio_daw_projects", "AudioLab DAW Projects", "Allows saving and loading personal AudioLab DAW projects.", PermissionDefault.USER, AudioLabPermGroup));
}

/// <summary>AudioLab API endpoints — provider-aware audio processing.</summary>
[API.APIClass("AudioLab API with provider-based audio processing")]
public static class AudioLabAPI
{
    /// <summary>Cap on any single string arg to ProcessAudio: 64 MB of base64 (~48 MB decoded), well above any
    /// realistic reference clip while still rejecting a runaway payload.</summary>
    public const int MaxArgStringLength = 64 * 1024 * 1024;

    /// <summary>Cap on the known text handed to a word aligner (lyrics, a script): the clip it is timed against
    /// has to fit a single 30-second model window, so anything near this is already far past useful.</summary>
    public const int MaxAlignTextLength = 20_000;

    /// <summary>Registers all API endpoints.</summary>
    public static void Register()
    {
        try
        {
            API.RegisterAPICall(ProcessAudio, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(ProcessSTT, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(AudioLabAlignLyrics, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(ProcessTTS, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(AudioLabSpeakRaw, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(ProcessWorkflow, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(GetAllProvidersStatus, false, AudioLabPermissions.PermCheckStatus);
            API.RegisterAPICall(GetInstallationStatus, false, AudioLabPermissions.PermCheckStatus);
            API.RegisterAPICall(ConvertAudioFormat, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(AudioLabTimeStretch, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(AudioLabListEngines, false, AudioLabPermissions.PermCheckStatus);
            API.RegisterAPICall(AudioLabInstallEngine, true, AudioLabPermissions.PermManageBackends);
            API.RegisterAPICall(AudioLabInstallAllModels, true, AudioLabPermissions.PermManageBackends);
            API.RegisterAPICall(AudioLabUninstallEngine, true, AudioLabPermissions.PermManageBackends);
            API.RegisterAPICall(AudioLabRemoveAllModels, true, AudioLabPermissions.PermManageBackends);
            API.RegisterAPICall(AudioLabSaveProject, true, AudioLabPermissions.PermDawProjects);
            API.RegisterAPICall(AudioLabLoadProject, false, AudioLabPermissions.PermDawProjects);
            API.RegisterAPICall(AudioLabListProjects, false, AudioLabPermissions.PermDawProjects);
            API.RegisterAPICall(AudioLabDeleteProject, true, AudioLabPermissions.PermDawProjects);
            API.RegisterAPICall(AudioLabSaveProjectAudio, true, AudioLabPermissions.PermDawProjects);
            API.RegisterAPICall(AudioLabLoadProjectAudio, false, AudioLabPermissions.PermDawProjects);
            API.RegisterAPICall(AudioLabListProjectAudio, false, AudioLabPermissions.PermDawProjects);
            API.RegisterAPICall(AudioLabScoreCapabilities, false, AudioLabPermissions.PermDawProjects);
            API.RegisterAPICall(AudioLabPlanScore, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(AudioLabTranscribeScore, false, AudioLabPermissions.PermProcessAudio);
            API.RegisterAPICall(AudioLabFetchSoundfont, true, AudioLabPermissions.PermManageBackends);
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Failed to register API endpoints: {ex.Message}");
            throw;
        }
    }

    /// <summary>Tempo-preserving time-stretch (and optional pitch shift) via ffmpeg atempo.
    /// rate = output tempo multiplier (2.0 = twice as fast / half as long). semitones shifts pitch.</summary>
    public static async Task<JObject> AudioLabTimeStretch(Session session, JObject input)
    {
        try
        {
            string audioData = input["audio_data"]?.ToString();
            double rate = input["rate"]?.Value<double>() ?? 1.0;
            double semitones = input["semitones"]?.Value<double>() ?? 0;
            if (string.IsNullOrEmpty(audioData))
            {
                return AudioLab.CreateErrorResponse("audio_data is required", "missing_audio");
            }
            if (rate < 0.25 || rate > 4.0)
            {
                return AudioLab.CreateErrorResponse("rate must be within 0.25-4.0", "bad_rate");
            }
            string ffmpeg = Utilities.FfmegLocation.Value;
            if (string.IsNullOrEmpty(ffmpeg))
            {
                return AudioLab.CreateErrorResponse("ffmpeg not found. Install ffmpeg and ensure it is in your PATH.", "ffmpeg_not_found");
            }
            byte[] audioBytes = Convert.FromBase64String(audioData);
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "audiolab");
            System.IO.Directory.CreateDirectory(tempDir);
            string inputPath = System.IO.Path.Combine(tempDir, $"stretch_input_{Guid.NewGuid()}.wav");
            string outputPath = System.IO.Path.Combine(tempDir, $"stretch_output_{Guid.NewGuid()}.wav");
            try
            {
                await System.IO.File.WriteAllBytesAsync(inputPath, audioBytes);
                // Pitch shift = resample by 2^(semi/12) then counter-stretch; atempo legal range is
                // 0.5-2.0 so the total tempo factor is decomposed into a chain.
                double pitchFactor = Math.Pow(2, semitones / 12.0);
                double tempo = rate / pitchFactor;
                List<string> filters = [];
                if (Math.Abs(semitones) > 0.01)
                {
                    filters.Add($"asetrate=44100*{pitchFactor.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture)},aresample=44100");
                }
                double remaining = tempo;
                while (remaining < 0.5 || remaining > 2.0)
                {
                    double step = remaining < 0.5 ? 0.5 : 2.0;
                    filters.Add($"atempo={step.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture)}");
                    remaining /= step;
                }
                if (Math.Abs(remaining - 1.0) > 0.0001)
                {
                    filters.Add($"atempo={remaining.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture)}");
                }
                List<string> args = ["-i", inputPath, "-y"];
                if (filters.Count > 0)
                {
                    args.AddRange(["-filter:a", string.Join(",", filters)]);
                }
                args.AddRange(["-codec:a", "pcm_s16le", "-ar", "44100", outputPath]);
                string result = await Utilities.QuickRunProcess(ffmpeg, [.. args]);
                Logs.Debug($"[AudioLab] ffmpeg stretch output: {result}");
                if (!System.IO.File.Exists(outputPath))
                {
                    return AudioLab.CreateErrorResponse("Time-stretch failed - no output file produced", "stretch_failed");
                }
                byte[] outputBytes = await System.IO.File.ReadAllBytesAsync(outputPath);
                return AudioLab.CreateSuccessResponse(new JObject()
                {
                    ["audio_data"] = Convert.ToBase64String(outputBytes),
                    ["rate"] = rate,
                    ["semitones"] = semitones
                });
            }
            finally
            {
                try { System.IO.File.Delete(inputPath); } catch { }
                try { System.IO.File.Delete(outputPath); } catch { }
            }
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] TimeStretch failed: {ex.Message}");
            return AudioLab.CreateErrorResponse($"Time-stretch failed: {ex.Message}", "stretch_failed");
        }
    }

    #region DAW Projects

    /// <summary>Legacy per-user generic-data namespace DAW projects were stored under before moving to files.</summary>
    private const string DawProjectDataName = "audiolab_daw";

    /// <summary>Max serialized project size accepted (base64 audio inflates ~1.33x).</summary>
    private const int MaxProjectBytes = 64 * 1024 * 1024;

    /// <summary>One upload at a time per project audio folder, so each quota check sees the files the others have written.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> ProjectAudioGates = new();

    /// <summary>Per-user legacy-project migration, run once and awaited by every project call so none races it.</summary>
    private static readonly ConcurrentDictionary<string, Lazy<Task>> ProjectMigrations = new();

    /// <summary>Per-user DAW project folder. Kept out of Data/Audio, which core serves to any logged-in user.</summary>
    private static string ProjectDir(User user)
    {
        string dir = Path.Combine(Utilities.CombinePathWithAbsolute(Environment.CurrentDirectory, Program.DataDir, "AudioLabProjects"), user.UserID);
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>Cleans a project name into its file stem (lowercased like the old generic-data keys), or null if nothing usable remains.</summary>
    private static string ProjectStem(string name)
    {
        string stem = Utilities.StrictFilenameClean(name.ToLowerFast()).Replace('/', '_');
        return string.IsNullOrWhiteSpace(stem) ? null : stem;
    }

    /// <summary>Full path of a project file for the given stem.</summary>
    private static string ProjectPath(User user, string stem) => Path.Combine(ProjectDir(user), $"{stem}.json");

    /// <summary>Writes a project file via temp-then-rename so a crash never leaves a half-written project.</summary>
    private static async Task WriteProjectFile(string path, string json)
    {
        string tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllTextAsync(tmp, json);
        File.Move(tmp, path, true);
    }

    /// <summary>Waits for the one-time move of a user's legacy DB-stored projects out to files. A failed run is retried next call.</summary>
    private static async Task MigrateLegacyProjects(User user)
    {
        Lazy<Task> migration = ProjectMigrations.GetOrAdd(user.UserID, _ => new(() => RunLegacyProjectMigration(user)));
        try
        {
            await migration.Value;
        }
        catch (Exception ex)
        {
            ProjectMigrations.TryRemove(new KeyValuePair<string, Lazy<Task>>(user.UserID, migration));
            Logs.Error($"[AudioLab] Migrating legacy DAW projects for user '{user.UserID}' failed: {ex.ReadableString()}");
        }
    }

    /// <summary>Moves each legacy DB-stored project (embedded audio) to a file, then drops its DB row.</summary>
    private static async Task RunLegacyProjectMigration(User user)
    {
        foreach (SessionHandler.GenericDataStore entry in user.GetAllGenericData(DawProjectDataName))
        {
            string name = entry.ID.After("///").After("///");
            string stem = ProjectStem(name);
            if (stem is null || string.IsNullOrEmpty(entry.Data))
            {
                continue;
            }
            string path = ProjectPath(user, stem);
            for (int i = 2; File.Exists(path); i++)
            {
                path = ProjectPath(user, $"{stem}_{i}");
            }
            await WriteProjectFile(path, entry.Data);
            user.DeleteGenericData(DawProjectDataName, name);
        }
    }

    /// <summary>Save a DAW project's arrangement JSON under the user's account. Its clip audio is stored separately
    /// (AudioLabSaveProjectAudio) and listed in the JSON's "audio" map; older projects carry it inline as "blobs".
    /// A save whose listed audio is not all on the server is refused with "audio_missing" and the keys it lacks.</summary>
    public static async Task<JObject> AudioLabSaveProject(Session session, JObject input)
    {
        try
        {
            string name = input["name"]?.ToString()?.Trim();
            string json = input["project_json"]?.ToString();
            if (string.IsNullOrWhiteSpace(name))
            {
                return AudioLab.CreateErrorResponse("Missing 'name' parameter", "missing_name");
            }
            if (string.IsNullOrEmpty(json))
            {
                return AudioLab.CreateErrorResponse("Missing 'project_json' parameter", "missing_project");
            }
            if (json.Length > MaxProjectBytes)
            {
                return AudioLab.CreateErrorResponse($"Project too large ({json.Length / (1024 * 1024)}MB, max {MaxProjectBytes / (1024 * 1024)}MB)", "project_too_large");
            }
            string stem = ProjectStem(name);
            if (stem is null)
            {
                return AudioLab.CreateErrorResponse("Project name has no usable characters", "invalid_name");
            }
            // Parsed before anything is written, so a malformed body leaves the saved project as it was
            JObject parsed = JObject.Parse(json);
            await MigrateLegacyProjects(session.User);
            // The audio check, the JSON write and the prune run under the upload gate, so a concurrent save cannot
            // prune audio this one has just checked, and a save never writes references to audio that is gone
            string dir = ProjectAudioDir(session.User, name);
            JObject audioRefs = parsed["audio"] as JObject;
            SemaphoreSlim gate = ProjectAudioGates.GetOrAdd(dir, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync();
            try
            {
                if (audioRefs is not null)
                {
                    List<string> missing = DawProjectAudio.MissingKeys(dir, audioRefs.Properties().Select(p => p.Name));
                    if (missing.Count > 0)
                    {
                        JObject refused = AudioLab.CreateErrorResponse($"{missing.Count} clip(s) of this project are no longer on the server", "audio_missing");
                        refused["missing"] = new JArray(missing);
                        return refused;
                    }
                }
                await WriteProjectFile(ProjectPath(session.User, stem), json);
                // Audio stored beside the project that this version no longer uses goes (projects with inline audio keep none)
                if (audioRefs is not null)
                {
                    HashSet<string> keep = [.. audioRefs.Properties().Select(p => p.Name)];
                    DawProjectAudio.Prune(dir, keep);
                }
            }
            finally
            {
                gate.Release();
            }
            return AudioLab.CreateSuccessResponse(new JObject() { ["name"] = name, ["size"] = json.Length });
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] SaveProject failed: {ex.Message}");
            return AudioLab.CreateErrorResponse($"Save failed: {ex.Message}", "save_failed");
        }
    }

    /// <summary>Load a previously saved DAW project by name.</summary>
    public static async Task<JObject> AudioLabLoadProject(Session session, JObject input)
    {
        try
        {
            string name = input["name"]?.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                return AudioLab.CreateErrorResponse("Missing 'name' parameter", "missing_name");
            }
            await MigrateLegacyProjects(session.User);
            string stem = ProjectStem(name);
            string path = stem is null ? null : ProjectPath(session.User, stem);
            if (path is null || !File.Exists(path))
            {
                return AudioLab.CreateErrorResponse($"No project named '{name}'", "not_found");
            }
            string json = await File.ReadAllTextAsync(path);
            return AudioLab.CreateSuccessResponse(new JObject() { ["name"] = name, ["project_json"] = json });
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] LoadProject failed: {ex.Message}");
            return AudioLab.CreateErrorResponse($"Load failed: {ex.Message}", "load_failed");
        }
    }

    /// <summary>List the user's saved DAW project names.</summary>
    public static async Task<JObject> AudioLabListProjects(Session session, JObject input)
    {
        try
        {
            await MigrateLegacyProjects(session.User);
            List<string> names = [.. Directory.EnumerateFiles(ProjectDir(session.User), "*.json").Select(Path.GetFileNameWithoutExtension).Order()];
            return AudioLab.CreateSuccessResponse(new JObject() { ["projects"] = JArray.FromObject(names) });
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] ListProjects failed: {ex.Message}");
            return AudioLab.CreateErrorResponse($"List failed: {ex.Message}", "list_failed");
        }
    }

    /// <summary>Delete a saved DAW project.</summary>
    public static async Task<JObject> AudioLabDeleteProject(Session session, JObject input)
    {
        try
        {
            string name = input["name"]?.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                return AudioLab.CreateErrorResponse("Missing 'name' parameter", "missing_name");
            }
            await MigrateLegacyProjects(session.User);
            string stem = ProjectStem(name);
            if (stem is not null)
            {
                File.Delete(ProjectPath(session.User, stem));
                DawProjectAudio.DeleteAll(DawProjectAudio.AudioDir(ProjectDir(session.User), stem));
            }
            return AudioLab.CreateSuccessResponse(new JObject() { ["name"] = name });
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] DeleteProject failed: {ex.Message}");
            return AudioLab.CreateErrorResponse($"Delete failed: {ex.Message}", "delete_failed");
        }
    }

    /// <summary>The audio folder of a named project, or null when the name has no usable characters.</summary>
    private static string ProjectAudioDir(User user, string name)
    {
        string stem = string.IsNullOrWhiteSpace(name) ? null : ProjectStem(name.Trim());
        return stem is null ? null : DawProjectAudio.AudioDir(ProjectDir(user), stem);
    }

    /// <summary>Store one clip's audio for a DAW project ({name, key, audio_b64}), as a file beside the project.</summary>
    public static async Task<JObject> AudioLabSaveProjectAudio(Session session, JObject input)
    {
        try
        {
            await MigrateLegacyProjects(session.User);
            string dir = ProjectAudioDir(session.User, input["name"]?.ToString());
            string key = DawProjectAudio.SafeKey(input["key"]?.ToString());
            string b64 = input["audio_b64"]?.ToString();
            if (dir is null || key is null || string.IsNullOrEmpty(b64))
            {
                return AudioLab.CreateErrorResponse("name, key (letters, digits, - and _) and audio_b64 are required", "invalid_request");
            }
            if (b64.Length / 4L * 3 > DawProjectAudio.MaxFileBytes)
            {
                return AudioLab.CreateErrorResponse($"One clip's audio is over {DawProjectAudio.MaxFileBytes / (1024 * 1024)} MB", "audio_too_large");
            }
            byte[] data = Convert.FromBase64String(b64);
            SemaphoreSlim gate = ProjectAudioGates.GetOrAdd(dir, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync();
            try
            {
                long others = DawProjectAudio.List(dir).Where(kv => kv.Key != key).Sum(kv => kv.Value);
                if (others + data.Length > DawProjectAudio.MaxProjectBytes)
                {
                    return AudioLab.CreateErrorResponse($"The project's audio would pass {DawProjectAudio.MaxProjectBytes / (1024 * 1024 * 1024)} GB", "project_too_large");
                }
                await DawProjectAudio.Write(dir, key, data);
            }
            finally
            {
                gate.Release();
            }
            return AudioLab.CreateSuccessResponse(new JObject() { ["key"] = key, ["size"] = data.Length });
        }
        catch (FormatException)
        {
            return AudioLab.CreateErrorResponse("audio_b64 is not valid base64", "invalid_request");
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] SaveProjectAudio failed: {ex.Message}");
            return AudioLab.CreateErrorResponse($"Saving the audio failed: {ex.Message}", "save_failed");
        }
    }

    /// <summary>Load one clip's audio of a DAW project ({name, key}) as base64.</summary>
    public static async Task<JObject> AudioLabLoadProjectAudio(Session session, JObject input)
    {
        try
        {
            await MigrateLegacyProjects(session.User);
            string dir = ProjectAudioDir(session.User, input["name"]?.ToString());
            string key = DawProjectAudio.SafeKey(input["key"]?.ToString());
            if (dir is null || key is null)
            {
                return AudioLab.CreateErrorResponse("name and key are required", "invalid_request");
            }
            byte[] data = await DawProjectAudio.Read(dir, key);
            if (data is null)
            {
                return AudioLab.CreateErrorResponse($"The project has no audio '{key}'", "not_found");
            }
            return AudioLab.CreateSuccessResponse(new JObject() { ["key"] = key, ["audio_b64"] = Convert.ToBase64String(data) });
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] LoadProjectAudio failed: {ex.Message}");
            return AudioLab.CreateErrorResponse($"Loading the audio failed: {ex.Message}", "load_failed");
        }
    }

    /// <summary>List the audio a DAW project holds ({name}) as key to size, so a save uploads only what is missing.</summary>
    public static async Task<JObject> AudioLabListProjectAudio(Session session, JObject input)
    {
        try
        {
            await MigrateLegacyProjects(session.User);
            string dir = ProjectAudioDir(session.User, input["name"]?.ToString());
            if (dir is null)
            {
                return AudioLab.CreateErrorResponse("name is required", "invalid_request");
            }
            JObject audio = [];
            foreach ((string key, long size) in DawProjectAudio.List(dir))
            {
                audio[key] = size;
            }
            return AudioLab.CreateSuccessResponse(new JObject() { ["audio"] = audio });
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] ListProjectAudio failed: {ex.Message}");
            return AudioLab.CreateErrorResponse($"Listing the audio failed: {ex.Message}", "list_failed");
        }
    }

    #endregion

    #region Generic Provider Processing

    /// <summary>Process audio through a specific provider. Takes provider_id and routes to the correct engine.</summary>
    public static async Task<JObject> ProcessAudio(Session session, JObject input)
    {
        try
        {
            string providerId = input["provider_id"]?.ToString();
            if (string.IsNullOrEmpty(providerId))
            {
                return AudioLab.CreateErrorResponse("provider_id is required", "missing_provider");
            }

            AudioProviderDefinition provider = AudioProviderRegistry.GetById(providerId);
            if (provider == null)
            {
                return AudioLab.CreateErrorResponse($"Unknown provider: {providerId}", "unknown_provider");
            }

            if (input["args"] is not JObject argsObj || !argsObj.Properties().Any())
            {
                return AudioLab.CreateErrorResponse("args is required and must be a non-empty object", "missing_args");
            }
            Dictionary<string, object> args = [];
            foreach (JProperty prop in argsObj.Properties())
            {
                // This endpoint is a generic passthrough, so it can't validate per-provider shapes — but an
                // oversized base64 blob must be rejected before it reaches a provider or an upstream API, at any
                // depth: a multi-speaker call nests its reference clips in an array of turns.
                IEnumerable<JToken> values = prop.Value is JContainer container ? container.DescendantsAndSelf() : [prop.Value];
                JToken oversized = values.FirstOrDefault(static t => t?.Type == JTokenType.String && ((string)t).Length > MaxArgStringLength);
                if (oversized is not null)
                {
                    return AudioLab.CreateErrorResponse(
                        $"{oversized.Path} is {((string)oversized).Length / (1024 * 1024)} MB, over the {MaxArgStringLength / (1024 * 1024)} MB limit for a single argument.",
                        "arg_too_large");
                }
                args[prop.Name] = prop.Value?.ToObject<object>();
            }

            JObject result = await AudioServerManager.Instance.ProcessAsync(provider, args, session?.User);
            return result;
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("Audio processing failed", "processing_error", ex);
        }
    }

    #endregion

    #region Backward-Compatible Endpoints

    /// <summary>Process Speech-to-Text. <c>word_timestamps</c> adds a time span per word to the response, and
    /// <c>align_text</c> (with it) times that known text instead of transcribing.</summary>
    public static async Task<JObject> ProcessSTT(Session session, JObject input)
    {
        try
        {
            STTRequest request = ParseSTTRequest(input, session.ID);
            long sttStart = Environment.TickCount64;
            JObject result = await TranscribeAsync(session, request.AudioData, request.Language,
                input["task"]?.ToString(), input["provider_id"]?.ToString(), input["model"]?.ToString(),
                AudioIo.ReadFlag(input["word_timestamps"]), input["align_text"]?.ToString());

            if (result["success"]?.Value<bool>() == true)
            {
                STTResponse response = new()
                {
                    Success = true,
                    Transcription = result["text"]?.ToString() ?? "",
                    Confidence = result["confidence"]?.Value<float>() ?? 0f,
                    Words = result["words"] as JArray ?? [],
                    Duration = (double?)result["duration"] ?? 0,
                    Language = request.Language,
                    ProcessingTime = (Environment.TickCount64 - sttStart) / 1000.0,
                    SessionId = session.ID
                };
                return response.ToJObject();
            }
            return result;
        }
        catch (ArgumentException ex)
        {
            return AudioLab.CreateErrorResponse("Invalid STT request parameters", "invalid_request", ex);
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("STT processing failed", "processing_error", ex);
        }
    }

    /// <summary>Times the words of a vocal clip with whichever speech models the caller names: with <c>lyrics</c>
    /// only the aligner (<c>align_provider_id</c>, <c>align_model</c>; Whisper by default) runs; without them
    /// <c>stt_provider_id</c> and <c>stt_model</c> transcribe, and a transcriber that cannot time words has its text
    /// timed by the aligner. See <see cref="LyricsAlignment"/>.</summary>
    public static async Task<JObject> AudioLabAlignLyrics(Session session, JObject input)
    {
        try
        {
            string audio = input["audio_data"]?.ToString() ?? "";
            string language = input["language"]?.ToString() ?? AudioConfiguration.DefaultLanguage;
            if (string.IsNullOrWhiteSpace(audio))
            {
                return AudioLab.CreateErrorResponse("No audio supplied to align", "invalid_request");
            }
            if (audio.Length > MaxArgStringLength)
            {
                return AudioLab.CreateErrorResponse(
                    $"The audio is {audio.Length / (1024 * 1024)} MB encoded, over the {MaxArgStringLength / (1024 * 1024)} MB limit. Align a shorter section.",
                    "arg_too_large");
            }
            if (string.IsNullOrWhiteSpace(language))
            {
                language = AudioConfiguration.DefaultLanguage;
            }
            return await LyricsAlignment.RunAsync(input, call =>
                TranscribeAsync(session, audio, language, null, call.ProviderId, call.Model, call.WordTimestamps, call.AlignText));
        }
        catch (ArgumentException ex)
        {
            return AudioLab.CreateErrorResponse("Invalid lyrics alignment request", "invalid_request", ex);
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("Lyrics alignment failed", "processing_error", ex);
        }
    }

    /// <summary>One speech-to-text call through the provider registry: the named provider (the first STT provider
    /// when none is named) and its model variant, returning the provider's result or an error response.</summary>
    private static async Task<JObject> TranscribeAsync(Session session, string audioData, string language, string task,
        string providerId, string model, bool wordTimestamps, string alignText)
    {
        if (alignText is not null && alignText.Length > MaxAlignTextLength)
        {
            return AudioLab.CreateErrorResponse(
                $"The text to align is {alignText.Length} characters, over the {MaxAlignTextLength} limit. It has to fit one 30-second window anyway.",
                "arg_too_large");
        }
        AudioProviderDefinition sttProvider = !string.IsNullOrEmpty(providerId)
            ? AudioProviderRegistry.GetById(providerId)
            : AudioProviderRegistry.GetByCategory(AudioCategory.STT).FirstOrDefault();

        if (sttProvider == null)
        {
            return AudioLab.CreateErrorResponse("No STT provider available", "no_provider");
        }

        Dictionary<string, object> args = new()
        {
            ["audio_data"] = audioData,
            ["language"] = language
        };
        // Whisper's task (transcribe or translate), under the key the generate path sends it as
        if (!string.IsNullOrWhiteSpace(task))
        {
            args["task"] = task;
        }
        // Known text is only used by the engine alongside word timestamps (it ignores it otherwise and would
        // silently transcribe instead), so asking to align it asks for word timestamps too.
        if (!string.IsNullOrWhiteSpace(alignText))
        {
            args["align_text"] = alignText;
            wordTimestamps = true;
        }
        if (wordTimestamps)
        {
            args["word_timestamps"] = true;
        }
        // A requested model used to be read off the request and then dropped on the floor: whatever the
        // caller asked for, the engine got no variant and loaded the provider's default. Tiny and turbo are
        // a factor of twenty apart in cost, so silently ignoring the choice is not a small thing — it is
        // the difference between a transcription that keeps up with a conversation and one that does not.
        // The variant travels as __model_id, the same key the generate path injects.
        if (!string.IsNullOrWhiteSpace(model))
        {
            AudioModelDefinition chosen = sttProvider.Models
                .FirstOrDefault(m => m.Id.Equals(model, StringComparison.OrdinalIgnoreCase));
            if (chosen is null)
            {
                return AudioLab.CreateErrorResponse(
                    $"'{model}' is not a model of '{sttProvider.Id}'. Available: "
                    + string.Join(", ", sttProvider.Models.Select(m => m.Id)) + ".",
                    "unknown_model");
            }
            args["__model_id"] = chosen.Id;
        }

        return await AudioServerManager.Instance.ProcessAsync(sttProvider, args, session?.User);
    }

    /// <summary>Process Text-to-Speech (backward compatible).</summary>
    /// <summary>Synthesizes speech and writes it as raw 16 kHz mono 16-bit PCM, returning a URL the caller
    /// fetches with a plain GET.
    ///
    /// <para>Exists for voice satellites. <see cref="ProcessTTS"/> returns a whole WAV base64-encoded inside a
    /// JSON envelope, and never reports the sample rate it synthesized at; a microcontroller with a few hundred
    /// KB of RAM cannot buffer 320 KB of base64 to recover 240 KB of audio, and would have to parse the WAV's
    /// <c>fmt </c> chunk to find out what rate it got. Here the rate is fixed by the server, the container is
    /// gone, and the body is bytes the device can feed straight to its DAC.</para>
    ///
    /// <para>Two steps on purpose: SwarmUI's API layer returns JSON, so this returns a URL under
    /// <c>/Audio/</c>, which serves raw bytes with a <c>Content-Length</c> and needs no session id. That second
    /// request is the one shaped for a small HTTP client.</para>
    ///
    /// <para>Request: <c>{ text (required), provider_id?, voice?, language?, volume?, sample_rate? }</c>.
    /// Response: <c>{ success, url, sample_rate, channels, bits_per_sample, samples, duration }</c>.</para></summary>
    public static async Task<JObject> AudioLabSpeakRaw(Session session, JObject input)
    {
        try
        {
            string text = input["text"]?.ToString();
            if (string.IsNullOrWhiteSpace(text))
            {
                return AudioLab.CreateErrorResponse("text is required.", "invalid_request");
            }
            int targetRate = input["sample_rate"]?.Value<int>() ?? 16000;
            if (targetRate is < 8000 or > 48000)
            {
                return AudioLab.CreateErrorResponse("sample_rate must be between 8000 and 48000.", "invalid_request");
            }
            string requestedProvider = input["provider_id"]?.ToString();
            // Default to Piper: it is the CPU-fastest TTS here, and its native 22.05 kHz is resampled below
            // anyway, so nothing is gained by picking a higher-rate model for a device that wants 16 kHz.
            AudioProviderDefinition provider = !string.IsNullOrEmpty(requestedProvider)
                ? AudioProviderRegistry.GetById(requestedProvider)
                : AudioProviderRegistry.GetById("piper_tts") ?? AudioProviderRegistry.GetByCategory(AudioCategory.TTS).FirstOrDefault();
            if (provider is null)
            {
                return AudioLab.CreateErrorResponse($"No TTS provider available (requested: '{requestedProvider}')", "no_provider");
            }

            // A voice satellite sends text and nothing else, so this route has to produce audio with no
            // parameters at all — and the generic "default" sentinel does not survive the trip for Piper.
            // When no concrete voice is named, the engine model token falls back to AudioLab's model id
            // ("piper"), and since Piper's weights are selected BY the voice, the engine then looks for a
            // voice literally called piper and fails with
            //   HuggingFace file not found: rhasspy/piper-voices/piper.onnx
            // Naming the voice explicitly is what makes an unparameterised request work. Verified against a
            // real install 2026-09-05: with "default" every call failed, with this value the same call
            // returned 1.20s of non-silent 16 kHz mono. Piper only — the zero-shot providers accept the
            // sentinel and pick their own speaker, so leave those alone. AudioConfiguration.ResolveVoice is
            // the one place this substitution happens now (see ProcessTTS, SpeakStreamRoute and
            // VoiceTurnOrchestrator for the other three callers that share it).
            string voice = AudioConfiguration.ResolveVoice(input["voice"]?.ToString(), provider.Id);
            Dictionary<string, object> args = new()
            {
                ["text"] = text,
                ["voice"] = voice,
                ["language"] = input["language"]?.ToString() ?? AudioConfiguration.DefaultLanguage,
                ["volume"] = input["volume"]?.Value<double>() ?? 1.0
            };
            // Hurston-1 steers its accent and voice through "instruction", which only the generate path filled in;
            // the raw route dropped it, so every accent and character voice came out as the default voice.
            if (provider.Id == "hurston_tts" && !string.IsNullOrWhiteSpace(input["voice"]?.ToString()))
            {
                args["instruction"] = input["voice"].ToString();
            }
            JObject result = await AudioServerManager.Instance.ProcessAsync(provider, args, session?.User);
            if (result["success"]?.Value<bool>() != true)
            {
                return result;
            }
            string base64 = result["audio_data"]?.ToString();
            if (string.IsNullOrEmpty(base64))
            {
                return AudioLab.CreateErrorResponse("The TTS provider returned no audio.", "no_audio");
            }

            byte[] wav = Convert.FromBase64String(base64);
            (int sourceRate, int channels, int bits) = AudioIo.ReadWavFormat(wav);
            float[] mono = PcmToMono(AudioIo.StripWavHeader(wav), channels, bits);
            if (sourceRate != targetRate)
            {
                mono = HartsyInference.Audio.Io.Resampler.Create(sourceRate, targetRate).Resample(mono);
            }

            byte[] pcm = new byte[mono.Length * 2];
            for (int i = 0; i < mono.Length; i++)
            {
                short sample = (short)Math.Clamp(mono[i] * 32767f, short.MinValue, short.MaxValue);
                pcm[i * 2] = (byte)(sample & 0xFF);
                pcm[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            string dir = Path.Combine(Utilities.CombinePathWithAbsolute(Environment.CurrentDirectory, Program.DataDir, "Audio"), "tts");
            Directory.CreateDirectory(dir);
            SweepOldClips(dir);
            string name = $"{Guid.NewGuid():N}.raw";
            await File.WriteAllBytesAsync(Path.Combine(dir, name), pcm);

            return new JObject
            {
                ["success"] = true,
                ["url"] = $"Audio/tts/{name}",
                ["sample_rate"] = targetRate,
                ["channels"] = 1,
                ["bits_per_sample"] = 16,
                ["samples"] = mono.Length,
                ["duration"] = (double)mono.Length / targetRate
            };
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] SpeakRaw failed: {ex.ReadableString()}");
            return AudioLab.CreateErrorResponse(ex.Message, "tts_error");
        }
    }

    /// <summary>Decodes interleaved PCM to a mono float waveform, averaging channels. Handles the 16- and
    /// 32-bit forms providers actually emit; anything else is rejected rather than silently misread as noise.</summary>
    internal static float[] PcmToMono(byte[] pcm, int channels, int bitsPerSample)
    {
        if (channels < 1) channels = 1;
        int bytesPerSample = bitsPerSample / 8;
        if (bitsPerSample is not (16 or 32))
        {
            throw new NotSupportedException($"Unsupported WAV bit depth {bitsPerSample}; expected 16 or 32.");
        }
        int frames = pcm.Length / (bytesPerSample * channels);
        float[] mono = new float[frames];
        for (int f = 0; f < frames; f++)
        {
            float sum = 0f;
            for (int c = 0; c < channels; c++)
            {
                int offset = (f * channels + c) * bytesPerSample;
                sum += bitsPerSample == 16
                    ? BitConverter.ToInt16(pcm, offset) / 32768f
                    : BitConverter.ToSingle(pcm, offset);
            }
            mono[f] = sum / channels;
        }
        return mono;
    }

    /// <summary>Deletes clips older than an hour. These are one-shot handoffs — the device fetches immediately
    /// and never again — so without this the directory grows without bound for the life of the install.</summary>
    private static void SweepOldClips(string dir)
    {
        try
        {
            DateTime cutoff = DateTime.UtcNow.AddHours(-1);
            foreach (string file in Directory.EnumerateFiles(dir, "*.raw"))
            {
                if (File.GetLastWriteTimeUtc(file) < cutoff) File.Delete(file);
            }
        }
        catch (Exception ex)
        {
            // A clip we failed to delete is clutter, not a reason to fail the request that is about to succeed.
            Logs.Debug($"[AudioLab] Could not sweep old TTS clips: {ex.Message}");
        }
    }

    /// <summary>Generation knobs that <see cref="ProcessTTS"/> forwards when the caller sends them: the scalar keys
    /// <c>AudioEngineRequests.Speech</c> reads. <c>instruction</c> is left to the Hurston branch in ProcessTTS.
    /// <c>references</c> and <c>history</c> are left out: they carry nested base64 clips, and this endpoint has no
    /// size guard for them (ProcessAudio has one).</summary>
    private static readonly string[] TtsKnobKeys =
    [
        "seed", "nfe_step", "cfg_scale", "temperature", "top_p", "top_k", "waveform_temp", "max_new_tokens",
        "speed", "speaker_id", "normalize_loudness", "speaking_rate", "pitch_std", "exaggeration", "emotion",
        "emotion_text", "emotion_alpha", "duration_seconds",
    ];

    /// <summary>Copies the generation knobs a ProcessTTS caller sent into the provider args. A key is forwarded only
    /// when the caller sent a non-null value, so a request that names no knob reaches the provider as it did before.
    /// A top-level <c>speed</c> wins over <c>options.speed</c>, and the option's 1.0 default is never forwarded.</summary>
    internal static void ForwardTtsKnobs(JObject input, IDictionary<string, object> args)
    {
        foreach (string key in TtsKnobKeys)
        {
            if (input[key] is JToken value && value.Type != JTokenType.Null)
            {
                args[key] = value.ToObject<object>();
            }
        }
        if (!args.ContainsKey("speed") && input["options"] is JObject options
            && options["speed"] is JToken optionSpeed && optionSpeed.Type != JTokenType.Null)
        {
            args["speed"] = optionSpeed.ToObject<object>();
        }
    }

    public static async Task<JObject> ProcessTTS(Session session, JObject input)
    {
        try
        {
            TTSRequest request = ParseTTSRequest(input, session.ID);

            string requestedProvider = input["provider_id"]?.ToString();
            Logs.Debug($"[AudioLab] ProcessTTS: requested provider_id='{requestedProvider}'");
            AudioProviderDefinition ttsProvider = !string.IsNullOrEmpty(requestedProvider)
                ? AudioProviderRegistry.GetById(requestedProvider)
                : AudioProviderRegistry.GetByCategory(AudioCategory.TTS).FirstOrDefault();

            if (ttsProvider == null)
            {
                return AudioLab.CreateErrorResponse($"No TTS provider available (requested: '{requestedProvider}')", "no_provider");
            }
            Logs.Info($"[AudioLab] ProcessTTS: routing to provider '{ttsProvider.Id}' ({ttsProvider.Name}).");

            // ParseTTSRequest defaults an unparameterised request's Voice to the generic "default" sentinel
            // (AudioConfiguration.DefaultVoice), which every zero-shot provider is fine receiving -- but Piper's
            // weights ARE the voice, so "default" cannot survive the trip to the Engine: with no real voice
            // named, the Engine's selector falls back to its bare catalog token ("piper") and 404s trying to
            // fetch "piper.onnx" from rhasspy/piper-voices (there is no such file -- every real voice there is
            // "<lang>/<lang_REGION>/<name>/<quality>/<lang_REGION>-<name>-<quality>.onnx"). ResolveVoice is the
            // one place every TTS entry point substitutes a real default for Piper; AudioLabSpeakRaw,
            // SpeakStreamRoute and VoiceTurnOrchestrator already relied on it (or its inline equivalent) --
            // this endpoint was the one call site that forwarded the sentinel unresolved.
            string voice = AudioConfiguration.ResolveVoice(request.Voice, ttsProvider.Id);
            Dictionary<string, object> args = new()
            {
                ["text"] = request.Text,
                ["voice"] = voice,
                ["language"] = request.Language,
                ["volume"] = request.Volume
            };
            // Hurston-1 reads its accent and voice description from "instruction" (see AudioLabSpeakRaw).
            if (ttsProvider.Id == "hurston_tts" && !string.IsNullOrWhiteSpace(request.Voice) && request.Voice != "default")
            {
                args["instruction"] = request.Voice;
            }
            // Forward the zero-shot voice reference so cloning providers (F5, VibeVoice, …) can actually run
            // via the API — the TtsHandler reads args["reference_audio"] (base64 WAV) + args["ref_text"].
            if (input["reference_audio"] is JToken refAudio && refAudio.Type != JTokenType.Null)
                args["reference_audio"] = refAudio.ToString();
            if (input["ref_text"] is JToken refText && refText.Type != JTokenType.Null)
                args["ref_text"] = refText.ToString();
            // Sampling and diffusion knobs (seed, cfg_scale, nfe_step, ...) reach the Engine only if they are forwarded here.
            ForwardTtsKnobs(input, args);

            long ttsStart = Environment.TickCount64;
            JObject result = await AudioServerManager.Instance.ProcessAsync(ttsProvider, args, session?.User);

            if (result["success"]?.Value<bool>() == true)
            {
                TTSResponse response = new()
                {
                    Success = true,
                    AudioData = result["audio_data"]?.ToString() ?? "",
                    Text = request.Text,
                    Voice = voice,
                    Language = request.Language,
                    Volume = request.Volume,
                    Duration = result["duration"]?.Value<double>() ?? 0,
                    ProcessingTime = (Environment.TickCount64 - ttsStart) / 1000.0,
                    SessionId = session.ID
                };
                return response.ToJObject();
            }
            return result;
        }
        catch (ArgumentException ex)
        {
            return AudioLab.CreateErrorResponse("Invalid TTS request parameters", "invalid_request", ex);
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("TTS processing failed", "processing_error", ex);
        }
    }

    /// <summary>Process modular workflow (backward compatible).</summary>
    public static async Task<JObject> ProcessWorkflow(Session session, JObject input)
    {
        try
        {
            WorkflowRequest request = ParseWorkflowRequest(input, session.ID);

            // Simple chained processing through providers
            object currentData = request.InputData;
            string currentDataType = request.InputType;
            List<string> executedSteps = [];
            Dictionary<string, object> results = [];
            DateTime startTime = DateTime.UtcNow;

            foreach (WorkflowStep step in request.Steps.Where(s => s.Enabled).OrderBy(s => s.Order))
            {
                // Unknown step types used to fall through to TTS, so an "llm" or misspelled step silently ran
                // as text-to-speech and the response still reported success.
                AudioCategory? mapped = step.Type.ToLowerInvariant() switch
                {
                    "stt" => AudioCategory.STT,
                    "tts" => AudioCategory.TTS,
                    _ => null
                };
                if (mapped is null)
                {
                    results[step.Type] = new JObject { ["success"] = false, ["error"] = $"Unsupported workflow step type '{step.Type}'. Supported: stt, tts." };
                    continue;
                }
                AudioCategory category = mapped.Value;

                AudioProviderDefinition provider = AudioProviderRegistry.GetByCategory(category)
                    .FirstOrDefault();

                if (provider == null)
                {
                    results[step.Type] = new JObject { ["success"] = false, ["error"] = $"No {category} provider is registered to run step '{step.Type}'." };
                    continue;
                }

                Dictionary<string, object> args = [];
                if (category == AudioCategory.STT)
                {
                    args["audio_data"] = currentData?.ToString() ?? "";
                    args["language"] = step.Config?["language"]?.ToString() ?? "en-US";
                }
                else if (category == AudioCategory.TTS)
                {
                    args["text"] = currentData?.ToString() ?? "";
                    // Same bug ProcessTTS had (fixed in #37): an unparameterised step used to forward the
                    // generic "default" sentinel unresolved, which 404s for Piper specifically (its weights
                    // ARE the voice, so "default" is not enough -- see AudioConfiguration.ResolveVoice).
                    // "tts" workflow steps run against whichever TTS provider GetByCategory returns first,
                    // which can be Piper, so this call site needed the same fix as every other TTS entry point.
                    args["voice"] = AudioConfiguration.ResolveVoice(step.Config?["voice"]?.ToString(), provider.Id);
                    args["language"] = step.Config?["language"]?.ToString() ?? "en-US";
                    args["volume"] = step.Config?["volume"]?.Value<float>() ?? 0.8f;
                }

                JObject stepResult = await AudioServerManager.Instance.ProcessAsync(provider, args, session?.User);
                results[step.Type] = stepResult;
                executedSteps.Add(step.Type);

                if (category == AudioCategory.STT)
                {
                    currentData = stepResult["text"]?.ToString() ?? "";
                    currentDataType = "text";
                }
                else if (category == AudioCategory.TTS)
                {
                    currentData = stepResult["audio_data"]?.ToString() ?? "";
                    currentDataType = "audio";
                }
            }

            // A step that never ran, or ran and failed, must not be reported as an unqualified success.
            List<string> failedSteps = [.. request.Steps.Where(s => s.Enabled).Select(s => s.Type)
                .Where(t => !executedSteps.Contains(t)
                    || (results.TryGetValue(t, out object r) && r is JObject ro && ro["success"]?.Value<bool>() == false))
                .Distinct()];
            return new JObject
            {
                ["success"] = failedSteps.Count == 0,
                ["message"] = failedSteps.Count == 0
                    ? "Workflow completed successfully"
                    : $"Workflow completed with {failedSteps.Count} failed step(s): {string.Join(", ", failedSteps)}",
                ["failed_steps"] = JArray.FromObject(failedSteps),
                ["workflow_results"] = JObject.FromObject(results),
                ["executed_steps"] = JArray.FromObject(executedSteps),
                ["total_processing_time"] = (DateTime.UtcNow - startTime).TotalSeconds,
                ["session_id"] = session.ID
            };
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("Workflow processing failed", "processing_error", ex);
        }
    }

    #endregion

    #region Provider Status and Dependencies

    /// <summary>Get status of all registered providers.</summary>
    public static async Task<JObject> GetAllProvidersStatus(Session session, JObject input)
    {
        try
        {
            JArray providers = [];
            foreach (AudioProviderDefinition provider in AudioProviderRegistry.All)
            {
                providers.Add(new JObject
                {
                    ["id"] = provider.Id,
                    ["name"] = provider.Name,
                    ["category"] = provider.Category.ToString(),
                    ["model_count"] = provider.Models.Count
                });
            }

            return new JObject
            {
                ["success"] = true,
                ["providers"] = providers,
                ["total_count"] = providers.Count
            };
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("Failed to get provider status", "status_error", ex);
        }
    }

    /// <summary>Get install status for all providers. "Installed" now means the provider's models are
    /// registered (engine-backed or API), reported from the running backend — no Python/venv involved.</summary>
    public static async Task<JObject> GetInstallationStatus(Session session, JObject input)
    {
        try
        {
            await Task.CompletedTask;
            DynamicAudioBackend backend = Program.Backends.AllBackends.Values
                .Select(b => b.AbstractBackend as DynamicAudioBackend)
                .FirstOrDefault(b => b is not null);
            IReadOnlySet<string> installedIds = backend?.GetInstalledEngineIds() ?? new HashSet<string>();
            bool engineAvailable = AudioEngineBridge.Available;

            JObject providerStatuses = [];
            foreach (AudioProviderDefinition provider in AudioProviderRegistry.All)
            {
                providerStatuses[provider.Id] = installedIds.Contains(provider.Id);
            }

            return new JObject
            {
                ["success"] = true,
                ["engine_available"] = engineAvailable,
                ["engine_ready"] = engineAvailable && AudioEngineBridge.EngineReady(),
                ["providers"] = providerStatuses
            };
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("Failed to check installation status", "status_error", ex);
        }
    }

    /// <summary>Plans a YuE2 score without rendering it, or reports what the context leaves for audio.
    ///
    /// <para>The model composes in two passes and the score is the only editable artifact it exposes, so
    /// planning alone turns the edit loop from minutes into seconds. Arguments here are ENGINE names, not the
    /// T2I parameter names the Generate path uses: <c>genre</c> carries the style, <c>prompt</c> the lyrics.</para>
    ///
    /// <para>Guarded by the audio-processing permission rather than the DAW-project one: this loads the model
    /// and runs it on the GPU, which is exactly what that permission is for.</para></summary>
    public static async Task<JObject> AudioLabPlanScore(Session session, JObject input)
    {
        try
        {
            string providerId = input["provider_id"]?.ToString();
            if (string.IsNullOrWhiteSpace(providerId))
            {
                providerId = "yue2_music";
            }
            AudioProviderDefinition provider = AudioProviderRegistry.GetById(providerId);
            if (provider is null)
            {
                return AudioLab.CreateErrorResponse($"Unknown audio provider '{providerId}'.", "no_provider");
            }
            string style = input["style"]?.ToString() ?? "";
            string lyrics = input["lyrics"]?.ToString() ?? "";
            if (string.IsNullOrWhiteSpace(style) && string.IsNullOrWhiteSpace(lyrics))
            {
                return AudioLab.CreateErrorResponse(
                    "A style or some lyrics are needed before a score can be planned.", "no_prompt");
            }
            bool budgetOnly = input["budget_only"]?.Value<bool>() == true;
            Dictionary<string, object> args = new()
            {
                ["genre"] = style,
                ["prompt"] = lyrics,
            };
            // No length means the model's own default (the bridge also caps one past its limit).
            if (input["duration"]?.Value<double>() is double duration)
            {
                args["duration"] = duration;
            }
            if (input["seed"]?.Value<long>() is long seed && seed >= 0)
            {
                args["seed"] = seed;
            }
            string cot = input["cot"]?.ToString();
            if (!string.IsNullOrWhiteSpace(cot))
            {
                args["yue2_cot"] = cot;
            }
            // Only the budget question carries a score; asking the planner for one while handing it the answer
            // would skip the planning pass and return the score it was given.
            if (budgetOnly && input["abc"]?.ToString() is string abc && !string.IsNullOrWhiteSpace(abc))
            {
                args["yue2_abc"] = abc;
            }
            string requestedModel = input["model"]?.ToString();
            if (!string.IsNullOrWhiteSpace(requestedModel))
            {
                AudioModelDefinition chosen = provider.Models
                    .FirstOrDefault(m => m.Id.Equals(requestedModel, StringComparison.OrdinalIgnoreCase));
                if (chosen is null)
                {
                    return AudioLab.CreateErrorResponse(
                        $"'{requestedModel}' is not a model of '{provider.Id}'.", "unknown_model");
                }
                args["__model_id"] = chosen.Id;
            }
            return await AudioServerManager.Instance.PlanScoreAsync(provider, args, budgetOnly);
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Score planning failed: {ex}");
            return AudioLab.CreateErrorResponse(ex.Message, "plan_failed");
        }
    }

    /// <summary>Reads the score out of a recording: melody, chords, key, meter and tempo as ABC.
    ///
    /// <para>Returns both renderings of the one transcription. They are not a substitution apart — a bar
    /// carrying a chord symbol cannot fold into a multi-bar rest, and a chord change inside a held note splits
    /// it into tied parts — so the melody form a cover renders from has to come from the model, not from
    /// deleting quoted text. The decode is the entire cost and serializing is free, so both come back.</para>
    ///
    /// <para>Guarded by the audio-processing permission, like every other endpoint that loads a model and runs
    /// the GPU.</para></summary>
    public static async Task<JObject> AudioLabTranscribeScore(Session session, JObject input)
    {
        try
        {
            string audioData = input["audio_data"]?.ToString() ?? "";
            if (string.IsNullOrWhiteSpace(audioData))
            {
                return AudioLab.CreateErrorResponse("No audio was sent to transcribe.", "no_audio");
            }
            if (audioData.Length > MaxArgStringLength)
            {
                return AudioLab.CreateErrorResponse(
                    $"The audio is {audioData.Length / (1024 * 1024)} MB encoded, over the {MaxArgStringLength / (1024 * 1024)} MB limit. Transcribe a shorter section.",
                    "arg_too_large");
            }
            string providerId = input["provider_id"]?.ToString();
            if (string.IsNullOrWhiteSpace(providerId))
            {
                providerId = "sheetsage2_transcribe";
            }
            AudioProviderDefinition provider = AudioProviderRegistry.GetById(providerId);
            if (provider is null)
            {
                return AudioLab.CreateErrorResponse($"Unknown audio provider '{providerId}'.", "no_provider");
            }
            Dictionary<string, object> args = new()
            {
                ["audio_data"] = audioData,
            };
            string requestedModel = input["model"]?.ToString();
            if (!string.IsNullOrWhiteSpace(requestedModel))
            {
                AudioModelDefinition chosen = provider.Models
                    .FirstOrDefault(m => m.Id.Equals(requestedModel, StringComparison.OrdinalIgnoreCase));
                if (chosen is null)
                {
                    return AudioLab.CreateErrorResponse(
                        $"'{requestedModel}' is not a model of '{provider.Id}'.", "unknown_model");
                }
                args["__model_id"] = chosen.Id;
            }
            JObject result = await AudioServerManager.Instance.TranscribeScoreAsync(provider, args);
            if (input["unload_after"]?.Value<bool>() == true)
            {
                // The engine can only free all pipelines together. Leave them alone if another request needs them.
                AudioEngineBridge.FreeMemory();
            }
            return result;
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Score transcription failed: {ex}");
            return AudioLab.CreateErrorResponse(ex.Message, "transcribe_failed");
        }
    }

    /// <summary>Reports whether LLM-assisted score editing can run, so the Score tab can offer it or explain
    /// why it cannot.
    ///
    /// <para>Swarm core has no usable LLM API: <c>LLMAPI.cs</c> exists but <c>Register()</c> is never called and
    /// both of its endpoints throw, so text generation only exists when the separate LLMAssistant extension is
    /// installed. Asking the API registry rather than the extension list checks the exact route we intend to
    /// call, and it is answered per request because extensions initialise in directory order — LLMAssistant may
    /// not have registered anything yet when AudioLab starts.</para></summary>
    public static async Task<JObject> AudioLabScoreCapabilities(Session session, JObject input)
    {
        await Task.CompletedTask;
        return new JObject
        {
            ["success"] = true,
            ["llm_available"] = API.APIHandlers.ContainsKey("llmassistanttestinstruction"),
            ["soundfont_notes"] = ScoreSoundfont.InstalledCount(),
            ["soundfont_total"] = ScoreSoundfont.NoteNames.Length
        };
    }

    /// <summary>Downloads the piano samples the Score tab auditions with, so it stops reaching out to a GitHub
    /// Pages host on every machine that has not cached them.
    ///
    /// <para>Polling <see cref="AudioLabScoreCapabilities"/> while this runs is how the tab shows progress:
    /// each note becomes readable as it lands, and the count is the truth about what is installed.</para></summary>
    public static async Task<JObject> AudioLabFetchSoundfont(Session session, JObject input)
    {
        try
        {
            (int fetched, List<string> failed) = await ScoreSoundfont.FetchAsync();
            int installed = ScoreSoundfont.InstalledCount();
            Logs.Info($"[AudioLab] Score soundfont: {installed}/{ScoreSoundfont.NoteNames.Length} notes installed ({fetched} fetched).");
            return new JObject
            {
                ["success"] = true,
                ["installed"] = installed,
                ["total"] = ScoreSoundfont.NoteNames.Length,
                ["fetched"] = fetched,
                ["failed"] = new JArray(failed.Cast<object>().ToArray())
            };
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Score soundfont download failed: {ex}");
            return AudioLab.CreateErrorResponse(ex.Message, "soundfont_failed");
        }
    }

    #endregion

    #region Engine Management

    /// <summary>Lists all available audio engines with their install status, metadata, and dependencies.
    /// Uses AllBackends instead of RunningBackendsOfType so installed engines are visible
    /// even while the backend is still starting (LOADING state).</summary>
    public static async Task<JObject> AudioLabListEngines(Session session, JObject input)
    {
        try
        {
            DynamicAudioBackend backend = Program.Backends.AllBackends.Values
                .Select(b => b.AbstractBackend as DynamicAudioBackend)
                .FirstOrDefault(b => b is not null);
            IReadOnlySet<string> installedIds = backend?.GetInstalledEngineIds() ?? new HashSet<string>();

            JArray engines = [];
            foreach (AudioProviderDefinition provider in AudioProviderRegistry.All)
            {
                // Two reasons an engine can't be installed: no C# implementation yet, or it's a cloud API
                // provider (none of which are tested, so they're all held back). Both render as a disabled
                // card carrying the note below.
                bool available = !provider.NotImplemented && !provider.IsApiProvider;
                string unavailableNote = provider.NotImplemented
                    ? "Not built in the C# engine yet."
                    : provider.IsApiProvider ? "Cloud API engines are untested and disabled for now." : "";

                // Self-managed (HF auto-download) providers fetch weights on first use, so per-model
                // presence is meaningless — the UI shows "Downloads on first use" instead of install buttons.
                bool selfManaged = AudioEngineBridge.ProviderManagesOwnWeights(provider.Id);

                // Build models list
                JArray models = [];
                foreach (AudioModelDefinition modelDef in provider.Models)
                {
                    models.Add(new JObject
                    {
                        ["id"] = modelDef.Id,
                        ["name"] = modelDef.Name,
                        ["description"] = modelDef.Description,
                        ["source_url"] = modelDef.SourceUrl,
                        // The model's Hartsy card, which installs download from; null until one is published.
                        ["hartsy_url"] = HartsyRepacks.PageUrlFor(provider.Id, modelDef.Id),
                        ["license"] = modelDef.License,
                        ["estimated_size"] = modelDef.EstimatedSize,
                        ["estimated_vram"] = modelDef.EstimatedVram,
                        // Name in Swarm's model registry, for generating via the core T2I pipeline.
                        ["swarm_model"] = provider.GetFullModelName(modelDef.Id),
                        // Available: the catalogue has this variant and the engine can run it. Installed: its
                        // artifact is on disk and admitted, which is what the selector lists. Kept apart, so a
                        // catalogue row never waits on the disk and an uninstalled variant is still available.
                        ["available"] = available,
                        ["installed"] = InstalledOnDisk(provider, modelDef.Id, available)
                    });
                }

                engines.Add(new JObject
                {
                    ["id"] = provider.Id,
                    ["name"] = provider.Name,
                    ["category"] = provider.Category.ToString(),
                    ["engine_group"] = provider.EngineGroup,
                    ["is_api_provider"] = provider.IsApiProvider,
                    ["api_key_settings_id"] = provider.ApiKeySettingsId,
                    // Whether this engine can be installed and used at all in this build.
                    ["available"] = available,
                    ["unavailable_note"] = unavailableNote,
                    ["installed"] = available && installedIds.Contains(provider.Id),
                    // Weights fetched on first use — no explicit per-model install/remove for this engine.
                    ["self_managed"] = selfManaged,
                    // Capability flags (e.g. tts_voice_ref) so the UI only offers what the engine supports.
                    ["features"] = JArray.FromObject(provider.FeatureFlags),
                    ["models"] = models
                });
            }

            return new JObject
            {
                ["success"] = true,
                ["engines"] = engines,
                ["backend_status"] = backend?.Status.ToString() ?? "NOT_FOUND"
            };
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("Failed to list engines", "list_error", ex);
        }
    }

    /// <summary>Whether a variant's artifact is on disk and admitted by <see cref="AudioArtifactIndex"/>.
    ///
    /// <para>A provider not yet file-backed never consults the index, so for it the weights check is the only evidence
    /// and is used instead. An unavailable engine is not probed for weights at all.</para></summary>
    public static bool InstalledOnDisk(AudioProviderDefinition provider, string modelId, bool available)
        => AudioArtifactIndex.IsInstalled(provider.Id, modelId)
            || (available && !provider.FileBacked && AudioEngineBridge.WeightsPresent(provider.Id, modelId));

    /// <summary>Why this provider can't be installed in this build, or null when it can. Mirrors the
    /// <c>available</c> flag AudioLabListEngines sends, so the UI's disabled state and the server's refusal
    /// can't drift apart.</summary>
    private static string UnavailableReason(AudioProviderDefinition provider)
    {
        if (provider.NotImplemented)
        {
            return "it is not built in the C# engine yet.";
        }
        if (provider.IsApiProvider)
        {
            return "cloud API engines are untested and disabled for now.";
        }
        return null;
    }

    /// <summary>The user's Hartsy API key, set in User Settings, or null. Only needed for a card their tier unlocks;
    /// open cards download without one.</summary>
    private static string HartsyApiKey(Session session)
        => session?.User?.GetGenericData("hartsy_api", "key");

    /// <summary>Installs an audio engine via WebSocket with streaming progress. Optional
    /// <paramref name="model_id"/> installs one specific model's weights (variants are distinct multi-GB
    /// checkpoints); without it the provider's default model set is fetched.
    /// Follows the DoModelDownloadWS pattern: WebSocket parameter auto-detected by API framework.</summary>
    public static async Task<JObject> AudioLabInstallEngine(Session session, WebSocket ws, string provider_id, string model_id = null)
    {
        try
        {
            if (string.IsNullOrEmpty(provider_id))
            {
                await ws.SendJson(new JObject { ["error"] = "provider_id is required" }, API.WebsocketTimeout);
                return null;
            }

            AudioProviderDefinition provider = AudioProviderRegistry.GetById(provider_id);
            if (provider == null)
            {
                await ws.SendJson(new JObject { ["error"] = $"Unknown provider: {provider_id}" }, API.WebsocketTimeout);
                return null;
            }

            string unavailable = UnavailableReason(provider);
            if (unavailable is not null)
            {
                await ws.SendJson(new JObject { ["error"] = $"{provider.Name} cannot be installed: {unavailable}" }, API.WebsocketTimeout);
                return null;
            }

            DynamicAudioBackend backend = Program.Backends.RunningBackendsOfType<DynamicAudioBackend>().FirstOrDefault();
            if (backend == null)
            {
                await ws.SendJson(new JObject { ["error"] = "Audio backend is not running. Add and enable the Audio Backend first." }, API.WebsocketTimeout);
                return null;
            }

            // A provider being installed doesn't mean THIS model's weights exist (per-model checkpoints) —
            // only short-circuit the no-model-id form.
            if (string.IsNullOrEmpty(model_id) && backend.GetInstalledEngineIds().Contains(provider_id))
            {
                await ws.SendJson(new JObject { ["success"] = true, ["message"] = $"{provider.Name} is already installed." }, API.WebsocketTimeout);
                return null;
            }

            bool success = await backend.InstallAndRegisterEngine(provider_id, async msg =>
            {
                Logs.Info($"[AudioLab] Install progress: {msg}");
                await ws.SendJson(new JObject { ["info"] = msg }, API.WebsocketTimeout);
            }, Program.GlobalProgramCancel, model_id, HartsyApiKey(session));

            if (success)
            {
                await ws.SendJson(new JObject { ["success"] = true, ["provider_id"] = provider_id, ["message"] = $"{provider.Name} installed successfully!" }, API.WebsocketTimeout);
            }
            else
            {
                await ws.SendJson(new JObject { ["error"] = $"Failed to install {provider.Name}. Check server logs for details." }, API.WebsocketTimeout);
            }
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Engine installation failed: {ex}");
            await ws.SendJson(new JObject { ["error"] = $"Engine installation failed: {ex.Message}" }, API.WebsocketTimeout);
        }
        return null;
    }

    /// <summary>Uninstalls an audio engine: removes models from registry and persists the change. When
    /// <paramref name="delete_weights"/> is true, also deletes the provider's downloaded weights from disk
    /// (shared side-model caches are retained). When <paramref name="model_id"/> is given, only that one
    /// variant's weights are deleted — the engine stays installed and its other models are untouched.</summary>
    public static async Task<JObject> AudioLabUninstallEngine(Session session, string provider_id, bool delete_weights = false, string model_id = null)
    {
        try
        {
            if (string.IsNullOrEmpty(provider_id))
            {
                return AudioLab.CreateErrorResponse("provider_id is required", "missing_provider");
            }

            AudioProviderDefinition provider = AudioProviderRegistry.GetById(provider_id);
            if (provider == null)
            {
                return AudioLab.CreateErrorResponse($"Unknown provider: {provider_id}", "unknown_provider");
            }

            DynamicAudioBackend backend = Program.Backends.RunningBackendsOfType<DynamicAudioBackend>().FirstOrDefault();
            if (backend == null)
            {
                return AudioLab.CreateErrorResponse("Audio backend is not running.", "no_backend");
            }

            if (!backend.GetInstalledEngineIds().Contains(provider_id))
            {
                return new JObject
                {
                    ["success"] = true,
                    ["message"] = $"{provider.Name} is not installed."
                };
            }

            // Per-model remove: delete just this variant's weights, leave the engine installed.
            if (!string.IsNullOrEmpty(model_id))
            {
                AudioModelDefinition modelDef = provider.Models.FirstOrDefault(m => string.Equals(m.Id, model_id, StringComparison.OrdinalIgnoreCase));
                if (modelDef == null)
                {
                    return AudioLab.CreateErrorResponse($"Unknown model '{model_id}' for provider {provider.Name}", "unknown_model");
                }
                backend.DeleteModelWeights(provider_id, model_id);
                return new JObject
                {
                    ["success"] = true,
                    ["provider_id"] = provider_id,
                    ["model_id"] = model_id,
                    ["deleted_weights"] = true,
                    ["message"] = $"{modelDef.Name} weights removed."
                };
            }

            backend.UnregisterEngine(provider_id, delete_weights);

            return new JObject
            {
                ["success"] = true,
                ["provider_id"] = provider_id,
                ["deleted_weights"] = delete_weights,
                ["message"] = delete_weights
                    ? $"{provider.Name} removed and weights deleted."
                    : $"{provider.Name} removed successfully."
            };
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse($"Engine uninstall failed: {ex.Message}", "uninstall_error", ex);
        }
    }

    /// <summary>Installs every not-yet-present model for a provider, streaming progress over the WebSocket.
    /// Skips models whose weights are already on disk. This is the server-side "Download All" — the UI and
    /// API testers call it instead of looping <see cref="AudioLabInstallEngine"/> per model.</summary>
    public static async Task<JObject> AudioLabInstallAllModels(Session session, WebSocket ws, string provider_id)
    {
        try
        {
            if (string.IsNullOrEmpty(provider_id))
            {
                await ws.SendJson(new JObject { ["error"] = "provider_id is required" }, API.WebsocketTimeout);
                return null;
            }
            AudioProviderDefinition provider = AudioProviderRegistry.GetById(provider_id);
            if (provider == null)
            {
                await ws.SendJson(new JObject { ["error"] = $"Unknown provider: {provider_id}" }, API.WebsocketTimeout);
                return null;
            }
            string unavailable = UnavailableReason(provider);
            if (unavailable is not null)
            {
                await ws.SendJson(new JObject { ["error"] = $"{provider.Name} cannot be installed: {unavailable}" }, API.WebsocketTimeout);
                return null;
            }
            DynamicAudioBackend backend = Program.Backends.RunningBackendsOfType<DynamicAudioBackend>().FirstOrDefault();
            if (backend == null)
            {
                await ws.SendJson(new JObject { ["error"] = "Audio backend is not running. Add and enable the Audio Backend first." }, API.WebsocketTimeout);
                return null;
            }
            List<AudioModelDefinition> pending = provider.Models
                .Where(m => !AudioEngineBridge.WeightsPresent(provider.Id, m.Id))
                .ToList();
            if (pending.Count == 0)
            {
                await ws.SendJson(new JObject { ["success"] = true, ["provider_id"] = provider_id, ["installed"] = 0, ["total"] = 0, ["message"] = $"All {provider.Name} models are already installed." }, API.WebsocketTimeout);
                return null;
            }
            int ok = 0;
            foreach (AudioModelDefinition model in pending)
            {
                await ws.SendJson(new JObject { ["info"] = $"Installing {model.Name}…" }, API.WebsocketTimeout);
                bool success = await backend.InstallAndRegisterEngine(provider_id,
                    async msg => await ws.SendJson(new JObject { ["info"] = msg }, API.WebsocketTimeout),
                    Program.GlobalProgramCancel, model.Id, HartsyApiKey(session));
                if (success)
                {
                    ok++;
                    await ws.SendJson(new JObject { ["info"] = $"{model.Name} installed.", ["model_id"] = model.Id, ["model_done"] = true }, API.WebsocketTimeout);
                }
                else
                {
                    await ws.SendJson(new JObject { ["info"] = $"Failed to install {model.Name}.", ["model_id"] = model.Id, ["model_failed"] = true }, API.WebsocketTimeout);
                }
            }
            await ws.SendJson(new JObject { ["success"] = true, ["provider_id"] = provider_id, ["installed"] = ok, ["total"] = pending.Count, ["message"] = $"Installed {ok}/{pending.Count} {provider.Name} models." }, API.WebsocketTimeout);
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Install-all failed: {ex}");
            await ws.SendJson(new JObject { ["error"] = $"Install-all failed: {ex.Message}" }, API.WebsocketTimeout);
        }
        return null;
    }

    /// <summary>Deletes the weights of every installed model for a provider (the engine stays installed).
    /// Server-side "Remove All". Fast (disk deletes only), so it's a plain call rather than a WebSocket.</summary>
    public static async Task<JObject> AudioLabRemoveAllModels(Session session, string provider_id)
    {
        try
        {
            if (string.IsNullOrEmpty(provider_id))
            {
                return AudioLab.CreateErrorResponse("provider_id is required", "missing_provider");
            }
            AudioProviderDefinition provider = AudioProviderRegistry.GetById(provider_id);
            if (provider == null)
            {
                return AudioLab.CreateErrorResponse($"Unknown provider: {provider_id}", "unknown_provider");
            }
            DynamicAudioBackend backend = Program.Backends.RunningBackendsOfType<DynamicAudioBackend>().FirstOrDefault();
            if (backend == null)
            {
                return AudioLab.CreateErrorResponse("Audio backend is not running.", "no_backend");
            }
            List<AudioModelDefinition> present = provider.Models
                .Where(m => AudioEngineBridge.WeightsPresent(provider.Id, m.Id))
                .ToList();
            if (present.Count == 0)
            {
                return new JObject { ["success"] = true, ["provider_id"] = provider_id, ["removed"] = 0, ["total"] = 0, ["message"] = $"No {provider.Name} models are installed." };
            }
            JArray removedIds = [];
            foreach (AudioModelDefinition model in present)
            {
                try { backend.DeleteModelWeights(provider_id, model.Id); removedIds.Add(model.Id); }
                catch (Exception ex)
                {
                    Logs.Warning($"[AudioLab] Failed to remove {model.Name}: {ex.Message}");
                    if (removedIds.Count == 0)
                    {
                        return AudioLab.CreateErrorResponse($"Could not remove {model.Name}: {ex.Message}", "remove_all_error", ex);
                    }
                    break;
                }
            }
            return new JObject { ["success"] = true, ["provider_id"] = provider_id, ["removed"] = removedIds.Count, ["total"] = present.Count, ["removed_ids"] = removedIds, ["message"] = $"Removed {removedIds.Count}/{present.Count} {provider.Name} models." };
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse($"Remove-all failed: {ex.Message}", "remove_all_error", ex);
        }
    }

    #endregion

    #region Audio Format Conversion

    /// <summary>Convert audio between formats using FFMpegCore. Accepts WAV base64, returns converted base64.</summary>
    public static async Task<JObject> ConvertAudioFormat(Session session, JObject input)
    {
        try
        {
            string audioData = input["audio_data"]?.ToString();
            string targetFormat = input["format"]?.ToString()?.ToLowerInvariant() ?? "mp3";
            if (string.IsNullOrEmpty(audioData))
            {
                return AudioLab.CreateErrorResponse("audio_data is required", "missing_audio");
            }

            string[] supportedFormats = ["mp3", "ogg", "flac", "wav", "aac", "m4a"];
            if (!supportedFormats.Contains(targetFormat))
            {
                return AudioLab.CreateErrorResponse($"Unsupported format: {targetFormat}. Supported: {string.Join(", ", supportedFormats)}", "unsupported_format");
            }

            string ffmpeg = Utilities.FfmegLocation.Value;
            if (string.IsNullOrEmpty(ffmpeg))
            {
                return AudioLab.CreateErrorResponse("ffmpeg not found. Install ffmpeg and ensure it is in your PATH.", "ffmpeg_not_found");
            }

            // Decode input base64 to temp WAV file
            byte[] audioBytes = Convert.FromBase64String(audioData);
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "audiolab");
            System.IO.Directory.CreateDirectory(tempDir);
            string inputPath = System.IO.Path.Combine(tempDir, $"convert_input_{Guid.NewGuid()}.wav");
            string outputPath = System.IO.Path.Combine(tempDir, $"convert_output_{Guid.NewGuid()}.{targetFormat}");

            try
            {
                await System.IO.File.WriteAllBytesAsync(inputPath, audioBytes);

                // Build ffmpeg args for format conversion
                List<string> args = ["-i", inputPath, "-y"];
                switch (targetFormat)
                {
                    case "mp3":
                        args.AddRange(["-codec:a", "libmp3lame", "-b:a", "192k"]);
                        break;
                    case "ogg":
                        args.AddRange(["-codec:a", "libvorbis", "-q:a", "6"]);
                        break;
                    case "flac":
                        args.AddRange(["-codec:a", "flac"]);
                        break;
                    case "aac":
                    case "m4a":
                        args.AddRange(["-codec:a", "aac", "-b:a", "192k"]);
                        break;
                    case "wav":
                        args.AddRange(["-codec:a", "pcm_s16le", "-ar", "44100", "-ac", "2"]);
                        break;
                }
                args.Add(outputPath);

                string result = await Utilities.QuickRunProcess(ffmpeg, [.. args]);
                Logs.Debug($"[AudioLab] ffmpeg convert output: {result}");

                if (!System.IO.File.Exists(outputPath))
                {
                    return AudioLab.CreateErrorResponse("Conversion failed - no output file produced", "conversion_failed");
                }

                byte[] outputBytes = await System.IO.File.ReadAllBytesAsync(outputPath);
                string outputBase64 = Convert.ToBase64String(outputBytes);

                string mimeType = targetFormat switch
                {
                    "mp3" => "audio/mpeg",
                    "ogg" => "audio/ogg",
                    "flac" => "audio/flac",
                    "aac" or "m4a" => "audio/mp4",
                    "wav" => "audio/wav",
                    _ => "audio/octet-stream"
                };

                return AudioLab.CreateSuccessResponse(new JObject
                {
                    ["audio_data"] = outputBase64,
                    ["format"] = targetFormat,
                    ["mime_type"] = mimeType,
                    ["size"] = outputBytes.Length
                });
            }
            finally
            {
                if (System.IO.File.Exists(inputPath)) System.IO.File.Delete(inputPath);
                if (System.IO.File.Exists(outputPath)) System.IO.File.Delete(outputPath);
            }
        }
        catch (FormatException)
        {
            return AudioLab.CreateErrorResponse("Invalid base64 audio data", "invalid_audio");
        }
        catch (Exception ex)
        {
            return AudioLab.CreateErrorResponse("Audio conversion failed", "conversion_error", ex);
        }
    }

    #endregion

    #region Request Parsing

    /// <summary>Parses and validates an STT request from raw JSON input.</summary>
    private static STTRequest ParseSTTRequest(JObject input, string sessionId)
    {
        STTRequest request = new()
        {
            SessionId = sessionId,
            AudioData = input["audio_data"]?.ToString() ?? "",
            Language = input["language"]?.ToString() ?? AudioConfiguration.DefaultLanguage,
            Options = new STTOptions()
        };
        if (input["options"] is JObject opts)
        {
            request.Options.ReturnConfidence = opts["return_confidence"]?.Value<bool>() ?? true;
            request.Options.ReturnAlternatives = opts["return_alternatives"]?.Value<bool>() ?? false;
            request.Options.ModelPreference = opts["model_preference"]?.ToString() ?? "accuracy";
        }
        request.Validate();
        return request;
    }

    /// <summary>Parses and validates a TTS request from raw JSON input.</summary>
    private static TTSRequest ParseTTSRequest(JObject input, string sessionId)
    {
        TTSRequest request = new()
        {
            SessionId = sessionId,
            Text = input["text"]?.ToString() ?? "",
            Voice = input["voice"]?.ToString() ?? AudioConfiguration.DefaultVoice,
            Language = input["language"]?.ToString() ?? AudioConfiguration.DefaultLanguage,
            Volume = input["volume"]?.Value<float>() ?? AudioConfiguration.DefaultVolume,
            Options = new TTSOptions()
        };
        if (input["options"] is JObject opts)
        {
            request.Options.Speed = opts["speed"]?.Value<float>() ?? 1.0f;
            request.Options.Pitch = opts["pitch"]?.Value<float>() ?? 1.0f;
            request.Options.Format = opts["format"]?.ToString() ?? "wav";
        }
        request.Validate();
        return request;
    }

    /// <summary>Parses and validates a workflow request from raw JSON input.</summary>
    private static WorkflowRequest ParseWorkflowRequest(JObject input, string sessionId)
    {
        WorkflowRequest request = new()
        {
            SessionId = sessionId,
            WorkflowType = input["workflow_type"]?.ToString() ?? "custom",
            InputData = input["input_data"]?.ToString() ?? "",
            InputType = input["input_type"]?.ToString() ?? "text",
            Steps = []
        };
        if (input["steps"] is JArray stepsArray)
        {
            foreach (JToken stepToken in stepsArray)
            {
                if (stepToken is JObject stepObj)
                {
                    WorkflowStep step = new()
                    {
                        Type = stepObj["type"]?.ToString() ?? "unknown",
                        Enabled = stepObj["enabled"]?.Value<bool>() ?? true,
                        Order = stepObj["order"]?.Value<int>() ?? 0,
                        Config = stepObj["config"] as JObject ?? []
                    };
                    step.Validate();
                    request.Steps.Add(step);
                }
            }
        }
        request.Steps = [.. request.Steps.OrderBy(s => s.Order)];
        request.Validate();
        return request;
    }

    #endregion
}
