import { browse, getCalendar, getClips, getPlays, still } from './configurationpage?name=PrerollPlus.api.js';
import { problems } from './configurationpage?name=PrerollPlus.folder.js';
import { address, dateRows, dayNumber, esc, isoDay, matchOf, MONTHS, nameOf, ruleList, shortDay, titleRows, titleRulesOf, verdict } from './configurationpage?name=PrerollPlus.text.js';

const fullName = (title, twice) => twice.has(title.name) && title.year ? `${title.name} (${title.year})` : title.name;

export async function show(view) {
    const [state, { items }, { today }] = await Promise.all([getClips(), browse('title'), getCalendar()]);
    const clips = new Map(state.clips.map(c => [c.file, c]));
    const seen = new Set(), twice = new Set();
    for (const { name } of items) seen.has(name) ? twice.add(name) : seen.add(name);
    const titles = new Map(items.map(t => [fullName(t, twice).toLowerCase(), t]));
    let date = today, asked = 0;

    const link = file => address('clip', { clip: file, from: 'calendar' });
    const picture = (file, height) => { const clip = clips.get(file); return clip?.image ? `background-image:url('${esc(still(clip, height))}')` : ''; };
    const undated = state.clips.filter(c => c.state === 'ready' && !c.rules.off && matchOf(c).length);
    view.main.innerHTML = `<h1 tabindex="-1">Calendar</h1>${problems(state)}
        <p class="soft">Click a day to see what plays then, or a bar to open that clip.</p>
        <div class="scroll"><div class="cal"></div></div>
        ${undated.length ? `<section class="group"><h2>On any day, before certain titles</h2><div class="undated">${undated.map(c => `<a href="${link(c.file)}">${c.image ? `<img src="${esc(still(c, 150))}" alt="">` : ''}<span><b>${esc(nameOf(c.file))}</b>${ruleList(titleRulesOf(c), 5)}</span></a>`).join('')}</div></section>` : ''}
        <div class="now"><div class="screen"></div><div>
            <div class="ask"><label>If someone starts <input type="text" name="title" list="prerollPlusTitles" placeholder="any film" autocomplete="off"></label><datalist id="prerollPlusTitles">${[...titles.values()].map(t => `<option value="${esc(fullName(t, twice))}">`).join('')}</datalist>
            <label>on <input type="date" name="date" required></label> <button type="button" class="btn" data-today>Today</button></div>
            <p class="answer" aria-live="polite"></p><div class="why"></div></div></div>`;
    const calendar = view.$('.cal'), titleField = view.$('[name=title]'), dateField = view.$('[name=date]');

    async function draw() {
        const mine = ++asked, year = Number(date.slice(0, 4));
        const typed = titleField.value.trim().toLowerCase(), title = titles.get(typed);
        dateField.value = date;
        const [{ calendar: rows }, plays] = await Promise.all([getCalendar(year), typed && !title ? null : getPlays(title?.id, date)]);
        if (mine !== asked) return;

        view.$('h1').textContent = `Calendar ${year}`;
        const first = dayNumber(`${year}-01-01`), length = dayNumber(`${year + 1}-01-01`) - first, percent = days => days / length * 100;
        const starts = MONTHS.map((_, i) => dayNumber(`${year}-${String(i + 1).padStart(2, '0')}-01`) - first).concat(length);
        const place = ({ from, to }) => `left:${percent(dayNumber(from) - first)}%;width:${percent(dayNumber(to) - dayNumber(from) + 1)}%`;
        const pin = `<i class="pin" style="left:${percent(dayNumber(date) - first + 0.5)}%"></i>`;
        const bar = (file, period) => { const text = esc(`${nameOf(file)}, ${shortDay(period.from)} to ${shortDay(period.to)}`); return `<a class="bar" href="${link(file)}" style="${place(period)};${picture(file, 90)}" aria-label="${text}" title="${text}"></a>`; };
        calendar.style.setProperty('--bands', `linear-gradient(90deg,${MONTHS.map((_, i) => `${i % 2 ? '#151515' : '#1d1d1d'} ${percent(starts[i])}% ${percent(starts[i + 1])}%`).join(',')})`);
        view.draw(calendar, `<div class="row head"><span></span><div class="months" style="grid-template-columns:${MONTHS.map((_, i) => `minmax(0,${starts[i + 1] - starts[i]}fr)`).join(' ')}">${MONTHS.map(m => `<span>${m.slice(0, 3)}</span>`).join('')}</div></div>
            ${rows.rows.map(row => `<div class="row"><span>${esc(nameOf(row.file))}</span><div class="track">${row.periods.map(p => bar(row.file, p)).join('')}${pin}</div></div>`).join('')}
            <div class="row"><span>Everyday clips</span><div class="track">${rows.everyday.map(p => `<i class="bar every" style="${place(p)}"></i>`).join('')}${pin}</div></div>`);

        const screen = view.$('.screen'), answer = view.$('.answer'), why = view.$('.why');
        if (!plays) {
            screen.innerHTML = '';
            answer.textContent = 'Choose a film or series from your library';
            why.innerHTML = '<p class="soft">Or leave the field empty for any film.</p>';
            return;
        }
        screen.innerHTML = plays.clips.map(c => { const text = esc(`${nameOf(c.file)}, ${Math.round(c.share * 100)}% of the time`); return `<a href="${link(c.file)}" style="flex-grow:${c.share};${picture(c.file, 400)}" aria-label="${text}" title="${text}"></a>`; }).join('');
        answer.textContent = verdict(plays);
        why.innerHTML = plays.reason === 'filmsOnly' ? '<p class="soft">Clips are set to play before films only.</p>'
            : !plays.clips.length ? '<p class="soft">No rule applies, and there is no everyday clip.</p>'
                : plays.reason === 'everyday' ? '<p class="soft">No rule applies, so the everyday clips take turns.</p>'
                    : plays.clips.map(c => `${plays.clips.length > 1 ? `<h3>${esc(nameOf(c.file))}</h3>` : ''}${ruleList([...dateRows(c.dates), ...titleRows(c.titles)])}`).join('');
    }

    const redraw = () => view.attempt(draw);
    calendar.onclick = e => {
        const track = e.target.closest('.track');
        if (!track || e.target.closest('a')) return;
        const box = track.getBoundingClientRect(), year = Number(date.slice(0, 4)), first = dayNumber(`${year}-01-01`), length = dayNumber(`${year + 1}-01-01`) - first;
        date = isoDay(first + Math.min(length - 1, Math.max(0, Math.floor((e.clientX - box.left) / box.width * length))));
        redraw();
    };
    titleField.oninput = redraw;
    dateField.onchange = () => { if (dateField.value >= '1900' && dateField.value < '2201') date = dateField.value; redraw(); };
    view.$('[data-today]').onclick = () => { date = today; redraw(); };
    await draw();
}
