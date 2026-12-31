// Run with node --test Tests/e2e/extension.test.cjs and playwright-core available to Node.
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { createServer } = require('node:http');
const { join } = require('node:path');
const { test } = require('node:test');
const { chromium } = require('playwright-core');

/** Serve only the browser fixtures and extension assets on an ephemeral loopback origin for AudioWorklet. */
function createFixture() {
    let read = path => readFileSync(join(__dirname, '../..', path), 'utf8');
    let scripts = ['Assets/audio-voice-state.js', 'Assets/audio-voice.js', 'Assets/audio-integration.js', 'Assets/audio-send.js',
        'Assets/audio-wakeword.js', 'Tests/e2e/voice-fake-socket.js'];
    let files = new Map();
    for (let path of [...scripts, 'Assets/audio-voice-worklet.js', 'Assets/audio-lab.css']) {
        files.set('/' + path, read(path));
    }
    files.set('/', `<!doctype html><meta charset="utf-8">
        <link rel="stylesheet" href="/Assets/audio-lab.css">
        <a id="maintab_voiceagent">Voice Agent</a>
        ${read('Tabs/Text2Image/Voice Agent.html')}
        <script>
            let permissions = { hasPermission: key => key == 'manage_presets' && !sessionStorage.getItem('readOnly') };
            function loadUserData(done) { allPresets.push(window.savedAudio); done(); }
            let allPresets = [
                { title: 'Short pauses', param_map: { wakesilencems: '350', voicesilencems: '850', prompt: 'unrelated' } },
                { title: 'No suppression', param_map: { wakenoisesuppression: 'false' } },
                { title: 'Lowest threshold', param_map: { wakethreshold: 0 } },
                { title: 'Image only', param_map: { steps: '12' } }
            ];
            function getPresetByTitle(name) { return allPresets.find(p => p.title === name); }
            let featureSetChangers = [], hideParamCallbacks = [], backendsRevisedCallbacks = [], sessionReadyCallbacks = [];
            let gen_param_types = [], currentModelHelper = { curArch: 'kokoro_tts' }, session_id = 'test';
            let mainGenHandler = { doGenerate: () => 'generate', internalHandleData: () => 'result' };
            function registerMediaButton() {}
            function translate(s) { return s; }
            function reviseBackendFeatureSet() {}
            function hideUnsupportableParams() {}
            function getWSAddress() { return 'ws://localhost'; }
            function element(tag, cls, text) {
                let el = document.createElement(tag);
                el.className = cls;
                el.textContent = text || '';
                return el;
            }
            function createDiv(id, cls, text) { return element('div', cls, text); }
            function createSpan(id, cls, text) { return element('span', cls, text); }
            function genericRequest(name, data, callback) {
                if (name == 'AudioLabDuplexOptions') {
                    return callback({ models: [{ id: 'q8', installed: !!window.installed, hartsy_url: 'https://hartsy.ai/Home?type=models&id=43e17e1b-baa6-45f7-bf16-aef937530e05' }] });
                }
                if (name == 'AudioLabVoiceAgentOptions') {
                    if (window.noAssistant) return callback({ llm_available: false, stt: [], tts: [] });
                    return callback({
                        stt: [{ id: 'english', name: 'English' }, { id: 'multi', name: 'Multilingual', multilingual: true }],
                        languages: [{ id: 'en', name: 'English' }, { id: 'uk', name: 'Ukrainian' }],
                        tts: [{ engine: 'kokoro', name: 'Kokoro', default_voice: 'af_heart', voices: [{ id: 'af_heart', name: 'Heart', group: 'English' }] }],
                        default_stt: 'english', default_tts: 'kokoro'
                    });
                }
                callback(name == 'LLMAssistantGetModels' ? { models: [{ id: 'test' }] } : {});
            }
        </script>
        ${scripts.map(path => '<script src="/' + path + '"></script>').join('')}`);
    return createServer((request, response) => {
        if (!files.has(request.url)) {
            response.writeHead(404).end();
            return;
        }
        let type = request.url == '/' ? 'text/html' : request.url.endsWith('.css') ? 'text/css' : 'text/javascript';
        response.setHeader('Content-Type', type + '; charset=utf-8');
        response.end(files.get(request.url));
    });
}

