using SwarmUI.Media;
using SwarmUI.Text2Image;

namespace Hartsy.Extensions.AudioLab;

/// <summary>Registers AudioLab T2I parameters with feature flags.
/// Category-level params use category flags (audiolab_tts, audiolab_stt, etc.).
/// Provider-specific params use provider flags (kokoro_tts_params, etc.) for visibility.</summary>
public static class AudioLabParams
{
    #region Groups

    /// <summary>Text-to-speech parameter group.</summary>
    public static T2IParamGroup TTSGroup;
    /// <summary>Speech-to-text parameter group.</summary>
    public static T2IParamGroup STTGroup;
    /// <summary>Audio generation parameter group (music + sound effects).</summary>
    public static T2IParamGroup AudioGenGroup;
    /// <summary>Voice reference parameter group for TTS voice cloning.</summary>
    public static T2IParamGroup VoiceRefGroup;
    /// <summary>Voice conversion parameter group (RVC, OpenVoice, GPT-SoVITS).</summary>
    public static T2IParamGroup CloneGroup;
    /// <summary>Audio processing parameter group (stem separation, enhancement).</summary>
    public static T2IParamGroup AudioProcGroup;

    /// <summary>Speech-to-speech parameter group (Haru): the recording to answer and how the model answers.</summary>
    public static T2IParamGroup ConversationGroup;

    /// <summary>Output format parameter group (shared across all audio-producing categories).</summary>
    public static T2IParamGroup OutputGroup;

    #endregion

    #region Output Format (flag: audiolab_output)

    /// <summary>Audio output file format. Feature flag: <c>audiolab_output</c>.</summary>
    public static T2IRegisteredParam<string> AudioOutputFormat;
    /// <summary>Quality/compression level for lossy formats. Feature flag: <c>audiolab_output</c>.</summary>
    public static T2IRegisteredParam<string> AudioQuality;

    #endregion

    #region TTS Shared (flag: audiolab_tts)

    /// <summary>Output volume multiplier. Feature flag: <c>audiolab_tts</c>.</summary>
    public static T2IRegisteredParam<double> Volume;
    /// <summary>Text chunking strategy for streaming TTS. Feature flag: <c>audiolab_tts</c>.</summary>
    public static T2IRegisteredParam<string> StreamChunkSize;

    #endregion

    #region TTS Shared Sampling (flag: tts_sampling)

    /// <summary>Sampling temperature for TTS generation. Feature flag: <c>tts_sampling</c>.</summary>
    public static T2IRegisteredParam<double> Temperature;
    /// <summary>Nucleus sampling threshold for TTS. Feature flag: <c>tts_sampling</c>.</summary>
    public static T2IRegisteredParam<double> TopP;
    /// <summary>Repetition penalty for TTS token sampling. Feature flag: <c>tts_sampling</c>.</summary>
    public static T2IRegisteredParam<double> RepetitionPenalty;
    /// <summary>Top-K token sampling limit for TTS. Feature flag: <c>tts_sampling</c>.</summary>
    public static T2IRegisteredParam<int> TopK;
    /// <summary>Minimum probability threshold for TTS sampling. Feature flag: <c>tts_sampling</c>.</summary>
    public static T2IRegisteredParam<double> MinP;

    #endregion

    #region Voice Reference Shared (flag: tts_voice_ref)

    /// <summary>Reference audio clip for voice cloning. Feature flag: <c>tts_voice_ref</c>.</summary>
    public static T2IRegisteredParam<AudioFile> ReferenceAudio;
    /// <summary>Transcript of the reference audio. Feature flag: <c>tts_voice_ref</c>.</summary>
    public static T2IRegisteredParam<string> ReferenceText;

    #endregion

    #region TTS — Bark (flag: bark_tts_params)

    /// <summary>Voice preset for Bark TTS. Feature flag: <c>bark_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> BarkVoice;
    /// <summary>Text token generation temperature for Bark. Feature flag: <c>bark_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> TextTemp;
    /// <summary>Audio waveform generation temperature for Bark. Feature flag: <c>bark_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> WaveformTemp;

    #endregion

    #region TTS — Chatterbox (flag: chatterbox_tts_params)

    /// <summary>Voice expressiveness level for Chatterbox. Feature flag: <c>chatterbox_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> Exaggeration;
    /// <summary>Classifier-free guidance weight for Chatterbox. Feature flag: <c>chatterbox_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> CFGWeight;

    #endregion

    #region TTS — Kokoro (flag: kokoro_tts_params)

    /// <summary>Voice preset for Kokoro TTS. Feature flag: <c>kokoro_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> KokoroVoice;
    public static T2IRegisteredParam<string> KokoroBlendVoice;
    public static T2IRegisteredParam<double> KokoroBlendWeight;

    /// <summary>All 54 official Kokoro voices from the model card, as id///label. Internal so the Voice Agent's
    /// options route offers the same list the parameter does.</summary>
    internal static readonly List<string> KokoroVoices =
    [
        "af_heart///American English: Heart (F)",
        "af_alloy///American English: Alloy (F)",
        "af_aoede///American English: Aoede (F)",
        "af_bella///American English: Bella (F)",
        "af_jessica///American English: Jessica (F)",
        "af_kore///American English: Kore (F)",
        "af_nicole///American English: Nicole (F)",
        "af_nova///American English: Nova (F)",
        "af_river///American English: River (F)",
        "af_sarah///American English: Sarah (F)",
        "af_sky///American English: Sky (F)",
        "am_adam///American English: Adam (M)",
        "am_echo///American English: Echo (M)",
        "am_eric///American English: Eric (M)",
        "am_fenrir///American English: Fenrir (M)",
        "am_liam///American English: Liam (M)",
        "am_michael///American English: Michael (M)",
        "am_onyx///American English: Onyx (M)",
        "am_puck///American English: Puck (M)",
        "am_santa///American English: Santa (M)",
        "bf_alice///British English: Alice (F)",
        "bf_emma///British English: Emma (F)",
        "bf_isabella///British English: Isabella (F)",
        "bf_lily///British English: Lily (F)",
        "bm_daniel///British English: Daniel (M)",
        "bm_fable///British English: Fable (M)",
        "bm_george///British English: George (M)",
        "bm_lewis///British English: Lewis (M)",
        "jf_alpha///Japanese: Alpha (F)",
        "jf_gongitsune///Japanese: Gongitsune (F)",
        "jf_nezumi///Japanese: Nezumi (F)",
        "jf_tebukuro///Japanese: Tebukuro (F)",
        "jm_kumo///Japanese: Kumo (M)",
        "zf_xiaobei///Mandarin: Xiaobei (F)",
        "zf_xiaoni///Mandarin: Xiaoni (F)",
        "zf_xiaoxiao///Mandarin: Xiaoxiao (F)",
        "zf_xiaoyi///Mandarin: Xiaoyi (F)",
        "zm_yunjian///Mandarin: Yunjian (M)",
        "zm_yunxi///Mandarin: Yunxi (M)",
        "zm_yunxia///Mandarin: Yunxia (M)",
        "zm_yunyang///Mandarin: Yunyang (M)",
        "ef_dora///Spanish: Dora (F)",
        "em_alex///Spanish: Alex (M)",
        "em_santa///Spanish: Santa (M)",
        "ff_siwis///French: Siwis (F)",
        "hf_alpha///Hindi: Alpha (F)",
        "hf_beta///Hindi: Beta (F)",
        "hm_omega///Hindi: Omega (M)",
        "hm_psi///Hindi: Psi (M)",
        "if_sara///Italian: Sara (F)",
        "im_nicola///Italian: Nicola (M)",
        "pf_dora///Brazilian Portuguese: Dora (F)",
        "pm_alex///Brazilian Portuguese: Alex (M)",
        "pm_santa///Brazilian Portuguese: Santa (M)"
    ];
    /// <summary>Speech speed multiplier for Kokoro. Feature flag: <c>kokoro_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> KokoroSpeed;

    #endregion

    #region TTS — Piper (flag: piper_tts_params)

    /// <summary>Voice model for Piper TTS. Feature flag: <c>piper_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> PiperVoice;
    /// <summary>Speech speed multiplier for Piper. Feature flag: <c>piper_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> PiperSpeed;

    /// <summary>All 37 English voices from Piper's official VOICES.md, as (id, display label) pairs. Each id
    /// is exactly <c>&lt;lang_REGION&gt;-&lt;name&gt;-&lt;quality&gt;</c> -- the format
    /// <c>PiperPipeline.VoiceRepoPath</c> (Engine side) splits on '-' to build the real
    /// <c>rhasspy/piper-voices</c> path, e.g. <c>en_US-amy-low</c> -&gt;
    /// <c>en/en_US/amy/low/en_US-amy-low(.onnx|.onnx.json)</c>. A static field (not inline in
    /// <see cref="RegisterAll"/>'s <c>GetValues</c> lambda below) so a test can read the same list the UI
    /// offers and check every entry actually resolves -- <c>RegisterAll</c> needs a SwarmUI host init the test
    /// project does not have, but a plain array does not.</summary>
    public static readonly (string Id, string Label)[] PiperVoices =
    [
        ("en_US-amy-low", "US amy (low)"),
        ("en_US-amy-medium", "US amy (medium)"),
        ("en_US-arctic-medium", "US arctic (medium)"),
        ("en_US-bryce-medium", "US bryce (medium)"),
        ("en_US-danny-low", "US danny (low)"),
        ("en_US-hfc_female-medium", "US hfc female (medium)"),
        ("en_US-hfc_male-medium", "US hfc male (medium)"),
        ("en_US-joe-medium", "US joe (medium)"),
        ("en_US-john-medium", "US john (medium)"),
        ("en_US-kathleen-low", "US kathleen (low)"),
        ("en_US-kristin-medium", "US kristin (medium)"),
        ("en_US-kusal-medium", "US kusal (medium)"),
        ("en_US-l2arctic-medium", "US l2arctic (medium)"),
        ("en_US-lessac-low", "US lessac (low)"),
        ("en_US-lessac-medium", "US lessac (medium)"),
        ("en_US-lessac-high", "US lessac (high)"),
        ("en_US-libritts-high", "US libritts (high)"),
        ("en_US-libritts_r-medium", "US libritts r (medium)"),
        ("en_US-ljspeech-medium", "US ljspeech (medium)"),
        ("en_US-ljspeech-high", "US ljspeech (high)"),
        ("en_US-norman-medium", "US norman (medium)"),
        ("en_US-reza_ibrahim-medium", "US reza ibrahim (medium)"),
        ("en_US-ryan-low", "US ryan (low)"),
        ("en_US-ryan-medium", "US ryan (medium)"),
        ("en_US-ryan-high", "US ryan (high)"),
        ("en_US-sam-medium", "US sam (medium)"),
        ("en_GB-alan-low", "GB alan (low)"),
        ("en_GB-alan-medium", "GB alan (medium)"),
        ("en_GB-alba-medium", "GB alba (medium)"),
        ("en_GB-aru-medium", "GB aru (medium)"),
        ("en_GB-cori-medium", "GB cori (medium)"),
        ("en_GB-cori-high", "GB cori (high)"),
        ("en_GB-jenny_dioco-medium", "GB jenny dioco (medium)"),
        ("en_GB-northern_english_male-medium", "GB northern english male (medium)"),
        ("en_GB-semaine-medium", "GB semaine (medium)"),
        ("en_GB-southern_english_female-low", "GB southern english female (low)"),
        ("en_GB-vctk-medium", "GB vctk (medium)"),
    ];

    #endregion

    #region TTS — Orpheus (flag: orpheus_tts_params)

    /// <summary>Voice preset for Orpheus TTS. Feature flag: <c>orpheus_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> OrpheusVoice;

    #endregion

    #region TTS — Hurston-1 (flag: hurston_tts_params)

    /// <summary>Voice description for Hurston-1. Feature flag: <c>hurston_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> HurstonDescription;

    #endregion

    #region TTS — CSM (flag: csm_tts_params)

    /// <summary>Speaker ID for CSM multi-speaker TTS. Feature flag: <c>csm_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> Speaker;

    #endregion

    #region TTS — VibeVoice (flag: vibevoice_tts_params)

    /// <summary>DDPM denoising step count for VibeVoice. Feature flag: <c>vibevoice_tts_params</c>.</summary>
    public static T2IRegisteredParam<int> DiffusionSteps;
    public static T2IRegisteredParam<double> VibeVoiceCFG;

    #endregion

    #region TTS — Dia (flag: dia_tts_params)

    /// <summary>Top-K filtering for Dia CFG guidance. Feature flag: <c>dia_tts_params</c>.</summary>
    public static T2IRegisteredParam<int> CFGFilterTopK;
    /// <summary>Classifier-free guidance scale for Dia. Feature flag: <c>dia_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> DiaCFGScale;

    #endregion

    #region TTS — F5-TTS (flag: f5_tts_params)

    /// <summary>Flow-matching function evaluation step count for F5-TTS. Feature flag: <c>f5_tts_params</c>.</summary>
    public static T2IRegisteredParam<int> NFEStep;
    /// <summary>Speech speed multiplier for F5-TTS. Feature flag: <c>f5_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> F5Speed;
    /// <summary>Classifier-free guidance scale for F5-TTS. Feature flag: <c>f5_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> F5CFG;
    /// <summary>Sway-sampling coefficient for F5-TTS flow matching. Feature flag: <c>f5_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> F5SwaySampling;

    #endregion

    #region TTS — ZipVoice (flag: zipvoice_tts_params)

    /// <summary>Euler flow-matching step count for ZipVoice. Feature flag: <c>zipvoice_tts_params</c>.</summary>
    public static T2IRegisteredParam<int> ZipVoiceSteps;
    /// <summary>Speech speed multiplier for ZipVoice. Feature flag: <c>zipvoice_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> ZipVoiceSpeed;
    /// <summary>Classifier-free guidance scale for ZipVoice. Feature flag: <c>zipvoice_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> ZipVoiceCFG;

    #endregion

    #region TTS — AuK (flag: auk_tts_params)

    /// <summary>Sampling step count for AuK. Ignored by the Flash variant (fixed 4 steps). Feature flag: <c>auk_tts_params</c>.</summary>
    public static T2IRegisteredParam<int> AukSteps;
    /// <summary>Classifier-free guidance scale for AuK. Ignored by the Flash variant (no CFG). Feature flag: <c>auk_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> AukCFG;
    /// <summary>Target output length in seconds for AuK; 0 means automatic. Feature flag: <c>auk_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> AukDuration;
    /// <summary>Natural-language instruction for AuK: a voice description with no reference clip, or a full edit command with one. Feature flag: <c>auk_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> AukInstruction;

    #endregion

    #region TTS — IndexTTS-2 (flag: indextts2_tts_params)

    /// <summary>Free-text description of the wanted emotion for IndexTTS-2; empty keeps the speaker's own emotion. Feature flag: <c>indextts2_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> IndexTts2EmotionText;
    /// <summary>Strength of the IndexTTS-2 text emotion, 0-1. Feature flag: <c>indextts2_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> IndexTts2EmotionAlpha;

    #endregion

    #region TTS — Zonos (flag: zonos_tts_params)

    /// <summary>Language selection for Zonos TTS. Feature flag: <c>zonos_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> ZonosLanguage;
    /// <summary>Emotional tone for Zonos TTS. Feature flag: <c>zonos_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> ZonosEmotion;
    /// <summary>Pitch standard deviation for Zonos. Feature flag: <c>zonos_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> ZonosPitchStd;
    /// <summary>Speaking rate for Zonos TTS. Feature flag: <c>zonos_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> SpeakingRate;

    #endregion

    #region TTS — Qwen3-TTS

    /// <summary>Language for Qwen3-TTS synthesis. Feature flag: <c>qwen3tts_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> Qwen3Language;
    /// <summary>Speaker voice for Qwen3-TTS CustomVoice models. Feature flag: <c>qwen3tts_speaker_params</c>.</summary>
    public static T2IRegisteredParam<string> Qwen3Speaker;
    /// <summary>Natural language instruction for Qwen3-TTS voice style/emotion. Feature flag: <c>qwen3tts_instruct_params</c>.</summary>
    public static T2IRegisteredParam<string> Qwen3Instruct;

    #endregion

    #region TTS — MeloTTS (flag: melotts_tts_params)

    /// <summary>Speaker/accent selection within a MeloTTS checkpoint. Feature flag: <c>melotts_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> MeloSpeaker;
    /// <summary>Speech speed multiplier for MeloTTS. Feature flag: <c>melotts_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> MeloSpeed;

    #endregion

    #region TTS — StyleTTS 2 (flag: styletts2_tts_params)

    /// <summary>Diffusion sampler step count for StyleTTS 2. Feature flag: <c>styletts2_tts_params</c>.</summary>
    public static T2IRegisteredParam<int> StyleTTS2DiffusionSteps;
    /// <summary>Classifier-free-style embedding scale for StyleTTS 2. Feature flag: <c>styletts2_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> StyleTTS2EmbeddingScale;
    /// <summary>Timbre blend toward the reference voice. Feature flag: <c>styletts2_clone_params</c>.</summary>
    public static T2IRegisteredParam<double> StyleTTS2Alpha;
    /// <summary>Prosody blend toward the reference voice. Feature flag: <c>styletts2_clone_params</c>.</summary>
    public static T2IRegisteredParam<double> StyleTTS2Beta;

