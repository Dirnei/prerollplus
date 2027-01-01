/* global ApiClient */
const authorization = () => `MediaBrowser Token="${ApiClient.accessToken()}"`;
const address = path => ApiClient.getUrl(`PrerollPlus/${path}`);

function read(status, text) {
    let value = null;
    try { value = text ? JSON.parse(text) : null; } catch { /* not from the plugin */ }
    if (status >= 200 && status < 300) return value;
    throw new Error(value?.message || (status === 403 ? 'Only administrators can do this.' : `Jellyfin answered with an error (${status}).`));
}

async function call(method, path, body) {
    let response;
    try {
        response = await fetch(address(path), { method, headers: { Authorization: authorization() }, body: body && JSON.stringify(body) });
    } catch {
        throw new Error('Jellyfin does not answer.');
    }
    return read(response.status, await response.text());
}

const query = values => new URLSearchParams(Object.entries(values).filter(([, v]) => v !== undefined && v !== '')).toString();

export const getClips = () => call('GET', 'clips');
export const putClip = (file, rules) => call('PUT', `clips/${encodeURIComponent(file)}`, rules);
export const deleteClip = file => call('DELETE', `clips/${encodeURIComponent(file)}`);
export const browse = (by, q) => call('GET', `browse?${query({ by, q })}`);
export const getCovered = rules => call('POST', 'titles', rules);
export const getTitle = id => call('GET', `titles/${encodeURIComponent(id)}`);
export const getCalendar = year => call('GET', `calendar?${query({ year })}`);
export const getPlays = (title, date) => call('GET', `plays?${query({ title, date })}`);
export const checkFolder = path => call('GET', `folder?${query({ path })}`);
export const putSettings = settings => call('PUT', 'settings', settings);

// Not with fetch, which cannot tell how far an upload is.
export const addClip = (file, onProgress) => new Promise((resolve, reject) => {
    const request = new XMLHttpRequest();
    request.open('POST', address(`clips?${query({ name: file.name })}`));
    request.setRequestHeader('Authorization', authorization());
    request.setRequestHeader('Content-Type', 'application/octet-stream');
    request.upload.addEventListener('progress', e => onProgress(e.loaded / e.total));
    request.addEventListener('load', () => { try { resolve(read(request.status, request.responseText)); } catch (error) { reject(error); } });
    request.addEventListener('error', () => reject(new Error(`The connection was lost while adding ${file.name}.`)));
    request.send(file);
});

export const still = (clip, maxHeight) => clip.id && clip.image ? ApiClient.getUrl(`Items/${clip.id}/Images/Primary`, { maxHeight, tag: clip.image }) : '';
export const video = clip => clip.state === 'ready' ? ApiClient.getUrl(`Videos/${clip.id}/stream`, { static: true, tag: clip.size }) : '';
export const poster = (id, fillHeight) => ApiClient.getUrl(`Items/${id}/Images/Primary`, { fillHeight, quality: 80 });