test('Avatar reads the new mouth level exactly on a scheduled boundary', () => {
    const source = readFileSync(join(__dirname, '../../Assets/audio-voice-state.js'), 'utf8');
    const state = require('node:vm').runInNewContext(source + '\nAudioVoiceState');
    for (const rate of [16000, 24000, 44100]) {
        const mouth = state.createMouthTrack(rate);
        const stride = rate / 50;
        const samples = new Float32Array(6 * stride);
        samples.fill(0.2, 2 * stride, 4 * stride);
        for (const start of [0.267, 6.4, 603, 3600.137]) {
            mouth.queue(2, start, samples);
            const open = start + 2 * stride / rate;
            const close = start + 4 * stride / rate;
            assert.equal(mouth.at(open - 1 / rate), 0);
            assert.equal(mouth.at(open), 1);
            assert.equal(mouth.at(close - 1 / rate), 1);
            assert.equal(mouth.at(close), 0);
        }
    }
});

test('Avatar follows the output clock across Haru frames, interruptions and hidden tabs', () => {
    const source = readFileSync(join(__dirname, '../../Assets/audio-voice-state.js'), 'utf8');
    const state = require('node:vm').runInNewContext(source + '\nAudioVoiceState');
    const mouth = state.createMouthTrack(24000);
    const samples = new Float32Array(3200);
    samples.fill(0.2, 480, 960);
    samples.fill(0.2, 2880);
    let start = 0.267;
    assert.equal(mouth.at(0), 0);
    for (let frame = 0; frame < 4500; frame++) {
        mouth.queue(0, start, samples);
        const expected = 0.267 + frame * 3200 / 24000;
        assert.equal(mouth.at(expected + 0.01999), 0);
        assert.equal(mouth.at(expected + 0.02001), 1);
        assert.equal(mouth.at(expected + 0.050), 0);
        assert.equal(mouth.at(expected + 0.130), 1);
        start += 3200 / 24000;
    }
    assert.equal(mouth.at(601), 0);
    mouth.queue(1, 602, samples);
    mouth.queue(2, 603, samples);
    mouth.interrupt(1);
    assert.equal(mouth.at(602.03), 0);
    assert.equal(mouth.at(603.03), 1);
    mouth.queue(3, 604, samples);
    mouth.queue(4, 605, samples);
    assert.equal(mouth.at(605.03), 1);
    mouth.clear();
    assert.equal(mouth.at(605.03), 0);
});

test('Haru can call without LLMAssistant and keeps its settings separate', async t => {
    const server = createFixture();
    await new Promise((resolve, reject) => server.once('error', reject).listen(0, '127.0.0.1', resolve));
    t.after(() => server.close());
    const browser = await chromium.launch();
    t.after(() => browser.close());
    const page = await browser.newPage();
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    page.setDefaultTimeout(5000);
    await page.goto('http://127.0.0.1:' + server.address().port);
    await page.evaluate(() => {
        window.noAssistant = true;
        voiceFake.install();
        sessionReadyCallbacks.forEach(fn => fn());
        document.querySelector('#maintab_voiceagent').dispatchEvent(new Event('shown.bs.tab'));
    });
    const mode = page.locator('.voice-agent-mode');
    const start = page.locator('.voice-agent-start');
    await mode.selectOption('haru');
    assert.equal(await start.isDisabled(), true);
    assert.equal(await page.locator('.voice-agent-type').isVisible(), false);
    assert.equal(await page.locator('.voice-agent-haru a').getAttribute('href'), 'https://hartsy.ai/Home?type=models&id=43e17e1b-baa6-45f7-bf16-aef937530e05');
    await page.evaluate(() => window.installed = true);
    await page.locator('.voice-agent-haru button').click();
    await page.locator('.voice-agent-haru textarea').fill('A gardener');
    await page.locator('.voice-agent-haru input[type=checkbox]').check();
    await page.locator('.voice-agent-haru input[type=file]').setInputFiles({ name: 'ref.wav', mimeType: 'audio/wav', buffer: Buffer.from('fixture') });
    await start.click();
    await page.waitForFunction(() => voiceFake.setup?.model === 'q8');
    assert.match(await page.evaluate(() => voiceFake.socket.url), /\/API\/AudioLabDuplexSession$/);
    const input = await page.evaluate(() => voiceFake.setup);
    assert.deepEqual(input, { session_id: 'test', inputRate: input.inputRate, model: 'q8', card: 'A gardener',
        speak_first: true, reference_audio: Buffer.from('fixture').toString('base64') });
    assert.equal(await mode.isDisabled(), true);
    await page.evaluate(() => voiceFake.state('warming'));
    await page.waitForTimeout(100);
    assert.equal(await page.evaluate(() => voiceFake.socket.sent.length), 1);
    await page.evaluate(() => {
        voiceFake.send({ state: 'listening', leadMs: 267 });
        voiceFake.send({ haruText: 'He', frame: 1 });
        voiceFake.send({ haruText: 'llo!', frame: 2 });
        voiceFake.send({ haruText: 'Again', frame: 14 });
    });
    assert.deepEqual(await page.locator('.voice-agent-bubble-text').allTextContents(), ['Hello!', 'Again']);
    await page.waitForFunction(() => voiceFake.socket.sent.some(s => s.binary));
    await page.evaluate(() => voiceFake.track.dispatchEvent(new Event('ended')));
    assert.equal(await page.evaluate(() => voiceFake.track.readyState), 'ended');
    await page.locator('.voice-agent-reconnect').click();
    await page.waitForFunction(() => voiceFake.socket.sent.length === 1);
    await page.evaluate(() => voiceFake.drop());
    await page.locator('.voice-agent-reconnect').click();
    await page.waitForFunction(() => voiceFake.socket.sent.length === 1);
    await page.locator('.voice-agent-stop').click();
    assert.equal(await page.evaluate(() => voiceFake.socket.sent.at(-1).end), true);
    await mode.selectOption('assistant');
    assert.equal(await start.isDisabled(), true);
    assert.equal(await page.locator('.voice-agent-type').isVisible(), true);
    assert.deepEqual(errors, []);
});