    #endregion

    #region TTS — Spark-TTS (flag: sparktts_tts_params)

    /// <summary>Voice gender for Spark-TTS voice creation. Feature flag: <c>sparktts_create_params</c>.</summary>
    public static T2IRegisteredParam<string> SparkGender;
    /// <summary>Pitch level for Spark-TTS voice creation. Feature flag: <c>sparktts_create_params</c>.</summary>
    public static T2IRegisteredParam<string> SparkPitch;
    /// <summary>Speed level for Spark-TTS voice creation. Feature flag: <c>sparktts_create_params</c>.</summary>
    public static T2IRegisteredParam<string> SparkSpeed;

    #endregion

    #region TTS — Fish Audio Drama 3 (flag: fishaudio_drama3_tts_params)

    /// <summary>Most frames each text chunk may generate; 0 keeps the model's own cap. Feature flag: <c>fishaudio_drama3_tts_params</c>.</summary>
    public static T2IRegisteredParam<int> Drama3MaxFrames;
    /// <summary>Earlier turns to revise, as a take's "turns" metadata (JSON). Feature flag: <c>fishaudio_drama3_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> Drama3History;

    #endregion

    #region TTS — Qwen3-TTS extras

    /// <summary>Faster clone mode that conditions on the speaker vector only, at some prosody cost.</summary>
    public static T2IRegisteredParam<string> Qwen3XVectorOnly;

    #endregion

    #region TTS — Fish Speech (flag: fishspeech_tts_params)

    /// <summary>Maximum new tokens to generate for Fish Speech. Feature flag: <c>fishspeech_tts_params</c>.</summary>
    public static T2IRegisteredParam<int> FishSpeechMaxTokens;
    /// <summary>Text chunk size in bytes for Fish Speech batched generation. Feature flag: <c>fishspeech_tts_params</c>.</summary>
    public static T2IRegisteredParam<int> FishSpeechChunkLength;
    /// <summary>Text normalization toggle for Fish Speech. Feature flag: <c>fishspeech_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> FishSpeechNormalize;

    #endregion

    #region TTS — CosyVoice (flag: cosyvoice_tts_params)

    /// <summary>Built-in voice preset for CosyVoice TTS. Feature flag: <c>cosyvoice_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> CosyVoiceVoice;

    #endregion

    #region TTS — Pocket TTS (flag: pockettts_tts_params)

    /// <summary>Built-in voice preset for Pocket TTS. Feature flag: <c>pockettts_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> PocketTTSVoice;

    #endregion

    #region TTS — Kyutai TTS (flag: kyutaitts_tts_params)

    /// <summary>Voice selection for Kyutai TTS from the tts-voices repo. Feature flag: <c>kyutaitts_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> KyutaiTTSVoice;

    #endregion

    #region Speech-to-Speech - Haru (flags: audiolab_s2s, haru_s2s_params)

    /// <summary>The recording the model answers. Feature flag: <c>audiolab_s2s</c>.</summary>
    public static T2IRegisteredParam<AudioFile> ConversationAudio;
    /// <summary>The voice the model speaks with. Feature flag: <c>audiolab_s2s</c>.</summary>
    public static T2IRegisteredParam<AudioFile> HaruReferenceVoice;
    /// <summary>Audio guidance weight, 1 to 2. Feature flag: <c>haru_s2s_params</c>.</summary>
    public static T2IRegisteredParam<double> HaruGuidance;
    /// <summary>Text sampling temperature. Feature flag: <c>haru_s2s_params</c>.</summary>
    public static T2IRegisteredParam<double> HaruTemperature;
    /// <summary>Text top-k. Feature flag: <c>haru_s2s_params</c>.</summary>
    public static T2IRegisteredParam<int> HaruTopK;
    /// <summary>Text top-p. Feature flag: <c>haru_s2s_params</c>.</summary>
    public static T2IRegisteredParam<double> HaruTopP;
    /// <summary>Penalize repeating a phrase already said. Feature flag: <c>haru_s2s_params</c>.</summary>
    public static T2IRegisteredParam<bool> HaruNoRepeat;
    /// <summary>Added to the logit that makes the model start to speak. Feature flag: <c>haru_s2s_params</c>.</summary>
    public static T2IRegisteredParam<double> HaruAnswerSooner;
    /// <summary>The model opens the conversation. Feature flag: <c>haru_s2s_params</c>.</summary>
    public static T2IRegisteredParam<bool> HaruSpeakFirst;
    /// <summary>Seconds of silence after the recording so the model can finish. Feature flag: <c>haru_s2s_params</c>.</summary>
    public static T2IRegisteredParam<int> HaruTailSeconds;
    /// <summary>Return the user's recording on the left channel and the model on the right. Feature flag: <c>haru_s2s_params</c>.</summary>
    public static T2IRegisteredParam<bool> HaruIncludeMyAudio;

    #endregion

    #region STT Shared (flag: audiolab_stt)

    /// <summary>Audio file input for speech-to-text. Feature flag: <c>audiolab_stt</c>.</summary>
    public static T2IRegisteredParam<AudioFile> AudioInput;
    /// <summary>Language hint for STT transcription. Feature flag: <c>audiolab_stt</c>.</summary>
    public static T2IRegisteredParam<string> Language;

    #endregion

    #region STT — Whisper (flag: whisper_stt_params)

    /// <summary>Whisper task type (transcribe or translate). Feature flag: <c>whisper_stt_params</c>.</summary>
    public static T2IRegisteredParam<string> WhisperTask;

    #endregion

    #region STT — Whisper extras (flag: whisper_stt_params)

    /// <summary>Beam count for Whisper beam search. Feature flag: <c>whisper_stt_params</c>.</summary>
    public static T2IRegisteredParam<int> WhisperBeamSize;
    /// <summary>Optional text prompt biasing Whisper's vocabulary. Feature flag: <c>whisper_stt_params</c>.</summary>
    public static T2IRegisteredParam<string> WhisperInitialPrompt;

    #endregion

    #region STT — AssemblyAI (flag: assemblyai_stt_params)

    /// <summary>Per-speaker labelling. Feature flag: <c>assemblyai_stt_params</c>.</summary>
    public static T2IRegisteredParam<string> AssemblySpeakerLabels;
    /// <summary>Per-utterance sentiment analysis. Feature flag: <c>assemblyai_stt_params</c>.</summary>
    public static T2IRegisteredParam<string> AssemblySentiment;

    #endregion

    #region TTS — ElevenLabs (flag: elevenlabs_tts_params)

    /// <summary>Voice consistency vs expressiveness. Feature flag: <c>elevenlabs_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> ElevenStability;
    /// <summary>Adherence to the original voice. Feature flag: <c>elevenlabs_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> ElevenSimilarity;
    /// <summary>Style exaggeration. Feature flag: <c>elevenlabs_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> ElevenStyle;
    /// <summary>Speaker-boost toggle. Feature flag: <c>elevenlabs_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> ElevenSpeakerBoost;

    #endregion

    #region TTS — Azure (flag: azure_tts_params)

    /// <summary>mstts express-as speaking style. Feature flag: <c>azure_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> AzureStyle;
    /// <summary>Intensity of the selected Azure style. Feature flag: <c>azure_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> AzureStyleDegree;

    #endregion

    #region TTS — Amazon Polly (flag: polly_tts_params)

    /// <summary>Polly synthesis engine. Feature flag: <c>polly_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> PollyEngine;
    /// <summary>Polly voice id. Feature flag: <c>polly_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> PollyVoice;

    #endregion

    /// <summary>Azure STT profanity handling. Feature flag: <c>azure_stt_params</c>.</summary>
    public static T2IRegisteredParam<string> AzureProfanity;
    /// <summary>Deepgram STT model. Feature flag: <c>deepgram_stt_params</c>.</summary>
    public static T2IRegisteredParam<string> DeepgramSTTModel;
    /// <summary>Google Cloud STT v1 model. Feature flag: <c>google_stt_params</c>.</summary>
    public static T2IRegisteredParam<string> GoogleSTTModel;
    /// <summary>Optional vocabulary hint for OpenAI transcription. Feature flag: <c>openai_stt_params</c>.</summary>
    public static T2IRegisteredParam<string> OpenAISTTPrompt;

    #region TTS — Cloud voice/style extras

    /// <summary>OpenAI TTS voice. Feature flag: <c>openai_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> OpenAIVoice;
    /// <summary>Free-form delivery instructions (gpt-4o-mini-tts only). Feature flag: <c>openai_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> OpenAIInstructions;
    /// <summary>Speech speed for OpenAI TTS. Feature flag: <c>openai_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> OpenAISpeed;
    /// <summary>Google Cloud TTS voice name. Feature flag: <c>google_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> GoogleVoiceName;
    /// <summary>Google Cloud TTS speaking rate. Feature flag: <c>google_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> GoogleSpeakingRate;
    /// <summary>Google Cloud TTS pitch offset in semitones. Feature flag: <c>google_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> GooglePitch;
    /// <summary>Deepgram Aura voice model. Feature flag: <c>deepgram_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> DeepgramVoice;
    /// <summary>Cartesia voice id. Feature flag: <c>cartesia_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> CartesiaVoice;
    /// <summary>Cartesia speech speed (generation_config, 0.6-1.5). Feature flag: <c>cartesia_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> CartesiaSpeed;
    /// <summary>Cartesia model id. Feature flag: <c>cartesia_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> CartesiaModel;
    /// <summary>PlayHT voice id. Feature flag: <c>playht_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> PlayHTVoice;
    /// <summary>PlayHT voice engine. Feature flag: <c>playht_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> PlayHTEngine;
    /// <summary>PlayHT speech speed. Feature flag: <c>playht_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> PlayHTSpeed;
    /// <summary>PlayHT output quality tier. Feature flag: <c>playht_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> PlayHTQuality;
    /// <summary>Dolby.io Media Enhance preset. Feature flag: <c>dolby_audioproc_params</c>.</summary>
    public static T2IRegisteredParam<string> DolbyPreset;
    /// <summary>Strip background noise before voice conversion. Feature flag: <c>elevenlabs_vc_params</c>.</summary>
    public static T2IRegisteredParam<string> ElevenRemoveNoise;
    /// <summary>ElevenLabs SFX clip length in seconds. Feature flag: <c>elevenlabs_sfx_params</c>.</summary>
    public static T2IRegisteredParam<double> ElevenSFXDuration;
    /// <summary>How literally ElevenLabs SFX follows the prompt. Feature flag: <c>elevenlabs_sfx_params</c>.</summary>
    public static T2IRegisteredParam<double> ElevenSFXInfluence;

    #endregion

    #region Audio Generation Shared (flag: audiolab_audiogen)

    /// <summary>Duration of generated music in seconds. Feature flag: <c>audiolab_audiogen</c>.</summary>
    public static T2IRegisteredParam<double> Duration;

    #endregion

    #region Music — AudioCraft Shared (flag: audiocraft_sampling)

    /// <summary>Classifier-free guidance scale for AudioCraft. Feature flag: <c>audiocraft_sampling</c>.</summary>
    public static T2IRegisteredParam<double> GuidanceScale;
    /// <summary>Sampling temperature for AudioCraft generation. Feature flag: <c>audiocraft_sampling</c>.</summary>
    public static T2IRegisteredParam<double> AudioCraftTemperature;
    /// <summary>Top-K token sampling for AudioCraft. Feature flag: <c>audiocraft_sampling</c>.</summary>
    public static T2IRegisteredParam<int> AudioCraftTopK;
    /// <summary>Nucleus sampling for AudioCraft. Feature flag: <c>audiocraft_sampling</c>.</summary>
    public static T2IRegisteredParam<double> AudioCraftTopP;

    #endregion

    #region Music — ACE-Step Core (flag: acestep_music_params)

    /// <summary>Diffusion inference step count for ACE-Step. Feature flag: <c>acestep_music_params</c>.</summary>
    public static T2IRegisteredParam<int> InferStep;
    /// <summary>Classifier-free guidance strength for ACE-Step. Feature flag: <c>acestep_music_params</c>.</summary>
    public static T2IRegisteredParam<double> ACEGuidanceScale;
    /// <summary>Instrumental-only toggle, shared by ACE-Step and Suno. Feature flag: <c>music_instrumental_param</c>.</summary>
    public static T2IRegisteredParam<string> Instrumental;
    /// <summary>Song length for a model that otherwise chooses it itself. Feature flag: <c>music_length_param</c>.</summary>
    public static T2IRegisteredParam<double> SongLength;
    /// <summary>Style/genre tags for the music providers core gives no Text2Audio Style (Suno, Udio, ACE Music V1 Flash). Feature flag: <c>music_style_params</c>.</summary>
    public static T2IRegisteredParam<string> MusicStyle;
    /// <summary>Noise schedule shift factor for ACE-Step. Feature flag: <c>acestep_music_params</c>.</summary>
    public static T2IRegisteredParam<double> ACEShift;
    /// <summary>ODE solver method for ACE-Step diffusion. Feature flag: <c>acestep_music_params</c>.</summary>
    public static T2IRegisteredParam<string> InferMethod;
    /// <summary>Adaptive Diffusion Guidance toggle for ACE-Step. Feature flag: <c>acestep_music_params</c>.</summary>
    public static T2IRegisteredParam<string> UseADG;
    /// <summary>CFG application interval start for ACE-Step. Feature flag: <c>acestep_music_params</c>.</summary>
    public static T2IRegisteredParam<double> CFGIntervalStart;
    /// <summary>CFG application interval end for ACE-Step. Feature flag: <c>acestep_music_params</c>.</summary>
    public static T2IRegisteredParam<double> CFGIntervalEnd;

    #endregion

    #region Music — ACE-Step LM Planner (flag: acestep_lm_params)

    /// <summary>Language Model planner selection for ACE-Step. Feature flag: <c>acestep_lm_params</c>.
    /// <para>TODO: Integrate with SwarmUI <c>AbstractLLMBackend</c> when LLMAPI.cs is complete.</para></summary>
    public static T2IRegisteredParam<string> ACELMModel;
    /// <summary>Chain-of-thought reasoning toggle for ACE-Step LM. Feature flag: <c>acestep_lm_params</c>.</summary>
    public static T2IRegisteredParam<string> Thinking;
    /// <summary>Sampling temperature for ACE-Step LM planner. Feature flag: <c>acestep_lm_params</c>.</summary>
    public static T2IRegisteredParam<double> LMTemperature;
    /// <summary>Classifier-free guidance scale for ACE-Step LM. Feature flag: <c>acestep_lm_params</c>.</summary>
    public static T2IRegisteredParam<double> LMCFGScale;
    /// <summary>Top-K sampling for ACE-Step LM planner. Feature flag: <c>acestep_lm_params</c>.</summary>
    public static T2IRegisteredParam<int> LMTopK;
    /// <summary>Nucleus sampling threshold for ACE-Step LM. Feature flag: <c>acestep_lm_params</c>.</summary>
    public static T2IRegisteredParam<double> LMTopP;
    /// <summary>Negative prompt for ACE-Step LM planner. Feature flag: <c>acestep_lm_params</c>.</summary>
    public static T2IRegisteredParam<string> LMNegativePrompt;
    /// <summary>Meta tag inclusion in ACE-Step chain-of-thought. Feature flag: <c>acestep_lm_params</c>.</summary>
    public static T2IRegisteredParam<string> UseCotMetas;
    /// <summary>Music caption inclusion in ACE-Step chain-of-thought. Feature flag: <c>acestep_lm_params</c>.</summary>
    public static T2IRegisteredParam<string> UseCotCaption;
    /// <summary>Language detection inclusion in ACE-Step chain-of-thought. Feature flag: <c>acestep_lm_params</c>.</summary>
    public static T2IRegisteredParam<string> UseCotLanguage;

    #endregion

    #region Music — ACE-Step Tasks (flag: acestep_task_params)

    /// <summary>ACE-Step generation task type. Feature flag: <c>acestep_task_params</c>.</summary>
    public static T2IRegisteredParam<string> ACETaskType;
    /// <summary>Source audio for ACE-Step cover/repaint/extract/lego/complete tasks. Feature flag: <c>acestep_task_params</c>.</summary>
    public static T2IRegisteredParam<AudioFile> ACESourceAudio;
    /// <summary>Style/timbre reference audio for ACE-Step. Feature flag: <c>acestep_task_params</c>.</summary>
    public static T2IRegisteredParam<AudioFile> ACEReferenceAudio;
    /// <summary>Repaint start time in seconds for ACE-Step. Feature flag: <c>acestep_task_params</c>.</summary>
    public static T2IRegisteredParam<double> RepaintStart;
    /// <summary>Repaint end time in seconds for ACE-Step. Feature flag: <c>acestep_task_params</c>.</summary>
    public static T2IRegisteredParam<double> RepaintEnd;
    /// <summary>Style transfer strength for ACE-Step cover task. Feature flag: <c>acestep_task_params</c>.</summary>
    public static T2IRegisteredParam<double> CoverStrength;
    /// <summary>Noise injection strength for ACE-Step cover task. Feature flag: <c>acestep_task_params</c>.</summary>
    public static T2IRegisteredParam<double> CoverNoiseStrength;

    #endregion

    #region TTS — Breeze (flag: breeze_tts_params)

