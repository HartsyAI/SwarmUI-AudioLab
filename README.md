# SwarmUI AudioLab

AudioLab adds speech synthesis, transcription, music and sound generation, voice conversion,
stem separation and voice tools to [SwarmUI](https://github.com/mcmonkeyprojects/SwarmUI).
For multitrack editing and projects, use the separate [AudioLab app](https://github.com/HartsyAI/AudioLab).
Generate and Voice Agent work independently of that app. The extension has no editor tab or project storage.
It leaves any existing project files untouched. The standalone app does not import those files.

The extension runs inference in the SwarmUI process with [HartsyInference](https://www.nuget.org/packages/HartsyInference).
The extension build restores the engine from NuGet.

## Contents

- [Highlights](#highlights)
- [Requirements](#requirements)
- [Installation](#installation)
- [Quick start](#quick-start)
- [The Audio Backend](#the-audio-backend)
- [Engines and models](#engines-and-models)
- [Wake word listener](#wake-word-listener)
- [Voice Agent](#voice-agent)
- [API reference](#api-reference)
- [Permissions](#permissions)
- [Network connections](#network-connections)
- [Roadmap](#roadmap)
- [Troubleshooting](#troubleshooting)
- [License and credits](#license-and-credits)

## Highlights

| | |
| --- | --- |
| **41 local engines, 82 models** | 20 text to speech, 6 speech to text, 9 music and sound effect, 3 voice conversion, 2 audio processing, 1 speech to speech |
| **No Python** | Models load and run inside the SwarmUI process on the HartsyInference C# engine |
| **Install only what you want** | Per model Install and Remove, with Download All for multi variant engines |
| **Wake word listener** | Voice satellites stream microphone audio in; detections are published on a WebSocket other extensions can subscribe to |
| **Voice Agent** | A live, barge-in-capable phone call in your browser tab: your mic in, a spoken reply out, answered by Haru-4B or LLMAssistant |
| **Works like any Swarm model** | Pick an audio model in the Generate tab, type a prompt, and the result lands in your output history |
| **Streaming speech** | Chunked text to speech plays back while it is still generating |

## Requirements

- SwarmUI, installed and working.
- `ffmpeg` on your PATH, for audio decode and encode and for the video plus audio endpoints.
- A CUDA or Vulkan GPU is recommended. Several models (Kokoro, Piper, Pocket TTS, Moonshine) run acceptably on CPU.

Voice Agent needs microphone permission on HTTPS or localhost. Choose Haru for local speech or install
[LLMAssistant](https://github.com/HartsyAI/SwarmUI-LLMAssistant) and configure a language model for tools and instructions.

Audio weights are stored under your Swarm model root, in `<ModelRoot>/audio`. There is no separate path setting to
keep in sync: AudioLab follows `Server` > `Server Configuration` > `Paths` > `ModelRoot`.

## Installation

AudioLab is not on SwarmUI's built in extension list yet, so install it by hand:

```bash
cd /path/to/SwarmUI/src/Extensions/
git clone https://github.com/HartsyAI/SwarmUI-AudioLab.git
```

Then rebuild. Restarting alone is not enough, because extensions are compiled: run the `update` script in the Swarm
root, or launch with a `launch-dev` script, which rebuilds every time.

After the restart, open `Server` > `Backends`, press **Audio Backend**, and save. The backend registers itself with
no engines installed; you add those next.

## Quick start

1. Go to `Server` > `Backends` and expand the **Audio Backend** card.
2. Open a category, for example **Text-to-Speech**, and press **Install** on an engine. Kokoro TTS is a good first
   pick: about 200MB, roughly 1GB of VRAM, and fast enough to be pleasant.
3. Switch to the **Generate** tab and select the model, for example `Audio Models/Kokoro/default`.
4. Type what you want spoken into the prompt box and press **Generate**.

The result is a WAV in your normal output history, with the same metadata, sharing, and history behaviour as an
image. Audio specific parameters appear automatically for whichever model you selected.

![Audio parameters in the Generate tab](Assets/readme/generate-params.png)

### Send to AudioLab

In the audio engine manager choose **Open AudioLab** if the DAW is running. Otherwise choose **Install AudioLab DAW**.
Review the installer, then run it on the computer running your browser. Git and the .NET 10 SDK are required.
The installer downloads a pinned [AudioLab](https://github.com/HartsyAI/AudioLab) source revision, builds it and starts it
independently. Run the same installer to reopen it. If Send was waiting, choose **Retry** once the DAW is ready.

Upgrading an older desktop? Stop it first and use the [side-by-side upgrade instructions](https://github.com/HartsyAI/AudioLab#upgrade-an-earlier-installation). The installer reuses a running desktop and leaves existing checkouts intact.

Select **Send to AudioLab** on an audio result in Generate or History. Choose or create a project in the new tab,
choose a track, check the source and confirm. The file is placed at the start of the timeline.

Offers expire after five minutes. WAV works directly. MP3, M4A, FLAC and OGG require the DAW decoder.
The limit is 128 MiB. The handoff sends only the selected file to `http://127.0.0.1:5280`.
Your SwarmUI login stays in SwarmUI.

## The Audio Backend

AudioLab adds one backend type, **Audio Backend**. Add a single instance; it routes every audio category.

![The Audio Backend card](Assets/readme/backend-card.png)

To run a large model such as MiniMax Music 3 across two NVIDIA cards, choose **Split CUDA** in **Device**.
Pick the larger GPU as primary. The engine decides how many layers to place on each GPU. Stages that
use one GPU run on the primary. Auto keeps its single-device behavior. For headless runs, set
`AUDIOLAB_DEVICE=cuda:0,cuda:1` with the primary first. Restart SwarmUI after changing the device.
Restarting an audio card with the same Auto setting reuses the device it selected on first use.
Headless settings `AUDIOLAB_DEVICE` and `AUDIOLAB_VRAM_MODE` take precedence over card settings.

The card's main setting is **Device**, listing every compute backend the engine supports on your machine with one
entry per GPU. The list is built from the engine itself, so a backend it gains later appears here automatically:

```
Auto (best available)
CPU only (very slow)
GPU 0: NVIDIA GeForce RTX 3060 (11.6 GB)
Vulkan 0: NVIDIA GeForce RTX 3060 (12.2 GB)
Vulkan 1: llvmpipe (LLVM 15.0.7, 256 bits) (31.3 GB, software)
```

GPU numbering is the engine's own enumeration, which is fastest first for CUDA and need not match the order
`nvidia-smi` prints. Software rasterizers are labelled as such so you do not pick one by accident. `Auto` is
correct unless you are deliberately steering audio off a card another backend is using.

One thing to know: audio shares a single engine instance for the whole process, so `Device` is not really a per
backend choice. Run one audio backend, and restart SwarmUI to change devices once audio has run.

A few more settings live on the same card (restart this backend, under Server > Backends, for a change to take
effect):

- **VRAM Mode**: how hard the engine works to fit audio models in VRAM (`Auto`/`Performance`/`Balanced`/
  `Aggressive`/`Maximum`).
- **Evict Below Gb**: free host RAM, in GB, below which loading a new audio model unloads every other one. `0`
  leaves the engine's own value (`vram.audioEvictBelowGb` in `~/.config/hartsyinference/settings.json`, else
  14 GB); any other value overrides that file.
- **Transcription VRAM limit and reserve** apply to standalone batch transcription, including direct API calls,
  alignment and score transcription. Both default to `0` (Auto). For example, a reserve of `2048` MiB asks the engine
  to leave 2 GiB free at admission for other jobs. A limit of `4096` MiB caps the engine's model forecast at
  4 GiB. This checks known allocations at admission. Runtime peaks can still exceed the forecast.
  The last valid audio backend configuration sets these values for the process. If the first configuration
  fails validation, direct transcription requests also fail until you apply valid settings. Later invalid
  changes leave the previous settings in effect. Disable **Keep Tts Stt Resident** before setting a budget,
  because a transcriber lease cannot enforce a per-request budget. GPU runners without the required forecast
  or telemetry refuse the budgeted request, including SheetSage2 score transcription. CPU execution, live Voice
  sessions, speech synthesis and music requests (including covers) have no new limits.
- **Unload Music After Run** asks the engine to release the music model after generation, score planning
  or a score budget check. Leave it off for faster repeat requests. Turn it on to free memory between
  requests when sharing a GPU with image generation. This setting applies across AudioLab and leaves
  pinned speech models and live sessions alone.
- **Unload Tts After Run** asks the engine to release the speech model when a buffered TTS request
  or a speech stream ends. Leave it off for faster repeat requests. Turn it on to make more memory
  available between requests. The next use may reload the model. Turn off **Keep Tts Stt Resident**
  first. A conflict on the first configuration blocks direct TTS requests until you apply valid settings.
  The last valid backend configuration applies across AudioLab. Duplex conversations and live Voice
  Agent sessions have separate lifetimes.
- **Keep Tts Stt Resident**: keep the last-used TTS model and the last-used STT model resident instead of
  letting the Evict Below Gb sweep unload whichever one isn't about to run. Off by default: without it, switching
  back and forth between a TTS and an STT model under low free RAM reloads one of them from disk on every switch,
  since the sweep still evicts the idle one even while protecting the one about to run. On, both stay warm as
  long as the box has room for both. AudioLab replaces the corresponding pin after successful batch
  transcription, buffered synthesis or a completed speech stream. A refused or interrupted request
  leaves the previous pin in place.
  This trades some RAM/VRAM headroom for that warm-switch latency, and uses
  the engine's `OpenSynthesizerAsync`/`OpenTranscriberAsync` leases rather than a coarser unload-everything step.
- **Unload Idle Models After Minutes**: `3` by default; `0` (or any negative value) turns it off, and the most it
  takes is `43200` (30 days). After this many minutes with no audio request, AudioLab releases its resident models
  and their device memory, the same release Server > Backends > Free Memory Now triggers.
  - *Why.* Audio models otherwise stay loaded after a generation. On a card shared with SwarmUI's image backend, that
    can leave an image generation no room until SwarmUI's own idle VRAM clear runs. The next audio request reloads
    its model, which costs that one request a few seconds.
  - *What is never released.* The timer starts only once every audio request has finished; a stream counts until it
    stops. Each new request resets it. A model pinned by Keep Tts Stt Resident, an open Voice Agent call or a
    wake-word training run holds it off until it ends.
  - *Timing with new requests.* A request that arrives while a release is running waits for it, then loads afresh.
  - *Wake listener.* A wake-word transcription counts as an audio request. It holds the timer off from the moment
    the word is heard until the transcript is done, which includes the wait for the command that follows the word,
    and the timer starts again afterwards, so a setup that only uses wake words has its transcription model
    released after the idle time like any other. A detection that arrives while a release is running waits for it
    before it captures the command, so a slow release can clip the start of that command.

### Installing engines

Expanding a category lists its engines with VRAM, license, download size, and a status dot: green for installed,
grey for available.

![The engine manager](Assets/readme/engine-manager.png)

Engines that ship several checkpoints open a per model table, so you can take just the variant you want instead of
every one. ACE-Step, for example, has nine:

![Per model install](Assets/readme/install-modal.png)

Choose **Install** for one model or **Download All** for all available packages in that engine.
AudioLab requests weights only from [Hartsy.ai](https://hartsy.ai). A signed download may continue on
Hartsy storage. Generation and voice calls read local files. They never trigger an install.

ControlFoley starts with text input. After installing it, choose **Add video encoders** for video
timing or **Add reference audio encoders** to follow an audio clip. You can install either group
or both. **Repair** restores the groups you chose. A new **Download All** skips these optional files.

**Repair** verifies files against the current manifest and replaces missing or corrupt managed files.
You can cancel a transfer and retry it. **Remove** keeps manually supplied files and files still used by another installation.
A model marked local only needs files already on disk. The manager explains why each unavailable package is withheld.

## Engines and models

Use the model name in the manager to open its Hartsy card. The table lists approximate requirements.
Kokoro installs the American and British English pronunciation dictionaries from its Hartsy package
into the audio model root. The accompanying `kokoro-pronunciation-licenses.txt` covers
[Misaki](https://github.com/hexgrad/misaki) and [CMUdict](https://github.com/cmusphinx/cmudict).
Other languages can require additional local pronunciation data.
Whisper can install all 11 sizes from Hartsy. Turn on **Whisper Word Timestamps** in Swarm's STT
group to include word timings in the output metadata under `transcription_words`. Swarm presets
use `whisperwordtimestamps`. Only multilingual checkpoints take language and translation settings.

#### Text to Speech (22 engines, 30 models)

| Engine | Models | VRAM | License | Weights |
| --- | --- | --- | --- | --- |
| AuK | 2 | ~10GB | MIT (text encoder: Qwen Research License) | per model |
| Bark TTS | 1 | ~5GB | MIT | per model |
| Chatterbox TTS | 1 | ~4GB | MIT | per model |
| CosyVoice TTS | 1 | ~8GB | Apache 2.0 | per model |
| CSM Conversational | 1 | ~4.5GB | Apache 2.0 | per model |
| Dia TTS | 1 | ~10GB | Apache 2.0 | per model |
| F5-TTS | 1 | ~4GB | CC-BY-NC-4.0 | per model |
| Fish Audio Drama 3 | 2 | ~40GB, ~22GB (int4); experts offload on smaller GPUs | Fish Audio Community License v1.0 (commercial use below USD 500k annual revenue) | local only |
| Fish Speech TTS | 2 | ~4GB | CC-BY-NC-SA-4.0 | per model |
| Kokoro TTS | 1 | ~1GB (or CPU) | Apache 2.0 | per model |
| Kyutai TTS | 1 | ~8 GB | CC-BY 4.0 | per model |
| MeloTTS | 1 | ~1GB (or CPU) | MIT | per model |
| NeuTTS Air | 1 | ~2GB (or CPU) | Apache 2.0 | per model |
| Orpheus TTS | 1 | ~16GB | Apache 2.0 | per model |
| Hurston-1 TTS | 1 | ~8GB | Apache 2.0 | per model |
| IndexTTS 2.0 and 2.5 | 2 | ~6 GB, ~9 GB with text emotion | [Bilibili Model Use License](https://github.com/index-tts/index-tts/blob/main/LICENSE) | per model |
| Piper Joe Medium | 1 | CPU only | MIT | per model |
| Pocket TTS | 1 | CPU (no GPU needed) | CC-BY-4.0 | per model |
| Qwen3 TTS | 5 | ~4GB, ~8GB | Apache 2.0 | per model |
| Spark-TTS | 1 | ~4GB | CC-BY-NC-SA-4.0 | per model |
| StyleTTS 2 | 1 | ~2GB | MIT | per model |
| VibeVoice TTS | 1 | ~7GB | MIT | per model |
| ZipVoice | 1 | ~2GB | Apache 2.0 | per model |
| Zonos TTS | 2 | ~4GB | Apache 2.0 | per model |

**AuK** (Tencent; variants `flash` and `base`) is unverified: there is no parity run against the reference implementation yet. AuK itself is MIT, but it also downloads the Qwen2.5-Omni-3B text encoder (~10GB), which is under the Qwen Research License. Flash uses a fixed 4 steps with no CFG, so the AuK Steps and AuK CFG settings only affect the base variant.

#### Speech to Text (7 engines, 22 models)

| Engine | Models | VRAM | License | Weights |
| --- | --- | --- | --- | --- |
| Distil-Whisper STT | 2 | ~2GB | MIT | per model |
| Kyutai STT | 2 | ~3 GB, ~6 GB | CC-BY 4.0 | per model |
| Moonshine Streaming STT | 3 | ~1.5GB to ~2GB | MIT | per model |
| Moonshine STT | 2 | CPU only, ~1GB (or CPU) | MIT | per model |
| SheetSage2 Transcription | 1 | ~4GB | CC-BY-NC-4.0 | per model |
| Whisper Streaming | 1 | ~1GB (or CPU) | MIT | per model |
| Whisper STT | 11 | CPU or GPU | MIT | per model |

#### Audio Generation (10 engines, 33 models)

**GroovaMusic Producer** runs locally with a HartsyInference build that includes the GroovaMusic recipe.
The [original release](https://huggingface.co/inclusionAI/GroovaMusic) is for noncommercial academic
research only. Place your copy under `audio/music/GroovaMusic/` in your models folder, keeping the
`groova/` and `msvae/` directories together. Refresh models and choose GroovaMusic Producer.
Enter a description in **Music Style** and lyrics in the main prompt. A blank prompt requests an
instrumental. **Song Length** defaults to 30 seconds when disabled. Output is 48 kHz stereo.

| Engine | Models | VRAM | License | Weights |
| --- | --- | --- | --- | --- |
| ACE Music V1 Flash | 1 | ~5GB (INT8) | ACE Music v1 Flash Community License | per model |
| ACE-Step Music | 9 | ~12GB, ~6GB | Apache 2.0 | per model |
| AudioGen SFX | 1 | ~4GB | CC-BY-NC-4.0 | per model |
| GroovaMusic Producer | 1 | Device dependent | GroovaMusic Academic Research License | local only |
| HeartLib Music | 9 | ~12GB (lazy load) to ~7GB | Apache-2.0 | per model |
| MiniMax Music 3 | 3 | ~10GB to ~22GB | CC-BY-NC-4.0 | per model |
| MusicGen | 3 | ~10GB to ~6GB | CC-BY-NC-4.0 | per model |
| Stable Audio Open Small | 1 | ~3GB | Stability AI Community License | per model |
| YuE Music | 4 | ~16GB (fp16) | Apache-2.0 | per model |
| YuE2 Music | 1 | ~9GB (bf16) | CC-BY-NC-4.0 | per model |

#### Voice Conversion (3 engines, 3 models)

| Engine | Models | VRAM | License | Weights |
| --- | --- | --- | --- | --- |
| GPT-SoVITS | 1 | ~4GB | MIT | per model |
| OpenVoice V2 | 1 | ~2GB | MIT | per model |
| RVC Voice Conversion | 1 | ~4GB | MIT | local only |

#### Audio Processing (2 engines, 4 models)

| Engine | Models | VRAM | License | Weights |
| --- | --- | --- | --- | --- |
| Demucs Separation | 2 | ~2GB | MIT | per model |
| Resemble Enhance | 2 | ~2GB | MIT | per model |

#### Speech-to-Speech (1 engine, 1 model)

| Engine | Models | VRAM | License | Weights |
| --- | --- | --- | --- | --- |
| Haru-4B | 1 (Q8) | ~8GB | Apache-2.0; the VibeVoice acoustic codec is MIT and forbids voice impersonation without consent | per model, then local conversion |

Haru listens and speaks at once, one 133 ms frame at a time. In the Generate tab the Prompt box
holds its character card (who it is; it may be empty), **Conversation Audio** is what it answers, and **Haru Reference Voice** is the voice it speaks with (one speaker,
3 seconds to 3 minutes, a voice you have consent to use). The output is the model's reply, as long as your recording plus **Haru Reply Time**; the words it
spoke are saved in the output's `speech_text` metadata. It is a pretrained base model: it holds a natural conversation but does not follow instructions, call tools
or transcribe you. Only the Q8 build is offered; lower-bit builds are unintelligible. For a live call, open [Voice Agent](#voice-agent).

### Verification status

Models are tested end to end through the SwarmUI API rather than in isolation: generate, decode the returned WAV,
and for speech run a Whisper round trip to compare the transcript against the input text.

[BENCHMARKS.md](BENCHMARKS.md) holds the detailed per model log: measured real time factors, VRAM peaks, word error
rates, and the specific reason for anything that does not work yet. It is a running record with dates on each pass,
so check it rather than assuming a model's state from this table.

The short version as of the most recent passes:

- **Speech to text is uniformly solid.** Every Whisper, Distil-Whisper, Moonshine and streaming variant transcribes
  on GPU at speeds in the faster-whisper reference range, with Moonshine tiny the fastest measured.
- **Most text to speech engines work and are word correct.** Kokoro, Chatterbox, Fish Speech, Kyutai TTS, Pocket
  TTS, Spark-TTS and StyleTTS 2 all produce intelligible, matching speech.
- **A few have caveats worth knowing** before you rely on them: Bark sounds staticy, F5-TTS is correct but slow,
  VibeVoice is a long form model that destabilizes on short prompts, NeuTTS can append a garbled tail, and Dia
  is a dialogue model, not a single-sentence narrator: start with `[S1]` and alternate `[S1]`/`[S2]` per speaker
  turn, and give it roughly 5-20 seconds of speech worth of text; a short single sentence often comes back as
  non-speech rather than silence, confirmed as upstream Dia's own behavior (same input through the reference
  implementation fails the same way), not an engine bug.
- **Piper Joe Medium** runs on CPU. Install it from the model manager to get the US English voice and its configuration.
  The Hartsy preset starts at normal speed. Piper Speed also applies to streamed speech.
- **Music generation works** across ACE-Step, ACE Music V1 Flash, MusicGen, AudioGen, HeartLib, YuE and YuE2, though the large
  autoregressive models are slow on consumer cards. YuE2 shares only its name with YuE: it plans an editable ABC
  score from your style tags and lyrics, then renders it to 48 kHz stereo, and its weights are non-commercial.
  Its duration is a hard token budget at 25 tokens a second, so a song asked for in under about 90 seconds
  usually stops mid-phrase, and the UI says so when that happens.
- **ACE Music V1 Flash** is not ACE-Step: it is another model with another licence. Put the description in **Music
  Style** and the lyrics in the prompt; an empty prompt gives an instrumental. The model chooses the length unless you
  switch on **Song Length** (up to ten minutes). **Write Score First** (off) makes it write an ABC score before the
  music: that cost 4 to 34 s more for a 60 s song and is not a quality switch. **Render Whole Song** (off) renders in
  one piece instead of in windows; it is faster and needs more memory as the song grows. Its music is by
  [ACE Music](https://acemusic.ai): the licence asks you to show that credit with its link, and a service whose main
  purpose is making music from its users' prompts needs a separate licence from ACE Music.

### Measured speed

A sample of recorded figures on an RTX 3060 12GB, warm (model already loaded). RTF is generated audio seconds per
wall second, so above 1.0 is faster than real time. Full tables, rigs and methodology are in
[BENCHMARKS.md](BENCHMARKS.md); these are not re-measured for this README.

| Model | Type | RTF (warm) |
| --- | --- | --- |
| Moonshine tiny | STT | 12.7x |
| Whisper turbo | STT | 5.1x |
| Kokoro | TTS | 4.3x |
| Whisper large-v3 | STT | 3.8x |
| ACE-Step 1.5 turbo | Music | 1.33x |
| Qwen3 TTS 0.6B | TTS | 1.06x |
| Fish Speech 1.5 | TTS | 0.81x |
| Chatterbox | TTS | 0.50x |

The small speech models are launch bound rather than compute bound, so a faster GPU moves them very little.

Voice cloning models require a reference clip and will tell you so rather than guessing. Supply one through the
**Voice Reference** parameter group.

## Wake word listener

AudioLab can hold an always on wake word listener. Voice satellites keep a connection open and stream microphone
audio; the engine scores it for the wake word, transcribes the command that follows, and identifies who spoke.

![The wake word section on the Audio Backend card](Assets/readme/wake-word.png)

**It is off by default.** A SwarmUI install with no voice satellite never binds a port or holds a detection thread.
It lives in the **Wake Word** section of the Audio Backend card, under the engine list, because it is set up
once and then runs headless. Start it there, or set "Start with SwarmUI" to have it start with the server.

Its UI sits on the backend card, but the listener itself is not a backend and does not share that backend's
lifecycle: restarting or disabling the Audio Backend leaves the listener running. It holds its own small CPU
models, so it neither takes the shared generation lock nor competes for VRAM with audio generation.

In **Wake Word**, choose **Install from Hartsy** beside **openWakeWord** for the shared audio
models and the **Hey Jarvis** detector. Install **Silero VAD** to detect the end of speech.
Optional **RNNoise** includes the float weights for wake detection and the INT8 tables for voice
calls. **CAM++** shares one file with IndexTTS. Installing it here downloads only the speaker encoder.
You need both backend and wake word management permissions. Trained words and speaker profiles stay
local. Training also requires local speech models.

Start or restart the listener after installation. Use the Swarm preset selector beside a word to
set its threshold. Use the settings selector for noise suppression and silence duration. Review
the values and choose **Save**. Applying a preset leaves unrelated settings alone.

### Satellites

Satellites connect two ways, with the same wire protocol either way, so firmware only changes transport:

- **Raw TCP** on the configured port, 10800 by default. Turn off "Bind the LAN port" and nothing listens on the LAN.
- **WebSocket**, through the `AudioLabWakeIngest` route. This exists because an HTTPS reverse proxy or tunnel cannot
  carry raw TCP but does carry WebSockets, so a satellite reaches the listener on the same hostname as the web UI.

> **Set the shared secret before exposing this beyond a trusted LAN.** Satellites send it in their hello frame. If
> it is empty the check is disabled, which is fine on a home network, but anyone who can reach the endpoint could
> otherwise stream audio in and read every detection, including transcripts of what was said.

### Server-side voice turns

**Off by default.** Turn on **Server-side turns** and the server runs the whole voice turn itself and sends the
reply back down the socket the satellite already has open, instead of the satellite opening its own connections
to ask the assistant and request speech. Turning it on marks every transcript frame `handled`, so firmware new
enough to read that stands down and waits for the reply on the socket; older firmware does not read the mark and
answers the turn itself as well, so the reply is spoken twice. Turn this on together with firmware that plays
`audio` frames.

With server-side turns on, **Satellite voice mode** picks which implementation runs:

- **Single turn** is the default. A finished transcript comes in, one loopback call asks the
  configured assistant, one synthesized reply goes back out. Each follow-up needs the wake word again; saying it
  again while a reply is still playing barges in on that reply instead of talking over it.
- **Session**: a continuous, VAD-endpointed voice-agent session per satellite -- barge-in by voice activity
  instead of by repeating the wake word, and a call that stays open for a follow-up without it, the same session
  shape the browser-tab [Voice Agent](#voice-agent) uses (answered through LLMAssistant, same shared voice
  models). On a detection the extension **claims** the satellite on the engine's wake listener
  (`WakeService.Claim`): the engine stops running its own wake scoring, capture and transcription for that device
  and hands its decoded audio to the session, while the connection, pings and outbound audio keep working. The
  session queues any command spoken with the wake word and sends replies at 16 kHz on the same socket, one stream
  per turn, flushed on barge-in; status frames follow the session's thinking/speaking state and a final `done`
  closes the call. The claim is released when the call ends: 15 seconds with nothing happening, the device
  going away, an engine release (free memory), or shutdown. A reconnecting satellite is re-claimed and the call
  continues. Tool calls the assistant makes are logged on the server; the satellite protocol has no frame for a
  device action, so they are not forwarded, and they never end the session. If there is no live connection to
  claim, that detection falls back to a single turn with a log line; if another host already holds the claim,
  the detection is left to it (a second voice on the same speaker would be worse).
  Wake words with a `route` are left alone in both modes.

  Session mode starts after the engine has delivered the detection, so with **Transcribe on detection** on
  (the default) the first command after the wake word has already been captured and transcribed by the engine
  and is not heard by the session; turn that setting off for the quickest hand-off, so the session hears the
  command itself. Selected from **Satellite voice mode** in the wake word settings.

### Words and speakers

Train a new wake word from its text in the **Wake Words** group. Training reports recall, false accept rate, false accepts per
hour and a suggested threshold, so you can judge a word before trusting it. Supply real room recordings as negative
audio; with too few negatives the false accept rate is unreliable.

Each word carries its own threshold, smoothing window, refractory period, a route tag, and optionally a required
speaker. Enrolled speakers are listed in the **Speakers** group, and a word can be restricted to one of them.
Enrollment itself is API-only for now: it needs recorded utterances, which `AudioLabWakeEnrollSpeaker` accepts as
base64 clips.

### Consuming detections

Detections are published for other extensions, which is the point of the feature. Each carries `device_id`, `word`,
`score`, `route`, `transcript`, `speaker` and `detected_at`.

- `AudioLabWakeEvents` is a WebSocket that streams them live.
- `AudioLabWakeRecentDetections` returns the recent buffer for consumers that cannot hold a socket open.
- `WakeWordService.Detected` is a plain C# event, for in process consumers that would rather not open a socket back
  into their own process.
- Configured webhook URLs receive a JSON POST per detection.

## Voice Agent

Enable **Show talking avatar** in call settings to put a face on the call indicator for either conversation mode.
Its mouth follows the volume of replies at playback time. It uses no camera or additional model. The setting stays
in the browser. With reduced motion enabled the face stays still.

For LLMAssistant calls, enable **Ask before tool actions** before starting the call. Read-only tools can run
immediately. Other actions show the tool and its arguments with **Allow once** and **Deny**. A request expires
after 90 seconds. Interrupting the turn or ending the call clears pending prompts. This browser setting defaults
to off. If the required voice approval route is missing, update LLMAssistant before using it.

### Live Haru

Install [Haru-4B](https://hartsy.ai/Home?type=models&id=43e17e1b-baa6-45f7-bf16-aef937530e05) from AudioLab's model manager.
AudioLab converts the downloaded weights to Q8 once. Open **Voice Agent**, choose **Haru-4B (local Q8)** and click
**Refresh** if you just installed it. Wear headphones to avoid echo. Optionally describe a character, choose a WAV
with 3–180 seconds of one consenting speaker or let Haru speak first. Press **Start** and wait for **Listening**.

Haru hears your microphone while it speaks. Mute and push-to-talk control what it hears. Only Haru's words appear
in the transcript. The header shows median and p99 compute time per frame and counts of late frames, dropped replies and dropped microphone samples.
A call lasts up to ten minutes. One conversation runs at a time, including recorded replies. **Stop** also cancels
a waiting call. A reconnect starts a new conversation. Microphone data goes to your Swarm server, and the call
runs locally there without contacting hartsy.ai.

### LLMAssistant

The **Voice Agent** main tab in SwarmUI is a live phone-style call running
in your browser: your microphone in, endpointed and transcribed on the server, a reply from your LLM assistant,
and spoken audio back, with barge-in (talk over the reply to interrupt it).

It runs on the engine's `HartsyInference.Voice` package -- the same session shape the phone-call voice agent
uses -- but answers through **LLMAssistant** instead of a local model: every turn is a loopback call to
LLMAssistant's own streaming route on the same SwarmUI process, so your reply comes from your own configured
assistant, its tools, and its permissions. If the model or extension is missing, the tab explains what to
configure before starting a call.

What the call view shows:

- A header with a state pill (Connecting, Warming up, Listening, Thinking, Using a tool, Speaking, Call ended), a call
  timer, and an orb that swells with your microphone while you talk and with the reply while the agent talks.
- The conversation as chat bubbles (you on the right, the agent on the left) with a time on each, and under each
  agent reply how long the turn took: heard, thought, first sound, whole turn. Tool calls appear as collapsible
  rows. Several transcript events for one turn grow one bubble.
- Notices as chips you can dismiss: repeats count up (×2), informational ones leave after a few seconds, errors stay
  until dismissed. A blocked or missing microphone, or a dropped connection, says what happened and what to do next;
  after a dropped call, **Reconnect** starts a fresh one.
- **Mute** silences your microphone without ending the call: the server keeps receiving (silent) audio, so it hears no
  speech, and the orb dims. **Push-to-talk** (a call setting, with a rebindable key, **H** by default) opens the
  microphone only while you hold the key; the header shows "Hold H to talk" and "Talking". The key only counts while a
  call is live and this tab is showing, it is ignored in text fields and with Ctrl, Cmd or Alt, and while it is held
  other page shortcuts do not see it. Mute wins over a held key, and both reset when a call ends.
- **Typed messages**: a text box under the transcript sends a message into the live call. It is answered and spoken like
  something you said, shows up as a "You" bubble, and interrupts a reply that is being spoken (when barge-in is on).
  It needs a call past warm-up; the box is off otherwise. The wire frame is `{ "text": "..." }`, at most 2000 characters.
- **Copy**, **Clear** and **Export** (Markdown, text or JSON, with the raw latency numbers) for the transcript.
- Call settings fold away while a call is live. If you scroll up in a long conversation the view stays where it is
  and **Jump to latest** brings you back.

Call settings:

- **Language model**: the models LLMAssistant reports, with a **Refresh** button for a provider you started after the
  page loaded. With no model (or no LLMAssistant) the tab says why and **Start** stays off until there is one.
- **Assistant**: LLMAssistant's assistants, or its default. **Voice**: every Kokoro voice, grouped by language, with a
  **Preview** button that speaks a short line in the chosen voice (needs the Kokoro model). **System prompt** folds
  away; **Allow barge-in** is on by default.
- Use **Save Swarm preset** to save end-of-turn silence, the selected Kokoro voice and the recognition
  language when the selected models support them. Swarm manages the named presets for your account.
  Use the **Presets** browser to import a Hartsy preset, rename it or delete it. Select it under
  **Swarm preset** in Voice Agent or Wake Word to apply compatible settings. Wake Word requires **Save**
  before changing shared settings. The browser remembers your last call setup. The system prompt,
  assistant, language model and microphone preferences stay out of saved speech presets.

What is pinned per call and what is yours to pick:

- **What hears you and what speaks are yours to pick**, from the models that work as a live call: **Hears you** is
  Whisper tiny.en, base.en, small.en (the default), medium.en, Distil-Whisper large v3.5, or Moonshine tiny or base;
  **Speaks with** is Kokoro (54 voices, the default engine and voice) or Piper (the English voices, light enough for a
  CPU. Joe comes with the Piper package. Other voices need their own local weights and configuration). The `.en` Whisper sizes, Distil-Whisper and Moonshine hear English;
  the four multilingual Whisper sizes (tiny, base, small, medium) hear the **Language** you pick (36 common ones, from
  Whisper's 99). The speech engine speaks its voice's language, so pick a voice to match; the tab says so when the
  language is not English. A call uses one recognizer, one language and one speech
  model, shared by every concurrent call on this server (`HartsyInference.Voice`'s own model set, loaded once and
  kept warm). Choosing a different recognizer, engine or voice while another call is using the loaded ones gets you a
  notice instead of a switch -- the model set is rebuilt only once every call using the old ones has ended. Install Whisper in Audio Backend and Silero VAD in Wake Word before calling. Other speech models (the cloning and music-style ones) are left
  out: they need a reference clip or are too slow to answer a sentence at a time.
- **The language model is yours to pick** per call: an LLMAssistant model and, optionally, a specific assistant
  id and a system prompt override.
- **Barge-in** is on by default; the toggle turns it off for a call that should finish speaking uninterrupted.

Voice calls require a local Silero VAD in the wake folder. They use INT8 RNNoise when available.
Wake detection uses the float denoiser when enabled and installed.

### The wire protocol

`AudioLabVoiceSession` is a WebSocket (permission `audio_process`, same as every other audio route). The first
frame is the call's setup, and everything else streams after it:

```jsonc
// client -> server, first frame
{ "model": "...", "assistantId": "...", "voice": "af_heart", "systemPrompt": "...", "bargeIn": true, "inputRate": 48000,
  "sttModel": "whisper:openai/whisper-small.en", "ttsEngine": "kokoro", "language": "en" }   // the last three are optional; unlisted values are refused,
                                                                                            // and a language other than "en" needs a multilingual sttModel
// client -> server, after that: binary mono PCM16 frames at inputRate, then a final
{ "end": true }
```

```jsonc
// server -> client: binary mono PCM16 reply audio at 24 kHz, each frame prefixed with a 4-byte little-endian
// turn id (0 outside any turn) -- the client uses it to drop queued audio for a turn a `bargein` event named.

// server -> client, JSON events, interleaved with that binary audio:
{ "state": "Listening" }                                   // Listening | Thinking | Speaking | ToolRunning | Warming | Ended
{ "transcript": { "role": "user", "text": "...", "turnId": 1 } }
{ "transcript": { "role": "assistant", "text": "...", "turnId": 1 } }
{ "bargein": { "turnId": 1 } }
{ "tool_call": { "id": "...", "name": "...", "arguments": "...", "turnId": 1 } }
{ "tool_result": { "id": "...", "name": "...", "result": "...", "turnId": 1 } }
{ "notice": "..." }                                         // eg tool calling unavailable for this model; the chosen voice unavailable mid-call
{ "metrics": { "turnId": 1, "kind": "utterance", "voice.stt.ms": 139.2, "voice.llm.ttft_ms": 65.2, "voice.tts.first_chunk_ms": 142.3, "voice.turn.total_ms": 1226.6, "...": "..." } }
{ "error": "..." }
```

## API reference

AudioLab follows SwarmUI's API conventions exactly, so everything in the
[SwarmUI API docs](https://github.com/mcmonkeyprojects/SwarmUI/blob/master/docs/API.md) applies: routes are `POST`
to `(your server)/API/(route)` with JSON in and JSON out, every route except `GetNewSession` needs a `session_id`,
and routes marked WebSocket take a socket and stream progress.

Most responses carry `success`, plus `error` and `error_code` on failure.

### Generating audio

You usually do **not** need these endpoints. The canonical path is Swarm's own `GenerateText2Image`, with the audio
model as `model` and your text as `prompt`. The result lands in output history like any generation:

```bash
# 1. Get a session
curl -s -H "Content-Type: application/json" -d '{}' \
  -X POST http://localhost:7801/API/GetNewSession
# {"session_id":"<ID>", ...}

# 2. Generate speech, exactly like generating an image
curl -s -H "Content-Type: application/json" -X POST http://localhost:7801/API/GenerateText2Image \
  -d '{"session_id":"<ID>","images":1,
       "model":"Audio Models/Kokoro/default",
       "prompt":"As she sells seashells by the seashore."}'
# {"images":["View/local/raw/2026-08-18/....wav"]}
```

The direct endpoints below exist for callers that want base64 audio back instead of a file in history.

```bash
# Text to speech, returning base64 WAV
curl -s -H "Content-Type: application/json" -X POST http://localhost:7801/API/ProcessTTS \
  -d '{"session_id":"<ID>","provider_id":"kokoro_tts",
       "text":"Hello from AudioLab.","voice":"af_heart","volume":0.8,
       "options":{"speed":1.0,"format":"wav"}}'
# {"success":true,"audio_data":"<base64 wav>", ...}

# Speech to text
curl -s -H "Content-Type: application/json" -X POST http://localhost:7801/API/ProcessSTT \
  -d '{"session_id":"<ID>","provider_id":"whisper_stt",
       "audio_data":"<base64 wav>","language":"en-US"}'
# {"success":true,"transcription":"hello from audiolab", ...}
```

#### Word timing

`ProcessSTT` with `"word_timestamps": true` adds `words: [{word, start, end}]` (seconds from the start of the audio) when the
chosen model can time words, and `duration` (the audio's length in seconds). Without the flag `words` is `[]`. Whisper,
Distil-Whisper and Whisper Streaming can; other speech models return an empty list. With
`"align_text": "..."` (which implies `word_timestamps`) the model times that known text (lyrics, a script) instead of transcribing;
it fits one 30 s window, so a longer clip is refused with an error saying so. The text is capped at 20,000 characters.

`AudioLabAlignLyrics` times a vocal clip and keeps the two model choices separate, so either can be swapped for another model:

- With `lyrics`, only the aligner runs (`align_provider_id`, `align_model`; Whisper by default).
- Without them, the transcriber runs (`stt_provider_id`, `stt_model`; it defaults to the aligner). If it times the words itself, those
  are returned (`source: "stt"`); if not, its text is handed to the aligner (`source: "stt+aligned"`, which also needs a clip of 30 s or
  less). Given lyrics, `source` is `"aligned"`. An aligner that cannot time words fails with `error_code: "no_word_timing"`.
- `audio_data` is capped at 64 MB of base64, like `ProcessAudio`. The response carries `text` (the lyrics given, or the transcript),
  not `transcription` as `ProcessSTT` does.

```bash
curl -s -H "Content-Type: application/json" -X POST http://localhost:7801/API/AudioLabAlignLyrics \
  -d '{"session_id":"<ID>","audio_data":"<base64 wav>","lyrics":"hold on let go","align_model":"base"}'
# {"success":true,"source":"aligned","text":"hold on let go","words":[{"word":"hold","start":0.0,"end":0.5}, ...],"duration":12.3}
```

Voice cloning engines take `reference_audio` (base64 WAV) and, where the model needs it, `ref_text` alongside the
usual `ProcessTTS` fields.

Fish Audio Drama 3 (`fishaudio_drama3_tts`) also takes, through `ProcessAudio` args, a `references` list for several voices
(one per `<|speaker:N|>`, in order) and a `history` of earlier turns. Each entry is `{"text": ..., "audio": "<base64 wav>"}`
(a reference: its exact transcript and clip) or `{"text": ..., "codes": [[...], ...]}`. Its result carries the take's `turns`
in the second form: send them back as `history` with a changed `[cue]` in the text to revise the take. On the Generate tab the
same turns are saved in the output's `speech_turns` metadata, and the "Drama 3 History" parameter takes them back.

#### Speech to speech

`AudioLabDuplexOptions` lists the model, whether it is installed, every knob with its default and range, the frame length and the limits, and loads nothing.
`AudioLabDuplexSession` takes a Swarm WebSocket handshake with `inputRate` in Hz (8000–96000, divisible by 50)
and the optional model, card, voice and sampling fields below. Wait for `{"state":"listening"}` and buffer
`leadMs` before playback. Send mono PCM16 little-endian messages (20 ms recommended) and receive 24 kHz PCM16
with a four-byte little-endian zero turn ID. JSON messages carry state, `haruText` fragments with frame indices,
`haruStats` or errors. Send `{"end":true}` to hang up.

`AudioLabDuplexRespond` plays a recording to the model as a conversation and returns its reply; `ProcessAudio` with `provider_id: haru_s2s` takes the same fields in `args`.

```bash
curl -s -H "Content-Type: application/json" -X POST http://localhost:7801/API/AudioLabDuplexRespond \
  -d '{"session_id":"<ID>","user_audio":"<base64 wav>","card":"","reference_audio":"<base64 wav, optional>",
       "temperature":0.7,"top_k":25,"guidance":1.5,"speak_first":false,"tail_seconds":10,"seed":1,"stereo":false}'
# {"success":true,"audio_data":"<base64 wav, 24 kHz>","text":"<what the model said>","duration":14.4,"frames":108,"median_frame_ms":59.1,"max_frame_ms":86.8,...}
```

`stereo` returns your recording on the left channel and the model on the right. A recording may run up to 10 minutes (`max_frames` 4,500), and `tail_seconds` defaults to 10. The first call after an install converts the weights if the install did not.

### Routes

| Route | Kind | Permission | Parameters |
| --- | --- | --- | --- |
| `ProcessTTS` | POST | `audio_process` | `provider_id`, `text`, `voice`, `language`, `volume`, `options`, `reference_audio`, `ref_text` |
| `ProcessSTT` | POST | `audio_process` | `provider_id`, `model`, `audio_data`, `language`, `task`, `word_timestamps`, `align_text`, `options` |
| `AudioLabAlignLyrics` | POST | `audio_process` | `audio_data`, `lyrics`, `language`, `stt_provider_id`, `stt_model`, `align_provider_id`, `align_model` |
| `AudioLabTranscribeScore` | POST | `audio_process` | `audio_data` (mono 24 kHz WAV), `provider_id`, `model` |
| `AudioLabPlanScore` | POST | `audio_process` | `style`, `lyrics`, `duration`, `seed`, `cot`, `abc`, `budget_only` |
| `ProcessAudio` | POST | `audio_process` | `provider_id`, `args` |
| `AudioLabDuplexOptions` | POST | `audio_check_status` | none |
| `AudioLabDuplexSession` | WebSocket | `audio_process` | `inputRate`, `model`, `card`, `reference_audio`, `guidance`, `temperature`, `top_k`, `top_p`, `repetition_penalty`, `eop_bias`, `speak_first`, `max_frames`, `seed` |
| `AudioLabDuplexRespond` | POST | `audio_process` | `user_audio`, `model`, `card`, `reference_audio`, `guidance`, `temperature`, `top_k`, `top_p`, `repetition_penalty`, `eop_bias`, `speak_first`, `max_frames`, `seed`, `tail_seconds`, `stereo` |
| `AudioLabListEngines` | POST | `audio_check_status` | none |
| `AudioLabInstallEngine` | WebSocket | `audio_manage_backends` | `provider_id`, `model_id` |
| `AudioLabInstallAllModels` | WebSocket | `audio_manage_backends` | `provider_id` |
| `AudioLabUninstallEngine` | POST | `audio_manage_backends` | `provider_id`, `delete_weights`, `model_id` |
| `AudioLabRemoveAllModels` | POST | `audio_manage_backends` | `provider_id` |
| `AudioLabWakeStatus` | POST | `audio_wake_listen` | none |
| `AudioLabWakeEvents` | WebSocket | `audio_wake_listen` | none |
| `AudioLabWakeRecentDetections` | POST | `audio_wake_listen` | none |
| `AudioLabWakeListWords` | POST | `audio_wake_listen` | none |
| `AudioLabWakeListSpeakers` | POST | `audio_wake_listen` | none |
| `AudioLabWakeIngest` | WebSocket | `audio_wake_listen` | satellite protocol frames |
| `AudioLabWakeGetSettings` | POST | `audio_wake_manage` | none |
| `AudioLabWakeSaveSettings` | POST | `audio_wake_manage` | `settings` |
| `AudioLabWakeStart` | POST | `audio_wake_manage` | none |
| `AudioLabWakeStop` | POST | `audio_wake_manage` | none |
| `AudioLabWakeConfigureWord` | POST | `audio_wake_manage` | `word`, `threshold`, `smoothing_window`, `refractory_seconds`, `route`, `required_speaker` |
| `AudioLabWakeTrainWord` | WebSocket | `audio_wake_manage` | `phrase`, `voices`, `negative_phrases`, `negative_audio`, `epochs` |
| `AudioLabWakeEnrollSpeaker` | POST | `audio_wake_manage` | `name`, `clips` (array of base64 WAV), `phrase` |
| `AudioLabWakeRemoveSpeaker` | POST | `audio_wake_manage` | `name` |
| `AudioLabVoiceSession` | WebSocket | `audio_process` | setup frame `model`, `assistantId`, `voice`, `systemPrompt`, `bargeIn`, `inputRate`, then binary PCM16 audio |

Reacting to wake detections from your own code is a WebSocket to `AudioLabWakeEvents`. It sends
`{"subscribed":true, ...}` on connect, then one `{"detection":{...}}` per hit, with a `{"keepalive":true}` every 30
seconds so an idle feed is not mistaken for a dead one.

## Permissions

AudioLab registers its permissions in an **AudioLab** group, so you can grant them per role under
`Server` > `Users`.

| Permission | Default | Covers |
| --- | --- | --- |
| `audio_process` | Power users | Running audio providers and Voice Agent calls |
| `audio_manage_backends` | Power users | Installing and removing engines and model weights |
| `audio_check_status` | Power users | Listing engines and reading provider status |
| `audio_wake_listen` | Users | Reading wake status and subscribing to detections |
| `audio_wake_manage` | Power users | Starting and stopping the listener, training words, enrolling speakers |

`audio_wake_listen` is deliberately the lower bar: it is the permission another extension needs in order to react
to wake events.

## Network connections

Per SwarmUI's extension standards, here is every outbound connection AudioLab makes and why:

| Connection | When | Avoidable |
| --- | --- | --- |
| **hartsy.ai**, **storage.hartsy.ai** | Explicit model install or repair | Yes, use local files |
| **raw.githubusercontent.com** | Download the selected AudioLab installer in the browser and verify its integrity | Yes, skip the installer |
| **127.0.0.1:5280** | Open the independent desktop or send a selected audio file to it in the browser | Yes, skip Open and Send |
| **Webhook URLs you configure** | One JSON POST per wake detection | Yes, leave the webhook list empty, which is the default |

No telemetry, no analytics, no update pings, no ads.

## Roadmap

Known and planned, so you can tell missing from broken:

- **RealtimeSTT** needs a C# engine implementation.
- **AuK editing.** Only AuK text-to-speech ships; a separate AuK editing provider is not built yet.
- **Voice cloning for a few engines** (Chatterbox, Fish Speech, NeuTTS, Spark-TTS) is waiting on encoder support; the
  default voice works meanwhile. Fish Speech refuses a reference clip rather than ignoring it.
- **Performance.** The large autoregressive music models are slow on consumer GPUs and are an active optimization
  target. See BENCHMARKS.md for measured numbers.
- **LLM assisted music metadata.** ACE-Step's planner parameters exist but wait on SwarmUI's `AbstractLLMBackend`.

## Troubleshooting

**An engine says it is not installed but you installed it.** Its weights are not on disk any more, most likely
freed manually. AudioLab resets it to not installed and tells you; reinstall from the backend card.

**Changing the Device setting did nothing.** The audio engine is built once per process. Restart SwarmUI.

**A model refuses with a specific message about a missing front end.** That is an engine side gate, not a bug in
your setup. See [Roadmap](#roadmap); it will start working when the engine gains the piece it names.

**Changes to the extension are not showing up.** Extensions are compiled. Restarting SwarmUI is not enough on its
own unless you launch with a `launch-dev` script; otherwise run the `update` script.

**Out of memory when switching between large models.** AudioLab evicts other providers under memory pressure, but
host RAM, not VRAM, is usually the limit with multi gigabyte models. Close other heavy processes.

**Out of VRAM after generating an image or video.** SwarmUI has priority on a shared GPU. AudioLab leaves
other backends' models in place. A backend that looks idle can already be selected for a generation. If
the audio engine runs out of memory, wait until enough GPU memory is free or choose a smaller audio model.
**Unload Idle Models After Minutes** controls the release of AudioLab's own idle models.

## License and credits

MIT. See [LICENSE](LICENSE).

Built by [Hartsy AI](https://github.com/HartsyAI) on top of [SwarmUI](https://github.com/mcmonkeyprojects/SwarmUI)
by mcmonkey, and the [HartsyInference](https://www.nuget.org/packages/HartsyInference) engine.

Each model carries its own upstream license, shown on its card in the engine manager and in the tables above.
Several are non commercial (F5-TTS, Fish Speech); check before shipping anything built with them.
