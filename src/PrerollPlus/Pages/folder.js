import { checkFolder, putSettings } from './configurationpage?name=PrerollPlus.api.js';
import { esc, plural } from './configurationpage?name=PrerollPlus.text.js';

/** What is wrong with the folder or its rules, in words. */
export function problems(state) {
    const list = [];
    if (state.folderProblem) list.push(`${state.folderProblem} No clip plays until it can be read.`);
    else if (state.rulesProblem) list.push(`${state.rulesProblem} No rule can be saved until this is corrected, and the rules last read apply.`);
    else if (state.folder && !state.writable) list.push(`Jellyfin cannot write to ${state.folder}. Clips play by their rules, but nothing can be changed.`);
    return list.map(text => `<p class="hint" role="alert">${esc(text)}</p>`).join('');
}

/** Asks for the folder and shows what is in it before it is saved. */
export function askForFolder(view, element, current, done) {
    element.innerHTML = `<form class="folder">
        <label>Folder with the clips, as Jellyfin sees it <input type="text" name="path" value="${esc(current)}" placeholder="/media/prerolls" spellcheck="false" autocomplete="off" required></label>
        <div class="adds"><button class="btn" name="check">Look inside</button><button type="button" class="btn main" name="save" disabled>Use this folder</button></div>
        <p class="result" aria-live="polite"></p></form>`;
    const form = element.firstElementChild, { path, save } = form.elements, result = form.querySelector('.result');
    path.addEventListener('input', () => { save.disabled = true; result.textContent = ''; });
    form.addEventListener('submit', async e => {
        e.preventDefault();
        try {
            const found = await checkFolder(path.value.trim());
            result.textContent = `${plural(found.clips, 'clip', 'clips')} found.${found.writable ? '' : ' Jellyfin cannot write to this folder, so rules cannot be saved.'}`;
            save.disabled = false;
            save.focus();
        } catch (error) {
            result.textContent = error.message;
        }
    });
    save.addEventListener('click', () => view.attempt(async () => {
        save.disabled = true;
        result.textContent = 'Reading the clips…';
        await putSettings({ folder: path.value.trim() });
        await done();
    }));
}