    /// <summary>Written voice description for Breeze voice design. Feature flag: <c>breeze_tts_params</c>.</summary>
    public static T2IRegisteredParam<string> BreezeInstruction;
    /// <summary>Classifier-free guidance scale for Breeze. Feature flag: <c>breeze_tts_params</c>.</summary>
    public static T2IRegisteredParam<double> BreezeCFG;

    #endregion

    #region Music — ControlFoley (flag: controlfoley_sfx_params)

    /// <summary>Flow-matching steps for ControlFoley. Feature flag: <c>controlfoley_sfx_params</c>.</summary>
    public static T2IRegisteredParam<int> ControlFoleySteps;
    /// <summary>Classifier-free guidance strength for ControlFoley. Feature flag: <c>controlfoley_sfx_params</c>.</summary>
    public static T2IRegisteredParam<double> ControlFoleyCFG;
    /// <summary>Source video ControlFoley scores (video-to-audio). Feature flag: <c>controlfoley_sfx_params</c>.</summary>
    public static T2IRegisteredParam<VideoFile> ControlFoleyVideo;
    /// <summary>Ignore the video's CLIP stream (official <c>--mask_away_clip</c>). Feature flag: <c>controlfoley_sfx_params</c>.</summary>
    public static T2IRegisteredParam<bool> ControlFoleyMaskAwayClip;
    /// <summary>Sounds to steer away from. Feature flag: <c>controlfoley_sfx_params</c>.</summary>
    public static T2IRegisteredParam<string> ControlFoleyNegativePrompt;
    /// <summary>Reference clip whose content and timbre the output follows. Feature flag: <c>controlfoley_sfx_params</c>.</summary>
    public static T2IRegisteredParam<AudioFile> ControlFoleyReferenceAudio;

    #endregion

    #region Music — Stable Audio (flag: stableaudio_music_params)

    /// <summary>Diffusion steps for Stable Audio Open Small. Feature flag: <c>stableaudio_music_params</c>.</summary>
    public static T2IRegisteredParam<int> StableAudioSteps;

    #endregion

    #region Music — MusicGen (flag: musicgen_music_params)

    #endregion

    #region Music — YuE (flag: yue_music_params)

    /// <summary>Song lyrics with [verse]/[chorus] section markers for YuE. Feature flag: <c>yue_music_params</c>.</summary>
    public static T2IRegisteredParam<string> YuELyrics;
    /// <summary>Max new tokens for Stage-1 generation (controls output length). Feature flag: <c>yue_music_params</c>.</summary>
    public static T2IRegisteredParam<int> YuEMaxTokens;
    /// <summary>Quantization mode for YuE Stage-1 model. Feature flag: <c>yue_music_params</c>.</summary>
    public static T2IRegisteredParam<string> YuEQuantization;
    /// <summary>Stage-2 batch size (lower = less VRAM). Feature flag: <c>yue_music_params</c>.</summary>
    public static T2IRegisteredParam<int> YuEStage2BatchSize;
    /// <summary>Sampling temperature for YuE generation. Feature flag: <c>yue_music_params</c>.</summary>
    public static T2IRegisteredParam<double> YuETemperature;
    /// <summary>Nucleus sampling threshold for YuE. Feature flag: <c>yue_music_params</c>.</summary>
    public static T2IRegisteredParam<double> YuETopP;
    /// <summary>Repetition penalty for YuE token generation. Feature flag: <c>yue_music_params</c>.</summary>
    public static T2IRegisteredParam<double> YuERepetitionPenalty;
    /// <summary>Number of lyric segments to generate for YuE. Feature flag: <c>yue_music_params</c>.</summary>
    public static T2IRegisteredParam<int> YuESegments;

    #endregion

    #region Music — YuE2 (flag: yue2_music_params)

    /// <summary>How much of a score YuE2 plans before rendering audio. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<string> Yue2PlanningMode;
    /// <summary>An ABC score rendered verbatim instead of a planned one. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<string> Yue2Score;
    /// <summary>Sampling temperature for the codec-token pass — the one you hear. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<double> Yue2Temperature;
    /// <summary>Nucleus threshold for the codec-token pass. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<double> Yue2TopP;
    /// <summary>Top-K for the codec-token pass. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<int> Yue2TopK;
    /// <summary>Repetition penalty for the codec-token pass. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<double> Yue2RepetitionPenalty;
    /// <summary>How many recent tokens the repetition penalty looks back over. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<int> Yue2PenaltyWindow;
    /// <summary>Tokens the song must produce before it may end. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<int> Yue2MinTokens;
    /// <summary>Classifier-free guidance, near 1.0 by design. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<double> Yue2Guidance;
    /// <summary>Flow-matching ODE steps for the acoustic stack. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<int> Yue2AcousticSteps;
    /// <summary>Score planner temperature, far cooler than the codec pass. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<double> Yue2ScoreTemperature;
    /// <summary>Score planner nucleus threshold. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<double> Yue2ScoreTopP;
    /// <summary>Score planner top-K. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<int> Yue2ScoreTopK;
    /// <summary>Score planner repetition penalty. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<double> Yue2ScoreRepetitionPenalty;
    /// <summary>Score planner token ceiling. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<int> Yue2ScoreMaxTokens;
    /// <summary>Repetition-penalty lookback for YuE2's score planner. Feature flag: <c>yue2_music_params</c>.</summary>
    public static T2IRegisteredParam<int> Yue2ScorePenaltyWindow;

    #endregion

    #region Music — HeartLib (flag: heartlib_music_params)

    /// <summary>Song lyrics with [Verse]/[Chorus]/[Bridge] section markers for HeartLib. Feature flag: <c>heartlib_music_params</c>.</summary>
    public static T2IRegisteredParam<string> HeartLibLyrics;
    /// <summary>Classifier-free guidance strength for HeartLib. Feature flag: <c>heartlib_music_params</c>.</summary>
    public static T2IRegisteredParam<double> HeartLibCFGScale;
    /// <summary>Sampling temperature for HeartLib generation. Feature flag: <c>heartlib_music_params</c>.</summary>
    public static T2IRegisteredParam<double> HeartLibTemperature;
    /// <summary>Top-K token sampling for HeartLib. Feature flag: <c>heartlib_music_params</c>.</summary>
    public static T2IRegisteredParam<int> HeartLibTopK;

    #endregion

    #region Music — ACE Music V1 Flash (flag: acemusicflash_music_params)

    /// <summary>Writes an ABC score before the music. Feature flag: <c>acemusicflash_music_params</c>.</summary>
    public static T2IRegisteredParam<bool> AceFlashWriteScore;
    /// <summary>Renders the song in one piece. Feature flag: <c>acemusicflash_music_params</c>.</summary>
    public static T2IRegisteredParam<bool> AceFlashWholeSong;

    #endregion

    #region Music — MiniMax Music 3 (flag: minimax_music3_params)

    /// <summary>Flow-matching guidance strength. Feature flag: <c>minimax_music3_params</c>.</summary>
    public static T2IRegisteredParam<double> MiniMaxMusic3CFGScale;
    /// <summary>Flow-matching Euler steps per window. Feature flag: <c>minimax_music3_params</c>.</summary>
    public static T2IRegisteredParam<int> MiniMaxMusic3Steps;

    #endregion

    #region Clone Shared (flag: audiolab_clone)

    /// <summary>Source audio for voice cloning or conversion. Feature flag: <c>audiolab_clone</c>.</summary>
    public static T2IRegisteredParam<AudioFile> SourceAudio;
    /// <summary>Target voice reference for tone conversion. Feature flag: <c>audiolab_clone</c>.</summary>
    public static T2IRegisteredParam<AudioFile> TargetVoice;

    #endregion

    #region Clone — RVC (flag: rvc_clone_params)

    /// <summary>Semitone pitch shift for RVC voice conversion. Feature flag: <c>rvc_clone_params</c>.</summary>
    public static T2IRegisteredParam<int> PitchShift;
    /// <summary>Pitch extraction algorithm for RVC. Feature flag: <c>rvc_clone_params</c>.</summary>
    public static T2IRegisteredParam<string> F0Method;
    /// <summary>RVC feature index influence rate. Feature flag: <c>rvc_clone_params</c>.</summary>
    public static T2IRegisteredParam<double> IndexRate;
    /// <summary>Volume envelope mixing ratio for RVC. Feature flag: <c>rvc_clone_params</c>.</summary>
    public static T2IRegisteredParam<double> RMSMixRate;
    /// <summary>Voiceless consonant protection for RVC. Feature flag: <c>rvc_clone_params</c>.</summary>
    public static T2IRegisteredParam<double> Protect;

    #endregion

    #region Clone — GPT-SoVITS (flag: gptsovits_clone_params)

    /// <summary>Reference audio transcript for GPT-SoVITS. Feature flag: <c>gptsovits_clone_params</c>.</summary>
    public static T2IRegisteredParam<string> ClonePromptText;
    /// <summary>Language selection for GPT-SoVITS cloning. Feature flag: <c>gptsovits_clone_params</c>.</summary>
    public static T2IRegisteredParam<string> CloneLanguage;

    #endregion

    #region Audio Processing Shared (flag: audiolab_audioproc)

    /// <summary>Audio file input for effects processing. Feature flag: <c>audiolab_audioproc</c>.</summary>
    public static T2IRegisteredParam<AudioFile> FXInput;

    #endregion

    #region FX — Demucs (flag: demucs_fx_params)

    /// <summary>Processing chunk overlap for Demucs separation. Feature flag: <c>demucs_fx_params</c>.</summary>
    public static T2IRegisteredParam<double> Overlap;
    /// <summary>Random shift count for Demucs equivariant stabilization. Feature flag: <c>demucs_fx_params</c>.</summary>
    public static T2IRegisteredParam<int> Shifts;
    /// <summary>Demucs segment length in seconds (lower = less memory). Feature flag: <c>demucs_fx_params</c>.</summary>
    public static T2IRegisteredParam<double> DemucsSegment;

    #endregion

    #region FX — Resemble Enhance (flag: resemble_enhance_fx_params)

    /// <summary>Function evaluation step count for Resemble Enhance. Feature flag: <c>resemble_enhance_fx_params</c>.</summary>
    public static T2IRegisteredParam<int> EnhanceNFE;
    /// <summary>ODE solver method for Resemble Enhance. Feature flag: <c>resemble_enhance_fx_params</c>.</summary>
    public static T2IRegisteredParam<string> EnhanceSolver;
    /// <summary>Prior temperature for Resemble Enhance. Feature flag: <c>resemble_enhance_fx_params</c>.</summary>
    public static T2IRegisteredParam<double> EnhanceLambda;
    /// <summary>CFM posterior temperature for Resemble Enhance. Feature flag: <c>resemble_enhance_fx_params</c>.</summary>
    public static T2IRegisteredParam<double> EnhanceTau;

    #endregion

    /// <summary>Registers all AudioLab parameters. Called from <see cref="AudioLab.OnInit"/>.</summary>
    /// <summary>Points saved workflows at the core params that replaced our duplicates.
    ///
    /// <para>Only 1:1 replacements belong here. The retired lyrics params (ACE-Step "Lyrics", YuE2 "Song Lyrics",
    /// "MiniMax Music 3 Lyrics") are deliberately NOT remapped: the convention also flipped, so an old preset has
    /// its lyrics in one param and its style in Prompt, and the new one wants them the other way round. A remap
    /// table cannot swap two values, and pointing lyrics at Prompt would collide with the style already there —
    /// producing a plausible-looking song with the wrong words. Better to let those presets fail visibly.</para></summary>
    private static void RegisterRemaps()
    {
        T2IParamTypes.ParameterRemaps["bpm"] = "textaudiobpm";
        T2IParamTypes.ParameterRemaps["keyscale"] = "textaudiokeyscale";
        T2IParamTypes.ParameterRemaps["timesignature"] = "textaudiotimesignature";
        T2IParamTypes.ParameterRemaps["vocallanguage"] = "textaudiolanguage";
    }

