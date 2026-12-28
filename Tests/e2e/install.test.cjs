const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { test } = require('node:test');
const { chromium } = require('playwright-core');

// Release check only. Downloads scripts through the real dialog but never executes them.
test('both verified installer downloads target the requested desktop build', {
    skip: !process.env.AUDIOLAB_EXPECT_REVISION
}, async t => {
    let revision = process.env.AUDIOLAB_EXPECT_REVISION;
    assert.match(revision, /^[0-9a-f]{40}$/);
    let browser = await chromium.launch();
    t.after(() => browser.close());
    let page = await browser.newPage();
    let script = readFileSync(join(__dirname, '../../Assets/audio-send.js'), 'utf8');
    await page.route('https://studio.example/', route => route.fulfill({
        contentType: 'text/html',
        body: '<script>function registerMediaButton() {} function translate(s) { return s; }</script>'
    }));
    await page.goto('https://studio.example/');
    await page.addScriptTag({ content: script });
    await page.evaluate(() => AudioLabInstaller.show());
    for (let [label, file] of [['Windows', 'Install-AudioLab.ps1'], ['macOS or Linux', 'install-audiolab.sh']]) {
        let [download] = await Promise.all([
            page.waitForEvent('download', { timeout: 40000 }),
            page.getByRole('button', { name: label, exact: true }).click()
        ]);
        assert.equal(download.suggestedFilename(), file);
        let content = readFileSync(await download.path(), 'utf8');
        let pin = file.endsWith('.ps1') ? "$revision = '" + revision + "'" : 'revision=' + revision;
        assert.ok(content.split(/\r?\n/).includes(pin), file + ' has the wrong desktop revision');
    }
});
