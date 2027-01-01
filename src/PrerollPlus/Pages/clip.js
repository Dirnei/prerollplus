import { getCovered, still, video } from './configurationpage?name=PrerollPlus.api.js';
import { hideMissing, posterGrid, ruleAttribute } from './configurationpage?name=PrerollPlus.posters.js';
import { openClip } from './configurationpage?name=PrerollPlus.rules.js';
import { address, countOf, datesOf, daysIn, esc, isEveryday, kindName, label, matchOf, MONTHS, nameOf, sayDates, size, valueOf, withoutOf } from './configurationpage?name=PrerollPlus.text.js';

const PRESETS = {
    Christmas: { from: '12-01', to: '12-26' },
    'New Year': { from: '12-30', to: '01-07' },
    Easter: { easter: [-14, 1] },
    Halloween: { from: '10-24', to: '11-01' },
    'Own dates': { from: '07-01', to: '07-31' }
};
const OFTEN = { rarely: 'Rarely', normal: 'Normal', often: 'Often' };
const MAX_EASTER_DAYS = 60;

const two = n => String(n).padStart(2, '0');

function dateFields(date, index) {
    if (date.easter) {
        const field = (at, value, name) => `<input type="number" data-date="${index}" data-easter="${at}" data-key="date ${index} ${at}" min="0" max="${MAX_EASTER_DAYS}" value="${value}" aria-label="${name}">`;
        return `${field(0, -date.easter[0], 'Days before Easter')} days before Easter to ${field(1, date.easter[1], 'Days after Easter')} after`;
    }
    const field = (end, text) => {
        const [month, day] = date[end].split('-').map(Number), name = end === 'from' ? 'First' : 'Last';
        return `<span class="md">${text}<input type="number" data-date="${index}" data-end="${end}" data-part="day" data-key="date ${index} ${end} day" min="1" max="${daysIn(month)}" value="${day}" aria-label="${name} day"><select data-date="${index}" data-end="${end}" data-part="month" data-key="date ${index} ${end} month" aria-label="${name} month">${MONTHS.map((m, i) => `<option value="${i + 1}" ${i + 1 === month ? 'selected' : ''}>${m}</option>`).join('')}</select></span>`;
    };
    return field('from', 'From') + field('to', 'to');
}