test('Voice calls release capture and allow a retry if setup fails before the socket opens', async t => {
    const server = createFixture();
    await new Promise((resolve, reject) => server.once('error', reject).listen(0, '127.0.0.1', resolve));
    t.after(() => server.close());
    const browser = await chromium.launch();
    t.after(() => browser.close());
    const page = await browser.newPage();
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    page.setDefaultTimeout(5000);
    await page.goto('http://127.0.0.1:' + server.address().port);
    await page.evaluate(() => {
        window.installed = true;
        voiceFake.install();
        sessionReadyCallbacks.forEach(fn => fn());
        document.querySelector('#maintab_voiceagent').dispatchEvent(new Event('shown.bs.tab'));
        const addModule = Worklet.prototype.addModule;
        Worklet.prototype.addModule = async function (...args) {
            await addModule.apply(this, args);
            Worklet.prototype.addModule = addModule;
            // Lose the device while the call is waiting for its audio graph.
            voiceFake.track.stop();
            voiceFake.track.dispatchEvent(new Event('ended'));
        };
    });
    await page.locator('.voice-agent-mode').selectOption('haru');
    const start = page.locator('.voice-agent-start');
    await start.click();
    await page.waitForFunction(() => voiceFake.socket || document.querySelector('.voice-agent-notice-error'));
    assert.equal(await page.evaluate(() => !!voiceFake.socket), false);
    await page.getByText('Microphone disconnected.', { exact: false }).first().waitFor();
    await page.evaluate(() => {
        const Node = window.AudioWorkletNode;
        window.AudioWorkletNode = class {
            constructor() {
                window.AudioWorkletNode = Node;
                throw new Error('Capture processor unavailable');
            }
        };
    });
    await start.click();
    await page.getByText('Capture processor unavailable', { exact: false }).first().waitFor();
    assert.deepEqual(await page.evaluate(() => [voiceFake.track.readyState, !!voiceFake.socket]), ['ended', false]);
    await start.click();
    await page.waitForFunction(() => voiceFake.setup?.model === 'q8');
    assert.equal(await page.evaluate(() => voiceFake.track.readyState), 'live');
    await page.locator('.voice-agent-stop').click();
    assert.equal(await page.evaluate(() => voiceFake.track.readyState), 'ended');
    assert.deepEqual(errors, []);
});

test('Voice tool results fill the oldest pending row for the same turn and call ID', () => {
    const source = readFileSync(join(__dirname, '../../Assets/audio-voice-state.js'), 'utf8');
    const state = require('node:vm').runInNewContext(source + '\nAudioVoiceState');
    const transcript = state.createTranscript();
    const add = (turnId, fields, id = 'call_0') => state.addTool(transcript, { turnId, id, name: 'lookup', ...fields });
    add(1, { args: 'first' });
    add(2, { args: 'second' });
    add(2, { result: 'denied' });
    add(1, { result: 'blue' });
    add(2, { args: 'third' });
    add(2, { args: 'fourth' });
    add(2, { result: 'green' });
    add(2, { result: 'yellow' });
    add(3, { args: 'anonymous' }, null);
    add(3, { result: 'red' }, null);
    assert.deepEqual(JSON.parse(state.toJson(transcript)).map(e => [e.turnId, e.args, e.result]), [
        [1, 'first', 'blue'], [2, 'second', 'denied'], [2, 'third', 'green'],
        [2, 'fourth', 'yellow'], [3, 'anonymous', 'red']
    ]);
});

