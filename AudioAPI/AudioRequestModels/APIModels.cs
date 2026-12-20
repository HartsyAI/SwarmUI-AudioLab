using Newtonsoft.Json.Linq;

namespace Hartsy.Extensions.AudioLab.WebAPI.Models;

#region Base Models

/// <summary>Base request model with common validation.</summary>
public abstract class BaseRequest
{
    /// <summary>User session identifier</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>Validates the request. Override in derived classes for specific validation.</summary>
    public virtual void Validate()
    {
        if (string.IsNullOrWhiteSpace(SessionId))
        {
            throw new ArgumentException("SessionId is required");
        }
    }
}

/// <summary>Base response model with common fields.</summary>
public class BaseResponse
{
    /// <summary>Whether the operation was successful</summary>
    public bool Success { get; set; }

    /// <summary>Human-readable message</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Error code for programmatic handling</summary>
    public string ErrorCode { get; set; } = string.Empty;

    /// <summary>When the response was generated</summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>How long the operation took in seconds</summary>
    public double ProcessingTime { get; set; } = 0.0;

    /// <summary>Converts the response to a JObject for API serialization.</summary>
    public virtual JObject ToJObject()
    {
        JObject result = new()
        {
            ["success"] = Success,
            ["timestamp"] = Timestamp.ToString("O"),
            ["processing_time"] = ProcessingTime
        };

        if (!string.IsNullOrEmpty(Message))
            result["message"] = Message;
        if (!string.IsNullOrEmpty(ErrorCode))
            result["error_code"] = ErrorCode;

        return result;
    }
}

#endregion

#region STT Models

/// <summary>Configuration options for STT processing.</summary>
public class STTOptions
{
    /// <summary>Whether to return confidence scores</summary>
    public bool ReturnConfidence { get; set; } = true;

    /// <summary>Whether to return alternative transcriptions</summary>
    public bool ReturnAlternatives { get; set; } = false;

    /// <summary>Model optimization preference</summary>
    public string ModelPreference { get; set; } = "accuracy"; // accuracy|speed

    /// <summary>Custom processing options</summary>
    public Dictionary<string, object> CustomOptions { get; set; } = [];
}

/// <summary>Request for STT processing.</summary>
public class STTRequest : BaseRequest
{
    /// <summary>Base64 encoded audio data</summary>
    public string AudioData { get; set; } = string.Empty;

    /// <summary>Language code for transcription</summary>
    public string Language { get; set; } = "en-US";

    /// <summary>STT processing options</summary>
    public STTOptions Options { get; set; } = new();

    public override void Validate()
    {
        base.Validate();

        if (string.IsNullOrWhiteSpace(AudioData))
        {
            throw new ArgumentException("AudioData is required");
        }

        if (!IsValidBase64(AudioData))
        {
            throw new ArgumentException("AudioData must be valid base64 encoded audio");
        }

        if (string.IsNullOrWhiteSpace(Language))
        {
            throw new ArgumentException("Language is required");
        }
    }

