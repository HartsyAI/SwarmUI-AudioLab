/** A single selected result crosses the browser boundary. No Swarm URL, metadata or key is sent. */
class AudioLabSend {
    static origin = 'http://127.0.0.1:5280';
    static pending = null;

    /** Start in the click handler so the browser permits the new tab. */
    static send(src) {
        if (this.pending) {
            if (!this.pending.popup?.closed) {
                this.pending.popup?.focus();
            }
            return;
        }
        let transfer = new AudioLabSend();
        this.pending = transfer;
        transfer.owner = session_id;
        transfer.source = src;
        transfer.start();
    }

    /** Reopening is allowed only until the receiver has taken the file. */
    start() {
        this.id = Array.from(crypto.getRandomValues(new Uint8Array(16)), n => n.toString(16).padStart(2, '0')).join('');
        let hash = new URLSearchParams({ audioLab: this.id, from: location.origin });
        this.popup = window.open(AudioLabSend.origin + '/#' + hash, '_blank');
        if (!this.popup) {
            this.finish('Allow pop-ups for SwarmUI, then try Send to AudioLab again.');
            return;
        }
        this.waiting = true;
        this.offline = false;
        this.notice('Opening AudioLab on this device…');
        this.slow = setTimeout(() => this.notice('Start AudioLab on this device, then retry the connection.', true), 12000);
        this.expire = setTimeout(() => this.cancel('The transfer expired. Send the audio again.'), 300000);
        this.watch = setInterval(() => {
            if (session_id !== this.owner) {
                this.cancel('The SwarmUI session changed. Select the result again.');
            }
            else if (this.popup.closed && !this.waiting) {
                this.cancel('The transfer ended. Check AudioLab before sending again.');
            }
            else if (this.popup.closed && !this.offline) {
                clearTimeout(this.slow);
                this.offline = true;
                this.notice('Start AudioLab on this device, then retry the connection.', true);
            }
        }, 1000);
        this.listener = event => this.receive(event);
        window.addEventListener('message', this.listener);
    }

    /** Only fetch the current user's Swarm output or an in-memory audio result. */
    async file() {
        let url = new URL(this.source, document.baseURI);
        let name;
        if (url.protocol === 'data:') {
            if (!url.href.startsWith('data:audio/')) {
                throw new Error('Select an audio result.');
            }
        }
        else {
            let prefix = new URL(getImageOutPrefix() + '/', document.baseURI);
            if (url.origin !== location.origin || url.username || url.password ||
                (url.protocol !== 'blob:' && !url.pathname.startsWith(prefix.pathname))) {
                throw new Error('Select an audio result in your SwarmUI outputs.');
            }
            if (url.protocol !== 'blob:') {
                name = decodeURIComponent(url.pathname.split('/').pop());
            }
        }
        let response = await fetch(url, { credentials: 'same-origin', redirect: 'error', signal: this.abort.signal });
        if (!response.ok) {
            throw new Error('SwarmUI could not read this audio result.');
        }
        let extensions = { 'audio/wav': 'wav', 'audio/x-wav': 'wav', 'audio/mpeg': 'mp3', 'audio/mp3': 'mp3',
            'audio/flac': 'flac', 'audio/ogg': 'ogg', 'audio/mp4': 'm4a', 'audio/x-m4a': 'm4a' };
        let type = response.headers.get('content-type')?.split(';')[0];
        if (!name && extensions[type]) {
            name = 'SwarmUI.' + extensions[type];
        }
        if (!name || !/\.(wav|mp3|ogg|flac|m4a)$/i.test(name) || type === 'text/html') {
            throw new Error('Use WAV, MP3, M4A, FLAC or OGG. Compressed audio needs the AudioLab decoder.');
        }
        let limit = 128 * 1024 * 1024;
        if (Number(response.headers.get('content-length')) > limit) {
            throw new Error('Choose an audio file up to 128 MiB.');
        }
        let parts = [], bytes = 0, reader = response.body.getReader();
        while (true) {
            let block = await reader.read();
            if (block.done) {
                break;
            }
            bytes += block.value.byteLength;
            if (bytes > limit) {
                throw new Error('Choose an audio file up to 128 MiB.');
            }
            parts.push(block.value);
        }
        if (!bytes) {
            throw new Error('This audio result is empty.');
        }
        return new File(parts, name, { type });
    }

