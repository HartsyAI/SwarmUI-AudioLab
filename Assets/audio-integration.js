/**
 * AudioLab Feature Handler for SwarmUI
 * Integrates audio processing models with SwarmUI's Generate tab feature system.
 * Mirrors the pattern from SwarmUI-API-Backends/Assets/api-backends.js.
 */

// Generate needs the flags synchronously, before any management API has loaded. Keys are model classes.
// Variant rows intentionally narrow the capabilities of their provider (e.g. ACE-Step turbo omits CFG).
let audioLabModelFlags = {
    "ace-step-1_5": ["audiolab_audiogen", "acestep_music_params", "acestep_cfg_params", "acestep_lm_params", "acestep_task_params", "music_instrumental_param"],
    "acemusicflash_music": ["audiolab_audiogen", "acemusicflash_music_params", "music_style_params", "music_length_param"],
    "acestep_music_turbo": ["audiolab_audiogen", "acestep_music_params", "acestep_lm_params", "acestep_task_params", "music_instrumental_param"],
    "audiogen_sfx": ["audiolab_audiogen", "audiocraft_sampling"],
    "controlfoley_sfx": ["audiolab_audiogen", "controlfoley_sfx_params"],
    "groovamusic_music": ["audiolab_audiogen", "music_style_params", "music_length_param"],
    "heartlib_music": ["audiolab_audiogen", "heartlib_music_params"],
    "minimax-music-3": ["audiolab_audiogen", "minimax_music3_params"],
    "musicgen_music": ["audiolab_audiogen", "audiocraft_sampling"],
    "stableaudio_music": ["audiolab_audiogen", "stableaudio_music_params"],
    "yue-2": ["audiolab_audiogen", "yue2_music_params"],
    "yue_music": ["audiolab_audiogen", "yue_music_params"],
    "demucs_fx": ["audiolab_audioproc", "demucs_fx_params"],
    "deformer_fx": ["audiolab_audioproc", "deformer_fx_params"],
    "resemble_enhance_fx": ["audiolab_audioproc", "resemble_enhance_fx_params"],
    "gptsovits_clone": ["audiolab_clone", "gptsovits_clone_params"],
    "openvoice_clone": ["audiolab_clone"],
    "rvc_clone": ["audiolab_clone", "rvc_clone_params"],
    "haru_s2s": ["audiolab_s2s", "haru_s2s_params"],
    "distilwhisper_stt": ["audiolab_stt"],
    "kyutaistt_stt": ["audiolab_stt"],
    "moonshine_stt": ["audiolab_stt"],
    "moonshinestreaming_stt": ["audiolab_stt"],
    "realtimestt_stt": ["audiolab_stt"],
    "sheetsage2": ["audiolab_stt", "sheetsage2_params"],
    "whisper_stt": ["audiolab_stt", "whisper_stt_params"],
    "whisperstreaming_stt": ["audiolab_stt"],
    "auk_tts": ["audiolab_tts", "auk_tts_params", "tts_voice_ref"],
    "bark_tts": ["audiolab_tts", "bark_tts_params"],
    "breeze_tts": ["audiolab_tts", "breeze_tts_params", "tts_voice_ref"],
    "chatterbox_tts": ["audiolab_tts", "chatterbox_tts_params", "tts_sampling"],
    "cosyvoice_tts": ["audiolab_tts", "cosyvoice_tts_params", "tts_voice_ref", "tts_streaming"],
    "csm_tts": ["audiolab_tts", "csm_tts_params", "tts_sampling", "tts_streaming"],
    "dia_tts": ["audiolab_tts", "dia_tts_params", "tts_sampling"],
    "f5_tts": ["audiolab_tts", "f5_tts_params", "tts_voice_ref"],
    "fishaudio_drama3_tts": ["audiolab_tts", "fishaudio_drama3_tts_params", "tts_voice_ref", "tts_streaming"],
    "fishaudio_tts": ["audiolab_tts", "tts_voice_ref"],
    "fishspeech_tts": ["audiolab_tts", "fishspeech_tts_params"],
    "hurston_tts": ["audiolab_tts", "hurston_tts_params", "tts_streaming"],
    "indextts2_tts": ["audiolab_tts", "indextts2_tts_params", "tts_voice_ref"],
    "indextts_tts": ["audiolab_tts", "tts_voice_ref"],
    "kokoro_tts": ["audiolab_tts", "kokoro_tts_params", "tts_streaming"],
    "kyutaitts_tts": ["audiolab_tts", "kyutaitts_tts_params", "tts_streaming"],
    "melotts_tts": ["audiolab_tts", "melotts_tts_params"],
    "neutts_tts": ["audiolab_tts", "tts_voice_ref"],
    "orpheus_tts": ["audiolab_tts", "orpheus_tts_params", "tts_sampling", "tts_streaming"],
    "piper_tts": ["audiolab_tts", "piper_tts_params", "tts_streaming"],
    "pockettts_tts": ["audiolab_tts", "pockettts_tts_params"],
    "qwen3_tts": ["audiolab_tts", "qwen3tts_tts_params"],
    "qwen3_tts_clone": ["audiolab_tts", "qwen3tts_tts_params", "tts_voice_ref"],
    "qwen3_tts_custom": ["audiolab_tts", "qwen3tts_tts_params", "qwen3tts_speaker_params", "qwen3tts_instruct_params"],
    "qwen3_tts_design": ["audiolab_tts", "qwen3tts_tts_params", "qwen3tts_instruct_params"],
    "sparktts_tts": ["audiolab_tts", "sparktts_create_params"],
    "styletts2_tts": ["audiolab_tts", "styletts2_tts_params", "tts_voice_ref", "styletts2_clone_params"],
    "vibevoice_tts": ["audiolab_tts", "vibevoice_tts_params", "tts_voice_ref", "tts_streaming"],
    "zipvoice_tts": ["audiolab_tts", "zipvoice_tts_params", "tts_voice_ref"],
    "zonos_tts": ["audiolab_tts", "zonos_tts_params", "tts_voice_ref"]
};