test('Voice approvals require one explicit answer and are cleared on interruption and hangup', async t => {
    const server = createFixture();
    await new Promise((resolve, reject) => server.once('error', reject).listen(0, '127.0.0.1', resolve));
    t.after(() => server.close());
    const browser = await chromium.launch();
    t.after(() => browser.close());
    const page = await browser.newPage({ viewport: { width: 860, height: 660 } });
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    page.setDefaultTimeout(5000);
    await page.goto('http://127.0.0.1:' + server.address().port);
    await page.evaluate(() => {
        sessionReadyCallbacks.forEach(fn => fn());
        document.querySelector('#maintab_voiceagent').dispatchEvent(new Event('shown.bs.tab'));
        voiceFake.install();
        window.decisions = [];
        const original = genericRequest;
        window.genericRequest = (route, args, done, ...rest) => {
            if (route !== 'LLMAssistantResolveToolApproval') return original(route, args, done, ...rest);
            decisions.push(args);
            window.resolveAnswer = done;
        };
        window.offer = (approvalId, expiresInMs = 90000) => voiceFake.send({
            tool_approval: { approvalId, id: 'c1', name: 'save_note', arguments: { title: 'Blue folder', text: '<b>Review</b>' } },
            expiresInMs
        });
    });
    const ask = page.getByRole('checkbox', { name: 'Ask before tool actions' });
    assert.equal(await ask.isChecked(), false);
    await ask.check();
    await page.getByRole('button', { name: 'Start', exact: true }).click();
    await page.waitForFunction(() => voiceFake.setup?.askBeforeActions === true);
    await page.evaluate(() => {
        voiceFake.state('Listening');
        offer('first');
        offer('first');
    });
    const card = page.getByRole('group', { name: 'Tool approval' });
    assert.equal(await card.count(), 1);
    assert.equal(await card.locator('b').count(), 0);
    assert.match(await card.innerText(), /<b>Review<\/b>/);
    assert.doesNotMatch(await page.locator('.voice-agent-transcript').innerText(), /Blue folder/);
    await card.getByRole('button', { name: 'Allow once' }).click();
    assert.equal(await card.getByRole('button', { name: 'Deny' }).isDisabled(), true);
    await page.evaluate(() => {
        resolveAnswer({ resolved: true });
        offer('second');
    });
    await card.getByRole('button', { name: 'Deny' }).click();
    await page.evaluate(() => {
        resolveAnswer({ resolved: true });
        offer('expired', 5);
    });
    await card.waitFor({ state: 'detached' });
    await page.evaluate(() => {
        offer('interrupted');
        voiceFake.send({ bargein: { turnId: 1 } });
        offer('interrupted');
        offer('first');
        offer('expired');
    });
    assert.equal(await card.count(), 0);
    await page.evaluate(() => {
        offer('leaving');
        voiceFake.send({ bargein: { turnId: 1 } });
    });
    assert.equal(await card.count(), 1);
    await page.getByRole('button', { name: 'Stop', exact: true }).click();
    assert.equal(await card.count(), 0);
    await page.evaluate(() => { voiceFake.setup = null; });
    await page.getByRole('button', { name: 'Start', exact: true }).click();
    await page.waitForFunction(() => voiceFake.setup?.askBeforeActions === true);
    await page.evaluate(() => {
        voiceFake.state('Listening');
        offer('first');
    });
    assert.equal(await card.count(), 1);
    await page.getByRole('button', { name: 'Stop', exact: true }).click();
    assert.deepEqual(await page.evaluate(() => decisions), [
        { approvalId: 'first', decision: 'allow' }, { approvalId: 'second', decision: 'deny' }
    ]);
    assert.deepEqual(errors, []);
});