    private static bool IsValidBase64(string data)
    {
        try
        {
            Convert.FromBase64String(data);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>Response from STT processing.</summary>
public class STTResponse : BaseResponse
{
    /// <summary>Transcribed text</summary>
    public string Transcription { get; set; } = string.Empty;

    /// <summary>Confidence score (0.0 to 1.0)</summary>
    public float Confidence { get; set; } = 0.0f;

    /// <summary>Language used for transcription</summary>
    public string Language { get; set; } = "en-US";

    /// <summary>Alternative transcriptions</summary>
    public string[] Alternatives { get; set; } = [];

    /// <summary>Per-word spans <c>[{word, start, end}]</c> in seconds, when word timestamps were asked for and the model produced them; empty otherwise.</summary>
    public JArray Words { get; set; } = [];

    /// <summary>Length of the transcribed audio in seconds (0 when the engine did not report it).</summary>
    public double Duration { get; set; }

    /// <summary>Session identifier</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>Additional processing metadata</summary>
    public Dictionary<string, object> Metadata { get; set; } = [];

    public override JObject ToJObject()
    {
        JObject result = base.ToJObject();
        result["transcription"] = Transcription;
        result["confidence"] = Confidence;
        result["words"] = Words;
        result["duration"] = Duration;
        result["language"] = Language;
        result["alternatives"] = JArray.FromObject(Alternatives);
        result["session_id"] = SessionId;
        result["metadata"] = JObject.FromObject(Metadata);
        return result;
    }
}

#endregion

#region TTS Models

/// <summary>Configuration options for TTS processing.</summary>
public class TTSOptions
{
    /// <summary>Speech speed multiplier (0.1 to 3.0)</summary>
    public float Speed { get; set; } = 1.0f;

    /// <summary>Voice pitch multiplier (0.1 to 3.0)</summary>
    public float Pitch { get; set; } = 1.0f;

    /// <summary>Audio output format</summary>
    public string Format { get; set; } = "wav";

    /// <summary>Custom processing options</summary>
    public Dictionary<string, object> CustomOptions { get; set; } = [];
}

/// <summary>Request for TTS processing.</summary>
public class TTSRequest : BaseRequest
{
    /// <summary>Text to convert to speech</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Voice identifier to use</summary>
    public string Voice { get; set; } = "default";

    /// <summary>Language code for synthesis</summary>
    public string Language { get; set; } = "en-US";

    /// <summary>Volume level (0.0 to 1.0)</summary>
    public float Volume { get; set; } = 0.8f;

    /// <summary>TTS processing options</summary>
    public TTSOptions Options { get; set; } = new();

    public override void Validate()
    {
        base.Validate();

        if (string.IsNullOrWhiteSpace(Text))
        {
            throw new ArgumentException("Text is required");
        }

        if (Text.Length > 1000)
        {
            throw new ArgumentException("Text must be 1000 characters or less");
        }

        if (Volume < 0.0f || Volume > 1.0f)
        {
            throw new ArgumentException("Volume must be between 0.0 and 1.0");
        }

        if (Options.Speed < 0.1f || Options.Speed > 3.0f)
        {
            throw new ArgumentException("Speed must be between 0.1 and 3.0");
        }

        if (Options.Pitch < 0.1f || Options.Pitch > 3.0f)
        {
            throw new ArgumentException("Pitch must be between 0.1 and 3.0");
        }

        // Must stay in step with the AudioOutputFormat param's values and ConvertAudioFormat's allowlist —
        // ogg and flac were both selectable in the UI but rejected here.
        string[] validFormats = ["wav", "mp3", "ogg", "flac"];
        if (!validFormats.Contains(Options.Format.ToLowerInvariant()))
        {
            throw new ArgumentException($"Format must be one of: {string.Join(", ", validFormats)}");
        }
    }
}

/// <summary>Response from TTS processing.</summary>
public class TTSResponse : BaseResponse
{
    /// <summary>Base64 encoded audio data</summary>
    public string AudioData { get; set; } = string.Empty;

    /// <summary>Original text that was synthesized</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Voice used for synthesis</summary>
    public string Voice { get; set; } = "default";

    /// <summary>Language used for synthesis</summary>
    public string Language { get; set; } = "en-US";

    /// <summary>Volume level applied</summary>
    public float Volume { get; set; } = 0.8f;

    /// <summary>Audio duration in seconds</summary>
    public double Duration { get; set; } = 0.0;

    /// <summary>Session identifier</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>Additional processing metadata</summary>
    public Dictionary<string, object> Metadata { get; set; } = [];

    public override JObject ToJObject()
    {
        JObject result = base.ToJObject();
        result["audio_data"] = AudioData;
        result["text"] = Text;
        result["voice"] = Voice;
        result["language"] = Language;
        result["volume"] = Volume;
        result["duration"] = Duration;
        result["session_id"] = SessionId;
        result["metadata"] = JObject.FromObject(Metadata);
        return result;
    }
}

#endregion

#region Workflow Models

/// <summary>Individual step in a workflow.</summary>
public class WorkflowStep
{
    /// <summary>Step type (stt, tts, llm, custom)</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Whether this step is enabled</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Step execution order</summary>
    public int Order { get; set; } = 0;

    /// <summary>Step-specific configuration</summary>
    public JObject Config { get; set; } = [];

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Type))
        {
            throw new ArgumentException("Step type is required");
        }

        string[] validTypes = ["stt", "tts", "llm", "custom"];
        if (!validTypes.Contains(Type.ToLowerInvariant()))
        {
            throw new ArgumentException($"Step type must be one of: {string.Join(", ", validTypes)}");
        }
    }
}

/// <summary>Request for workflow processing.</summary>
public class WorkflowRequest : BaseRequest
{
    /// <summary>Type of workflow (stt_to_tts, custom, etc.)</summary>
    public string WorkflowType { get; set; } = "custom";

    /// <summary>Type of input data (audio, text)</summary>
    public string InputType { get; set; } = "text";

    /// <summary>Input data (base64 audio or text)</summary>
    public string InputData { get; set; } = string.Empty;

    /// <summary>Workflow steps to execute</summary>
    public List<WorkflowStep> Steps { get; set; } = [];

    public override void Validate()
    {
        base.Validate();

        if (string.IsNullOrWhiteSpace(InputData))
        {
            throw new ArgumentException("InputData is required");
        }

        if (Steps.Count == 0)
        {
            throw new ArgumentException("At least one workflow step is required");
        }

        foreach (WorkflowStep step in Steps)
        {
            step.Validate();
        }

        // Validate workflow logic
        if (InputType.Equals("audio", StringComparison.InvariantCultureIgnoreCase) && !Steps.First().Type.Equals("stt", StringComparison.InvariantCultureIgnoreCase))
        {
            throw new ArgumentException("Audio input requires STT as first step");
        }
    }
}

#endregion