const AudioLabConfig = {
    // Only extension flags belong in the remove list. Core controls text2audio and audio_ace_inputs.
    allAudioFlags: [...new Set(['audiolab_output', 'audiolab_duration', ...Object.values(audioLabModelFlags).flat()])],

    /** Class ids whose compat class core grants `text2audio` to, so core's Text2Audio Duration renders for them
     *  and AudioLab's own Max Duration must not. 'acestep_music_turbo' is ours but sits under core's
     *  ace-step-1_5 compat, and core grants by COMPAT class, so it belongs here too. */
    coreDurationArchs: ['ace-step-1_5', 'acestep_music_turbo', 'minimax-music-3', 'yue-2'],

    /** Core image params to hide when an audio model is selected. */
    coreParamsToHide: [
        'steps', 'cfgscale', 'width', 'height', 'sidelength', 'aspectratio',
        'batchsize', 'initimage', 'initimagecreativity', 'initimageresettonorm',
        'initimagenoise', 'maskimage', 'maskblur', 'maskgrow', 'maskshrinkgrow',
        'useinpaintingencode', 'initimagerecompositemask', 'unsamplerprompt', 'zeronegative',
        'seamlesstileable', 'cascadelatentcompression', 'sdtextencs',
        'fluxguidancescale', 'fluxdisableguidance', 'clipstopatlayer',
        'vaetilesize', 'vaetileoverlap', 'removebackground', 'automaticvae',
        'modelspecificenhancements'
    ],

    /** Core parameter groups that are image-only. */
    coreGroupsToHide: [
        'resolution',
        'refineupscale',
        'controlnet',
        'swarminternal',
        'advancedvideo',
        'videoextend',
        'advancedmodeladdons',
        'magicpromptautoenable',
        'dynamicthresholding',
        'regionalprompting',
        'segmentrefining',
        'segmentparamoverrides',
        'advancedsampling',
        'initimage',
        'freeu',
        'texttovideo',
        'alternateguidance',
        'sampling',
        'variation'
    ],

    /** Image-only feature flags incompatible with audio models. */
    incompatibleFlags: [
        'sampling', 'zero_negative', 'refiners', 'controlnet', 'variation_seed',
        'video', 'autowebui', 'comfyui', 'frameinterps', 'ipadapter', 'sdxl',
        'dynamic_thresholding', 'cascade', 'sd3', 'flux-dev', 'seamless',
        'freeu', 'teacache', 'text2video', 'yolov8', 'aitemplate', 'sdcpp'
    ],

    /** True when this param sits in, or under, a group that is meaningless for audio models. */
    inHiddenGroup(param) {
        for (let group = param.group; group; group = group.parent) {
            if (this.coreGroupsToHide.includes(group.id)) {
                return true;
            }
        }
        return false;
    },

    /** Check if the given architecture is an AudioLab model. */
    isAudioModel(arch) {
        return Object.hasOwn(audioLabModelFlags, arch);
    }
};

/** Controls parameter visibility for audio models via SwarmUI's feature flag system. */
featureSetChangers.push(() => {
    if (!gen_param_types) {
        return [[], []];
    }

    const curArch = currentModelHelper.curArch;
    const isAudioModel = AudioLabConfig.isAudioModel(curArch);

    if (!isAudioModel) {
        // Only ever add/remove flags AudioLab owns. Removes are applied after adds, so returning a core flag
        // here would undo core's own grant of it.
        return [[], AudioLabConfig.allAudioFlags.slice()];
    }

    let activeSet = new Set(audioLabModelFlags[curArch]);
    // Mirrors DynamicAudioBackend: every non-STT provider advertises the output-format flag.
    if (!activeSet.has('audiolab_stt')) {
        activeSet.add('audiolab_output');
    }
    // Our Max Duration only for families that have no other length control: core's, or the optional Song Length.
    if (activeSet.has('audiolab_audiogen') && !AudioLabConfig.coreDurationArchs.includes(curArch) && !activeSet.has('music_length_param')) {
        activeSet.add('audiolab_duration');
    }
    const otherAudioFlags = AudioLabConfig.allAudioFlags.filter(f => !activeSet.has(f));
    const removeFlags = [...AudioLabConfig.incompatibleFlags, ...otherAudioFlags];
    const addFlags = ['prompt', ...activeSet];

    return [addFlags, removeFlags];
});

/**
 * Hides core's image-only params when an audio model is selected.
 *
 * This is core's own seam for "extra logic for showing/hiding specific params", and it runs after core has
 * already decided visibility from the real feature flags. Setting `dataset.disabled` is what actually matters:
 * `isParamEnabled` reads it, so a param hidden here is also left out of the generation request.
 *
 * It replaces an older approach that overwrote `param.feature_flag` on the shared `gen_param_types` objects and
 * stashed the original alongside. That state is global — API-Backends and the HartsyInference backend patch the
 * same field — and a param caught by BOTH lists below had its second stash capture the first's sentinel, so
 * switching back to an image model restored the sentinel and hid Width/Height and the whole Init Image group
 * until the page was reloaded. Nothing is stashed here, so there is nothing to restore and nothing to collide.
 */
hideParamCallbacks.push((groups) => {
    if (typeof gen_param_types == 'undefined' || !gen_param_types) {
        return;
    }
    if (!AudioLabConfig.isAudioModel(currentModelHelper.curArch)) {
        return;
    }
    for (const param of gen_param_types) {
        if (!AudioLabConfig.coreParamsToHide.includes(param.id) && !AudioLabConfig.inHiddenGroup(param)) {
            continue;
        }
        const elem = document.getElementById(`input_${param.id}`);
        const box = elem ? findParentOfClass(elem, 'auto-input') : null;
        if (!box) {
            continue;
        }
        const wasVisible = box.style.display != 'none';
        if (!box.dataset.visible_controlled) {
            box.style.display = 'none';
        }
        box.dataset.disabled = 'true';
        if (!wasVisible) {
            continue;
        }
        // Core counted this param toward its groups before calling us; take it back out, or the group header
        // stays open around nothing and its altered-count badge overstates.
        const toggler = document.getElementById(`input_${param.id}_toggle`);
        const wasAltered = toggler ? toggler.checked : `${getInputVal(elem)}` != `${param.default}`;
        for (let group = param.group; group; group = group.parent) {
            const groupData = groups[group.id];
            if (!groupData) {
                continue;
            }
            groupData.visible = Math.max(0, groupData.visible - 1);
            if (wasAltered) {
                groupData.altered = Math.max(0, groupData.altered - 1);
            }
        }
    }
});

