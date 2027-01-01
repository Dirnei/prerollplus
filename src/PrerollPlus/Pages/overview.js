import { getClips, putSettings, still, video } from './configurationpage?name=PrerollPlus.api.js';
import { askForFolder, problems } from './configurationpage?name=PrerollPlus.folder.js';
import { address, datesOf, esc, isEveryday, kindOf, matchOf, nameOf, ruleList, rulesOf, verdict } from './configurationpage?name=PrerollPlus.text.js';

const withRule = (...kinds) => clip => !clip.rules.off && matchOf(clip).some(r => kinds.includes(kindOf(r)));
const GROUPS = [
    ['Any time', clip => !clip.rules.off && isEveryday(clip)],
    ['Calendar', clip => !clip.rules.off && datesOf(clip).length > 0],
    ['Franchises', withRule('franchise')],
    ['Titles', withRule('title', 'words')],
    ['Genres', withRule('genre')],
    ['Studios', withRule('studio')],
    ['Tags', withRule('tag')],
    ['Off', clip => clip.rules.off]
];

export async function show(view) {
    const state = await getClips();
    if (!state.folder) {
        view.main.innerHTML = '<h1 tabindex="-1">Choose the folder with your clips</h1><p class="soft">Every video file in it is a clip. The rules are kept there too, so the folder is all there is to back up.</p><div data-folder></div>';
        askForFolder(view, view.$('[data-folder]'), '', () => show(view));
        return undefined;
    }

    const { reason, clips: playing } = state.today.plays;
    const today = new Set(reason === 'date' ? playing.map(c => c.file) : []);
    const card = clip => `<a class="clip ${clip.rules.off ? 'off' : ''}" href="${address('clip', { clip: clip.file })}" data-clip="${esc(clip.file)}">
        <span class="pic">${clip.image ? `<img src="${esc(still(clip, 300))}" alt="">` : ''}${today.has(clip.file) ? '<span class="live">Plays today</span>' : ''}</span>
        <b>${esc(nameOf(clip.file))}</b>${clip.rules.off || isEveryday(clip) ? '' : ruleList(rulesOf(clip), 5)}</a>`;
    const groups = GROUPS.map(([name, test]) => [name, state.clips.filter(test)]).filter(([, clips]) => clips.length);
    view.main.innerHTML = `<h1 tabindex="-1">Overview</h1>
        ${state.clips.length ? `<p class="soft">Today: ${esc(verdict(state.today.plays))}.</p>` : ''}
        ${problems(state)}
        ${state.clips.length || state.folderProblem ? '' : `<p>There are no clips in ${esc(state.folder)} yet.</p><p class="adds"><a class="btn main" href="${address('clips')}">Add clips</a></p>`}
        ${groups.map(([name, clips]) => `<section class="group"><h2>${name}</h2><div class="grid">${clips.map(card).join('')}</div></section>`).join('')}
        <section class="settings">
            <p><label>Play clips before <select name="playBefore"><option value="filmsAndSeries">films and series</option><option value="films">films only</option></select></label></p>
            <p>Clips folder: <b>${esc(state.folder)}</b> <button type="button" class="link" data-change>Change</button></p>
            <div data-folder></div>
        </section>`;

    const select = view.$('[name=playBefore]');
    let saved = select.value = state.playBefore;
    const savePlayBefore = async value => {
        const before = saved;
        try {
            await putSettings({ playBefore: value });
            saved = select.value = value;
            view.tell('Saved', value === before ? undefined : () => savePlayBefore(before));
        } catch (error) {
            select.value = saved;
            view.tell(`Not saved. ${error.message}`);
        }
    };
    select.addEventListener('change', () => savePlayBefore(select.value));
    view.$('[data-change]').addEventListener('click', () => {
        askForFolder(view, view.$('[data-folder]'), state.folder, async () => { await show(view); view.tell('Folder changed'); });
        view.$('[name=path]').focus();
    });

    // Pointing at a clip plays it silently.
    for (const link of view.main.querySelectorAll('.clip')) {
        link.addEventListener('pointerenter', e => {
            const source = video(state.clips.find(c => c.file === link.dataset.clip));
            if (!source || e.pointerType !== 'mouse' || matchMedia('(prefers-reduced-motion: reduce)').matches) return;
            const player = Object.assign(document.createElement('video'), { src: source, muted: true, loop: true });
            link.querySelector('.pic').append(player);
            player.play().catch(() => player.remove());
            link.addEventListener('pointerleave', () => { player.removeAttribute('src'); player.load(); player.remove(); }, { once: true });
        });
    }
    return undefined;
}
