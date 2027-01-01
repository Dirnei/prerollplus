export const esc = text => String(text).replace(/[&<>"']/g, c => `&#${c.charCodeAt(0)};`);
export const plural = (n, one, many) => `${n} ${n === 1 ? one : many}`;
export const join = list => list.length < 2 ? list.join('') : `${list.slice(0, -1).join(', ')} or ${list.at(-1)}`;
export const megabytes = bytes => `${(bytes / 1048576).toFixed(1)} MB`;
/** "3 films and 1 series" */
export const size = ({ films, series }) => [films && plural(films, 'film', 'films'), series && plural(series, 'series', 'series')].filter(Boolean).join(' and ') || 'nothing yet';
export const countOf = titles => { const series = titles.filter(t => t.series).length; return { films: titles.length - series, series }; };

/** The address of a view; every view has its own, so that going back and links work. */
export const address = (view, more = {}) =>
    `#/configurationpage?${new URLSearchParams({ name: 'PrerollPlus', ...(view === 'overview' ? {} : { view }), ...more }).toString().replaceAll('+', '%20')}`;

/** "08 My Cinema - Horror.mp4" is called "Horror". */
export const nameOf = file => file.replace(/\.[^.]+$/, '').replace(/^\d+\s+(?=\S)/, '').replace(/^.* - (?=\S)/, '');

const DAY_MS = 864e5;
export const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];
export const daysIn = month => [31, 29, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31][month - 1];
/** Days as numbers, so that they can be counted. */
export const dayNumber = iso => Date.parse(`${iso}T00:00:00Z`) / DAY_MS;
export const isoDay = number => new Date(number * DAY_MS).toISOString().slice(0, 10);
export const shortDay = iso => new Date(`${iso}T00:00:00Z`).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', timeZone: 'UTC' });
const shortMonthDay = text => { const [month, day] = text.split('-').map(Number); return `${day} ${MONTHS[month - 1].slice(0, 3)}`; };

const KINDS = { franchise: 'Franchise', title: 'Title', genre: 'Genre', studio: 'Studio', tag: 'Tag', words: 'Title has' };
export const kindOf = rule => Object.keys(KINDS).find(kind => kind in rule);
export const kindName = rule => KINDS[kindOf(rule)];
export const valueOf = rule => rule[kindOf(rule)];
const identity = rule => {
    const kind = kindOf(rule);
    if (kind === 'title') return JSON.stringify([kind, !!rule.series, Object.entries(rule.ids ?? {}).sort(), rule.item]);
    return JSON.stringify([kind, kind === 'franchise' && rule.tmdb || valueOf(rule).toLowerCase()]);
};
export const same = (a, b) => identity(a) === identity(b);

export const label = rule => {
    const value = valueOf(rule);
    return { franchise: `${value} films`, title: value, genre: `${value} titles`, studio: `from ${value}`, tag: `tagged ${value}`, words: `titles with "${value}"` }[kindOf(rule)];
};
export const sayDates = date => date.easter ? 'Around Easter' : `${shortMonthDay(date.from)} to ${shortMonthDay(date.to)}`;

export const datesOf = clip => clip.rules.dates ?? [];
export const matchOf = clip => clip.rules.titles?.match ?? [];
export const withoutOf = clip => clip.rules.titles?.without ?? [];
export const isEveryday = clip => !datesOf(clip).length && !matchOf(clip).length;

export const dateRows = dates => dates.map(d => ['Calendar', sayDates(d)]);
export const titleRows = match => match.map(r => [kindName(r), valueOf(r)]);
const exceptRows = clip => withoutOf(clip).length ? [['Except', plural(withoutOf(clip).length, 'title', 'titles')]] : [];
export const titleRulesOf = clip => [...titleRows(matchOf(clip)), ...exceptRows(clip)];
export const rulesOf = clip => [...dateRows(datesOf(clip)), ...titleRulesOf(clip)];
export const ruleList = (rows, max = 99) => {
    const shown = rows.slice(0, rows.length > max ? max - 1 : max);
    return `<span class="rules">${shown.map(([kind, value]) => `<span>${kind}</span><span>${esc(value)}</span>`).join('')}${rows.length > max ? `<span></span><span>and ${rows.length - shown.length} more</span>` : ''}</span>`;
};

/** "Horror plays" */
export const verdict = ({ reason, clips }) => !clips.length ? 'No clip plays'
    : clips.length > 3 ? `One of ${clips.length} ${reason === 'everyday' ? 'everyday' : 'special'} clips plays`
        : `${join(clips.map(c => nameOf(c.file)))} plays`;