/** Auto-play queue for streaming TTS chunks. Uses the Web Audio API (AudioContext + decodeAudioData +
 * AudioBufferSourceNode.start(scheduledTime)) instead of chaining discrete <audio> elements on their 'ended'
 * event — each <audio> element carries its own decode/startup latency, which is exactly the audible seam a
 * "streaming" player shouldn't have. Scheduling every chunk against a running nextStartTime cursor (start it the
 * instant the previous chunk's audio ends, not when its 'ended' EVENT fires) is what makes this gapless. */
const AudioStreamPlayer = {
    /** @type {AudioContext|null} */
    ctx: null,
    /** @type {boolean} */
    active: false,
    /** @type {number} AudioContext-clock time the next scheduled chunk should start at. */
    nextStartTime: 0,
    /** @type {AudioBufferSourceNode[]} currently scheduled/playing sources, for stop(). */
    scheduled: [],
    /** @type {Promise<void>} serializes fetch+decode+schedule so out-of-order decode completion (chunk 2's
     * network/decode finishing before chunk 1's) can never schedule chunks out of order. */
    chain: Promise.resolve(),

    /** Reset state and prepare for a new streaming session. */
    start() {
        this.stop();
        this.active = true;
        this.chain = Promise.resolve();
        this.nextStartTime = 0;
        if (!this.ctx || this.ctx.state === 'closed') {
            this.ctx = new (window.AudioContext || window.webkitAudioContext)();
        }
        if (this.ctx.state === 'suspended') {
            // Called from doGenerate's synchronous call chain (a button click), so this is still within the
            // user-gesture window autoplay policies require.
            this.ctx.resume().catch(err => console.warn('[audiolab] AudioContext resume failed:', err.message));
        }
        console.log('[audiolab] Stream playback started');
    },

    /** Queues a chunk's fetch+decode+schedule onto the serialization chain; begins playback the instant the
     * previous chunk's scheduled end time, not whenever this chunk happens to finish decoding. */
    enqueue(dataUrl) {
        if (!this.active) return;
        this.chain = this.chain.then(() => this._decodeAndSchedule(dataUrl))
            .catch(err => console.warn('[audiolab] Stream chunk failed:', err.message));
    },

    /** Fetches (a no-network no-op for the data: URIs these chunks actually arrive as), decodes, and schedules
     * one chunk to start exactly when the previous one's audio ends. Bails silently at every await point once
     * playback has been stopped, so a decode already in flight when stop() is called can't schedule late audio. */
    async _decodeAndSchedule(dataUrl) {
        if (!this.active || !this.ctx) return;
        const response = await fetch(dataUrl);
        const bytes = await response.arrayBuffer();
        if (!this.active) return;
        const buffer = await this.ctx.decodeAudioData(bytes);
        if (!this.active) return;
        const source = this.ctx.createBufferSource();
        source.buffer = buffer;
        source.connect(this.ctx.destination);
        const startAt = Math.max(this.nextStartTime, this.ctx.currentTime);
        source.start(startAt);
        this.nextStartTime = startAt + buffer.duration;
        this.scheduled.push(source);
        source.addEventListener('ended', () => {
            const idx = this.scheduled.indexOf(source);
            if (idx >= 0) this.scheduled.splice(idx, 1);
        });
    },

    /** Stop playback: cuts every currently-scheduled source and drops the queue. In-flight fetch/decode calls
     * check `active` on their next await and become no-ops instead of scheduling after this point. */
    stop() {
        this.active = false;
        for (const source of this.scheduled) {
            try { source.stop(); } catch { /* already ended/stopped */ }
        }
        this.scheduled = [];
        this.nextStartTime = 0;
    }
};

/** Hook into doGenerate + internalHandleData for streaming audio playback. */
/**
 * Wraps the generate handler so streamed TTS chunks play as they arrive.
 *
 * Core exposes no hook for this (there is no equivalent of hideParamCallbacks or backendsRevisedCallbacks on
 * the generate handler), so the two methods are wrapped in place. Waiting for the handler by polling a frame at
 * a time rather than guessing a delay: a fixed timeout either fired before the page was ready on a slow load,
 * silently installing nothing, or made everyone else wait for the slowest case.
 */
function audioLabInstallGenerateHooks(attemptsLeft = 600) {
    const handler = typeof mainGenHandler !== 'undefined' ? mainGenHandler
                  : typeof genHandler !== 'undefined' ? genHandler : null;
    if (!handler) {
        if (attemptsLeft > 0) {
            requestAnimationFrame(() => audioLabInstallGenerateHooks(attemptsLeft - 1));
        }
        else {
            console.warn('[audiolab] No generate handler found, streaming hooks not installed');
        }
        return;
    }

    const origDoGenerate = handler.doGenerate.bind(handler);
    handler.doGenerate = function(input_overrides = {}, input_preoverrides = {}, postCollectRun = null) {
        const curArch = currentModelHelper.curArch;
        if (AudioLabConfig.isAudioModel(curArch)) {
            if (audioLabModelFlags[curArch].includes('audiolab_tts')) {
                // StreamChunkSize is a string dropdown ("off"/"word"/"phrase"/"sentence"/"paragraph"), not a
                // number — parseInt(...) > 0 was always NaN > 0 = false here, so the player never actually
                // started. Match the C# gate (DynamicAudioBackend.GenerateLive: chunkMode != "off") exactly.
                const streamParam = document.getElementById('input_streamchunksize');
                if (streamParam && streamParam.value && streamParam.value !== 'off') {
                    AudioStreamPlayer.start();
                }
            }
        }
        return origDoGenerate(input_overrides, input_preoverrides, postCollectRun);
    };

    const origHandleData = handler.internalHandleData.bind(handler);
    handler.internalHandleData = function(data, images, discardable, timeLastGenHit, actualInput, socketId, socket, isPreview, batch_id) {
        if (data.image && AudioStreamPlayer.active) {
            const batchIdx = parseInt(data.batch_index);
            if (batchIdx < 0 && isAudioExt(data.image)) {
                AudioStreamPlayer.enqueue(data.image);
            }
        }
        if (data.socket_intention === 'close') {
            AudioStreamPlayer.stop();
        }
        return origHandleData(data, images, discardable, timeLastGenHit, actualInput, socketId, socket, isPreview, batch_id);
    };

    console.log('[audiolab] Streaming audio hooks installed');
}
audioLabInstallGenerateHooks();