    /** Match the exact tab, origin and one-use request before reading the result. */
    async receive(event) {
        if (!event.isTrusted || event.source !== this.popup || event.origin !== AudioLabSend.origin || event.data?.id !== this.id) {
            return;
        }
        if (session_id !== this.owner) {
            this.cancel('The SwarmUI session changed. Select the result again.');
            return;
        }
        let type = event.data.type;
        if (type === 'audiolab/ready' && this.waiting) {
            clearTimeout(this.slow);
            this.waiting = false;
            this.notice('Sending the selected audio…');
            try {
                this.abort = new AbortController();
                let file = await this.file();
                if (AudioLabSend.pending === this && session_id === this.owner) {
                    this.popup.postMessage({ type: 'audiolab/file', id: this.id, file }, AudioLabSend.origin);
                }
            }
            catch (error) {
                this.cancel(error.message);
            }
        }
        else if (type === 'audiolab/received') {
            this.notice('Choose a project and confirm the import in AudioLab.');
        }
        else if (type === 'audiolab/importing') {
            this.importing = true;
            this.notice('Importing in AudioLab…');
        }
        else {
            let results = new Map([
                ['audiolab/imported', 'Imported into AudioLab.'],
                ['audiolab/cancelled', 'Import cancelled.'],
                ['audiolab/expired', 'The transfer expired.'],
                ['audiolab/failed', 'Import failed. Check the message in AudioLab.'],
                ['audiolab/unsupported', 'AudioLab could not accept this file. Try a WAV file.']
            ]);
            if (results.has(type)) {
                this.finish(results.get(type));
            }
        }
    }

    /** Give the recipient control over the pending transfer without blocking the Generate tab. */
    notice(message, retry = false) {
        this.panel?.remove();
        let panel = document.createElement('aside');
        this.panel = panel;
        panel.className = 'audiolab-send';
        panel.setAttribute('role', 'status');
        panel.textContent = translate(message);
        let button = (label, action) => {
            let el = document.createElement('button');
            el.className = 'basic-button';
            el.textContent = translate(label);
            el.onclick = action;
            panel.appendChild(el);
        };
        if (retry) {
            button('Install AudioLab DAW', () => AudioLabInstaller.show());
            button('Retry', () => {
                this.stop();
                this.start();
            });
        }
        if (this === AudioLabSend.pending && !this.importing) {
            button('Cancel', () => this.cancel('Import cancelled.'));
        }
        else {
            button('Dismiss', () => panel.remove());
        }
        document.body.appendChild(panel);
        if (this !== AudioLabSend.pending) {
            setTimeout(() => panel.remove(), 9000);
        }
    }

    /** Cancel only the unconsumed offer. Never close the independent app. */
    cancel(message) {
        if (this === AudioLabSend.pending) {
            this.popup?.postMessage({ type: 'audiolab/cancel', id: this.id }, AudioLabSend.origin);
            this.finish(this.importing ? 'Check the import in AudioLab.' : message);
        }
    }

    stop() {
        clearTimeout(this.slow);
        clearTimeout(this.expire);
        clearInterval(this.watch);
        window.removeEventListener('message', this.listener);
        this.abort?.abort();
    }

    finish(message) {
        this.stop();
        this.source = null;
        AudioLabSend.pending = null;
        this.notice(message);
    }
}

registerMediaButton('Send to AudioLab', src => AudioLabSend.send(src), 'Import this audio in the standalone DAW', ['audio'], true);