export async function show(view) {
    const { params } = view, from = params.from || 'overview';
    const file = params.clip ?? '';
    view.main.innerHTML = `<a class="back" href="${address(from)}">Back to ${from}</a><h1 tabindex="-1">${esc(nameOf(file))}</h1><p class="soft file">${esc(file)}</p>
        <div class="two"><video controls playsinline preload="metadata"></video><div data-form></div></div><div data-matches></div>`;
    const form = view.$('[data-form]'), matches = view.$('[data-matches]'), player = view.$('video');
    let open = null;

    const store = await openClip(view, draw);

    async function draw() {
        const { clip } = store, off = !!clip.rules.off, match = matchOf(clip);
        // Before anything that waits, so that the page answers at once.
        const covered = match.length ? await getCovered(clip.rules.titles) : { titles: [], counts: [] };
        if (store.clip !== clip) return;
        const row = (kind, value, note, button) => `<li><span class="kind">${kind}</span><span class="val">${value}${note ? `<small>${note}</small>` : ''}</span>${button}</li>`;
        const x = (attributes, name) => `<button type="button" class="x" ${attributes} aria-label="${esc(name)}">×</button>`;
        const rows = [
            ...datesOf(clip).map((d, i) => row('Calendar', dateFields(d, i), '', x(`data-undate="${i}"`, `Remove ${sayDates(d)}`))),
            ...match.map((r, i) => row(kindName(r), esc(valueOf(r)), r.title ? '' : size(covered.counts[i]), x(ruleAttribute('remove', r), `Remove ${label(r)}`))),
            ...withoutOf(clip).map(r => row('Except', esc(r.title), '', x(ruleAttribute('back', r), `Put back ${r.title}`)))
        ];
        view.draw(form, `<div class="rhead"><h2>Rules</h2><label class="switch"><input type="checkbox" role="switch" name="on" data-key="on" ${off ? '' : 'checked'}><i></i>${off ? 'Off' : 'On'}</label></div>
            <p class="soft">${off ? 'This clip is off and never plays. Its rules are kept.' : isEveryday(clip) ? 'No rules, so this clip plays any time, in turn with the other everyday clips.' : 'Plays when any of these applies. The everyday clips pause then.'}</p>
            <ul class="rulelist">${rows.join('')}</ul>
            <div class="adds"><a class="btn main" href="${address('titles', { clip: clip.file, from })}">Add titles</a>
            <details class="menu"><summary class="btn main" data-key="dates">Add dates</summary><div>${Object.keys(PRESETS).map(name => `<button type="button" data-preset="${name}">${name}</button>`).join('')}</div></details></div>
            <p class="soft small">Titles can be a genre, studio, tag, franchise or a single film or series.</p>
            ${off ? '' : `<fieldset class="often"><legend>How often, compared to clips it takes turns with?</legend><div class="seg">${Object.entries(OFTEN).map(([value, name]) => `<label><input type="radio" name="often" value="${value}" data-key="often ${value}" ${(clip.rules.often ?? 'normal') === value ? 'checked' : ''}>${name}</label>`).join('')}</div></fieldset>`}`);
        await drawMatches(covered.titles);
    }

    async function drawMatches(titles) {
        if (!matchOf(store.clip).length) matches.innerHTML = '';
        else if (!titles.length) matches.innerHTML = '<h2>Plays before</h2><p class="soft">Nothing in your library fits yet. It applies as soon as you add a title that does.</p>';
        else view.draw(matches, `<h2>Plays before ${size(countOf(titles))}</h2>${await posterGrid(titles, open, store, 'Titles this clip plays before')}`);
        matches.titles = titles;
    }

    const focusAdd = () => view.$('.adds a')?.focus({ preventScroll: true });
    form.onclick = async e => {
        const button = e.target.closest('button');
        if (!button) return;
        const { undate, preset, remove, back } = button.dataset;
        if (preset) {
            await store.change(rules => { rules.dates = [...(rules.dates ?? []), structuredClone(PRESETS[preset])]; }, 'Added');
            return view.$(`[data-date="${datesOf(store.clip).length - 1}"]`)?.focus({ preventScroll: true });
        }
        if (undate) await store.change(rules => { rules.dates.splice(Number(undate), 1); }, 'Removed');
        else if (remove) await store.remove(JSON.parse(remove));
        else if (back) await store.putBack(JSON.parse(back));
        focusAdd();
    };
    const nameDate = index => form.querySelector(`[data-undate="${index}"]`).setAttribute('aria-label', `Remove ${sayDates(datesOf(store.clip)[index])}`);
    form.onchange = e => {
        const field = e.target, { date, easter, end, part } = field.dataset;
        if (field.name === 'on') return store.change(rules => { rules.off = !field.checked; }, field.checked ? 'Switched on' : 'Switched off');
        if (field.name === 'often') return store.change(rules => { rules.often = field.value; });
        // The fields are not drawn again, which would disturb typing; they only show the value that was saved.
        if (easter) {
            field.value = Math.min(MAX_EASTER_DAYS, Math.max(0, Math.round(Number(field.value)) || 0));
            store.change(rules => { rules.dates[date].easter[easter] = easter === '0' ? -field.value : Number(field.value); }, 'Saved', false);
            return nameDate(date);
        }
        if (part) {
            const dayField = form.querySelector(`[data-date="${date}"][data-end="${end}"][data-part=day]`);
            const month = Number(form.querySelector(`[data-date="${date}"][data-end="${end}"][data-part=month]`).value);
            dayField.max = daysIn(month);
            dayField.value = Math.min(daysIn(month), Math.max(1, Math.round(Number(dayField.value)) || 1));
            store.change(rules => { rules.dates[date][end] = `${two(month)}-${two(dayField.value)}`; }, 'Saved', false);
            return nameDate(date);
        }
    };
    matches.onclick = e => view.attempt(async () => {
        const button = e.target.closest('button');
        if (!button) return;
        if (button.dataset.open) {
            open = open === button.dataset.open ? null : button.dataset.open;
            await drawMatches(matches.titles);
        } else if (button.dataset.add) {
            await store.add(JSON.parse(button.dataset.add));
        } else if (button.dataset.out) {
            open = null;
            await store.leaveOut(JSON.parse(button.dataset.out), JSON.parse(button.dataset.covering));
            (matches.querySelector('.cover') ?? view.$('.adds a')).focus({ preventScroll: true });
        }
    });
    hideMissing(matches);

    const closeMenu = e => {
        const menu = view.$('.menu[open]');
        if (!menu || (e.type === 'keydown' ? e.key !== 'Escape' : menu.contains(e.target))) return;
        menu.open = false;
        if (e.type === 'keydown') menu.firstElementChild.focus();
    };
    document.addEventListener('click', closeMenu);
    document.addEventListener('keydown', closeMenu);

    if (video(store.clip)) player.src = video(store.clip);
    player.poster = still(store.clip, 600);
    await draw();
    return () => {
        player.pause();
        document.removeEventListener('click', closeMenu);
        document.removeEventListener('keydown', closeMenu);
    };
}