// Run the first pass once the param list exists, rather than at a guessed moment after load.
function audioLabInitialParamPass(attemptsLeft = 600) {
    if (typeof gen_param_types == 'undefined' || !gen_param_types) {
        if (attemptsLeft > 0) {
            requestAnimationFrame(() => audioLabInitialParamPass(attemptsLeft - 1));
        }
        return;
    }
    reviseBackendFeatureSet();
    hideUnsupportableParams();
}
audioLabInitialParamPass();

/** Category display order and labels for the engine manager UI. */
const ENGINE_CATEGORIES = [
    { key: 'TTS', label: 'Text-to-Speech' },
    { key: 'STT', label: 'Speech-to-Text' },
    { key: 'AudioGeneration', label: 'Audio Generation' },
    { key: 'VoiceConversion', label: 'Voice Conversion' },
    { key: 'AudioProcessing', label: 'Audio Processing' },
    { key: 'SpeechToSpeech', label: 'Speech-to-Speech' }
];

let audioLabEngineData = null;
let audioLabRetryTimer = null;
let audioLabRetriesLeft = 10;

/** Backend states that can still become RUNNING on their own. Anything else (ERRORED, DISABLED, ...) will
 * not fix itself, so polling it forever just spams the API. */
const AUDIOLAB_TRANSIENT_STATES = ['LOADING', 'WAITING'];

/** Loads engine list from the API and caches it. Retries a bounded number of times while the backend is
 * still coming up. */
function audioLabLoadEngines(callback) {
    genericRequest('AudioLabListEngines', {}, data => {
        if (!data.success) {
            console.error('[audiolab] Failed to load engines:', data);
            return;
        }
        audioLabEngineData = data.engines;
        if (callback) callback(data.engines);
        const status = data.backend_status;
        if (!status || status === 'RUNNING') {
            audioLabRetriesLeft = 10;
            return;
        }
        if (!AUDIOLAB_TRANSIENT_STATES.includes(status) || audioLabRetriesLeft <= 0) {
            console.log(`[audiolab] Backend status: ${status}, no longer retrying.`);
            return;
        }
        if (!audioLabRetryTimer) {
            audioLabRetriesLeft--;
            console.log(`[audiolab] Backend status: ${status}, will retry in 3s`);
            audioLabRetryTimer = setTimeout(() => {
                audioLabRetryTimer = null;
                audioLabRefreshEngineManager();
            }, 3000);
        }
    });
}

/** Renders the engine manager section into the given container element. */
function audioLabRenderEngineManager(container, engines) {
    container.innerHTML = '';
    container.appendChild(AudioLabInstaller.controls());
    let header = createDiv(null, 'audiolab-engine-section-header');
    header.innerHTML = `<b>${translate('Available Engines')}</b>`;
    container.appendChild(header);

    for (const cat of ENGINE_CATEGORIES) {
        const catEngines = engines.filter(e => e.category === cat.key);
        if (catEngines.length === 0) continue;

        // Count only engines you can actually install, so the tally doesn't include disabled cards.
        const usable = catEngines.filter(e => e.available);
        const installedCount = usable.filter(e => e.installed).length;
        const countLabel = usable.length > 0 ? ` (${installedCount}/${usable.length} ${translate('installed')})` : ` (${catEngines.length})`;
        const catGroup = createDiv(null, 'audiolab-cat-group');
        const catHeader = createDiv(null, 'audiolab-cat-header');
        const arrow = document.createElement('span');
        arrow.className = 'audiolab-cat-arrow';
        arrow.innerHTML = '&#x2B9F;';
        catHeader.appendChild(arrow);
        const label = document.createElement('span');
        // Translated at render time, not in ENGINE_CATEGORIES, so a language switch picks it up on refresh.
        label.innerText = translate(cat.label);
        catHeader.appendChild(label);
        const count = document.createElement('span');
        count.style.cssText = 'color:var(--text-soft);font-weight:normal;font-size:0.85em';
        count.innerText = countLabel;
        catHeader.appendChild(count);
        catHeader.addEventListener('click', () => {
            catGroup.classList.toggle('collapsed');
        });
        // Start collapsed by default
        catGroup.classList.add('collapsed');
        catGroup.appendChild(catHeader);

        // Card grid body
        const catBody = createDiv(null, 'audiolab-cat-body');
        for (const engine of catEngines) {
            catBody.appendChild(audioLabBuildEngineCard(engine));
        }
        catGroup.appendChild(catBody);
        container.appendChild(catGroup);
    }
}