test('Generate works independently and a voice call survives tab changes', async t => {
    let server = createFixture();
    await new Promise((resolve, reject) => server.once('error', reject).listen(0, '127.0.0.1', resolve));
    t.after(() => server.close());
    let browser = await chromium.launch();
    t.after(() => browser.close());
    let page = await browser.newPage();
    let errors = [];
    page.on('pageerror', error => errors.push(error.message));
    page.setDefaultTimeout(5000);
    await page.goto('http://127.0.0.1:' + server.address().port);
    let show = () => page.evaluate(() => document.querySelector('#maintab_voiceagent').dispatchEvent(new Event('shown.bs.tab')));
    await page.evaluate(() => sessionReadyCallbacks.forEach(fn => fn()));
    let panel = page.locator('.voice-agent-root');
    assert.equal(await panel.count(), 0);
    assert.deepEqual(await page.evaluate(() => [
        featureSetChangers[0]()[0].includes('audiolab_tts'), mainGenHandler.doGenerate(),
        mainGenHandler.internalHandleData({}), typeof WakeWordUI.start
    ]), [true, 'generate', 'result', 'function']);

    // DAW actions stay available even with no inference engines installed, including after a refresh.
    await page.evaluate(() => {
        let manager = document.body.appendChild(document.createElement('div'));
        audioLabRenderEngineManager(manager, []);
        audioLabRenderEngineManager(manager, []);
    });
    assert.equal(await page.getByRole('button', { name: 'Open AudioLab', exact: true }).count(), 1);
    await page.getByRole('button', { name: 'Install AudioLab DAW' }).click();
    let dialog = page.getByRole('dialog', { name: 'Install AudioLab DAW' });
    await dialog.getByRole('button', { name: 'macOS or Linux' }).waitFor();
    await page.keyboard.press('Escape');
    await dialog.waitFor({ state: 'detached' });

    for (let [arch, required, excluded] of [
        ['breeze_tts', ['breeze_tts_params', 'tts_voice_ref'], ['controlfoley_sfx_params']],
        ['pockettts_tts', ['pockettts_tts_params'], ['tts_voice_ref']],
        ['sparktts_tts', ['sparktts_create_params'], ['tts_voice_ref']],
        ['fishaudio_tts', ['tts_voice_ref'], ['breeze_tts_params']],
        ['indextts_tts', ['tts_voice_ref'], ['indextts2_tts_params']],
        ['controlfoley_sfx', ['controlfoley_sfx_params'], ['tts_voice_ref']],
        ['groovamusic_music', ['music_style_params', 'music_length_param'], ['acemusicflash_music_params', 'audiolab_duration']],
        ['acemusicflash_music', ['music_style_params', 'music_length_param'], ['audiolab_duration']],
        ['acestep_music_turbo', ['acestep_music_params'], ['acestep_cfg_params', 'audiolab_duration']],
        ['whisper_stt', ['audiolab_stt'], ['audiolab_output']],
        ['sdxl', [], ['audiolab_tts', 'audiolab_stt', 'audiolab_output', 'tts_voice_ref']],
        ['kokoro_tts', ['audiolab_tts', 'tts_streaming'], ['whisper_stt_params']]
    ]) {
        let [add, remove] = await page.evaluate(arch => {
            currentModelHelper.curArch = arch;
            return featureSetChangers[0]();
        }, arch);
        for (let flag of required) {
            assert.ok(add.includes(flag) && !remove.includes(flag), arch + ' needs ' + flag);
        }
        for (let flag of excluded) {
            assert.ok(!add.includes(flag) && remove.includes(flag), arch + ' excludes ' + flag);
        }
        assert.ok(!remove.includes('text2audio') && !remove.includes('audio_ace_inputs'));
    }

    await show();
    await page.evaluate(() => {
        let container = document.createElement('div');
        container.innerHTML = WakeWordUI.sectionHtml();
        document.body.appendChild(container);
        window.getRequiredElementById = id => document.getElementById(id);
        window.genericRequest = (name, args, callback) => {
            if (name == 'AddNewPreset') {
                window.savedAudio = args;
                callback({ success: true });
            }
            if (name == 'AudioLabWakeListWords') callback({ words: [{ name: 'hey_jarvis', threshold: 0.5 }, { name: 'custom', threshold: 0.6 }] });
            if (name == 'AudioLabWakeGetSettings') callback({ settings: { EndOfSpeechSilenceMs: 600 } });
            if (name == 'AudioLabWakeSaveSettings') window.savedWake = args.settings;
        };
        WakeWordUI.refreshSettings();
    });
    await page.evaluate(() => {
        window.escapeHtml = text => text;
        WakeWordUI.renderModels({ can_install_wake_models: false });
    });
    let action = page.locator('.audiolab-vad-action button');
    assert.equal(await action.count(), 0);
    await page.evaluate(() => {
        window.makeWSRequest = (route, args, callback, depth, fail, opened) => {
            window.vadRequest = { route, args };
            opened({ readyState: WebSocket.OPEN, send: data => { window.wakeCancel = data; }, addEventListener() {} });
        };
        WakeWordUI.renderModels({ can_install_wake_models: true });
        document.getElementById('wakeword_root_group').classList.remove('collapsed');
    });
    await action.click();
    assert.deepEqual(await page.evaluate(() => window.vadRequest), {
        route: 'AudioLabInstallEngine', args: { provider_id: 'wake', model_id: 'silero_vad' }
    });
    await page.evaluate(() => WakeWordUI.renderModels({ can_install_wake_models: true }));
    await page.getByRole('button', { name: 'Cancel silero_vad' }).click();
    assert.equal(await page.evaluate(() => window.wakeCancel), 'cancel');
    await page.evaluate(() => document.querySelector('.audiolab-speaker-action button').click());
    assert.deepEqual(await page.evaluate(() => window.vadRequest.args), { provider_id: 'wake', model_id: 'campplus' });
    await page.evaluate(() => WakeWordUI.renderModels({ can_install_wake_models: true, vad_installed: true, speaker_installed: true }));
    assert.equal(await page.locator('.audiolab-speaker-action button').count(), 0);
    assert.equal(await action.count(), 0);
    for (let [selector, id] of [['.audiolab-jarvis-action', 'openwakeword'], ['.audiolab-rnnoise-action', 'rnnoise']]) {
        await page.locator(selector + ' button').evaluate(button => button.click());
        assert.deepEqual(await page.evaluate(() => window.vadRequest.args), { provider_id: 'wake', model_id: id });
    }
    await page.evaluate(() => {
        WakeWordUI.renderModels({ can_install_wake_models: true, rnnoise_installed: true, backbone_installed: true, installed_heads: ['hey_jarvis'] });
        WakeWordUI.refreshWords();
        document.getElementById('wakeword_setting_denoise').checked = true;
    });
    assert.equal(await page.locator('.audiolab-jarvis-action button, .audiolab-rnnoise-action button').count(), 0);
    await page.locator('#wakeword_preset_hey_jarvis').evaluate(select => {
        select.value = 'Lowest threshold';
        select.dispatchEvent(new Event('change'));
    });
    assert.equal(await page.locator('#wakeword_thresh_hey_jarvis').inputValue(), '0');
    assert.equal(await page.locator('#wakeword_thresh_custom').inputValue(), '0.6');
    let thresholds = await page.evaluate(() => {
        let requests = [];
        let original = window.genericRequest;
        try {
            window.genericRequest = (route, args) => requests.push([route, args.threshold]);
            for (let value of ['', '-0.001', '1.001', '0.555']) {
                document.getElementById('wakeword_thresh_custom').value = value;
                WakeWordUI.saveWord('custom');
            }
        }
        finally {
            window.genericRequest = original;
        }
        return requests;
    });
    assert.deepEqual(thresholds, [['AudioLabWakeConfigureWord', 0.555]]);
    let wake = page.locator('#wakeword_swarm_preset');
    await wake.evaluate(select => {
        select.value = 'No suppression';
        select.dispatchEvent(new Event('change'));
    });
    assert.equal(await page.locator('#wakeword_setting_denoise').isChecked(), false);
    assert.equal(await page.locator('#wakeword_setting_eos_silence').inputValue(), '600');
    await wake.evaluate(select => {
        select.value = 'Short pauses';
        select.dispatchEvent(new Event('change'));
    });
    assert.equal(await page.locator('#wakeword_setting_eos_silence').inputValue(), '350');
    assert.equal(await page.evaluate(() => window.savedWake), undefined);
    assert.equal(await page.evaluate(() => {
        WakeWordUI.saveSettings();
        return window.savedWake.EndOfSpeechSilenceMs;
    }), 350);
    let swarm = panel.locator('select').filter({ has: page.locator('option[value="Short pauses"]') });
    assert.equal(await swarm.locator('option[value="Image only"]').count(), 0);
    await swarm.selectOption('Short pauses');
    assert.equal(await panel.locator('input[type="number"][max="10000"]').inputValue(), '850');
    let title = panel.getByPlaceholder('Swarm preset name');
    let save = panel.getByRole('button', { name: 'Save Swarm preset' });
    await title.fill('My voice');
    await save.click();
    let saved = await page.evaluate(() => window.savedAudio);
    assert.equal(saved.title, 'My voice');
    assert.deepEqual(saved.param_map, { voicesilencems: '850', kokorovoice: 'af_heart' });
    await swarm.focus();
    assert.equal(await swarm.locator('option[value="My voice"]').count(), 1);
    let recognizer = panel.locator('select').filter({ has: page.locator('option[value="multi"]') });
    await recognizer.selectOption('multi');
    await panel.locator('select').filter({ has: page.locator('option[value="uk"]') }).selectOption('uk');
    await title.fill('Ukrainian');
    await save.click();
    assert.equal(await page.evaluate(() => window.savedAudio.param_map.language), 'uk');
    await recognizer.selectOption('english');
    let start = page.getByRole('button', { name: 'Start', exact: true });
    await page.evaluate(() => voiceFake.install({ micError: 'NotAllowedError' }));
    await start.click();
    await page.getByText('The microphone is blocked.', { exact: false }).first().waitFor();
    assert.equal(await page.evaluate(() => voiceFake.socket), null);
    const avatar = page.getByRole('checkbox', { name: 'Show talking avatar' });
    const face = page.locator('.voice-agent-face');
    assert.equal(await face.isVisible(), false);
    await avatar.check();
    assert.equal(await face.isVisible(), true);
    await page.evaluate(() => {
        // Exercise the scheduler without playing sound. Freeze the output clock independently of arrival.
        window.starts = [];
        window.output = 0;
        AudioContext.prototype.getOutputTimestamp = () => ({ contextTime: window.output });
        AudioBufferSourceNode.prototype.start = function (when) { window.starts.push(when); };
        window.sendFrame = turn => {
            const buffer = new ArrayBuffer(4 + 2 * 3200);
            new DataView(buffer).setInt32(0, turn, true);
            new Int16Array(buffer, 4).fill(5000);
            voiceFake.socket.deliver(buffer);
        };
    });
    await page.evaluate(() => voiceFake.install());
    await start.click();
    await page.waitForFunction(() => voiceFake.setup?.model == 'test');
    assert.equal(await page.evaluate(() => voiceFake.setup.voicesilencems), 850);
    await page.evaluate(() => {
        voiceFake.state('Listening');
        voiceFake.say('user', 'hello', 1);
    });
    await page.evaluate(() => {
        sendFrame(1);
        sendFrame(2);
        window.output = starts[0] + 0.04;
    });
    const mouthAt = value => page.waitForFunction(expected =>
        Number(document.querySelector('.voice-agent-face').style.getPropertyValue('--mouth')) === expected, value);
    await mouthAt(1);
    await page.evaluate(() => {
        voiceFake.send({ bargein: { turnId: 1 } });
        sendFrame(1); // Late packet from the interrupted turn.
        sendFrame(2);
    });
    await mouthAt(0);
    const starts = await page.evaluate(() => window.starts);
    assert.equal(starts.length, 3);
    assert.ok(starts[2] >= starts[1] + 3200 / 24000 - 1e-6);
    await page.evaluate(() => { window.output = starts[1] + 0.04; });
    await mouthAt(1);
    await panel.evaluate(el => { el.parentElement.hidden = true; });
    await panel.evaluate(el => { el.parentElement.hidden = false; });
    await show();
    assert.equal(await panel.count(), 1);
    await page.getByText('hello', { exact: true }).waitFor();
    await page.getByRole('button', { name: 'Stop', exact: true }).click();
    assert.equal(await page.evaluate(() => voiceFake.socket.sent.at(-1).end), true);

    await mouthAt(0);
    await page.evaluate(() => sessionStorage.setItem('readOnly', 'true'));
    // A bookmarked tab can already be visible when SwarmUI finishes initializing the session.
    await page.reload();
    await page.evaluate(() => {
        document.querySelector('#maintab_voiceagent').classList.add('active');
        sessionReadyCallbacks.forEach(fn => fn());
    });
    assert.equal(await panel.count(), 1);
    assert.equal(await avatar.isChecked(), true);
    assert.equal(await face.isVisible(), true);
    assert.equal(await save.count(), 0);
    assert.deepEqual(errors, []);
});