    public static void RegisterAll()
    {
        RegisterRemaps();

        #region Groups
        TTSGroup = new("TTS", Open: true, OrderPriority: -28, Toggles: false,
            Description: "Text-to-speech parameters. Enter text in the Prompt box above.");
        VoiceRefGroup = new("Voice Reference", Open: true, OrderPriority: -27, Toggles: false,
            Description: "Reference audio for voice cloning in TTS. Upload a clean ~10 second recording to clone.");
        STTGroup = new("STT", Open: true, OrderPriority: -26, Toggles: false,
            Description: "Speech-to-text parameters. Upload audio to transcribe.");
        AudioGenGroup = new("Audio Generation", Open: true, OrderPriority: -25, Toggles: false,
            Description: "Audio generation parameters for music and sound effects. Describe what you want in the Prompt box above.");
        CloneGroup = new("Voice Conversion", Open: true, OrderPriority: -24, Toggles: false,
            Description: "Voice conversion parameters. Provide source audio to convert and target voice reference.");
        AudioProcGroup = new("Audio Processing", Open: true, OrderPriority: -23, Toggles: false,
            Description: "Audio processing parameters. Upload audio to process (stem separation, denoising, enhancement).");

        ConversationGroup = new("Speech-to-Speech", Open: true, OrderPriority: -22, Toggles: false,
            Description: "Speech-to-speech parameters. Upload a recording for the model to answer; the Prompt box holds its character card (who it is), which may be empty.");

        OutputGroup = new("Output Format", Open: false, OrderPriority: -20, Toggles: false,
            Description: "Audio output format and quality settings. Applies to all generated audio.");

        #endregion

        #region Output Format
        AudioOutputFormat = T2IParamTypes.Register<string>(new("Audio Output Format",
            "File format for saved audio output.\nWAV 16-bit = standard quality, smallest WAV. WAV 32-bit = lossless float, larger.\nFLAC = lossless compression (~50% of WAV). MP3/OGG = lossy, smallest files.",
            "wav_16", IgnoreIf: "wav_16",
            GetValues: _ => [
                "wav_16///WAV (16-bit PCM)",
                "wav_32///WAV (32-bit Float)",
                "flac///FLAC (Lossless)",
                "mp3///MP3",
                "ogg///OGG Vorbis"
            ],
            OrderPriority: -10, Group: OutputGroup, FeatureFlag: "audiolab_output"));

        AudioQuality = T2IParamTypes.Register<string>(new("Audio Quality",
            "Quality level for compressed formats.\nAffects MP3 bitrate and OGG quality. Ignored for WAV and FLAC.",
            "high", IgnoreIf: "high",
            GetValues: _ => [
                "low///Low (128kbps MP3)",
                "medium///Medium (192kbps MP3)",
                "high///High (256kbps MP3)",
                "max///Maximum (320kbps MP3)"
            ],
            OrderPriority: -9, Group: OutputGroup, FeatureFlag: "audiolab_output", IsAdvanced: true));

        #endregion

        #region TTS Shared
        Volume = T2IParamTypes.Register<double>(new("Volume",
            "Output volume multiplier.\n1.0 = full volume, 0.5 = half volume.",
            "0.8",
            Min: 0.1, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -10, Group: TTSGroup, FeatureFlag: "audiolab_tts"));

        StreamChunkSize = T2IParamTypes.Register<string>(new("Stream Chunk Size",
            "How to split text for streaming audio generation.\nSmaller chunks = faster first audio. Larger chunks = better quality per chunk.\nPer Sentence is recommended for most models.\nEach chunk plays immediately while the next generates.",
            "off", IgnoreIf: "off",
            GetValues: _ => [
                "off///Off (Full Text)",
                "word///Per Word",
                "phrase///Short Phrases (~5 words)",
                "sentence///Per Sentence",
                "paragraph///Per Paragraph"
            ],
            OrderPriority: -9, Group: TTSGroup, FeatureFlag: "audiolab_tts", IsAdvanced: true));

        #endregion

        #region TTS Shared Sampling
        Temperature = T2IParamTypes.Register<double>(new("Temperature",
            "Sampling temperature.\nHigher = more varied/creative speech. Lower = more consistent.",
            "0.8",
            Min: 0.1, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: TTSGroup, FeatureFlag: "tts_sampling", IsAdvanced: true));

        TopP = T2IParamTypes.Register<double>(new("Top P",
            "Nucleus sampling threshold.\n1.0 = no filtering. Lower values restrict to higher probability tokens.",
            "1.0",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -7, Group: TTSGroup, FeatureFlag: "tts_sampling", IsAdvanced: true));

        RepetitionPenalty = T2IParamTypes.Register<double>(new("Repetition Penalty",
            "Penalizes repeated tokens.\nHigher values reduce stuttering and repetitive speech patterns.",
            "1.2",
            Min: 1.0, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -6, Group: TTSGroup, FeatureFlag: "tts_sampling", IsAdvanced: true));

        TopK = T2IParamTypes.Register<int>(new("Top K",
            "Top-K token sampling.\nLimits sampling to the K most likely tokens. 0 = disabled.",
            "50",
            Min: 0, Max: 1000, Step: 10, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "tts_sampling", IsAdvanced: true));

        MinP = T2IParamTypes.Register<double>(new("Min P",
            "Minimum probability threshold.\nTokens below this probability are excluded from sampling.",
            "0.05",
            Min: 0.0, Max: 1.0, Step: 0.01, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "tts_sampling", IsAdvanced: true));

        #endregion

        #region Voice Reference Shared
        ReferenceAudio = T2IParamTypes.Register<AudioFile>(new("Reference Audio",
            "Reference audio clip for voice cloning.\nOptional; uses the default voice when not provided.",
            null,
            OrderPriority: -10, Group: VoiceRefGroup, FeatureFlag: "tts_voice_ref"));

        ReferenceText = T2IParamTypes.Register<string>(new("Reference Text",
            "Approximate transcript of what is spoken in Reference Audio, in plain text (no special formatting).\n"
            + "Optional, but several models, including AuK, use its length compared to the Prompt's to estimate how long the generated speech should be when no explicit duration is set.",
            "",
            ViewType: ParamViewType.PROMPT,
            OrderPriority: -9, Group: VoiceRefGroup, FeatureFlag: "tts_voice_ref"));

        #endregion

        #region TTS — Bark
        BarkVoice = T2IParamTypes.Register<string>(new("Bark Voice",
            "Voice preset for Bark TTS.\nSelect a speaker voice. 'Random' generates a random voice.",
            "v2/en_speaker_6",
            GetValues: _ => [
                "v2/en_speaker_6///English Speaker 6", "v2/en_speaker_0///English Speaker 0",
                "v2/en_speaker_1///English Speaker 1", "v2/en_speaker_2///English Speaker 2",
                "v2/en_speaker_3///English Speaker 3", "v2/en_speaker_4///English Speaker 4",
                "v2/en_speaker_5///English Speaker 5", "v2/en_speaker_7///English Speaker 7",
                "v2/en_speaker_8///English Speaker 8", "v2/en_speaker_9///English Speaker 9",
                "v2/zh_speaker_0///Chinese Speaker 0", "v2/zh_speaker_1///Chinese Speaker 1",
                "v2/de_speaker_0///German Speaker 0", "v2/fr_speaker_0///French Speaker 0",
                "v2/ja_speaker_0///Japanese Speaker 0", "v2/ko_speaker_0///Korean Speaker 0",
                "random///Random"
            ],
            OrderPriority: -9, Group: TTSGroup, FeatureFlag: "bark_tts_params"));

        TextTemp = T2IParamTypes.Register<double>(new("Text Temperature",
            "Controls randomness of text token generation.\nHigher = more varied speech patterns.",
            "0.7",
            Min: 0.0, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: TTSGroup, FeatureFlag: "bark_tts_params", IsAdvanced: true));

        WaveformTemp = T2IParamTypes.Register<double>(new("Waveform Temperature",
            "Controls randomness of audio waveform generation.\nHigher = more varied audio quality.",
            "0.7",
            Min: 0.0, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -7, Group: TTSGroup, FeatureFlag: "bark_tts_params", IsAdvanced: true));

        #endregion

        #region TTS — Chatterbox
        Exaggeration = T2IParamTypes.Register<double>(new("Exaggeration",
            "Voice expressiveness level.\nHigher values produce more animated, expressive speech.",
            "0.5",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "chatterbox_tts_params"));

        CFGWeight = T2IParamTypes.Register<double>(new("CFG Weight",
            "Classifier-free guidance weight.\nHigher = more controlled/stable. Lower = more variation.",
            "0.5",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "chatterbox_tts_params", IsAdvanced: true));

        #endregion

        #region TTS — Kokoro
        KokoroVoice = T2IParamTypes.Register<string>(new("Kokoro Voice",
            "Voice to synthesize with. The first letter is the language (a=American, b=British, j=Japanese, z=Mandarin, e=Spanish, f=French, h=Hindi, i=Italian, p=Portuguese); the second is f=female / m=male.\nAll 54 official voices from the model card are listed.",
            "af_heart",
            GetValues: _ => KokoroVoices,
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "kokoro_tts_params"));

        KokoroBlendVoice = T2IParamTypes.Register<string>(new("Kokoro Blend Voice",
            "Blend a second voice into the Kokoro Voice, as Kokoro's own pipeline mixes voices (the style vectors are averaged).\nThe language still follows the main Kokoro Voice.",
            "af_bella",
            GetValues: _ => KokoroVoices,
            OrderPriority: -4.8, Group: TTSGroup, FeatureFlag: "kokoro_tts_params", Toggleable: true, IsAdvanced: true));

        KokoroBlendWeight = T2IParamTypes.Register<double>(new("Kokoro Blend Weight",
            "How much of the Kokoro Blend Voice to mix in.\n0 = only the main voice, 0.5 = an even mix, 1 = only the blend voice.",
            "0.5",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4.7, Group: TTSGroup, FeatureFlag: "kokoro_tts_params", IsAdvanced: true));

        KokoroSpeed = T2IParamTypes.Register<double>(new("Kokoro Speed",
            "Speech speed multiplier.\n1.0 = normal, 0.5 = half, 2.0 = double.",
            "1.0",
            Min: 0.25, Max: 4.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "kokoro_tts_params"));

        #endregion

        #region TTS — Piper
        PiperVoice = T2IParamTypes.Register<string>(new("Piper Voice",
            "Piper voice. Each voice is a separate download, named language-speaker-quality.\nAll 37 English voices from the official VOICES.md are listed; higher quality is larger and slower.",
            "en_US-amy-medium",
            GetValues: _ => [.. PiperVoices.Select(v => $"{v.Id}///{v.Label}")],
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "piper_tts_params"));

        PiperSpeed = T2IParamTypes.Register<double>(new("Piper Speed",
            "Speech speed multiplier.\n1.0 = normal, 0.5 = half, 2.0 = double.",
            "1.0",
            Min: 0.25, Max: 4.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "piper_tts_params"));

        #endregion

        #region TTS — Orpheus
        OrpheusVoice = T2IParamTypes.Register<string>(new("Orpheus Voice",
            "Voice preset for Orpheus TTS.\nSupports emotion tags: <laugh>, <chuckle>, <sigh>, <cough>, <sniffle>, <groan>, <yawn>, <gasp>",
            "tara",
            GetValues: _ => [
                "tara///Tara (Female)", "leah///Leah (Female)", "jess///Jess (Female)",
                "leo///Leo (Male)", "dan///Dan (Male)", "mia///Mia (Female)",
                "zac///Zac (Male)", "zoe///Zoe (Female)"
            ],
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "orpheus_tts_params"));

        #endregion

        #region TTS — Hurston-1
        HurstonDescription = T2IParamTypes.Register<string>(new("Hurston Voice Description",
            "Voice description for Hurston-1: Gender, age, accent, style, pace.\n"
            + "Example: Female, adult, Nigerian English accent, clear conversational voice, natural pacing.\n"
            + "Accents: American, Southern American, Nigerian, Nigerian (Yoruba), Nigerian (Igbo), West African, East African, East African (Swahili), Southern African.",
            "Female, adult, American accent, clear conversational voice, natural pacing",
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "hurston_tts_params"));

        #endregion

        #region TTS — CSM
        Speaker = T2IParamTypes.Register<string>(new("Speaker",
            "Speaker ID for multi-speaker conversation.\n0 = primary speaker.",
            "0",
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "csm_tts_params"));

        #endregion

        #region TTS — VibeVoice
        DiffusionSteps = T2IParamTypes.Register<int>(new("Diffusion Steps",
            "Number of DDPM denoising steps.\nMore steps = higher quality but slower. 10 is recommended.",
            "10",
            Min: 5, Max: 100, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "vibevoice_tts_params", IsAdvanced: true));

        VibeVoiceCFG = T2IParamTypes.Register<double>(new("VibeVoice CFG",
            "Classifier-free guidance scale for speech diffusion.\n1.3 is recommended for standard models, 1.5 for streaming.",
            "1.3",
            Min: 0.0, Max: 5.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "vibevoice_tts_params"));

        #endregion

        #region TTS — Dia
        CFGFilterTopK = T2IParamTypes.Register<int>(new("CFG Filter Top K",
            "Top-K filtering for classifier-free guidance (Dia\'s cfg_filter_top_k).\nUpstream default is 45.",
            "45",
            Min: 0, Max: 500, Step: 5, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "dia_tts_params", IsAdvanced: true));

        DiaCFGScale = T2IParamTypes.Register<double>(new("Dia CFG Scale",
            "Classifier-free guidance strength for Dia.\nHigher = closer to the prompt, lower = more natural variation.",
            "3.0",
            Min: 1.0, Max: 10.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -6, Group: TTSGroup, FeatureFlag: "dia_tts_params"));

        #endregion

        #region TTS — F5-TTS
        NFEStep = T2IParamTypes.Register<int>(new("NFE Steps",
            "Number of function evaluation steps for flow matching.\nMore steps = higher quality but slower.",
            "32",
            Min: 1, Max: 100, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "f5_tts_params", IsAdvanced: true));

        F5Speed = T2IParamTypes.Register<double>(new("Speed",
            "Speech speed multiplier.\n1.0 = normal, 0.5 = half speed, 2.0 = double speed.",
            "1.0",
            Min: 0.25, Max: 4.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "f5_tts_params"));

        F5CFG = T2IParamTypes.Register<double>(new("F5 CFG",
            "Classifier-free guidance for flow matching.\n2.0 is recommended. Higher = stronger prompt adherence.",
            "2.0",
            Min: 0.0, Max: 10.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -3, Group: TTSGroup, FeatureFlag: "f5_tts_params", IsAdvanced: true));

        F5SwaySampling = T2IParamTypes.Register<double>(new("F5 Sway Sampling",
            "Sway-sampling coefficient.\nNegative values bias sampling toward earlier flow steps; -1.0 is the upstream default.",
            "-1.0",
            Min: -1.0, Max: 1.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -2, Group: TTSGroup, FeatureFlag: "f5_tts_params", IsAdvanced: true));

        #endregion

        #region TTS — ZipVoice
        ZipVoiceSteps = T2IParamTypes.Register<int>(new("ZipVoice Steps",
            "Flow-matching sampling steps.\nUpstream default is 8; the distill model can go as low as 4.",
            "8",
            Min: 1, Max: 100, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "zipvoice_tts_params", IsAdvanced: true));

        ZipVoiceSpeed = T2IParamTypes.Register<double>(new("ZipVoice Speed",
            "Speech speed multiplier.\n1.0 = normal, 0.5 = half speed, 2.0 = double speed.",
            "1.0",
            Min: 0.25, Max: 4.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "zipvoice_tts_params"));

        ZipVoiceCFG = T2IParamTypes.Register<double>(new("ZipVoice CFG",
            "Classifier-free guidance for flow matching.\n1.0 is the base checkpoint's default. Higher = stronger prompt adherence.",
            "1.0",
            Min: 0.0, Max: 10.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -3, Group: TTSGroup, FeatureFlag: "zipvoice_tts_params", IsAdvanced: true));

        #endregion

        #region TTS — IndexTTS-2
        IndexTts2EmotionText = T2IParamTypes.Register<string>(new("IndexTTS-2 Emotion",
            "Describe the emotion you want in words and IndexTTS-2 speaks the Prompt that way, in the Reference Audio's voice. Example: \"I am absolutely furious about this!\".\n"
            + "Empty keeps the emotion of the Reference Audio itself.\n"
            + "A small classifier reads this text on first use, which downloads about 1.2 GB once and takes a moment to load.",
            "",
            ViewType: ParamViewType.PROMPT,
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "indextts2_tts_params"));

        IndexTts2EmotionAlpha = T2IParamTypes.Register<double>(new("IndexTTS-2 Emotion Strength",
            "How strongly the Emotion text applies, from 0 (none) to 1 (full). Ignored when Emotion is empty.",
            "1.0",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -3, Group: TTSGroup, FeatureFlag: "indextts2_tts_params", IsAdvanced: true));

        #endregion

        #region TTS — AuK
        AukSteps = T2IParamTypes.Register<int>(new("AuK Steps",
            "Sampling steps.\nThe AuK base model defaults to 32. The Flash variant is fixed at 4 steps and ignores this.",
            "32",
            Min: 1, Max: 100, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "auk_tts_params", IsAdvanced: true));

        AukCFG = T2IParamTypes.Register<double>(new("AuK CFG",
            "Classifier-free guidance scale.\nThe AuK base model defaults to 2.0. The Flash variant has no CFG and ignores this.",
            "2.0",
            Min: 0.0, Max: 10.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "auk_tts_params", IsAdvanced: true));

        AukDuration = T2IParamTypes.Register<double>(new("AuK Duration",
            "Target length of the generated speech in seconds.\n"
            + "0 = automatic, which needs Reference Audio: it matches the reference clip's own length, or scales from it by the ratio of Prompt length to Reference Text length when both of those are filled in.\n"
            + "With no Reference Audio (voice design from AuK Instruction alone), this must be a positive number.",
            "0",
            Min: 0.0, Max: 60.0, Step: 0.5, ViewType: ParamViewType.SLIDER,
            OrderPriority: -3, Group: TTSGroup, FeatureFlag: "auk_tts_params"));

        AukInstruction = T2IParamTypes.Register<string>(new("AuK Instruction",
            "What AuK does with this and the Prompt depends on Reference Audio.\n"
            + "No Reference Audio: this is the voice description, Prompt is the line to speak. Example: \"A calm young woman speaking softly\".\n"
            + "Reference Audio, this left empty: Prompt is cloned verbatim in the reference voice.\n"
            + "Reference Audio, this filled in: it replaces Prompt entirely and must be a full command, not just a description. Examples: \"Change the emotion to happy.\", \"Raise the pitch by 2 semitones.\", \"Adjust the speech speed to 1.5x.\", \"Replace 'old text' with 'new text'.\", \"Convert this speech into a soft whisper while preserving the speaker and content.\", \"Remove the background noise, preserve everything else, and output audio of the same length.\"",
            "",
            ViewType: ParamViewType.PROMPT,
            OrderPriority: -2, Group: TTSGroup, FeatureFlag: "auk_tts_params"));

        #endregion

        #region TTS — Zonos
        ZonosLanguage = T2IParamTypes.Register<string>(new("Zonos Language",
            "Language for Zonos TTS synthesis.",
            "en-us",
            GetValues: _ => [
                "en-us///English (US)", "en-gb///English (UK)",
                "es///Spanish", "fr///French", "de///German",
                "it///Italian", "pt///Portuguese", "ja///Japanese",
                "zh///Chinese", "ko///Korean"
            ],
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "zonos_tts_params"));

        ZonosEmotion = T2IParamTypes.Register<string>(new("Emotion",
            "Emotion preset. Zonos conditions on an 8-way vector (Happiness, Sadness, Disgust, Fear, Surprise, Anger, Other, Neutral);\neach preset weights that vector, which is then renormalized to sum 1.",
            "neutral",
            GetValues: _ => [
                "neutral///Neutral", "happy///Happy", "sad///Sad",
                "angry///Angry", "fearful///Fearful", "surprised///Surprised",
                "disgusted///Disgusted"
            ],
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "zonos_tts_params"));

        SpeakingRate = T2IParamTypes.Register<double>(new("Speaking Rate",
            "Speaking rate in phonemes per second.\nReference range is 0-40: 15 is the default, 30 is very fast, 10 is slow.",
            "15.0",
            Min: 0.0, Max: 40.0, Step: 0.5, ViewType: ParamViewType.SLIDER,
            OrderPriority: -3, Group: TTSGroup, FeatureFlag: "zonos_tts_params"));

        ZonosPitchStd = T2IParamTypes.Register<double>(new("Pitch Variation",
            "Pitch standard deviation.\nReference guidance: 20-45 for normal speech, 60-150 for expressive delivery.",
            "20.0",
            Min: 0.0, Max: 400.0, Step: 5.0, ViewType: ParamViewType.SLIDER,
            OrderPriority: -2, Group: TTSGroup, FeatureFlag: "zonos_tts_params", IsAdvanced: true));

        #endregion

        #region TTS — Fish Speech
        FishSpeechMaxTokens = T2IParamTypes.Register<int>(new("FishSpeech Max Tokens",
            "Cap on generated tokens.\nUpstream default is 0, which means generate until the stop token.",
            "0",
            Min: 0, Max: 4096, Step: 64, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "fishspeech_tts_params", IsAdvanced: true));

        FishSpeechChunkLength = T2IParamTypes.Register<int>(new("FishSpeech Chunk Length",
            "Text chunk size for long-form synthesis (upstream default 300).\nNOTE: the in-process engine does not chunk text yet, so this currently has no effect.",
            "300",
            Min: 100, Max: 1000, Step: 10, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "fishspeech_tts_params", IsAdvanced: true));

        FishSpeechNormalize = T2IParamTypes.Register<string>(new("FishSpeech Normalize",
            "Normalize text before synthesis.\nImproves handling of numbers, abbreviations, and special characters.",
            "true",
            GetValues: _ => ["true///Yes (Recommended)", "false///No"],
            OrderPriority: -3, Group: TTSGroup, FeatureFlag: "fishspeech_tts_params", IsAdvanced: true));

        #endregion

        #region TTS — Fish Audio Drama 3
        Drama3MaxFrames = T2IParamTypes.Register<int>(new("Drama 3 Max Frames",
            "Most audio frames (about 21.5 per second) each text chunk may generate.\n"
            + "0 keeps the model's own cap (600 per chunk). Long text is split into chunks of about 300 bytes, so this caps each chunk, not the whole take.",
            "0",
            Min: 0, Max: 2048, Step: 16, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "fishaudio_drama3_tts_params", IsAdvanced: true));

        Drama3History = T2IParamTypes.Register<string>(new("Drama 3 History",
            "Earlier turns to revise: paste the 'speech_turns' metadata of a take here, then change the [cue] in the prompt and generate again.\n"
            + "Each turn is {\"text\": ..., \"codes\": [[...], ...]}. Leave empty for a fresh take.",
            "",
            IgnoreIf: "",
            ViewType: ParamViewType.BIG,
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "fishaudio_drama3_tts_params", IsAdvanced: true));

        #endregion

        #region TTS — Qwen3-TTS
        Qwen3Language = T2IParamTypes.Register<string>(new("Qwen3 Language",
            "Language for Qwen3-TTS synthesis.\n'Auto' lets the model detect automatically.",
            "Auto",
            GetValues: _ => [
                "Auto///Auto-detect",
                "Chinese///Chinese", "English///English",
                "Japanese///Japanese", "Korean///Korean",
                "German///German", "French///French",
                "Russian///Russian", "Portuguese///Portuguese",
                "Spanish///Spanish", "Italian///Italian"
            ],
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "qwen3tts_tts_params"));

        Qwen3Speaker = T2IParamTypes.Register<string>(new("Qwen3 Speaker",
            "Built-in CustomVoice speaker.\nFour are confirmed against the checkpoint (Ryan, Serena, Ono_Anna, Sohee); the others fall back to the default voice until their ids are verified.",
            "Ryan",
            GetValues: _ => [
                "Ryan///Ryan (English Male)",
                "Aiden///Aiden (English Male)",
                "Vivian///Vivian (Chinese Female)",
                "Serena///Serena (Chinese Female)",
                "Uncle_Fu///Uncle Fu (Chinese Male)",
                "Dylan///Dylan (Chinese Male, Beijing)",
                "Eric///Eric (Chinese Male, Sichuan)",
                "Ono_Anna///Ono Anna (Japanese Female)",
                "Sohee///Sohee (Korean Female)"
            ],
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "qwen3tts_speaker_params"));

        Qwen3Instruct = T2IParamTypes.Register<string>(new("Qwen3 Instruct",
            "Natural language instruction for voice control.\nCustomVoice: describe emotion/style (e.g. 'Speak with excitement').\nVoiceDesign: describe the voice (e.g. 'A deep male voice with a British accent').\nIgnored for Base models.",
            "",
            OrderPriority: -3, Group: TTSGroup, FeatureFlag: "qwen3tts_instruct_params"));

        Qwen3XVectorOnly = T2IParamTypes.Register<string>(new("Qwen3 X-Vector Only",
            "Condition on the speaker vector alone instead of the full reference encoding.\nFaster, with less prosody transfer. Clone (Base) models only.",
            "false",
            GetValues: _ => ["false///No", "true///Yes"],
            OrderPriority: -2, Group: TTSGroup, FeatureFlag: "qwen3tts_tts_params", IsAdvanced: true));

        #endregion

        #region TTS — MeloTTS
        MeloSpeaker = T2IParamTypes.Register<string>(new("MeloTTS Speaker",
            "Speaker/accent within the selected MeloTTS checkpoint.\nEnglish ships EN-US, EN-BR, EN-AU, EN-Default and EN-India; other languages have a single speaker.",
            "EN-US",
            GetValues: _ => ["EN-US///English (US)", "EN-BR///English (British)", "EN-AU///English (Australian)",
                "EN-Default///English (Default)", "EN_INDIA///English (Indian)"],
            OrderPriority: -10, Group: TTSGroup, FeatureFlag: "melotts_tts_params"));

        MeloSpeed = T2IParamTypes.Register<double>(new("MeloTTS Speed",
            "Speech speed multiplier.",
            "1.0",
            Min: 0.5, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -9, Group: TTSGroup, FeatureFlag: "melotts_tts_params"));

        #endregion

        #region TTS — StyleTTS 2
        StyleTTS2DiffusionSteps = T2IParamTypes.Register<int>(new("StyleTTS2 Diffusion Steps",
            "Style-diffusion sampler steps.\nUpstream inference uses 5; more steps trade speed for style stability.",
            "5",
            Min: 1, Max: 100, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -10, Group: TTSGroup, FeatureFlag: "styletts2_tts_params", IsAdvanced: true));

        StyleTTS2EmbeddingScale = T2IParamTypes.Register<double>(new("StyleTTS2 Embedding Scale",
            "Classifier-free-style guidance on the text embedding.\nHigher = more emotive delivery. This is NOT the alpha/beta reference blend.",
            "1.0",
            Min: 0.5, Max: 5.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -9, Group: TTSGroup, FeatureFlag: "styletts2_tts_params", IsAdvanced: true));

        StyleTTS2Alpha = T2IParamTypes.Register<double>(new("StyleTTS2 Alpha (Timbre)",
            "Timbre balance between the reference clip and the sampled style.\nUpstream: 0 matches the reference deterministically, 1 is maximum diversity and least similarity. Default 0.3.",
            "0.3",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: VoiceRefGroup, FeatureFlag: "styletts2_clone_params"));

        StyleTTS2Beta = T2IParamTypes.Register<double>(new("StyleTTS2 Beta (Prosody)",
            "Prosody balance between the reference clip and the sampled style.\nUpstream: 0 matches the reference deterministically, 1 is maximum diversity. Default 0.7.",
            "0.7",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -7, Group: VoiceRefGroup, FeatureFlag: "styletts2_clone_params"));

        #endregion

        #region TTS — Spark-TTS
        SparkGender = T2IParamTypes.Register<string>(new("Spark Voice Gender",
            "Voice gender for Spark-TTS voice CREATION.\nIgnored when a reference clip is supplied (that switches it to cloning).",
            "female",
            GetValues: _ => ["female///Female", "male///Male"],
            OrderPriority: -10, Group: TTSGroup, FeatureFlag: "sparktts_create_params"));

        SparkPitch = T2IParamTypes.Register<string>(new("Spark Pitch",
            "Pitch level for Spark-TTS voice creation.",
            "moderate",
            GetValues: _ => ["very_low///Very Low", "low///Low", "moderate///Moderate", "high///High", "very_high///Very High"],
            OrderPriority: -9, Group: TTSGroup, FeatureFlag: "sparktts_create_params"));

        SparkSpeed = T2IParamTypes.Register<string>(new("Spark Speed",
            "Speed level for Spark-TTS voice creation.",
            "moderate",
            GetValues: _ => ["very_low///Very Slow", "low///Slow", "moderate///Moderate", "high///Fast", "very_high///Very Fast"],
            OrderPriority: -8, Group: TTSGroup, FeatureFlag: "sparktts_create_params"));

        #endregion

        #region TTS — CosyVoice
        CosyVoiceVoice = T2IParamTypes.Register<string>(new("CosyVoice Voice",
            "Preset speaker. NOTE: these presets belong to the CosyVoice-300M-SFT checkpoint.\nThe shipped CosyVoice2-0.5B has no built-in presets and works zero-shot. Supply a Reference Audio clip and its transcript instead; this selection is ignored.",
            "中文女",
            GetValues: _ => [
                "中文女///Chinese Female", "中文男///Chinese Male",
                "英文女///English Female", "英文男///English Male",
                "日语男///Japanese Male", "粤语女///Cantonese Female",
                "韩语女///Korean Female"
            ],
            // Hidden: nothing AudioLab ships reads it, and showing it invited users to skip the reference clip
            // CosyVoice 2 requires. Still registered so saved workflows that set it keep loading.
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "cosyvoice_tts_params", VisibleNormally: false));

        #endregion

        #region TTS — Pocket TTS
        PocketTTSVoice = T2IParamTypes.Register<string>(new("Pocket TTS Voice",
            "Built-in voice embedding. All 27 voices published in the model repo are listed.",
            "alba",
            GetValues: _ => [
                "alba///Alba",
                "anna///Anna",
                "azelma///Azelma",
                "bill_boerst///Bill Boerst",
                "caro_davy///Caro Davy",
                "charles///Charles",
                "cosette///Cosette",
                "daan///Daan",
                "eponine///Eponine",
                "estelle///Estelle",
                "eve///Eve",
                "fantine///Fantine",
                "george///George",
                "giovanni///Giovanni",
                "jane///Jane",
                "javert///Javert",
                "jean///Jean",
                "juergen///Juergen",
                "lola///Lola",
                "marius///Marius",
                "mary///Mary",
                "michael///Michael",
                "paul///Paul",
                "peter_yearsley///Peter Yearsley",
                "rafael///Rafael",
                "stuart_bell///Stuart Bell",
                "vera///Vera"
            ],
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "pockettts_tts_params"));

        #endregion

        #region TTS — Kyutai TTS
        KyutaiTTSVoice = T2IParamTypes.Register<string>(new("Kyutai TTS Voice",
            "Voice file path within the kyutai/tts-voices repo.\nFolders: expresso/ (emotive), ears/ (per-speaker emotion), vctk/ (speaker ids), voice-donations/ (named).\nExamples: expresso/ex03-ex01_happy_001_channel1_334s.wav, vctk/p225_023.wav, voice-donations/James.wav",
            "expresso/ex03-ex01_happy_001_channel1_334s.wav",
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "kyutaitts_tts_params"));

        #endregion

        #region Speech-to-Speech - Haru
        ConversationAudio = T2IParamTypes.Register<AudioFile>(new("Conversation Audio",
            "The recording the model answers: you speaking to it. Any common format; it is mixed to mono.",
            null,
            OrderPriority: -10, Group: ConversationGroup, FeatureFlag: "audiolab_s2s"));

        HaruReferenceVoice = T2IParamTypes.Register<AudioFile>(new("Haru Reference Voice",
            "The voice the model speaks with: one speaker, 3 seconds to 3 minutes of clean speech, a voice you have consent to use. Empty uses the model's own voice.",
            null,
            OrderPriority: -9.5, Group: ConversationGroup, FeatureFlag: "audiolab_s2s"));

        HaruGuidance = T2IParamTypes.Register<double>(new("Haru Guidance",
            "Audio guidance weight (1 to 2). Higher follows the voice reference more closely.",
            "1.5",
            Min: 1.0, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -9, Group: ConversationGroup, FeatureFlag: "haru_s2s_params", IsAdvanced: true));

        HaruTemperature = T2IParamTypes.Register<double>(new("Haru Temperature",
            "Sampling temperature of the words the model speaks. 0 always takes the most likely word.",
            "0.7",
            Min: 0.0, Max: 1.5, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: ConversationGroup, FeatureFlag: "haru_s2s_params", IsAdvanced: true));

        HaruTopK = T2IParamTypes.Register<int>(new("Haru Top K",
            "Limits the words the model samples from to the K most likely.",
            "25",
            Min: 1, Max: 200, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -7, Group: ConversationGroup, FeatureFlag: "haru_s2s_params", IsAdvanced: true));

        HaruTopP = T2IParamTypes.Register<double>(new("Haru Top P",
            "Nucleus sampling threshold of the words the model speaks. 1.0 means no filtering.",
            "1.0",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -6, Group: ConversationGroup, FeatureFlag: "haru_s2s_params", IsAdvanced: true));

        HaruNoRepeat = T2IParamTypes.Register<bool>(new("Haru Avoid Repeating",
            "Penalize repeating a phrase the model has already said. Recommended: without it a base model tends to loop.",
            "true",
            OrderPriority: -5, Group: ConversationGroup, FeatureFlag: "haru_s2s_params", IsAdvanced: true));

        HaruAnswerSooner = T2IParamTypes.Register<double>(new("Haru Answer Sooner",
            "Added to the logit that makes the model start speaking. Above 0 it answers sooner (and may talk over you); below 0 it waits longer.",
            "0",
            Min: -4.0, Max: 4.0, Step: 0.25, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: ConversationGroup, FeatureFlag: "haru_s2s_params", IsAdvanced: true));

        HaruSpeakFirst = T2IParamTypes.Register<bool>(new("Haru Speak First",
            "The model opens the conversation instead of waiting for you.",
            "false",
            OrderPriority: -3, Group: ConversationGroup, FeatureFlag: "haru_s2s_params", IsAdvanced: true));

        HaruTailSeconds = T2IParamTypes.Register<int>(new("Haru Reply Time",
            "Seconds of silence added after your recording so the model can finish its answer. The reply is as long as the recording plus this.",
            "10",
            Min: 0, Max: 60, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -2, Group: ConversationGroup, FeatureFlag: "haru_s2s_params"));

        HaruIncludeMyAudio = T2IParamTypes.Register<bool>(new("Haru Include My Audio",
            "Return a stereo file: your recording on the left channel and the model on the right.",
            "false",
            OrderPriority: -1, Group: ConversationGroup, FeatureFlag: "haru_s2s_params", IsAdvanced: true));

        #endregion

        #region STT Shared
        AudioInput = T2IParamTypes.Register<AudioFile>(new("Audio Input",
            "Audio file to transcribe.\nSupports WAV, MP3, and other common formats.",
            null,
            OrderPriority: -10, Group: STTGroup, FeatureFlag: "audiolab_stt"));

        Language = T2IParamTypes.Register<string>(new("Language",
            "Language hint for transcription.\n'auto' lets the model auto-detect.",
            "en",
            GetValues: _ => [
                "auto///Auto-detect", "en///English",
                "es///Spanish", "fr///French", "de///German",
                "it///Italian", "pt///Portuguese", "ja///Japanese",
                "zh///Chinese", "ko///Korean", "ru///Russian",
                "ar///Arabic", "nl///Dutch", "pl///Polish"
            ],
            OrderPriority: -9, Group: STTGroup, FeatureFlag: "audiolab_stt"));

        #endregion

        #region STT — Whisper
        WhisperTask = T2IParamTypes.Register<string>(new("Whisper Task",
            "Whisper task type.\nTranscribe = speech-to-text in original language.\nTranslate = speech-to-English translation.",
            "transcribe",
            GetValues: _ => ["transcribe///Transcribe", "translate///Translate to English"],
            OrderPriority: -8, Group: STTGroup, FeatureFlag: "whisper_stt_params"));

        WhisperBeamSize = T2IParamTypes.Register<int>(new("Whisper Beam Size",
            "Beam-search width.\n1 = greedy (fastest); 5 is the upstream default for best accuracy.",
            "5",
            Min: 1, Max: 10, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -7, Group: STTGroup, FeatureFlag: "whisper_stt_params", IsAdvanced: true));

        WhisperInitialPrompt = T2IParamTypes.Register<string>(new("Whisper Initial Prompt",
            "Optional text to bias vocabulary and spelling, useful for names, jargon and acronyms.",
            "",
            OrderPriority: -6, Group: STTGroup, FeatureFlag: "whisper_stt_params", IsAdvanced: true));

        #endregion

        #region STT — AssemblyAI
        AssemblySpeakerLabels = T2IParamTypes.Register<string>(new("Speaker Labels",
            "Label each utterance with a speaker id (diarization).",
            "false",
            GetValues: _ => ["false///No", "true///Yes"],
            OrderPriority: -8, Group: STTGroup, FeatureFlag: "assemblyai_stt_params"));

        AssemblySentiment = T2IParamTypes.Register<string>(new("Sentiment Analysis",
            "Return per-utterance sentiment alongside the transcript.",
            "false",
            GetValues: _ => ["false///No", "true///Yes"],
            OrderPriority: -7, Group: STTGroup, FeatureFlag: "assemblyai_stt_params"));

        #endregion

        #region TTS — ElevenLabs
        ElevenStability = T2IParamTypes.Register<double>(new("ElevenLabs Stability",
            "Lower = more expressive and variable, higher = more consistent and monotone.",
            "0.5",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -10, Group: TTSGroup, FeatureFlag: "elevenlabs_tts_params"));

        ElevenSimilarity = T2IParamTypes.Register<double>(new("ElevenLabs Similarity Boost",
            "How closely to match the original voice.\nVery high values can reproduce artifacts present in the source recording.",
            "0.75",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -9, Group: TTSGroup, FeatureFlag: "elevenlabs_tts_params"));

        ElevenStyle = T2IParamTypes.Register<double>(new("ElevenLabs Style",
            "Style exaggeration. 0 disables it and is fastest.",
            "0.0",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: TTSGroup, FeatureFlag: "elevenlabs_tts_params"));

        ElevenSpeakerBoost = T2IParamTypes.Register<string>(new("ElevenLabs Speaker Boost",
            "Boost similarity to the original speaker, at some latency cost.",
            "true",
            GetValues: _ => ["false///No", "true///Yes"],
            OrderPriority: -7, Group: TTSGroup, FeatureFlag: "elevenlabs_tts_params"));

        #endregion

        #region TTS — Azure
        AzureStyle = T2IParamTypes.Register<string>(new("Azure Speaking Style",
            "mstts express-as style. Availability depends on the chosen neural voice.",
            "",
            GetValues: _ => ["///Default", "cheerful///Cheerful", "sad///Sad", "angry///Angry", "excited///Excited",
                "friendly///Friendly", "hopeful///Hopeful", "shouting///Shouting", "whispering///Whispering",
                "terrified///Terrified", "unfriendly///Unfriendly", "newscast///Newscast", "customerservice///Customer Service"],
            OrderPriority: -10, Group: TTSGroup, FeatureFlag: "azure_tts_params"));

        AzureStyleDegree = T2IParamTypes.Register<double>(new("Azure Style Degree",
            "Intensity of the selected speaking style. 1.0 is normal.",
            "1.0",
            Min: 0.01, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -9, Group: TTSGroup, FeatureFlag: "azure_tts_params"));

        #endregion

        #region STT — Cloud model selection
        AzureProfanity = T2IParamTypes.Register<string>(new("Azure Profanity Handling",
            "How Azure handles profanity in the transcript.\nAPI default is masked (asterisks); removed strips it; raw leaves it in.",
            "masked",
            GetValues: _ => ["masked///Masked", "removed///Removed", "raw///Raw"],
            OrderPriority: -10, Group: STTGroup, FeatureFlag: "azure_stt_params"));

        DeepgramSTTModel = T2IParamTypes.Register<string>(new("Deepgram Model",
            "Deepgram speech-to-text model. Nova-3 is the current general-purpose recommendation.",
            "nova-3",
            GetValues: _ => ["nova-3///Nova-3 (recommended)", "nova-3-medical///Nova-3 Medical",
                "nova-2///Nova-2", "flux-general-en///Flux General (EN)", "flux-general-multi///Flux General (multi)",
                "whisper-large///Whisper Cloud (large)"],
            OrderPriority: -10, Group: STTGroup, FeatureFlag: "deepgram_stt_params"));

        GoogleSTTModel = T2IParamTypes.Register<string>(new("Google STT Model",
            "Google Speech-to-Text v1 model.\nChirp 2/3 are Speech-to-Text v2 only and are not reachable from this v1 endpoint.",
            "latest_long",
            GetValues: _ => ["latest_long///Latest Long", "latest_short///Latest Short", "telephony///Telephony",
                "telephony_short///Telephony Short", "medical_dictation///Medical Dictation",
                "medical_conversation///Medical Conversation", "command_and_search///Command & Search",
                "video///Video", "phone_call///Phone Call", "default///Default"],
            OrderPriority: -10, Group: STTGroup, FeatureFlag: "google_stt_params"));

        OpenAISTTPrompt = T2IParamTypes.Register<string>(new("Transcription Prompt",
            "Optional text biasing the transcript's vocabulary and spelling: names, jargon, acronyms.",
            "",
            OrderPriority: -10, Group: STTGroup, FeatureFlag: "openai_stt_params"));

        #endregion

        #region TTS — Cloud voice/style extras
        OpenAIVoice = T2IParamTypes.Register<string>(new("OpenAI Voice",
            "Voice for OpenAI text-to-speech. All 13 documented voices are listed.\ntts-1 and tts-1-hd support only 9 of them; ballad, marin and cedar are gpt-4o-mini-tts only.",
            "alloy",
            GetValues: _ => [
                "alloy///Alloy",
                "ash///Ash",
                "ballad///Ballad (gpt-4o-mini-tts only)",
                "coral///Coral",
                "echo///Echo",
                "fable///Fable",
                "nova///Nova",
                "onyx///Onyx",
                "sage///Sage",
                "shimmer///Shimmer",
                "verse///Verse",
                "marin///Marin (gpt-4o-mini-tts only)",
                "cedar///Cedar (gpt-4o-mini-tts only)"
            ],
            OrderPriority: -10, Group: TTSGroup, FeatureFlag: "openai_tts_params"));

        OpenAIInstructions = T2IParamTypes.Register<string>(new("OpenAI Instructions",
            "Free-form delivery direction, e.g. 'Speak slowly and sound apologetic'.\nSupported by gpt-4o-mini-tts only.",
            "",
            OrderPriority: -9, Group: TTSGroup, FeatureFlag: "openai_tts_instructions_params"));

        OpenAISpeed = T2IParamTypes.Register<double>(new("OpenAI Speed",
            "Speech speed multiplier.",
            "1.0",
            Min: 0.25, Max: 4.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: TTSGroup, FeatureFlag: "openai_tts_params"));

        GoogleVoiceName = T2IParamTypes.Register<string>(new("Google Voice Name",
            "Google Cloud voice name. Must match the selected language.",
            "en-US-Neural2-F",
            OrderPriority: -10, Group: TTSGroup, FeatureFlag: "google_tts_params"));

        GoogleSpeakingRate = T2IParamTypes.Register<double>(new("Google Speaking Rate",
            "Speaking rate. 1.0 is the voice's natural speed.\nThe API accepts 0.25 to 2.0.",
            "1.0",
            Min: 0.25, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -9, Group: TTSGroup, FeatureFlag: "google_tts_params"));

        GooglePitch = T2IParamTypes.Register<double>(new("Google Pitch",
            "Pitch offset in semitones.",
            "0.0",
            Min: -20.0, Max: 20.0, Step: 0.5, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: TTSGroup, FeatureFlag: "google_tts_params"));

        DeepgramVoice = T2IParamTypes.Register<string>(new("Deepgram Voice",
            "Deepgram Aura voice model.\nAura-2 is the newer generation; the Aura-1 voices remain available.",
            "aura-2-thalia-en",
            GetValues: _ => [
                "aura-2-thalia-en///Thalia (Aura-2)",
                "aura-2-andromeda-en///Andromeda (Aura-2)",
                "aura-2-helena-en///Helena (Aura-2)",
                "aura-2-apollo-en///Apollo (Aura-2)",
                "aura-2-arcas-en///Arcas (Aura-2)",
                "aura-2-asteria-en///Asteria (Aura-2)",
                "aura-2-athena-en///Athena (Aura-2)",
                "aura-2-atlas-en///Atlas (Aura-2)",
                "aura-2-aurora-en///Aurora (Aura-2)",
                "aura-2-cora-en///Cora (Aura-2)",
                "aura-2-draco-en///Draco (Aura-2)",
                "aura-2-electra-en///Electra (Aura-2)",
                "aura-2-hera-en///Hera (Aura-2)",
                "aura-2-hermes-en///Hermes (Aura-2)",
                "aura-2-iris-en///Iris (Aura-2)",
                "aura-2-juno-en///Juno (Aura-2)",
                "aura-2-jupiter-en///Jupiter (Aura-2)",
                "aura-2-luna-en///Luna (Aura-2)",
                "aura-2-mars-en///Mars (Aura-2)",
                "aura-2-minerva-en///Minerva (Aura-2)",
                "aura-2-neptune-en///Neptune (Aura-2)",
                "aura-2-orion-en///Orion (Aura-2)",
                "aura-2-orpheus-en///Orpheus (Aura-2)",
                "aura-2-phoebe-en///Phoebe (Aura-2)",
                "aura-2-saturn-en///Saturn (Aura-2)",
                "aura-2-selene-en///Selene (Aura-2)",
                "aura-2-theia-en///Theia (Aura-2)",
                "aura-2-vesta-en///Vesta (Aura-2)",
                "aura-2-zeus-en///Zeus (Aura-2)",
                "aura-asteria-en///Asteria (Aura-1)", "aura-luna-en///Luna (F)", "aura-stella-en///Stella (F)",
                "aura-athena-en///Athena (F)", "aura-hera-en///Hera (F)", "aura-orion-en///Orion (M)",
                "aura-arcas-en///Arcas (M)", "aura-perseus-en///Perseus (M)", "aura-angus-en///Angus (M)",
                "aura-orpheus-en///Orpheus (M)", "aura-helios-en///Helios (M)", "aura-zeus-en///Zeus (M)"],
            OrderPriority: -10, Group: TTSGroup, FeatureFlag: "deepgram_tts_params"));

        CartesiaVoice = T2IParamTypes.Register<string>(new("Cartesia Voice ID",
            "Cartesia voice id from your voice library.",
            "",
            OrderPriority: -10, Group: TTSGroup, FeatureFlag: "cartesia_tts_params"));

        CartesiaModel = T2IParamTypes.Register<string>(new("Cartesia Model",
            "Cartesia Sonic model id.\nsonic-3.5 is the current API default.",
            "sonic-3.5",
            GetValues: _ => ["sonic-3.5///Sonic 3.5 (default)", "sonic-3///Sonic 3",
                "sonic-preview///Sonic Preview", "sonic-latest///Sonic Latest"],
            OrderPriority: -9, Group: TTSGroup, FeatureFlag: "cartesia_tts_params"));

        CartesiaSpeed = T2IParamTypes.Register<double>(new("Cartesia Speed",
            "Speech speed via generation_config.\nThe API accepts 0.6x to 1.5x.",
            "1.0",
            Min: 0.6, Max: 1.5, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: TTSGroup, FeatureFlag: "cartesia_tts_params"));

        PlayHTVoice = T2IParamTypes.Register<string>(new("PlayHT Voice",
            "PlayHT voice id or manifest URL.",
            "",
            OrderPriority: -10, Group: TTSGroup, FeatureFlag: "playht_tts_params"));

        PlayHTQuality = T2IParamTypes.Register<string>(new("PlayHT Quality",
            "Output quality tier. Higher costs more and is slower.",
            "medium",
            GetValues: _ => ["draft///Draft", "low///Low", "medium///Medium", "high///High", "premium///Premium"],
            OrderPriority: -9, Group: TTSGroup, FeatureFlag: "playht_tts_params"));

        PlayHTEngine = T2IParamTypes.Register<string>(new("PlayHT Voice Engine",
            "Synthesis engine. The API default is PlayHT2.0; the Play3.0/PlayDialog engines are newer.",
            "PlayHT2.0",
            GetValues: _ => ["PlayDialog-turbo///PlayDialog Turbo", "PlayDialog///PlayDialog",
                "Play3.0-mini///Play 3.0 Mini", "PlayHT2.0-turbo///PlayHT 2.0 Turbo",
                "PlayHT2.0///PlayHT 2.0 (default)", "PlayHT1.0///PlayHT 1.0"],
            OrderPriority: -8, Group: TTSGroup, FeatureFlag: "playht_tts_params"));

        PlayHTSpeed = T2IParamTypes.Register<double>(new("PlayHT Speed",
            "Speech speed. The API accepts 0.1 to 5.0.",
            "1.0",
            Min: 0.1, Max: 5.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -7, Group: TTSGroup, FeatureFlag: "playht_tts_params"));

        DolbyPreset = T2IParamTypes.Register<string>(new("Dolby Enhance Preset",
            "Dolby.io Media Enhance content.type preset.\nNOTE: the public Media Enhance reference is currently unreachable, so this list could not be verified. An unsupported value will be rejected by the API.",
            "voice_over",
            GetValues: _ => [
                "voice_over///Voice Over", "conference///Conference", "interview///Interview",
                "lecture///Lecture", "meeting///Meeting", "mobile_phone///Mobile Phone",
                "music///Music", "podcast///Podcast", "studio///Studio"
            ],
            OrderPriority: -10, Group: AudioProcGroup, FeatureFlag: "dolby_audioproc_params"));

        ElevenSFXDuration = T2IParamTypes.Register<double>(new("SFX Duration",
            "Length of the generated sound effect, in seconds.\nThe API accepts 0.5-30; 0 lets it choose the optimal duration, which is the API default.",
            "0",
            Min: 0.0, Max: 30.0, Step: 0.5, ViewType: ParamViewType.SLIDER,
            OrderPriority: -10, Group: AudioGenGroup, FeatureFlag: "elevenlabs_sfx_params"));

        ElevenSFXInfluence = T2IParamTypes.Register<double>(new("SFX Prompt Influence",
            "How literally the result follows the prompt. Higher = more literal, less creative.",
            "0.3",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -9, Group: AudioGenGroup, FeatureFlag: "elevenlabs_sfx_params"));

        ElevenRemoveNoise = T2IParamTypes.Register<string>(new("Remove Background Noise",
            "Run the audio-isolation model on the input before converting.\nDocumented for Voice Changer only.",
            "false",
            GetValues: _ => ["false///No", "true///Yes"],
            OrderPriority: -10, Group: CloneGroup, FeatureFlag: "elevenlabs_vc_params"));

        #endregion

        #region TTS — Amazon Polly
        PollyEngine = T2IParamTypes.Register<string>(new("Polly Engine",
            "Polly synthesis engine. Neural sounds better; standard covers more voices.",
            "neural",
            GetValues: _ => ["neural///Neural", "standard///Standard", "long-form///Long Form", "generative///Generative"],
            OrderPriority: -10, Group: TTSGroup, FeatureFlag: "polly_tts_params"));

        PollyVoice = T2IParamTypes.Register<string>(new("Polly Voice",
            "Polly voice id. Each voice supports only some engines. The label lists which, so pair them correctly.",
            "Joanna",
            GetValues: _ => [
                "Joanna///Joanna (en-US F, neural/standard/generative)",
                "Matthew///Matthew (en-US M, neural/generative)",
                "Ruth///Ruth (en-US F, neural/long-form/generative)",
                "Stephen///Stephen (en-US M, neural/generative)",
                "Danielle///Danielle (en-US F, neural/long-form/generative)",
                "Gregory///Gregory (en-US M, neural/long-form)",
                "Patrick///Patrick (en-US M, long-form)",
                "Tiffany///Tiffany (en-US F, generative)",
                "Salli///Salli (en-US F, neural/standard/generative)",
                "Kimberly///Kimberly (en-US F, neural/standard)",
                "Kendra///Kendra (en-US F, neural/standard)",
                "Ivy///Ivy (en-US F child, neural/standard)",
                "Joey///Joey (en-US M, neural/standard)",
                "Justin///Justin (en-US M child, neural)",
                "Kevin///Kevin (en-US M child, neural/standard)",
                "Amy///Amy (en-GB F, neural/standard/generative)",
                "Emma///Emma (en-GB F, neural/standard)",
                "Brian///Brian (en-GB M, neural/standard/generative)",
                "Arthur///Arthur (en-GB M, neural)",
                "Olivia///Olivia (en-AU F, neural/generative)",
                "Nicole///Nicole (en-AU F, standard)",
                "Russell///Russell (en-AU M, standard)",
                "Aria///Aria (en-NZ F, neural/generative)",
                "Ayanda///Ayanda (en-ZA F, neural/generative)",
                "Niamh///Niamh (en-IE F, neural/generative)",
                "Kajal///Kajal (en-IN F, neural/generative)",
                "Raveena///Raveena (en-IN F, standard)"
            ],
            OrderPriority: -9, Group: TTSGroup, FeatureFlag: "polly_tts_params"));

        #endregion

        #region Music Shared
        Duration = T2IParamTypes.Register<double>(new("Max Duration",
            "Maximum duration of generated audio in seconds.\nThe actual output may be shorter depending on lyrics/content.\nLonger durations need more time and VRAM.\n"
            + "This is a ceiling, not a target: a model that finishes early returns the shorter take, and one that\n"
            + "would run past it is cut off there, so set it above what the lyrics need rather than at the length you want.",
            "30",
            // This param now only serves the families core does NOT classify — ACE-Step, MiniMax-Music-3 and
            // YuE2 take core's Text2Audio Duration instead. The longest-form model left on it is YuE v1 or
            // HeartMuLa at 300s; the rest clamp lower internally (Stable Audio Open Small 11.89s). The ceiling
            // stays at 900 so a workflow saved when YuE2 used this param still loads its value unchanged.
            Min: 1, Max: 900, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -10, Group: AudioGenGroup, FeatureFlag: "audiolab_duration"));

        #endregion

        #region Music — AudioCraft Shared
        GuidanceScale = T2IParamTypes.Register<double>(new("Guidance Scale",
            "Classifier-free guidance for music/sound generation.\nHigher values increase prompt adherence.",
            "3.0",
            Min: 0.0, Max: 10.0, Step: 0.5, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: AudioGenGroup, FeatureFlag: "audiocraft_sampling", IsAdvanced: true));

        AudioCraftTemperature = T2IParamTypes.Register<double>(new("AudioCraft Temperature",
            "Sampling temperature for audio generation.\nHigher = more varied/creative. Lower = more predictable.",
            "1.0",
            Min: 0.0, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -7, Group: AudioGenGroup, FeatureFlag: "audiocraft_sampling", IsAdvanced: true));

        AudioCraftTopK = T2IParamTypes.Register<int>(new("AudioCraft Top K",
            "Top-K token sampling for audio generation.\nLimits sampling to the K most likely tokens. 250 is the AudioCraft default.",
            "250",
            Min: 0, Max: 1000, Step: 10, ViewType: ParamViewType.SLIDER,
            OrderPriority: -6, Group: AudioGenGroup, FeatureFlag: "audiocraft_sampling", IsAdvanced: true));

        AudioCraftTopP = T2IParamTypes.Register<double>(new("AudioCraft Top P",
            "Nucleus sampling for audio generation.\n0.0 = disabled (use Top K instead). Values > 0 enable nucleus sampling.",
            "0.0",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: AudioGenGroup, FeatureFlag: "audiocraft_sampling", IsAdvanced: true));

        #endregion

        #region Music — ACE-Step Core
        InferStep = T2IParamTypes.Register<int>(new("Infer Steps",
            "Denoising steps. 0 uses the checkpoint default.\nUpstream guidance: turbo 1-20 (8 recommended), base 1-200 (32-64 recommended).",
            "0",
            Min: 0, Max: 200, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -7, Group: AudioGenGroup, FeatureFlag: "acestep_music_params", IsAdvanced: true));

        ACEGuidanceScale = T2IParamTypes.Register<double>(new("ACE Guidance",
            "Classifier-free guidance scale (documented range 1.0-15.0, default 7.0).\nNot shown for Turbo checkpoints, which bake guidance into distillation and run without CFG.",
            "7.0",
            Min: 1.0, Max: 15.0, Step: 0.5, ViewType: ParamViewType.SLIDER,
            OrderPriority: -6, Group: AudioGenGroup, FeatureFlag: "acestep_cfg_params", IsAdvanced: true));

        // Shared across every music provider whose API takes an instrumental toggle (ACE-Step, Suno) —
        // one param on its own flag rather than a near-duplicate registered per provider.
        Instrumental = T2IParamTypes.Register<string>(new("Instrumental",
            "Generate instrumental-only track without vocals.",
            "false",
            GetValues: _ => ["false///No", "true///Yes"],
            OrderPriority: -5, Group: AudioGenGroup, FeatureFlag: "music_instrumental_param"));

        // For a model that picks the length itself: Max Duration always sends a number, this one only when it is switched on.
        SongLength = T2IParamTypes.Register<double>(new("Song Length",
            "How long the song should be, in seconds. Leave it off to let the model choose from the description and the lyrics.",
            "120",
            Min: 1, Max: 900, Step: 1, ViewType: ParamViewType.SLIDER, Toggleable: true,
            OrderPriority: -10, Group: AudioGenGroup, FeatureFlag: "music_length_param"));

        // Shared by the music providers that take a separate style/tags field but that core does not give its own. ACE-Step uses core's
        // Text2AudioStyle instead (it has the whole text2audio group), so it does NOT get this flag.
        MusicStyle = T2IParamTypes.Register<string>(new("Music Style",
            "Style of the generated music: genre tags, or a description of the song.\nExample: pop, electronic, upbeat, female vocals",
            "",
            ViewType: ParamViewType.PROMPT,
            OrderPriority: -8, Group: AudioGenGroup, FeatureFlag: "music_style_params"));

        ACEShift = T2IParamTypes.Register<double>(new("Shift",
            "Timestep shift factor (documented range 1.0-5.0, default 1.0). 0 uses the checkpoint default.\nUpstream recommends 3.0 for turbo checkpoints, and it is NOT auto-corrected.",
            "0",
            Min: 0, Max: 5.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: 0, Group: AudioGenGroup, FeatureFlag: "acestep_music_params", IsAdvanced: true));

        InferMethod = T2IParamTypes.Register<string>(new("Infer Method",
            "ODE solver method for diffusion inference.\nODE = deterministic. SDE = stochastic (more varied).",
            "ode",
            GetValues: _ => ["ode///ODE (Default)", "sde///SDE (Stochastic)"],
            OrderPriority: 1, Group: AudioGenGroup, FeatureFlag: "acestep_music_params", IsAdvanced: true));

        UseADG = T2IParamTypes.Register<string>(new("Use ADG",
            "Enable Adaptive Diffusion Guidance.\nCan improve prompt adherence for some models.",
            "false",
            GetValues: _ => ["false///No", "true///Yes"],
            OrderPriority: 2, Group: AudioGenGroup, FeatureFlag: "acestep_music_params", IsAdvanced: true));

        CFGIntervalStart = T2IParamTypes.Register<double>(new("CFG Interval Start",
            "Start of the CFG application interval.\n0.0 = apply from beginning of denoising.\nNot shown for Turbo checkpoints, which run without CFG.",
            "0.0",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: 3, Group: AudioGenGroup, FeatureFlag: "acestep_cfg_params", IsAdvanced: true));

        CFGIntervalEnd = T2IParamTypes.Register<double>(new("CFG Interval End",
            "End of the CFG application interval.\n1.0 = apply through end of denoising.\nNot shown for Turbo checkpoints, which run without CFG.",
            "1.0",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: 4, Group: AudioGenGroup, FeatureFlag: "acestep_cfg_params", IsAdvanced: true));

        #endregion

        #region Music — ACE-Step LM Planner
        // TODO: Integrate with SwarmUI's AbstractLLMBackend when LLMAPI.cs is complete.
        // These params are registered and wired through BuildEngineArgs but the actual
        // LM inference is stubbed in music_acestep.py until SwarmUI LLM integration is ready.
        ACELMModel = T2IParamTypes.Register<string>(new("ACE LM Model",
            "Language Model planner for structured music metadata generation.\nRequires SwarmUI LLM backend integration (not yet available).",
            "none",
            GetValues: _ => [
                "none///None (Disabled)", "0.6B///Qwen3 0.6B (Fast)",
                "1.7B///Qwen3 1.7B (Balanced)", "4B///Qwen3 4B (Best)"
            ],
            OrderPriority: -10, Group: AudioGenGroup, FeatureFlag: "acestep_lm_params", IsAdvanced: true));

        Thinking = T2IParamTypes.Register<string>(new("LM Thinking",
            "Enable chain-of-thought reasoning in the LM planner.",
            "true",
            GetValues: _ => ["true///Yes", "false///No"],
            OrderPriority: -9, Group: AudioGenGroup, FeatureFlag: "acestep_lm_params", IsAdvanced: true));

        LMTemperature = T2IParamTypes.Register<double>(new("LM Temperature",
            "Sampling temperature for the LM planner.\nHigher = more creative metadata generation.",
            "0.85",
            Min: 0.0, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: AudioGenGroup, FeatureFlag: "acestep_lm_params", IsAdvanced: true));

        LMCFGScale = T2IParamTypes.Register<double>(new("LM CFG Scale",
            "Classifier-free guidance scale for the LM planner.",
            "2.0",
            Min: 1.0, Max: 5.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -7, Group: AudioGenGroup, FeatureFlag: "acestep_lm_params", IsAdvanced: true));

        LMTopK = T2IParamTypes.Register<int>(new("LM Top K",
            "Top-K sampling for the LM planner.\n0 = disabled.",
            "0",
            Min: 0, Max: 500, Step: 10, ViewType: ParamViewType.SLIDER,
            OrderPriority: -6, Group: AudioGenGroup, FeatureFlag: "acestep_lm_params", IsAdvanced: true));

        LMTopP = T2IParamTypes.Register<double>(new("LM Top P",
            "Nucleus sampling threshold for the LM planner.",
            "0.9",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: AudioGenGroup, FeatureFlag: "acestep_lm_params", IsAdvanced: true));

        LMNegativePrompt = T2IParamTypes.Register<string>(new("LM Negative Prompt",
            "Negative prompt for the LM planner.\nDescribes unwanted characteristics to avoid.",
            "",
            OrderPriority: -4, Group: AudioGenGroup, FeatureFlag: "acestep_lm_params", IsAdvanced: true));

        UseCotMetas = T2IParamTypes.Register<string>(new("CoT Metas",
            "Include meta tags (genre, mood, instruments) in chain-of-thought.",
            "true",
            GetValues: _ => ["true///Yes", "false///No"],
            OrderPriority: -3, Group: AudioGenGroup, FeatureFlag: "acestep_lm_params", IsAdvanced: true));

        UseCotCaption = T2IParamTypes.Register<string>(new("CoT Caption",
            "Include music description caption in chain-of-thought.",
            "true",
            GetValues: _ => ["true///Yes", "false///No"],
            OrderPriority: -2, Group: AudioGenGroup, FeatureFlag: "acestep_lm_params", IsAdvanced: true));

        UseCotLanguage = T2IParamTypes.Register<string>(new("CoT Language",
            "Include language detection in chain-of-thought.",
            "true",
            GetValues: _ => ["true///Yes", "false///No"],
            OrderPriority: -1, Group: AudioGenGroup, FeatureFlag: "acestep_lm_params", IsAdvanced: true));

        #endregion

        #region Music — ACE-Step Tasks
        ACETaskType = T2IParamTypes.Register<string>(new("Task Type",
            "ACE-Step generation task type.\ntext2music = generate from prompt. cover = style transfer.\nrepaint = regenerate a section. complete = extend/continue."
            + "\n'Extract Elements' and 'Lego (Combine)' are not listed, because the Engine has no implementation for either yet (would silently fall back to plain text2music instead of erroring, which is worse than not offering them).",
            "text2music",
            GetValues: _ => [
                "text2music///Text to Music", "cover///Cover (Style Transfer)",
                "repaint///Repaint (Section Regen)", "complete///Complete (Extend)"
            ],
            OrderPriority: -10, Group: AudioGenGroup, FeatureFlag: "acestep_task_params"));

        ACESourceAudio = T2IParamTypes.Register<AudioFile>(new("ACE Source Audio",
            "Source audio for cover, repaint, and complete tasks.\nRequired for all tasks except text2music.",
            null,
            OrderPriority: -9, Group: AudioGenGroup, FeatureFlag: "acestep_task_params"));

        ACEReferenceAudio = T2IParamTypes.Register<AudioFile>(new("Style Reference Audio",
            "Optional style/timbre reference audio.\nThe generated music will match the style of this reference.",
            null,
            OrderPriority: -8, Group: AudioGenGroup, FeatureFlag: "acestep_task_params"));

        RepaintStart = T2IParamTypes.Register<double>(new("Repaint Start",
            "Start time in seconds for repaint task.\nThe section from this point will be regenerated.",
            "0.0",
            Min: 0.0, Max: 600.0, Step: 0.5, ViewType: ParamViewType.SLIDER,
            OrderPriority: -7, Group: AudioGenGroup, FeatureFlag: "acestep_task_params", IsAdvanced: true));

        RepaintEnd = T2IParamTypes.Register<double>(new("Repaint End",
            "End time in seconds for repaint task.\n-1 = auto (repaint to end of audio).",
            "-1.0",
            Min: -1.0, Max: 600.0, Step: 0.5, ViewType: ParamViewType.SLIDER,
            OrderPriority: -6, Group: AudioGenGroup, FeatureFlag: "acestep_task_params", IsAdvanced: true));

        CoverStrength = T2IParamTypes.Register<double>(new("Cover Strength",
            "Style transfer strength for cover task.\n1.0 = full transfer. Lower = more of original.",
            "1.0",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: AudioGenGroup, FeatureFlag: "acestep_task_params", IsAdvanced: true));

        CoverNoiseStrength = T2IParamTypes.Register<double>(new("Cover Noise",
            "Noise injection strength for cover task.\nAdds variation to the style transfer.",
            "0.0",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: AudioGenGroup, FeatureFlag: "acestep_task_params", IsAdvanced: true));

        #endregion

        #region TTS — Breeze
        BreezeInstruction = T2IParamTypes.Register<string>(new("Breeze Instruction",
            "Voice design: describe the voice and Breeze invents it, for example \"A warm, thoughtful young woman with a calm, reflective delivery\".\nLeave empty when you supply Reference Audio to clone a voice instead.",
            "",
            ViewType: ParamViewType.PROMPT,
            OrderPriority: -5, Group: TTSGroup, FeatureFlag: "breeze_tts_params"));

        BreezeCFG = T2IParamTypes.Register<double>(new("Breeze CFG",
            "Classifier-free guidance scale.\n1 disables guidance; voice design works best around 4.",
            "1.0",
            Min: 1.0, Max: 8.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: TTSGroup, FeatureFlag: "breeze_tts_params", IsAdvanced: true));

        #endregion

        #region Music — ControlFoley
        ControlFoleySteps = T2IParamTypes.Register<int>(new("ControlFoley Steps",
            "Flow-matching steps.\nThe reference demo uses 25; fewer steps are faster and noisier.",
            "25",
            Min: 1, Max: 100, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -10, Group: AudioGenGroup, FeatureFlag: "controlfoley_sfx_params", IsAdvanced: true));

        ControlFoleyCFG = T2IParamTypes.Register<double>(new("ControlFoley CFG",
            "Classifier-free guidance strength.\nThe reference demo uses 4.5.",
            "4.5",
            // The engine refuses 0; anything below 1 already runs unguided.
            Min: 0.1, Max: 12.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -9, Group: AudioGenGroup, FeatureFlag: "controlfoley_sfx_params", IsAdvanced: true));

        ControlFoleyVideo = T2IParamTypes.Register<VideoFile>(new("ControlFoley Video",
            "A video to score: the sound is generated to match its picture and timing, and cut to the clip's length when that is under the duration.\nNeeds ffmpeg on the server.",
            null,
            OrderPriority: -12, Group: AudioGenGroup, FeatureFlag: "controlfoley_sfx_params"));

        ControlFoleyMaskAwayClip = T2IParamTypes.Register<bool>(new("ControlFoley Mask Away CLIP",
            "With a video, ignore its CLIP view and follow only the motion and sync streams, so the prompt describes the sound rather than competing with the picture.",
            "false",
            OrderPriority: -11, Group: AudioGenGroup, FeatureFlag: "controlfoley_sfx_params", IsAdvanced: true));

        ControlFoleyNegativePrompt = T2IParamTypes.Register<string>(new("ControlFoley Negative Prompt",
            "Sounds to steer away from. Empty for none.",
            "",
            OrderPriority: -8, Group: AudioGenGroup, FeatureFlag: "controlfoley_sfx_params", IsAdvanced: true));

        ControlFoleyReferenceAudio = T2IParamTypes.Register<AudioFile>(new("ControlFoley Reference Audio",
            "A clip whose content and timbre the generated sound follows (audio-conditioned mode).\n2 to 4 seconds of the clip set the timbre.",
            null,
            OrderPriority: -13, Group: AudioGenGroup, FeatureFlag: "controlfoley_sfx_params"));

        #endregion

        #region Music — Stable Audio
        StableAudioSteps = T2IParamTypes.Register<int>(new("Stable Audio Steps",
            "Diffusion steps.\nThe official example uses 8; this is a distilled small model tuned for few steps.",
            "8",
            Min: 1, Max: 100, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -10, Group: AudioGenGroup, FeatureFlag: "stableaudio_music_params", IsAdvanced: true));

        #endregion

        #region Music — YuE
        YuELyrics = T2IParamTypes.Register<string>(new("YuE Lyrics",
            "Song lyrics for YuE. Structure them with SECTION MARKERS. Each becomes its own generated segment:\n"
            + "  [verse] [chorus] [bridge] [intro] [outro]\n"
            + "Put one section tag on its own line, then that section's lines under it. Required, since un-tagged\n"
            + "lyrics are treated as a single verse and tend to drift.\n\n"
            + "GENRE / STYLE goes in the main Prompt box (NOT here), as SPACE-separated tags (NO commas),\n"
            + "recommended order: genre, instrument, mood, gender, timbre. Example:\n"
            + "  inspiring female uplifting pop airy vocal electronic bright vocal\n"
            + "Include a gender tag (male / female) for vocals; more descriptive tags = better adherence.\n\n"
            + "EXAMPLE lyrics:\n  [verse]\n  first verse lines\n  [chorus]\n  the hook",
            "",
            ViewType: ParamViewType.PROMPT,
            OrderPriority: -9, Group: AudioGenGroup, FeatureFlag: "yue_music_params"));

        YuEMaxTokens = T2IParamTypes.Register<int>(new("Max Tokens",
            "Maximum new tokens for Stage-1 generation.\nControls output length. Higher = longer songs but slower.\n3000 ≈ ~30s of audio.",
            "3000",
            Min: 1000, Max: 12000, Step: 500, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: AudioGenGroup, FeatureFlag: "yue_music_params", IsAdvanced: true));

        YuEQuantization = T2IParamTypes.Register<string>(new("Quantization",
            "Weight quantization for the Stage-1 LM.\nThis is a HartsyInference engine feature, not an upstream YuE flag.",
            "fp16",
            GetValues: _ => ["fp16///FP16 (Best Quality)", "8bit///8-bit (Balanced)", "4bit///4-bit (Low VRAM)"],
            OrderPriority: -7, Group: AudioGenGroup, FeatureFlag: "yue_music_params", IsAdvanced: true));

        YuEStage2BatchSize = T2IParamTypes.Register<int>(new("Stage-2 Batch Size",
            "Batch size for Stage-2 refinement.\nLower = less VRAM but slower. Higher = faster but more VRAM.\nProcesses in 6-second chunks.",
            "4",
            Min: 1, Max: 32, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: AudioGenGroup, FeatureFlag: "yue_music_params", IsAdvanced: true));

        YuETemperature = T2IParamTypes.Register<double>(new("YuE Temperature",
            "Sampling temperature for music generation.\nHigher = more creative/varied. Lower = more predictable.",
            "0.9",
            Min: 0.1, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: AudioGenGroup, FeatureFlag: "yue_music_params", IsAdvanced: true));

        YuETopP = T2IParamTypes.Register<double>(new("YuE Top P",
            "Nucleus sampling threshold.\nLower values produce more focused, deterministic output.",
            "0.93",
            Min: 0.0, Max: 1.0, Step: 0.01, ViewType: ParamViewType.SLIDER,
            OrderPriority: -3, Group: AudioGenGroup, FeatureFlag: "yue_music_params", IsAdvanced: true));

        YuERepetitionPenalty = T2IParamTypes.Register<double>(new("YuE Repetition Penalty",
            "Penalty on repeated tokens.\nUpstream inference uses 1.1.",
            "1.1",
            Min: 1.0, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -2, Group: AudioGenGroup, FeatureFlag: "yue_music_params", IsAdvanced: true));

        YuESegments = T2IParamTypes.Register<int>(new("Segments",
            "Number of lyric segments to generate.\nMore segments = longer song. 0 = generate all segments from lyrics.",
            "2",
            Min: 0, Max: 10, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -1, Group: AudioGenGroup, FeatureFlag: "yue_music_params", IsAdvanced: true));

        #endregion

        #region Music — YuE2
        // Display names deliberately avoid a "YuE2" prefix: T2IParamTypes.CleanTypeName keeps only a-z, so the
        // digit is stripped and "YuE2 Lyrics" would collide with v1's "YuE Lyrics" and throw at registration.
        // Naming them for the two passes instead is both collision-free and clearer about what each knob drives.
        Yue2PlanningMode = T2IParamTypes.Register<string>(new("Score Planning Mode",
            "How much of a score YuE2 writes before it renders any audio.\n"
            + "Full plans melody and chords, melody plans the tune alone, off skips straight to audio.\n"
            + "When you supply a score, match the mode to it: melody for a score with no chord symbols (this is\n"
            + "the cover setting), full for a chord-annotated one. The mode picks the instruction the model was\n"
            + "trained on, so a mismatch quietly degrades the result.",
            "full",
            GetValues: _ => ["full///Full (melody + chords)", "melody///Melody only", "off///Off (straight to audio)"],
            OrderPriority: -8, Group: AudioGenGroup, FeatureFlag: "yue2_music_params"));

        Yue2Score = T2IParamTypes.Register<string>(new("Song Score (ABC)",
            "An ABC score to render verbatim, skipping the planning pass. Leave empty to let YuE2 write one.\n"
            + "Every generation that plans a score saves it under 'Planned Score' in the result metadata, so generate\n"
            + "once, copy the score out, edit it and feed it back here. The Score tab of the Audio Lab does this\n"
            + "round trip for you, with a staff view and an editor.\nIgnored when Score Planning Mode is off.",
            "",
            ViewType: ParamViewType.PROMPT,
            OrderPriority: -7, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2Guidance = T2IParamTypes.Register<double>(new("Song Guidance",
            "Classifier-free guidance. YuE2 runs at or just above 1.0; the release uses 1.01 with planning off\n"
            + "and 1.0 otherwise. Anything much higher distorts rather than sharpens.",
            "1.0",
            Min: 1.0, Max: 3.0, Step: 0.01, ViewType: ParamViewType.SLIDER,
            OrderPriority: -6, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2AcousticSteps = T2IParamTypes.Register<int>(new("Acoustic Steps",
            "Flow-matching ODE steps for the acoustic stack. The release uses 32; fewer is faster and grainier.",
            "32",
            Min: 8, Max: 128, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2Temperature = T2IParamTypes.Register<double>(new("Song Temperature",
            "Sampling temperature for the pass that emits codec tokens: the audio you actually hear.",
            "1.0",
            Min: 0.1, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2TopP = T2IParamTypes.Register<double>(new("Song Top P",
            "Nucleus threshold for the codec-token pass.", "0.95",
            Min: 0.01, Max: 1.0, Step: 0.01, ViewType: ParamViewType.SLIDER,
            OrderPriority: -3, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2TopK = T2IParamTypes.Register<int>(new("Song Top K",
            "Top-K for the codec-token pass. 0 disables it.", "100",
            Min: 0, Max: 1000, Step: 10, ViewType: ParamViewType.SLIDER,
            OrderPriority: -2, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2RepetitionPenalty = T2IParamTypes.Register<double>(new("Song Repetition Penalty",
            "Penalty on tokens seen inside the window below. The release uses 1.2 for this pass.", "1.2",
            Min: 1.0, Max: 2.0, Step: 0.01, ViewType: ParamViewType.SLIDER,
            OrderPriority: -1, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2PenaltyWindow = T2IParamTypes.Register<int>(new("Song Penalty Window",
            "How many recent tokens the repetition penalty looks back over.", "50",
            // 1-100 is the release's own bound and the Engine rejects the rest, so a wider slider here is not a
            // wider range — it is positions that throw.
            Min: 1, Max: 100, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: 0, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2MinTokens = T2IParamTypes.Register<int>(new("Song Minimum Tokens",
            "Tokens the song must produce before it is allowed to end, at 25 per second of audio.\n"
            + "Clamped down when the requested duration is shorter than this.",
            "200",
            Min: 0, Max: 22500, Step: 25, ViewType: ParamViewType.SLIDER,
            OrderPriority: 1, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2ScoreTemperature = T2IParamTypes.Register<double>(new("Score Temperature",
            "Temperature for the score planner. It runs far cooler than the codec pass; the release uses 0.7.",
            "0.7",
            Min: 0.1, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: 2, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2ScoreTopP = T2IParamTypes.Register<double>(new("Score Top P",
            "Nucleus threshold for the score planner.", "0.9",
            Min: 0.01, Max: 1.0, Step: 0.01, ViewType: ParamViewType.SLIDER,
            OrderPriority: 3, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2ScoreTopK = T2IParamTypes.Register<int>(new("Score Top K",
            "Top-K for the score planner. 0 disables it.", "30",
            Min: 0, Max: 1000, Step: 5, ViewType: ParamViewType.SLIDER,
            OrderPriority: 4, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2ScoreRepetitionPenalty = T2IParamTypes.Register<double>(new("Score Repetition Penalty",
            "Penalty on repeated tokens in the score planner. The release uses 1.005; a score repeats by nature.",
            "1.005",
            Min: 1.0, Max: 2.0, Step: 0.005, ViewType: ParamViewType.SLIDER,
            OrderPriority: 5, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2ScoreMaxTokens = T2IParamTypes.Register<int>(new("Score Max Tokens",
            "Token ceiling for the score planner. A score that hits it is reported as truncated.", "4096",
            Min: 256, Max: 16384, Step: 128, ViewType: ParamViewType.SLIDER,
            OrderPriority: 6, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        Yue2ScorePenaltyWindow = T2IParamTypes.Register<int>(new("Score Penalty Window",
            "How many recent tokens the score planner's repetition penalty looks back over. The release uses 100,\n"
            + "twice the codec pass's 50, because a score is meant to repeat over a longer span than a phrase.",
            "100",
            Min: 1, Max: 100, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: 7, Group: AudioGenGroup, FeatureFlag: "yue2_music_params", IsAdvanced: true));

        #endregion

        #region Music — HeartLib
        HeartLibLyrics = T2IParamTypes.Register<string>(new("HeartLib Lyrics",
            "Song lyrics for HeartLib music generation.\n\n"
            + "SECTION MARKERS (only these 6 are recognized):\n"
            + "  [Intro] [Verse] [Prechorus] [Chorus] [Bridge] [Outro]\n"
            + "Repeat markers for multiple sections (e.g. two [Verse] blocks), do NOT number them ([Verse 1] won't work).\n"
            + "[Prechorus] is heavily used in training data, so include it if your song has a pre-chorus.\n\n"
            + "INSTRUMENTAL SECTIONS:\n"
            + "  Use <||> under a section marker for sections without vocals.\n"
            + "  (Instrumental) is NOT recognized.\n\n"
            + "FORMATTING NOTES:\n"
            + "  - All text is lowercased internally, capitalization doesn't matter.\n"
            + "  - No inline controls for emphasis, yelling, pauses, or dynamics.\n"
            + "  - Vocal style is controlled globally via tags (Prompt), not lyrics.\n\n"
            + "GENRE / STYLE goes in the main Prompt box (NOT here): genre, mood, instruments, and vocal\n"
            + "  style tags, e.g. 'pop, energetic, female vocal, bright synths, driving drums'.\n\n"
            + "EXAMPLE:\n"
            + "  [Intro]\n  <||>\n  [Verse]\n  your lyrics here\n  [Prechorus]\n  building up\n"
            + "  [Chorus]\n  main hook\n  [Verse]\n  second verse\n  [Bridge]\n  bridge lyrics\n"
            + "  [Chorus]\n  hook again\n  [Outro]\n  <||>",
            "",
            ViewType: ParamViewType.PROMPT,
            OrderPriority: -9, Group: AudioGenGroup, FeatureFlag: "heartlib_music_params"));

        HeartLibCFGScale = T2IParamTypes.Register<double>(new("HeartLib CFG Scale",
            "Classifier-free guidance strength.\nUpstream inference uses 1.5.",
            "1.5",
            Min: 0.1, Max: 10.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: AudioGenGroup, FeatureFlag: "heartlib_music_params", IsAdvanced: true));

        HeartLibTemperature = T2IParamTypes.Register<double>(new("HeartLib Temperature",
            "Sampling temperature for music generation.\nHigher = more creative/varied. Lower = more predictable.",
            "1.0",
            Min: 0.1, Max: 2.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -7, Group: AudioGenGroup, FeatureFlag: "heartlib_music_params", IsAdvanced: true));

        HeartLibTopK = T2IParamTypes.Register<int>(new("HeartLib Top K",
            "Top-K token sampling limit.\nLower values produce more focused output. Higher values increase variety.",
            "50",
            Min: 1, Max: 500, Step: 10, ViewType: ParamViewType.SLIDER,
            OrderPriority: -6, Group: AudioGenGroup, FeatureFlag: "heartlib_music_params", IsAdvanced: true));

        #endregion

        #region Music — MiniMax Music 3
        AceFlashWriteScore = T2IParamTypes.Register<bool>(new("Write Score First",
            "Lets the model write an ABC score before the music, which then follows it. The score is saved with the song.\n"
            + "It takes longer and is not a quality setting.",
            "false",
            OrderPriority: -7, Group: AudioGenGroup, FeatureFlag: "acemusicflash_music_params"));

        AceFlashWholeSong = T2IParamTypes.Register<bool>(new("Render Whole Song",
            "Renders the song in one piece instead of in overlapping windows, so that every moment sees the whole song.\n"
            + "Faster, but its memory grows with the length of the song.",
            "false",
            OrderPriority: -6, Group: AudioGenGroup, FeatureFlag: "acemusicflash_music_params", IsAdvanced: true));

        MiniMaxMusic3CFGScale = T2IParamTypes.Register<double>(new("MiniMax Music 3 CFG Scale",
            "Flow-matching guidance strength.\nThe reference recipe uses 1.7; the autoregressive stage's own guidance is fixed at 1.5.",
            "1.7",
            Min: 0.1, Max: 10.0, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -8, Group: AudioGenGroup, FeatureFlag: "minimax_music3_params", IsAdvanced: true));

        MiniMaxMusic3Steps = T2IParamTypes.Register<int>(new("MiniMax Music 3 Steps",
            "Flow-matching Euler steps per 200-frame window.\nThe reference recipe uses 30. Fewer is faster and grainier.",
            "30",
            Min: 4, Max: 100, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -7, Group: AudioGenGroup, FeatureFlag: "minimax_music3_params", IsAdvanced: true));

        #endregion

        #region Voice Clone Shared
        SourceAudio = T2IParamTypes.Register<AudioFile>(new("Source Audio",
            "Audio with the voice to clone or the audio to convert.\nProvide a clean recording.",
            null,
            OrderPriority: -10, Group: CloneGroup, FeatureFlag: "audiolab_clone"));

        TargetVoice = T2IParamTypes.Register<AudioFile>(new("Target Voice",
            "Reference voice for tone conversion.\nThe source audio will be converted to match this voice.",
            null,
            OrderPriority: -9, Group: CloneGroup, FeatureFlag: "audiolab_clone"));

        #endregion

        #region Clone — RVC
        PitchShift = T2IParamTypes.Register<int>(new("Pitch Shift",
            "Semitone pitch shift for RVC voice conversion.\n0 = no shift, +12 = octave up, -12 = octave down.",
            "0",
            Min: -12, Max: 12, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: CloneGroup, FeatureFlag: "rvc_clone_params"));

        F0Method = T2IParamTypes.Register<string>(new("F0 Method",
            "Pitch-extraction algorithm.\nRMVPE tracks pitch (incl. octave errors and unvoiced segments) more robustly than YIN; pm/harvest/crepe are not implemented in the engine yet and fall back to YIN.",
            "rmvpe",
            GetValues: _ => [
                "rmvpe///RMVPE (in use today)", "yin///YIN (in use today)", "pm///PM (pending)",
                "harvest///Harvest (pending)", "crepe///CREPE (pending)"
            ],
            OrderPriority: -4, Group: CloneGroup, FeatureFlag: "rvc_clone_params"));

        IndexRate = T2IParamTypes.Register<double>(new("Index Rate",
            "How much the index file influences the result.\nUpstream default is 0.75; lower values can reduce artifacts.\nNOTE: index retrieval is not implemented in the engine yet.",
            "0.75",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -3, Group: CloneGroup, FeatureFlag: "rvc_clone_params", IsAdvanced: true));

        RMSMixRate = T2IParamTypes.Register<double>(new("RMS Mix Rate",
            "Volume envelope mixing ratio.\n1.0 = use original input volume. 0.0 = use model output volume.",
            "1.0",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -2, Group: CloneGroup, FeatureFlag: "rvc_clone_params", IsAdvanced: true));

        Protect = T2IParamTypes.Register<double>(new("Protect",
            "Protects voiceless consonants and breath sounds.\nHigher values preserve more consonant detail. 0.5 = max protection.",
            "0.33",
            Min: 0.0, Max: 0.5, Step: 0.01, ViewType: ParamViewType.SLIDER,
            OrderPriority: -1, Group: CloneGroup, FeatureFlag: "rvc_clone_params", IsAdvanced: true));

        #endregion

        #region Clone — GPT-SoVITS
        ClonePromptText = T2IParamTypes.Register<string>(new("Clone Prompt Text",
            "Transcript of the reference audio for GPT-SoVITS.\nImproves cloning accuracy when provided.",
            "",
            OrderPriority: -5, Group: CloneGroup, FeatureFlag: "gptsovits_clone_params"));

        CloneLanguage = T2IParamTypes.Register<string>(new("Clone Language",
            "Language for GPT-SoVITS voice cloning.",
            "en",
            GetValues: _ => [
                "en///English", "zh///Chinese",
                "ja///Japanese", "ko///Korean"
            ],
            OrderPriority: -4, Group: CloneGroup, FeatureFlag: "gptsovits_clone_params"));

        #endregion

        #region Audio FX Shared
        FXInput = T2IParamTypes.Register<AudioFile>(new("FX Input",
            "Audio file to process.\nUpload audio for separation, enhancement, or denoising.",
            null,
            OrderPriority: -10, Group: AudioProcGroup, FeatureFlag: "audiolab_audioproc"));

        #endregion

        #region FX — Demucs
        Overlap = T2IParamTypes.Register<double>(new("Demucs Overlap",
            "Fractional overlap between processing segments.\nUpstream default is 0.25; its README notes this can be reduced to about 0.1 for a bit more speed.",
            "0.25",
            Min: 0.0, Max: 0.95, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: AudioProcGroup, FeatureFlag: "demucs_fx_params", IsAdvanced: true));

        DemucsSegment = T2IParamTypes.Register<double>(new("Demucs Segment",
            "Length of each processing segment, in seconds.\nLower it if you run out of memory. Hybrid Transformer checkpoints support at most 7.8s, so larger values are clamped.",
            "7.8",
            Min: 1.0, Max: 7.8, Step: 0.1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -4, Group: AudioProcGroup, FeatureFlag: "demucs_fx_params", IsAdvanced: true));

        Shifts = T2IParamTypes.Register<int>(new("Demucs Shifts",
            "Demucs \"shift trick\" repetitions: separate several randomly time-shifted copies and average them.\nUpstream documents this as worth up to 0.2 SDR, and it makes the run exactly this many times slower. 0 = off.",
            "0",
            Min: 0, Max: 10, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -3, Group: AudioProcGroup, FeatureFlag: "demucs_fx_params", IsAdvanced: true));

        #endregion

        #region FX — Resemble Enhance
        EnhanceNFE = T2IParamTypes.Register<int>(new("Enhancement Steps (NFE)",
            "CFM function-evaluation budget.\nUpstream's own interface exposes 1-128 with a default of 64. More = slower, generally cleaner.",
            "64",
            Min: 1, Max: 128, Step: 1, ViewType: ParamViewType.SLIDER,
            OrderPriority: -5, Group: AudioProcGroup, FeatureFlag: "resemble_enhance_fx_params", IsAdvanced: true));

        EnhanceSolver = T2IParamTypes.Register<string>(new("Solver",
            "ODE solver method for enhancement.\nMidpoint is recommended for best quality/speed balance.",
            "midpoint",
            GetValues: _ => [
                "midpoint///Midpoint (Recommended)", "euler///Euler", "rk4///RK4"
            ],
            OrderPriority: -4, Group: AudioProcGroup, FeatureFlag: "resemble_enhance_fx_params", IsAdvanced: true));

        EnhanceLambda = T2IParamTypes.Register<double>(new("Lambda (Denoise Blend)",
            "How much the denoiser output is blended in before enhancement.\nThis is NOT the temperature; that is Tau.",
            "0.1",
            Min: 0.0, Max: 1.0, Step: 0.01, ViewType: ParamViewType.SLIDER,
            OrderPriority: -3, Group: AudioProcGroup, FeatureFlag: "resemble_enhance_fx_params", IsAdvanced: true));

        EnhanceTau = T2IParamTypes.Register<double>(new("Tau (Prior Temperature)",
            "CFM prior temperature.\nUpstream's interface exposes 0-1 with a default of 0.5.",
            "0.5",
            Min: 0.0, Max: 1.0, Step: 0.05, ViewType: ParamViewType.SLIDER,
            OrderPriority: -2, Group: AudioProcGroup, FeatureFlag: "resemble_enhance_fx_params", IsAdvanced: true));

        #endregion

    }
}