/** Builds a single engine card element. */
function audioLabBuildEngineCard(engine) {
    const card = createDiv(null, 'audiolab-engine-card');
    if (!engine.available) card.classList.add('incompatible');

    const cardHeader = createDiv(null, 'audiolab-engine-card-header');
    const status = createDiv(null, 'audiolab-engine-status-dot');
    if (!engine.available) {
        status.style.backgroundColor = 'var(--backend-disabled)';
        // Server-supplied note or our own fallback: translated here, so no class="translate" on this one.
        status.title = engine.unavailable_note || translate('Not available');
    } else if (engine.installed) {
        status.style.backgroundColor = 'var(--backend-running)';
        status.title = translate('Installed');
    } else {
        status.style.backgroundColor = 'var(--backend-idle)';
        status.title = translate('Not installed');
    }
    cardHeader.appendChild(status);
    const nameSpan = document.createElement('span');
    nameSpan.className = 'audiolab-engine-name';
    nameSpan.innerText = engine.name;
    cardHeader.appendChild(nameSpan);
    card.appendChild(cardHeader);

    let models = engine.models || [];
    if (models.length) {
        let meta = createDiv(null, 'audiolab-engine-meta');
        let desc = createDiv(null, 'audiolab-engine-desc');
        if (models.length == 1) {
            meta.innerText = audioLabModelDetails(models[0]);
            desc.innerText = models[0].description || '';
        }
        else {
            meta.innerText = translate('Models') + ' (' + models.length + ')';
            desc.innerText = models.map(m => m.name).join(' · ');
        }
        card.appendChild(meta);
        card.appendChild(desc);
    }

    const footer = createDiv(null, 'audiolab-engine-card-footer');
    if (!engine.available) {
        const note = document.createElement('span');
        note.style.cssText = 'color:var(--text-soft);font-size:0.8em;margin-right:auto';
        note.innerText = engine.unavailable_note || translate('Not available yet');
        footer.appendChild(note);
    } else if (engine.installed) {

        // Checkpoint engines can hold several variants, so let the user add or remove individual models.
        // These footer buttons carry class="translate" and are swept once below: each is written here and
        // never reassigned, so there is no direct assignment for a later sweep to clobber.
        const perModel = (engine.models || []).length > 0;
        if (perModel) {
            const manageBtn = document.createElement('button');
            manageBtn.className = 'basic-button btn-primary translate';
            manageBtn.innerText = 'Manage';
            manageBtn.title = 'Install or remove individual models';
            manageBtn.addEventListener('click', (e) => { e.stopPropagation(); audioLabShowInstallModal(engine); });
            footer.appendChild(manageBtn);
        }
        const btn = document.createElement('button');
        btn.className = 'basic-button translate';
        btn.innerText = 'Remove';
        btn.title = 'Remove the whole engine and all its models';
        btn.addEventListener('click', (e) => { e.stopPropagation(); audioLabConfirmUninstall(engine); });
        footer.appendChild(btn);
    } else {
        const btn = document.createElement('button');
        btn.className = 'basic-button btn-primary translate';
        btn.innerText = 'Install';
        btn.addEventListener('click', (e) => { e.stopPropagation(); audioLabShowInstallModal(engine); });
        footer.appendChild(btn);
    }
    card.appendChild(footer);

    // Core's own sweep only runs at page load; this card is built lazily, so sweep it here.
    applyTranslations(card);
    return card;
}

/** Describe the file and runtime separately. A CPU-only entry has no VRAM estimate. */
function audioLabModelDetails(model) {
    return [model.audio_details, model.license].filter(Boolean).join(' | ');
}

function audioLabShowInstallModal(engine) {
    // Disabled engines have no install path; the card shouldn't offer one, but guard anyway so a stale
    // render can't open a modal whose buttons the server would refuse.
    if (!engine.available) {
        // Only the static wrapper is translated; the engine name and the server's note are passed through.
        doNoticePopover(`${engine.name}: ${translate('not available yet.')} ${engine.unavailable_note || ''}`.trim(), 'notice-pop-yellow');
        return;
    }
    const existingModal = document.getElementById('audiolab_install_modal');
    if (existingModal) existingModal.remove();

    const models = engine.models || [];
    const runtimeNoteHtml = `<p style="color:var(--text-soft);margin-top:0.5em">⚙ ${translate('Runs on the HartsyInference C# engine. Install or repair selected models from Hartsy.ai. Generation uses local files only.')}</p>`;

    let modelsListHtml = '';
    if (models.length > 0) {
        const modelRows = models.map(m => {
            const modelUrl = m.hartsy_url;
            const sourceLink = modelUrl
                ? `<a href="${escapeHtml(modelUrl)}" target="_blank" rel="noopener" style="font-size:0.85em">${escapeHtml(m.name)}</a>`
                : escapeHtml(m.name);
            let description = m.description ? `<div>${escapeHtml(m.description)}</div>` : '';
            const actionCells = `<td class="audiolab-model-status" data-model-status></td>
                   <td class="audiolab-model-action" style="text-align:right" data-model-action></td>`;
            return `<tr data-model-id="${escapeHtml(m.id)}">
                <td style="padding:3px 8px 3px 0">${sourceLink}</td>
                <td style="padding:3px 8px 3px 0;color:var(--text-soft);font-size:0.85em">${escapeHtml(audioLabModelDetails(m))}${description}</td>
                ${actionCells}
            </tr>`;
        }).join('');
        modelsListHtml = `<table style="width:100%;margin:0.3em 0" id="audiolab_install_models">${modelRows}</table>`;
    }

    const heading = `<b>${translate('Models')} (${models.length})</b> &mdash; ${translate('install only what you need:')}`;
    const bodyHtml = `
        <div class="modal-body">
            <p><b>${escapeHtml(engine.name)}</b></p>
            <p style="color:var(--text-soft);margin-top:0.5em">${heading}</p>
            ${modelsListHtml}
            ${runtimeNoteHtml}
            <div id="audiolab_install_progress" style="display:none;margin-top:1em">
                <p style="color:var(--text-soft)"><b>${translate('Progress:')}</b></p>
                <div id="audiolab_install_progress_text" style="font-family:monospace;font-size:0.85em;max-height:150px;overflow-y:auto;padding:0.5em;border:1px solid var(--border-color);border-radius:4px"></div>
            </div>
        </div>`;

    const footerHtml = `<div class="modal-footer">
            <button class="btn btn-primary basic-button" id="audiolab_install_downloadall_btn">${translate('Download All')}</button>
            <button class="btn btn-secondary basic-button" id="audiolab_install_cancel_btn">${translate('Close')}</button>
        </div>`;

    // The Download All / Install button's label is rewritten later (audioLabUpdateManageFooter),
    // so it is translated inline here and at every reassignment — never via class="translate".
    const title = engine.installed
        ? `${translate('Manage')} ${escapeHtml(engine.name)}`
        : `${translate('Install')} ${escapeHtml(engine.name)}`;
    const html = modalHeader('audiolab_install_modal', title) + bodyHtml + footerHtml + modalFooter();

    const wrapper = document.createElement('div');
    wrapper.innerHTML = html;
    document.body.appendChild(wrapper.firstElementChild);

    const modal = document.getElementById('audiolab_install_modal');
    const cancelBtn = document.getElementById('audiolab_install_cancel_btn');
    cancelBtn.addEventListener('click', () => {
        $(modal).modal('hide');
        setTimeout(() => modal.remove(), 300);
    });

    {
        for (const m of models) {
            const row = modal.querySelector(`tr[data-model-id="${cssEscape(m.id)}"]`);
            if (row) audioLabRenderModelRow(engine, m, row);
        }
        // The primary footer button flips between "Download All" and "Remove All" based on how many models
        // are installed — so once everything's installed you get a Remove All instead of a dead Download All.
        audioLabUpdateManageFooter(engine);
    }

    $(modal).modal('show');
}

