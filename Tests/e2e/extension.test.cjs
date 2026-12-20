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
    let scripts = ['Assets/audio-voice-state.js', 'Assets/audio-voice.js', 'Assets/audio-integration.js',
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
            let featureSetChangers = [], hideParamCallbacks = [], backendsRevisedCallbacks = [], sessionReadyCallbacks = [];
            let gen_param_types = [], currentModelHelper = { curArch: 'kokoro_tts' }, session_id = 'test';
            let mainGenHandler = { doGenerate: () => 'generate', internalHandleData: () => 'result' };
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

    await show();
    let start = page.getByRole('button', { name: 'Start', exact: true });
    await page.evaluate(() => voiceFake.install({ micError: 'NotAllowedError' }));
    await start.click();
    await page.getByText('The microphone is blocked.', { exact: false }).first().waitFor();
    assert.equal(await page.evaluate(() => voiceFake.socket), null);
    await page.evaluate(() => voiceFake.install());
    await start.click();
    await page.waitForFunction(() => voiceFake.setup?.model == 'test');
    await page.evaluate(() => {
        voiceFake.state('Listening');
        voiceFake.say('user', 'hello', 1);
    });
    await panel.evaluate(el => { el.parentElement.hidden = true; });
    await panel.evaluate(el => { el.parentElement.hidden = false; });
    await show();
    assert.equal(await panel.count(), 1);
    await page.getByText('hello', { exact: true }).waitFor();
    await page.getByRole('button', { name: 'Stop', exact: true }).click();
    assert.equal(await page.evaluate(() => voiceFake.socket.sent.at(-1).end), true);

    // A bookmarked tab can already be visible when SwarmUI finishes initializing the session.
    await page.reload();
    await page.evaluate(() => {
        document.querySelector('#maintab_voiceagent').classList.add('active');
        sessionReadyCallbacks.forEach(fn => fn());
    });
    assert.equal(await panel.count(), 1);
    assert.deepEqual(errors, []);
});
