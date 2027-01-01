import { browse, getCovered, getTitle } from './configurationpage?name=PrerollPlus.api.js';
import { cover, details, hideMissing, posterGrid, ruleAttribute } from './configurationpage?name=PrerollPlus.posters.js';
import { openClip } from './configurationpage?name=PrerollPlus.rules.js';
import { address, countOf, esc, kindName, label, matchOf, nameOf, same, size, valueOf, withoutOf } from './configurationpage?name=PrerollPlus.text.js';

const TABS = { all: 'All', franchise: 'Franchises', title: 'Titles', genre: 'Genres', studio: 'Studios', tag: 'Tags' };
const TYPING_MS = 150;
const wordsTitle = rule => `Anything with "${rule.words}" in the title`;

export async function show(view) {
    const { params } = view, file = params.clip ?? '', back = { clip: file, ...(params.from ? { from: params.from } : {}) };
    view.main.innerHTML = `<a class="back" href="${address('clip', back)}">Back to ${esc(nameOf(file))}</a><h1 tabindex="-1">Titles for ${esc(nameOf(file))}</h1>
        <div class="together"></div>
        <div class="browse"><div class="side"><input type="text" name="q" placeholder="Title, franchise, genre, studio or tag" aria-label="Find titles to add" spellcheck="false" autocomplete="off">
            <div class="tabs" role="group" aria-label="Show">${Object.entries(TABS).map(([by, name]) => `<button type="button" data-tab="${by}">${name}</button>`).join('')}</div><div class="found"></div></div>
            <div class="preview" tabindex="-1" role="region" aria-label="Titles"></div></div>`;
    const field = view.$('[name=q]'), found = view.$('.found'), together = view.$('.together'), preview = view.$('.preview');

    // The page itself stays still: what is left of the window belongs to the list and the posters.
    const fit = () => {
        view.root.style.height = '';
        view.root.style.height = `${innerHeight - view.root.getBoundingClientRect().top - scrollY}px`;
    };
    view.root.classList.add('still');
    addEventListener('resize', fit);
    fit();

    let by = 'genre'; // the list on the left
    let selected = null; // the entry whose titles are shown on the right; looking at it changes no rule
    let open = null; // the poster that is unfolded
    let choices = { items: [], total: 0 };
    let typing, asked = 0;

    const store = await openClip(view, draw);

    function drawChoices() {
        const text = field.value.trim(), { items, total } = choices;
        for (const tab of view.main.querySelectorAll('[data-tab]')) tab.setAttribute('aria-pressed', tab.dataset.tab === by);
        const note = ({ rule, count, year }) => store.has(rule) ? 'Added'
            : rule.title ? [by === 'all' && (rule.series ? 'Series' : 'Film'), year].filter(Boolean).join(' from ')
                : by === 'all' && !rule.words ? `${kindName(rule)}, ${size(count)}` : size(count);
        const at = found.querySelector('ul')?.scrollTop ?? 0;
        view.draw(found, items.length ? `<ul class="names" aria-label="Results">${items.map(choice => `<li><button type="button" ${ruleAttribute('select', choice.rule)} data-key="select ${esc(JSON.stringify(choice.rule))}" aria-pressed="${!!selected && same(selected, choice.rule)}"><span>${esc(choice.rule.words ? wordsTitle(choice.rule) : choice.name)}</span><small>${esc(note(choice))}</small></button></li>`).join('')}</ul>${total > items.length ? `<p class="soft small">The ${items.length} most common of ${total}. Type to find the others.</p>` : ''}`
            : `<p class="soft">${by !== 'all' ? `No ${TABS[by].toLowerCase()} match this. ${text ? 'Try All.' : ''}` : text ? 'Nothing matches this.' : 'Type a name, or open one of the lists above to browse.'}</p>`);
        const list = found.querySelector('ul');
        if (list) list.scrollTop = at;
    }

    async function search() {
        const mine = ++asked, answer = await browse(by, field.value.trim());
        if (mine !== asked) return; // typed on in the meantime
        choices = answer;
        drawChoices();
        found.querySelector('ul')?.scrollTo(0, 0);
    }

    async function drawPreview(all) {
        const shown = selected, unfolded = open, at = preview.scrollTop;
        let html;
        if (shown) {
            const added = store.has(shown), covered = (await getCovered({ match: [shown] })).titles;
            const only = shown.title && covered[0];
            const note = shown.title ? [shown.series ? 'Series' : 'Film', only?.year].filter(Boolean).join(' from ')
                : `${shown.words ? '' : `${kindName(shown)}, `}${size(countOf(covered))}, and matching ones you add later`;
            html = `<div class="rhead"><div><h2>${esc(shown.words ? wordsTitle(shown) : valueOf(shown))}</h2><p class="soft">${esc(note)}</p></div>
                <button type="button" class="btn ${added ? '' : 'main'}" ${ruleAttribute(added ? 'remove' : 'add', shown)} data-key="main">${added ? 'Remove' : 'Add'}</button></div>
                ${only ? `<div class="one"><span class="cover">${cover(only, 420)}</span>${details(await getTitle(only.id), store)}</div>`
        : await posterGrid(covered, unfolded, store, 'Titles it covers')}`;
        } else if (all.length) {
            html = `<h2>Plays before ${size(countOf(all))}</h2>${await posterGrid(all, unfolded, store, 'Titles this clip plays before')}`;
        } else {
            html = matchOf(store.clip).length ? '<p class="soft">Nothing in your library fits yet. It applies as soon as you add a title that does.</p>' : '';
        }
        if (shown !== selected || unfolded !== open) return;
        view.draw(preview, html);
        preview.scrollTop = at;
    }

    async function draw() {
        const { clip } = store, match = matchOf(clip);
        const all = match.length ? (await getCovered(clip.rules.titles)).titles : [];
        if (store.clip !== clip) return;
        const chip = (text, attribute, rule, name, look) => `<span class="chosen ${look ? '' : 'out'}">${look ? `<button type="button" class="look" ${ruleAttribute('select', rule)}>${esc(text)}</button>` : esc(text)}<button type="button" class="x" ${ruleAttribute(attribute, rule)} aria-label="${esc(name)}">×</button></span>`;
        view.draw(together, match.length ? `<div class="chips">${match.map(r => chip(label(r), 'remove', r, `Remove ${label(r)}`, true)).join('')}${withoutOf(clip).map(r => chip(`without ${r.title}`, 'back', r, `Put back ${r.title}`, false)).join('')}</div>
            <p>Together: ${size(countOf(all))}${selected ? ' <button type="button" class="link" data-all>Show them</button>' : ''}</p>`
            : '<p class="soft">Nothing added yet. Click a name to see its titles first.</p>');
        drawChoices();
        await drawPreview(all);
    }

    field.oninput = () => { clearTimeout(typing); typing = setTimeout(() => view.attempt(search), TYPING_MS); if (field.value.trim() && by !== 'all' && !field.dataset.searched) { by = 'all'; field.dataset.searched = 'yes'; } };
    view.main.onclick = e => view.attempt(async () => {
        const button = e.target.closest('button');
        if (!button) return;
        const { tab, select, add, remove, back: putBack, out, covering } = button.dataset;
        if (tab) {
            by = tab;
            field.dataset.searched = 'yes';
            choices = { items: [], total: 0 };
            await search();
        } else if (select || 'all' in button.dataset) {
            selected = select ? JSON.parse(select) : null;
            open = null;
            preview.scrollTop = 0;
            await draw();
            if (!select) preview.focus({ preventScroll: true });
        } else if (button.dataset.open) {
            open = open === button.dataset.open ? null : button.dataset.open;
            await draw();
        } else {
            if (add) await store.add(JSON.parse(add));
            else if (remove) await store.remove(JSON.parse(remove));
            else if (putBack) await store.putBack(JSON.parse(putBack));
            else if (out) { open = null; await store.leaveOut(JSON.parse(out), JSON.parse(covering)); }
            if (!view.main.contains(document.activeElement)) preview.focus({ preventScroll: true });
        }
    });
    hideMissing(preview);

    await search();
    await draw();
    return () => {
        clearTimeout(typing);
        removeEventListener('resize', fit);
        view.root.classList.remove('still');
        view.root.style.height = '';
    };
}