/** CSS.escape shim (some older embedded browsers lack it) for building attribute selectors from model ids. */
function cssEscape(value) {
    if (window.CSS && CSS.escape) return CSS.escape(value);
    return String(value).replace(/[^a-zA-Z0-9_-]/g, '\\$&');
}

/** Renders the status + action cells of one per-model row to reflect its current installed state. */
function audioLabRenderModelRow(engine, model, row) {
    const statusCell = row.querySelector('[data-model-status]');
    const actionCell = row.querySelector('[data-model-action]');
    if (!statusCell || !actionCell) return;
    statusCell.innerHTML = '';
    actionCell.innerHTML = '';
    if (model.installed) {
        const badge = document.createElement('span');
        badge.className = 'audiolab-model-installed';
        badge.innerText = '✓ ' + translate('Installed');
        statusCell.appendChild(badge);
        if (!model.managed) {
            badge.innerText = translate('Local file');
            return;
        }
    }
    else if (model.managed) {
        statusCell.innerText = translate('Incomplete');
    }
    if (model.managed) {
        const removeBtn = document.createElement('button');
        removeBtn.className = 'basic-button audiolab-model-btn';
        removeBtn.innerText = translate('Remove');
        removeBtn.title = translate('Delete this model\'s weights from disk');
        removeBtn.addEventListener('click', () => audioLabRemoveModel(engine, model, row));
        actionCell.appendChild(removeBtn);
    }
    if (model.install_issue) {
        if (!model.installed) statusCell.innerText = model.install_issue;
        return;
    }
    {
        const installBtn = document.createElement('button');
        installBtn.className = 'basic-button btn-primary audiolab-model-btn';
        installBtn.innerText = translate(model.managed ? 'Repair' : 'Install');
        // Refresh the footer after a single install so it flips to Remove All once the last model lands.
        installBtn.addEventListener('click', async () => { await audioLabInstallModel(engine, model, row); audioLabUpdateManageFooter(engine); });
        actionCell.appendChild(installBtn);
        if (engine.id == 'controlfoley_sfx' && model.installed && model.managed) {
            for (let [option, label] of [['video', 'Add video encoders (795 MiB)'], ['reference', 'Add reference audio encoders (698 MiB)']]) {
                if (model.conditioning?.includes(option)) {
                    continue;
                }
                let button = document.createElement('button');
                button.className = 'basic-button audiolab-model-btn';
                button.innerText = translate(label);
                button.addEventListener('click', async () => {
                    await audioLabInstallModel(engine, model, row, option);
                    audioLabUpdateManageFooter(engine);
                });
                actionCell.appendChild(button);
            }
        }
    }
}

/** Shows the shared progress area and returns its text element. */
function audioLabShowProgress(initialLine) {
    const area = document.getElementById('audiolab_install_progress');
    const text = document.getElementById('audiolab_install_progress_text');
    if (area) area.style.display = 'block';
    if (text && initialLine) { text.innerText += initialLine + '\n'; text.scrollTop = text.scrollHeight; }
    return text;
}

/** Installs one model's weights via WebSocket with streaming progress. Resolves true on success,
 * false on error (so Download All can sequence and keep going). */
function audioLabInstallSocket(route, args, callback, depth, failure, controls = document.getElementById('audiolab_install_progress')) {
    const cancel = document.createElement('button');
    cancel.className = 'basic-button';
    cancel.innerText = translate('Cancel') + ' ' + (args.model_id || args.provider_id);
    controls?.appendChild(cancel);
    makeWSRequest(route, args, data => {
        if (data.success) cancel.remove();
        callback(data);
    }, depth, error => {
        cancel.remove();
        failure(error);
    }, socket => {
        cancel.addEventListener('click', () => {
            if (socket.readyState === WebSocket.OPEN) socket.send('cancel');
            cancel.disabled = true;
        });
        socket.addEventListener('close', () => cancel.remove());
    });
}

function audioLabInstallModel(engine, model, row, conditioning = '') {
    const actionCell = row.querySelector('[data-model-action]');
    const statusCell = row.querySelector('[data-model-status]');
    if (actionCell) actionCell.innerHTML = '';
    if (statusCell) statusCell.innerHTML = `<span class="audiolab-model-installing">${translate('Installing…')}</span>`;
    const progressText = audioLabShowProgress(`${translate('Installing')} ${model.name}…`);

    return new Promise(resolve => {
        let request = { provider_id: engine.id, model_id: model.id };
        if (conditioning) {
            request.conditioning = conditioning;
        }
        audioLabInstallSocket('AudioLabInstallEngine', request, data => {
            if (data.info) {
                if (progressText) { progressText.innerText += data.info + '\n'; progressText.scrollTop = progressText.scrollHeight; }
            }
            else if (data.success) {
                if (progressText) { progressText.innerText += `${model.name}: ${translate('installed.')}\n`; progressText.scrollTop = progressText.scrollHeight; }
                model.installed = true;
                model.managed = true;
                if (conditioning) {
                    model.conditioning = [...(model.conditioning || []), conditioning];
                }
                audioLabRenderModelRow(engine, model, row);
                audioLabRefreshEngineManager();
                resolve(true);
            }
            else if (data.error) {
                // Raw server error text is never translated — only the label in front of it.
                if (progressText) { progressText.innerText += `${translate('Error:')} ${data.error}\n`; progressText.scrollTop = progressText.scrollHeight; }
                audioLabRenderModelRow(engine, model, row);
                showError(`${translate('Failed to install')} ${model.name}: ${data.error}`);
                resolve(false);
            }
        }, 0, e => {
            if (progressText) { progressText.innerText += `${translate('Connection error:')} ${e}\n`; }
            audioLabRenderModelRow(engine, model, row);
            showError(`${translate('Failed to install')} ${model.name}: ${e}`);
            resolve(false);
        });
    });
}

