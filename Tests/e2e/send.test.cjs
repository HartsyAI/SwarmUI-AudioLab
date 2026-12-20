const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { test } = require('node:test');
const { chromium } = require('playwright-core');

test('a remote Swarm tab sends one selected file only to its own DAW window', async t => {
    let browser = await chromium.launch();
    t.after(() => browser.close());
    let context = await browser.newContext();
    context.setDefaultTimeout(6000);
    let reads = [];
    let script = readFileSync(join(__dirname, '../../Assets/audio-send.js'), 'utf8');
    await context.route('**/*', route => {
        let url = new URL(route.request().url());
        if (url.hostname === '127.0.0.1') {
            return route.fulfill({ contentType: 'text/html', body: '<title>DAW</title>' });
        }
        if (url.pathname.startsWith('/View/')) {
            reads.push(url.pathname);
            return route.fulfill({ contentType: 'audio/wav', body: 'audio' });
        }
        return route.fulfill({ contentType: 'text/html', body: `<script>
            let session_id = "private", user_id = "alice";
            function getImageOutPrefix() { return "View/" + user_id; }
            function translate(s) { return s; }
            function registerMediaButton(name, action, title, types) { window.send = action; window.types = types; }
            ${script}
            </script><button onclick="send('View/alice/voice.wav?private=1')">Send</button>` });
    });
    let page = await context.newPage();
    await page.goto('https://studio.example/');
    assert.deepEqual(await page.evaluate(() => window.types), ['audio']);
    let [app] = await Promise.all([page.waitForEvent('popup'), page.click('button')]);
    await app.waitForLoadState();
    assert.equal(new URL(app.url()).origin, 'http://127.0.0.1:5280');
    assert.ok(!app.url().includes('private'));
    await page.evaluate(() => send('View/alice/other.wav'));
    assert.equal(context.pages().length, 2);
    await app.evaluate(() => {
        window.receipts = [];
        window.id = new URLSearchParams(location.hash.slice(1)).get('audioLab');
        addEventListener('message', e => receipts.push(e.data));
        window.reply = (type, token = id) => opener.postMessage({type: 'audiolab/' + type, id: token}, 'https://studio.example');
        reply('ready', 'wrong');
    });
    let [impostor] = await Promise.all([page.waitForEvent('popup'), page.evaluate(() => { window.open('http://127.0.0.1:5280/'); })]);
    await impostor.waitForLoadState();
    await impostor.evaluate(id => opener.postMessage({ type: 'audiolab/ready', id }, 'https://studio.example'), await app.evaluate(() => id));
    await impostor.close();
    assert.deepEqual(reads, []);
    await app.evaluate(() => { reply('ready'); reply('ready'); });
    await app.waitForFunction(() => receipts.length);
    assert.deepEqual(await app.evaluate(async () => {
        let { file, ...envelope } = receipts[0];
        return [receipts.length, file.name, await file.text(), Object.keys(envelope).sort()];
    }), [1, 'voice.wav', 'audio', ['id', 'type']]);
    assert.deepEqual(reads, ['/View/alice/voice.wav']);
    await app.evaluate(() => reply('cancelled'));
    await page.getByText('Import cancelled.').waitFor();
    let [second] = await Promise.all([page.waitForEvent('popup'), page.evaluate(() => send('View/bob/other.wav'))]);
    await second.waitForLoadState();
    await second.evaluate(() => opener.postMessage({type:'audiolab/ready',
        id:new URLSearchParams(location.hash.slice(1)).get('audioLab')}, 'https://studio.example'));
    await page.getByText('Select an audio result in your SwarmUI outputs.').waitFor();
    assert.deepEqual(reads, ['/View/alice/voice.wav']);
});

test('no file leaves while the DAW is offline, installation needs a click, retry sends once', async t => {
    let browser = await chromium.launch();
    t.after(() => browser.close());
    let context = await browser.newContext();
    context.setDefaultTimeout(6000);
    let page = await context.newPage();
    let reads = 0, installs = 0;
    let script = readFileSync(join(__dirname, '../../Assets/audio-send.js'), 'utf8');
    await context.route('**/*', route => {
        let url = new URL(route.request().url());
        if (url.hostname == '127.0.0.1') {
            return route.fulfill({ contentType: 'text/html', body: '<title>Waiting</title>' });
        }
        if (url.hostname == 'raw.githubusercontent.com') {
            installs++;
            return route.fulfill({ contentType: 'text/plain', headers: {'Access-Control-Allow-Origin':'*'}, body:'wrong file' });
        }
        if (url.pathname == '/Output/test.wav') {
            reads++;
            return route.fulfill({ contentType: 'audio/wav', body: 'audio' });
        }
        return route.fulfill({ contentType: 'text/html', body: `<script>
            let session_id = "private";
            let delay = window.setTimeout;
            window.setTimeout = (fn, ms) => delay(fn, ms == 12000 ? 150 : ms);
            function getImageOutPrefix() { return "Output"; }
            function translate(s) { return s; }
            function registerMediaButton(name, action) { window.send = action; }
            ${script}
            </script><button onclick="send('Output/test.wav')">Send</button>` });
    });
    await page.goto('https://studio.example/');
    let click = name => page.getByRole('button', { name, exact: true }).click();
    let [old] = await Promise.all([page.waitForEvent('popup'), click('Send')]);
    await click('Install AudioLab DAW');
    assert.equal(installs, 0);
    await click('Windows');
    await page.getByText('Could not download and verify', { exact:false }).waitFor();
    assert.equal(installs, 1);
    await click('Close');
    let [app] = await Promise.all([page.waitForEvent('popup'), click('Retry')]);
    await app.waitForLoadState();
    let ready = () => opener.postMessage({type: 'audiolab/ready', id: new URLSearchParams(location.hash.slice(1)).get('audioLab')},
        'https://studio.example');
    await old.evaluate(ready);
    assert.equal(reads, 0);
    await app.evaluate(() => { window.receipts = []; addEventListener('message', e => receipts.push(e.data)); });
    await app.evaluate(ready);
    await app.waitForFunction(() => receipts.length > 0);
    assert.equal(reads, 1);
    await app.evaluate(() => opener.postMessage({ type: 'audiolab/imported', id: receipts[0].id }, 'https://studio.example'));
    await page.getByText('Imported into AudioLab.').waitFor();
});