test('Install uses the selected Hartsy model and exposes local-only, repair and cancel states', async t => {
    let server = createFixture();
    await new Promise((resolve, reject) => server.once('error', reject).listen(0, '127.0.0.1', resolve));
    t.after(() => server.close());
    let browser = await chromium.launch();
    t.after(() => browser.close());
    let page = await browser.newPage();
    let errors = [];
    page.on('pageerror', error => errors.push(error.message));
    page.setDefaultTimeout(5000);
    await page.goto('http://127.0.0.1:' + server.address().port);
    await page.evaluate(() => {
        window.escapeHtml = value => String(value);
        window.modalHeader = id => '<div id="' + id + '">';
        window.modalFooter = () => '</div>';
        window.$ = () => ({ modal() {} });
        window.makeWSRequest = (route, args, receive, depth, failure, opened) => {
            window.install = {route, args};
            opened({readyState: 1, addEventListener() {}, send: msg => { window.cancelled = msg; }});
        };
        audioLabShowInstallModal({id: 'whisper_stt', name: 'Whisper', available: true, models: [
            {id: 'tiny', name: 'Tiny', description: 'Compact model', audio_details: '16 kHz mono to text | FP32 | CPU only', hartsy_url: 'https://hartsy.ai/card', source_url: 'https://other.invalid'},
            {id: 'base', name: 'Base', managed: true, description: 'Shared with streaming', license: 'Apache 2.0', audio_details: '16 kHz mono to text | FP32 | ~292MB download | VRAM ~1GB'},
            {id: 'large', name: 'Large', install_issue: 'Local only', source_url: 'https://other.invalid'},
            {id: 'local', name: 'Manual', installed: true}
        ]});
    });
    let modal = page.locator('#audiolab_install_modal');
    assert.deepEqual(await modal.locator('a').evaluateAll(links => links.map(a => a.href)), ['https://hartsy.ai/card']);
    assert.equal(await modal.locator('tr[data-model-id="large"] button').count(), 0);
    assert.equal(await modal.locator('tr[data-model-id="local"] button').count(), 0);
    let incomplete = modal.locator('tr[data-model-id="base"]');
    assert.match(await incomplete.innerText(), /16 kHz mono to text \| FP32 \| ~292MB download \| VRAM ~1GB \| Apache 2\.0/);
    assert.match(await incomplete.innerText(), /Shared with streaming/);
    assert.doesNotMatch(await incomplete.innerText(), /Compact model/);
    let tiny = modal.locator('tr[data-model-id="tiny"]');
    assert.match(await tiny.innerText(), /Compact model/);
    assert.doesNotMatch(await tiny.innerText(), /VRAM/);
    assert.equal(await incomplete.locator('[data-model-status]').innerText(), 'Incomplete');
    assert.deepEqual(await incomplete.locator('button').allInnerTexts(), ['Remove', 'Repair']);
    await modal.locator('tr[data-model-id="tiny"] button').click();
    assert.deepEqual(await page.evaluate(() => window.install),
        {route: 'AudioLabInstallEngine', args: { provider_id: 'whisper_stt', model_id: 'tiny' }});
    await modal.getByText('Cancel tiny').click();
    assert.equal(await page.evaluate(() => window.cancelled), 'cancel');
    await page.evaluate(() => {
        audioLabShowInstallModal({id: 'controlfoley_sfx', name: 'ControlFoley', available: true, models: [
            {id: 'large-44k', name: 'ControlFoley', managed: true, installed: true, conditioning: ['video']}
        ]});
    });
    let foley = modal.locator('tr[data-model-id="large-44k"]');
    assert.equal(await foley.getByText(/Add video/).count(), 0);
    await foley.getByText(/Add reference audio/).click();
    assert.deepEqual(await page.evaluate(() => window.install),
        {route: 'AudioLabInstallEngine', args: { provider_id: 'controlfoley_sfx', model_id: 'large-44k', conditioning: 'reference' }});
    assert.deepEqual(errors, []);
});