/** Deletes one model's weights from disk (no confirm), updating its row. Resolves true on success so
 * Remove All can sequence and keep going. */
function audioLabDoRemoveModel(engine, model, row) {
    return new Promise(resolve => {
        genericRequest('AudioLabUninstallEngine', { provider_id: engine.id, model_id: model.id, delete_weights: true }, data => {
            if (data.success) {
                model.installed = model.managed = false;
                model.conditioning = [];
                if (row) audioLabRenderModelRow(engine, model, row);
                resolve(true);
            } else {
                showError(`${translate('Failed to remove')} ${model.name}: ${data.error || translate('Unknown error')}`);
                resolve(false);
            }
        }, 0, e => { showError(`${translate('Failed to remove')} ${model.name}: ${e}`); resolve(false); });
    });
}

/** Deletes one model's weights from disk, leaving the engine installed. */
async function audioLabRemoveModel(engine, model, row) {
    if (!confirm(`${translate('Delete this model\'s weights from disk?')} (${model.name})`
        + `\n\n${translate('Reinstall this model before using it again.')}`)) {
        return;
    }
    if (await audioLabDoRemoveModel(engine, model, row)) {
        doNoticePopover(`${model.name}: ${translate('weights removed.')}`, 'notice-pop-green');
        audioLabUpdateManageFooter(engine);
        audioLabRefreshEngineManager();
    }
}

/** Installs every not-yet-installed model via the server-side bulk endpoint (AudioLabInstallAllModels),
 * streaming progress into the shared box and flipping each model's row as it completes. */
function audioLabDownloadAll(engine, modal, button) {
    const pending = (engine.models || []).filter(m => !m.installed && !m.install_issue);
    if (pending.length === 0) {
        doNoticePopover(`${engine.name}: ${translate('all models are already installed.')}`, 'notice-pop-green');
        return;
    }
    // Mark every pending row as installing up front (the server installs them in sequence).
    for (const m of pending) {
        const row = modal.querySelector(`tr[data-model-id="${cssEscape(m.id)}"]`);
        const statusCell = row && row.querySelector('[data-model-status]');
        const actionCell = row && row.querySelector('[data-model-action]');
        if (actionCell) actionCell.innerHTML = '';
        if (statusCell) statusCell.innerHTML = `<span class="audiolab-model-installing">${translate('Installing…')}</span>`;
    }
    button.disabled = true;
    // This button's label flips between several states, so every assignment translates itself.
    button.innerText = translate('Downloading…');
    const progressText = audioLabShowProgress(`${engine.name}: ${translate('installing all models…')}`);
    const flipRow = (modelId, installed) => {
        const model = (engine.models || []).find(m => m.id === modelId);
        const row = modal.querySelector(`tr[data-model-id="${cssEscape(modelId)}"]`);
        if (model) {
            model.installed = installed;
            if (installed) model.managed = true;
        }
        if (model && row) audioLabRenderModelRow(engine, model, row);
    };
    audioLabInstallSocket('AudioLabInstallAllModels', { provider_id: engine.id }, data => {
        if (data.info) {
            if (progressText) { progressText.innerText += data.info + '\n'; progressText.scrollTop = progressText.scrollHeight; }
            if (data.model_done) flipRow(data.model_id, true);
            else if (data.model_failed) flipRow(data.model_id, false);
        }
        else if (data.success) {
            button.disabled = false;
            button.innerText = translate('Download All');
            // data.message is server-authored text; only our own fallback is translated.
            doNoticePopover(data.message || `${engine.name}: ${translate('models installed.')}`, data.installed === data.total ? 'notice-pop-green' : 'notice-pop-red');
            audioLabUpdateManageFooter(engine);
            audioLabRefreshEngineManager();
        }
        else if (data.error) {
            button.disabled = false;
            button.innerText = translate('Download All');
            if (progressText) { progressText.innerText += `${translate('Error:')} ${data.error}\n`; }
            showError(data.error);
            // Re-render rows to whatever their real state is now.
            for (const m of pending) { const row = modal.querySelector(`tr[data-model-id="${cssEscape(m.id)}"]`); if (row) audioLabRenderModelRow(engine, m, row); }
            audioLabUpdateManageFooter(engine);
        }
    }, 0, e => {
        button.disabled = false;
        button.innerText = translate('Download All');
        showError(`${translate('Install-all failed:')} ${e}`);
        for (const m of pending) { const row = modal.querySelector(`tr[data-model-id="${cssEscape(m.id)}"]`); if (row) audioLabRenderModelRow(engine, m, row); }
        audioLabUpdateManageFooter(engine);
    });
}

/** Removes every installed model via the server-side bulk endpoint (AudioLabRemoveAllModels). One bulk
 * confirm, then flips each removed model's row from the authoritative removed_ids list. */
function audioLabRemoveAll(engine, modal, button) {
    const models = (engine.models || []).filter(m => m.managed);
    if (models.length === 0) {
        doNoticePopover(`${engine.name}: ${translate('no models are installed.')}`, 'notice-pop-green');
        return;
    }
    if (!confirm(`${translate('Remove every installed model?')} (${engine.name}, ${models.length})`
        + `\n\n${translate('Only files managed by AudioLab are removed. Reinstall them before use.')}`)) {
        return;
    }
    button.disabled = true;
    button.innerText = translate('Removing…');
    genericRequest('AudioLabRemoveAllModels', { provider_id: engine.id }, data => {
        button.disabled = false;
        if (data.success) {
            for (const id of (data.removed_ids || [])) {
                const model = (engine.models || []).find(m => m.id === id);
                const row = modal.querySelector(`tr[data-model-id="${cssEscape(id)}"]`);
                if (model) model.installed = model.managed = false;
                if (model && row) audioLabRenderModelRow(engine, model, row);
            }
            doNoticePopover(data.message || `${engine.name}: ${translate('models removed.')}`, data.removed === data.total ? 'notice-pop-green' : 'notice-pop-red');
        } else {
            showError(data.error || translate('Remove all failed'));
        }
        audioLabUpdateManageFooter(engine);
        audioLabRefreshEngineManager();
    }, 0, e => {
        button.disabled = false;
        showError(`${translate('Remove all failed:')} ${e}`);
        audioLabUpdateManageFooter(engine);
    });
}