/** The DAW publishes its own installers. Swarm only offers a download to the person using the browser. */
class AudioLabInstaller {
    static revision = 'e80aeba9ef4842e0387df6bc0ebde14386c1c45f';
    static scripts = [
        ['Windows', 'Install-AudioLab.ps1', 'sha256-Himh9QD8qkZKNf1uzqdmmpB2Fmca5jdaNBsMVyyurw0='],
        ['macOS or Linux', 'install-audiolab.sh', 'sha256-Vdd5ffR4Z62HZtTHmDSEgI4EQ1jcDS44ZkiSTDebyx8=']
    ];

    /** Create a translated SwarmUI action. */
    static button(label, action) {
        let button = document.createElement('button');
        button.type = 'button';
        button.className = 'basic-button';
        button.textContent = translate(label);
        button.onclick = action;
        return button;
    }

    /** Make independent controls for each audio backend card. */
    static controls() {
        let bar = document.createElement('div');
        bar.className = 'audiolab-daw-actions';
        bar.append(this.button('Open AudioLab', () => window.open(AudioLabSend.origin, '_blank', 'noopener,noreferrer')),
            this.button('Install AudioLab DAW', () => this.show()));
        return bar;
    }

    /** Download only after an explicit platform choice and an integrity check. */
    static show() {
        let dialog = document.createElement('dialog');
        dialog.className = 'audiolab-install';
        let heading = document.createElement('h3');
        heading.textContent = translate('Install AudioLab DAW');
        dialog.setAttribute('aria-label', heading.textContent);
        let description = document.createElement('p');
        description.textContent = translate('Run the downloaded installer on this device. It requires Git and the .NET 10 SDK, plus curl on macOS and Linux. It clones the official AudioLab repository into your user folder, builds it and starts the DAW. Run the same file again to reopen it.');
        let note = document.createElement('p');
        note.setAttribute('role', 'status');
        note.textContent = translate('Choose your operating system. Nothing runs on the SwarmUI server.');
        let source = document.createElement('a');
        source.href = 'https://github.com/HartsyAI/AudioLab/tree/' + this.revision + '/scripts';
        source.target = '_blank';
        source.rel = 'noopener noreferrer';
        source.textContent = translate('View installer source');
        dialog.append(heading, description);
        for (let [label, file, integrity] of this.scripts) {
            let button = this.button(label, async () => {
                button.disabled = true;
                note.textContent = translate('Downloading installer…');
                try {
                    let url = 'https://raw.githubusercontent.com/HartsyAI/AudioLab/' + this.revision + '/scripts/' + file;
                    let response = await fetch(url, { integrity, credentials: 'omit', referrerPolicy: 'no-referrer',
                        signal: AbortSignal.timeout(30000) });
                    if (!response.ok) {
                        throw new Error('Download failed');
                    }
                    let link = document.createElement('a');
                    link.href = URL.createObjectURL(await response.blob());
                    link.download = file;
                    if (dialog.open) {
                        link.click();
                    }
                    setTimeout(() => URL.revokeObjectURL(link.href), 60000);
                    note.textContent = translate(file.endsWith('.ps1')
                        ? 'Review Install-AudioLab.ps1, then right-click it and choose Run with PowerShell.'
                        : 'Review the file, then run sh install-audiolab.sh from your downloads folder.');
                    if (AudioLabSend.pending) {
                        note.textContent += ' ' + translate('Once AudioLab is ready, close this dialog and choose Retry in SwarmUI.');
                    }
                }
                catch {
                    note.textContent = translate('Could not download and verify the installer. Check your connection or open the source on GitHub.');
                }
                finally {
                    button.disabled = false;
                }
            });
            dialog.appendChild(button);
        }
        dialog.append(note, source, this.button('Close', () => dialog.close()));
        dialog.onclose = () => dialog.remove();
        document.body.appendChild(dialog);
        dialog.showModal();
    }
}
