import { addClip, deleteClip, getClips, still } from './configurationpage?name=PrerollPlus.api.js';
import { problems } from './configurationpage?name=PrerollPlus.folder.js';
import { address, esc, isEveryday, megabytes, nameOf, plural, rulesOf } from './configurationpage?name=PrerollPlus.text.js';

const AGAIN_MS = 5000;

const plays = clip => clip.state === 'waiting' ? 'Not yet, the file is still being copied'
    : clip.state === 'unreadable' ? 'Never, Jellyfin finds no video in this file'
        : clip.rules.off ? 'Off'
            : isEveryday(clip) ? 'Any time'
                : [...new Set(rulesOf(clip).map(([kind]) => kind).filter(kind => kind !== 'Except').map(kind => kind === 'Title has' ? 'Title' : kind))].join(', ');

export async function show(view) {
    let timer, active = true, adding = false;
    view.main.innerHTML = `<div class="top"><div><h1 tabindex="-1">Clips</h1><p class="soft" data-total></p></div>
        <div><button type="button" class="btn main" data-add>Add clips</button><input type="file" accept="video/*,.mkv,.ts" multiple hidden></div></div>
        <div data-problems></div>
        <div class="scroll"><table><thead><tr><th scope="col">File</th><th scope="col">Plays</th><th scope="col" class="num">Length</th><th scope="col" class="num">Size</th><th scope="col"><span class="unseen">Delete</span></th></tr></thead><tbody></tbody></table></div>`;
    const input = view.$('input[type=file]'), body = view.$('tbody');

    async function load() {
        clearTimeout(timer);
        const state = await getClips();
        if (!active) return;
        view.$('[data-total]').textContent = `${plural(state.clips.length, 'file', 'files')}, ${megabytes(state.clips.reduce((sum, c) => sum + c.size, 0))}`;
        view.$('[data-problems]').innerHTML = state.folder ? problems(state) : `<p class="hint">Choose a folder on the <a href="${address('overview')}">Overview</a> first.</p>`;
        view.$('[data-add]').disabled = !state.writable;
        view.$('table').hidden = !state.clips.length;
        view.draw(body, state.clips.map(clip => `<tr class="${clip.rules.off ? 'off' : ''}">
            <td><a href="${address('clip', { clip: clip.file, from: 'clips' })}">${clip.image ? `<img src="${esc(still(clip, 90))}" alt="">` : '<span class="blank"></span>'}${esc(clip.file)}</a></td>
            <td>${plays(clip)}</td><td class="num">${clip.seconds ? `${clip.seconds.toFixed(1)} s` : ''}</td><td class="num">${megabytes(clip.size)}</td>
            <td class="num"><button type="button" class="x" data-delete="${esc(clip.file)}" data-key="delete ${esc(clip.file)}" aria-label="Delete ${esc(clip.file)}" title="Delete">×</button></td></tr>`).join(''));
        if (state.clips.some(c => c.state === 'waiting')) timer = setTimeout(() => view.attempt(load), AGAIN_MS);
    }

    async function add(files) {
        if (!files.length || adding) return;
        adding = true;
        const added = [], failed = [];
        for (const file of files) {
            const progress = part => view.tell(`Adding ${file.name}: ${part < 1 ? `${Math.floor(part * 100)} %` : 'reading it'}`);
            progress(0);
            try {
                await addClip(file, progress);
                added.push(file.name);
            } catch (error) {
                failed.push(error.message);
            }
        }
        adding = false;
        if (!active) return;
        if (added.length === 1 && !failed.length) return view.go('clip', { clip: added[0], from: 'clips' });
        await view.attempt(load);
        view.tell([added.length && `${plural(added.length, 'clip', 'clips')} added.`, ...failed].filter(Boolean).join(' '));
    }

    view.$('[data-add]').onclick = () => input.click();
    input.onchange = () => { add([...input.files]); input.value = ''; };
    body.onclick = async e => {
        const file = e.target.closest('[data-delete]')?.dataset.delete;
        if (!file || !await view.confirm(`Delete ${file}? The file and its rules are gone for good.`, 'Delete')) return;
        await view.attempt(async () => {
            await deleteClip(file);
            await load();
            view.$('h1').focus({ preventScroll: true });
            view.tell(`${nameOf(file)} deleted`);
        });
    };

    // Files can be dropped anywhere on the page.
    let depth = 0;
    const hasFiles = e => e.dataTransfer?.types.includes('Files');
    const over = on => view.root.classList.toggle('drop', on);
    const drag = {
        dragenter: e => { if (hasFiles(e)) { e.preventDefault(); depth++; over(true); } },
        dragleave: e => { if (hasFiles(e) && --depth <= 0) { depth = 0; over(false); } },
        dragover: e => { if (hasFiles(e)) e.preventDefault(); },
        drop: e => { if (hasFiles(e)) { e.preventDefault(); depth = 0; over(false); add([...e.dataTransfer.files]); } }
    };
    for (const [name, handler] of Object.entries(drag)) document.addEventListener(name, handler);
    const stop = () => {
        active = false;
        clearTimeout(timer);
        over(false);
        for (const [name, handler] of Object.entries(drag)) document.removeEventListener(name, handler);
    };

    await view.attempt(load);
    return stop;
}