/** Flips the primary footer button between Download All (something's missing) and Remove All (everything
 * installed), re-binding its click handler. Cloning the node strips the previous listener so handlers can't
 * stack. No-op outside the per-model manage modal (button absent). */
function audioLabUpdateManageFooter(engine) {
    const oldBtn = document.getElementById('audiolab_install_downloadall_btn');
    if (!oldBtn) return;
    const modal = document.getElementById('audiolab_install_modal');
    const models = engine.models || [];
    const allInstalled = models.every(m => m.installed || m.install_issue);
    oldBtn.hidden = models.length < 2 || (allInstalled && !models.some(m => m.managed));
    // Shallow clone (drops children + listeners); keep id so future lookups still find it.
    const btn = oldBtn.cloneNode(false);
    btn.id = 'audiolab_install_downloadall_btn';
    oldBtn.parentNode.replaceChild(btn, oldBtn);
    // Same element, relabelled every time this runs: translate at each assignment, never class="translate".
    if (allInstalled) {
        btn.className = 'btn btn-danger basic-button';
        btn.innerText = translate('Remove All');
        btn.title = translate('Remove files managed by AudioLab');
        btn.addEventListener('click', () => audioLabRemoveAll(engine, modal, btn));
    } else {
        btn.className = 'btn btn-primary basic-button';
        btn.innerText = translate('Download All');
        btn.title = '';
        btn.addEventListener('click', () => audioLabDownloadAll(engine, modal, btn));
    }
}

/** Confirms and uninstalls an engine, optionally deleting its downloaded weights from disk. */
function audioLabConfirmUninstall(engine) {
    if (!confirm(`${translate('Remove this engine?')} (${engine.name})`
        + `\n\n${translate('Its models will be unregistered from the model browser.')}`)) {
        return;
    }
    // Second prompt: keep or delete the downloaded files. Engine-private weights are removed; shared
    // side-model caches (used by other installed engines) are retained automatically by the backend.
    const deleteWeights = confirm(
        `${translate('Also DELETE its downloaded weights from disk to free space?')} (${engine.name})\n\n`
        + `${translate('OK = delete the files (you\'ll re-download to use it again).')}\n`
        + `${translate('Cancel = keep the files on disk.')}`);
    genericRequest('AudioLabUninstallEngine', { provider_id: engine.id, delete_weights: deleteWeights }, data => {
        if (data.success) {
            doNoticePopover(`${engine.name}: ${data.deleted_weights ? translate('removed (weights deleted).') : translate('removed.')}`, 'notice-pop-green');
            audioLabRefreshEngineManager();
        } else {
            showError(`${translate('Failed to remove')} ${engine.name}: ${data.error || translate('Unknown error')}`);
        }
    });
}

/** Refreshes every engine manager on the page by reloading data from the API. There is one per audio
 * backend card, so this cannot assume a single element. */
function audioLabRefreshEngineManager() {
    audioLabLoadEngines(engines => {
        for (const container of document.querySelectorAll('.audiolab-engine-manager')) {
            audioLabRenderEngineManager(container, engines);
        }
    });
}

/** Injects engine manager UI into Audio Backend cards via backendsRevisedCallbacks. */
backendsRevisedCallbacks.push(() => {
    for (const [id, backend] of Object.entries(backends_loaded)) {
        if (backend.type !== 'audio-backend') continue;

        const card = document.getElementById(`backend-card-${id}`);
        if (!card) continue;

        const cardBody = card.querySelector('.card-body');
        if (!cardBody) continue;

        // Per-card check: a second audio backend used to get no engine manager at all, because the guard
        // looked for one shared id anywhere on the page.
        if (cardBody.querySelector('.audiolab-engine-manager')) continue;

        const separator = document.createElement('hr');
        separator.style.borderColor = 'var(--border-color)';
        separator.style.margin = '1em 0';
        cardBody.appendChild(separator);

        const container = createDiv(`audiolab_engine_manager_${id}`, 'audiolab-engine-manager');
        container.innerHTML = `<em style="color:var(--text-soft)">${translate('Loading engines...')}</em>`;
        cardBody.appendChild(container);

        audioLabLoadEngines(engines => {
            audioLabRenderEngineManager(container, engines);
        });

        // The wake listener is server-wide, not part of this backend, but this is where audio gets set up.
        if (typeof WakeWordUI !== 'undefined') {
            const wakeSep = document.createElement('hr');
            wakeSep.style.borderColor = 'var(--border-color)';
            wakeSep.style.margin = '1em 0';
            cardBody.appendChild(wakeSep);
            const wake = createDiv(`audiolab_wakeword_${id}`, 'audiolab-wakeword-section');
            cardBody.appendChild(wake);
            WakeWordUI.mount(wake);
        }
    }
});

/** Use Swarm's already escaped usage line for audio metadata, including on hosts that show image dimensions. */
function audioLabDescribeModel(result, model) {
    let data = model.data;
    if (!data?.name?.startsWith('Audio Models/') || !data.tags?.includes('audiolab') || !data.usage_hint) {
        return;
    }
    let emptySize = safeHtmlOnly('0x0');
    result.className = (result.className || '') + ' audiolab-model-card';
    result.description = result.description.replace('<b>Resolution:</b> <span>' + emptySize + '</span><br>', '')
        .replace('<b>Usage Hint:</b>', '<b>Audio:</b>');
    if (data.license) {
        result.description = result.description.trimEnd().replace(/(<br>)+$/, '') + '<br><b>License:</b> ' + escapeHtml(data.license);
    }
    result.searchable = result.searchable.replace('Resolution: 0x0, ', '');
}

if (typeof sessionReadyCallbacks != 'undefined') {
    sessionReadyCallbacks.push(() => {
        let callbacks = typeof sdModelBrowser == 'undefined' ? null : sdModelBrowser?.modelDescribeCallbacks;
        if (callbacks && !callbacks.includes(audioLabDescribeModel)) {
            callbacks.push(audioLabDescribeModel);
        }
    });
}
