import * as overview from './configurationpage?name=PrerollPlus.overview.js';
import * as clips from './configurationpage?name=PrerollPlus.clips.js';
import * as clip from './configurationpage?name=PrerollPlus.clip.js';
import * as titles from './configurationpage?name=PrerollPlus.titles.js';
import * as calendar from './configurationpage?name=PrerollPlus.calendar.js';
import { address, esc } from './configurationpage?name=PrerollPlus.text.js';

const VIEWS = { overview, clips, clip, titles, calendar };
const TOAST_MS = 8000;

/** What every view gets: its element, the parameters in the address, and ways to tell the user something. */
function frame(page, params) {
    const root = page.querySelector('.prerollplus'), toast = root.querySelector('.toast');
    let timer, undo;
    const hide = () => { toast.hidden = true; undo = null; };
    const wait = () => { clearTimeout(timer); timer = setTimeout(hide, TOAST_MS); };
    toast.addEventListener('pointerenter', () => clearTimeout(timer));
    toast.addEventListener('pointerleave', wait);
    toast.addEventListener('focusin', () => clearTimeout(timer));
    toast.addEventListener('focusout', wait);

    const view = {
        root,
        params,
        main: root.querySelector('main'),
        $: selector => root.querySelector(selector),
        /** Shows a message, with a button to undo if there is something to undo. */
        tell(text, onUndo) {
            toast.firstElementChild.textContent = text;
            toast.lastElementChild.hidden = !onUndo;
            toast.hidden = false;
            undo = onUndo;
            wait();
        },
        go(name, more) { location.hash = address(name, more); },
        /** Runs something that asks the server, and says so if it fails. */
        async attempt(action) {
            try {
                return await action();
            } catch (error) {
                view.tell(error.message);
                return undefined;
            }
        },
        /** Replaces the content and keeps the focus on the element with the same data-key or address. */
        draw(element, html) {
            const at = document.activeElement, inside = element.contains(at);
            const key = inside && (at.dataset.key ? `[data-key="${CSS.escape(at.dataset.key)}"]` : at.getAttribute('href') && `[href="${CSS.escape(at.getAttribute('href'))}"]`);
            element.innerHTML = html;
            if (key) element.querySelector(key)?.focus({ preventScroll: true });
        },
        confirm(question, action) {
            return new Promise(resolve => {
                const dialog = document.createElement('dialog');
                dialog.innerHTML = `<form method="dialog"><p>${esc(question)}</p><div class="adds"><button class="btn" value="">Cancel</button><button class="btn danger" value="yes">${esc(action)}</button></div></form>`;
                dialog.addEventListener('close', () => { dialog.remove(); resolve(dialog.returnValue === 'yes'); });
                root.append(dialog);
                dialog.showModal();
            });
        }
    };
    toast.lastElementChild.addEventListener('click', () => { const action = undo; hide(); action?.(); });
    return view;
}

// Jellyfin calls this for every new address, and keeps the last pages to show them again when going back.
export default function (page, params) {
    const name = params.view in VIEWS ? params.view : 'overview';
    const view = frame(page, params);
    const home = ['clip', 'titles'].includes(name) ? params.from || 'overview' : name;
    for (const link of view.root.querySelectorAll('nav a')) {
        if (link.getAttribute('href') === address(home)) link.setAttribute('aria-current', 'page');
    }

    let left, leave;
    page.addEventListener('viewshow', async () => {
        const back = left;
        let stay = true;
        leave = () => { stay = false; };
        const stop = await view.attempt(() => VIEWS[name].show(view));
        if (!stay) return stop?.();
        leave = stop;
        if (back) {
            const link = back.href && view.main.querySelector(`[href="${CSS.escape(back.href)}"]`);
            (link || view.$('h1'))?.focus({ preventScroll: true });
            scrollTo(0, back.scroll);
        } else {
            view.$('h1')?.focus({ preventScroll: true });
            scrollTo(0, 0);
        }
    });
    page.addEventListener('viewbeforehide', () => {
        left = { scroll: scrollY, href: view.main.contains(document.activeElement) && document.activeElement.getAttribute('href') };
        leave?.();
        leave = null;
    });
}
