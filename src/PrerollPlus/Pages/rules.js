import { getClips, putClip } from './configurationpage?name=PrerollPlus.api.js';
import { matchOf, same, withoutOf } from './configurationpage?name=PrerollPlus.text.js';

/** One clip whose changes are saved at once, one after the other, each with an undo. */
export async function openClip(view, redraw) {
    const load = async () => {
        const clip = (await getClips()).clips.find(c => c.file === view.params.clip);
        if (!clip) throw new Error(`${view.params.clip} is not in the folder any more.`);
        return clip;
    };
    const store = { clip: await load() };
    let saving = Promise.resolve();

    const save = (rules, text, undoable, draw) => {
        const before = store.clip.rules;
        store.clip = { ...store.clip, rules };
        saving = saving.then(async () => {
            try {
                await putClip(store.clip.file, rules);
                view.tell(text, undoable ? () => save(before, 'Undone', false, true) : undefined);
            } catch (error) {
                // Show what is stored, not what was wanted.
                await view.attempt(async () => { store.clip = await load(); });
                view.tell(`Not saved. ${error.message}`);
                draw = true;
            }
            if (draw) await redraw();
        });
        return saving;
    };

    /** Saves a changed copy of the rules. */
    store.change = (change, text = 'Saved', draw = true) => {
        const rules = structuredClone(store.clip.rules);
        change(rules);
        return save(rules, text, true, draw);
    };
    const changeTitles = (change, text) => store.change(rules => {
        const titles = { match: rules.titles?.match ?? [], without: rules.titles?.without ?? [] };
        change(titles);
        if (titles.match.length) rules.titles = titles;
        else delete rules.titles;
    }, text);
    const remove = (list, rule) => list.filter(r => !same(r, rule));
    store.has = rule => matchOf(store.clip).some(r => same(r, rule));
    store.isOut = rule => withoutOf(store.clip).some(r => same(r, rule));
    store.add = rule => changeTitles(t => { t.match.push(rule); t.without = remove(t.without, rule); }, 'Added');
    store.remove = rule => changeTitles(t => { t.match = remove(t.match, rule); }, 'Removed');
    // A title that was added itself is not added any more; left out as well if another rule covers it.
    store.leaveOut = (rule, covering) => changeTitles(t => {
        t.match = remove(t.match, rule);
        if (covering.some(r => !same(r, rule))) t.without.push(rule);
    }, 'Left out');
    store.putBack = rule => changeTitles(t => { t.without = remove(t.without, rule); }, 'Put back');
    return store;
}