test('Swarm card callback replaces empty image dimensions only for AudioLab', async t => {
    let server = createFixture();
    await new Promise((resolve, reject) => server.once('error', reject).listen(0, '127.0.0.1', resolve));
    t.after(() => server.close());
    let browser = await chromium.launch();
    t.after(() => browser.close());
    let page = await browser.newPage();
    await page.goto('http://127.0.0.1:' + server.address().port);
    let result = await page.evaluate(() => {
        window.sdModelBrowser = { modelDescribeCallbacks: [] };
        window.safeHtmlOnly = value => '<div class="safe-html-only">' + value + '</div>';
        window.escapeHtml = value => value.replaceAll('<', '&lt;');
        sessionReadyCallbacks.forEach(fn => fn());
        let original = { description: '<b>Resolution:</b> <span><div class="safe-html-only">0x0</div></span><br><b>Usage Hint:</b> <span>44.1 kHz stereo &amp; Q8</span><br>',
            searchable: 'Resolution: 0x0, Author: MiniMax' };
        let audio = { ...original }, other = { ...original };
        let data = { name: 'Audio Models/MiniMaxMusic3/q8', tags: ['audiolab'], license: 'MIT <test>', usage_hint: '44.1 kHz stereo & Q8' };
        for (let fn of sdModelBrowser.modelDescribeCallbacks) {
            fn(audio, { data });
            fn(other, { data: { ...data, name: 'Other/model' } });
        }
        return { audio, other, original };
    });
    assert.deepEqual(result.original, result.other);
    assert.equal(result.audio.searchable, 'Author: MiniMax');
    assert.equal(result.audio.description, '<b>Audio:</b> <span>44.1 kHz stereo &amp; Q8</span><br><b>License:</b> MIT &lt;test>');
});
