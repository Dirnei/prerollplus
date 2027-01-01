import { getTitle, poster } from './configurationpage?name=PrerollPlus.api.js';
import { esc, kindName, label } from './configurationpage?name=PrerollPlus.text.js';

/** A poster; the name shows while there is no picture. */
export const cover = (title, height) => `<span>${esc(title.name)}</span><img src="${esc(poster(title.id, height))}" alt="" loading="lazy">`;

/** Rules are kept in attributes as JSON. */
export const ruleAttribute = (name, rule) => `data-${name}="${esc(JSON.stringify(rule))}"`;

/** All a title can be added by, each with a button. */
export function details(title, store) {
    const line = (name, values) => `<p class="soft small">${name}</p>${values.length ? `<div class="chips">${values.map(({ name: value, rule, count }) => {
        const on = store.has(rule);
        return `<button type="button" class="btn" ${ruleAttribute('add', rule)} data-key="add ${esc(JSON.stringify(rule))}" ${on ? 'disabled' : ''} aria-label="Add ${kindName(rule).toLowerCase()} ${esc(value)}" title="${on ? 'Added' : 'Add to this clip'}">${esc(value)} (${count.films + count.series})</button>`;
    }).join('')}</div>` : '<p class="small none">None</p>'}`;
    return `<div class="info">${title.rule.series ? '' : line('Franchise', title.franchises)}${line('Genres', title.genres)}${line('Studios', title.studios)}${line('Tags', title.tags)}</div>`;
}

/** A grid of posters in which one can be opened to see why it is covered. */
export async function posterGrid(titles, open, store, name) {
    const details_ = open && titles.some(t => t.id === open) ? await getTitle(open) : null;
    return `<ul class="posters" aria-label="${esc(name)}">${titles.map(title => {
        const isOpen = details_ && title.id === open;
        const more = isOpen ? `<li class="full"><div class="rhead"><div><b>${esc(title.name)}</b><span class="soft">${[title.year, ...title.rules.map(label)].filter(Boolean).map(esc).join(', ')}</span></div>
            ${title.rules.some(store.has) && !store.isOut(details_.rule) ? `<button type="button" class="btn" ${ruleAttribute('out', details_.rule)} data-covering="${esc(JSON.stringify(title.rules))}" aria-label="Leave out ${esc(title.name)}">Leave out</button>` : ''}</div>${details(details_, store)}</li>` : '';
        return `<li><button type="button" class="cover" data-open="${esc(title.id)}" data-key="open ${esc(title.id)}" aria-expanded="${!!isOpen}" aria-label="${esc(title.name)}" title="${esc(title.name)}${title.year ? `, ${title.year}` : ''}">${cover(title, 210)}</button></li>${more}`;
    }).join('')}</ul>`;
}

/** Titles without a poster show their name instead. */
export const hideMissing = element => element.addEventListener('error', e => { if (e.target.matches?.('.cover img')) e.target.remove(); }, true);
