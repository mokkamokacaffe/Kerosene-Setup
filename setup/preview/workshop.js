// Preview only. No network, plugin loading, persistence or file content reads.
Object.assign(paths, {
  star: 'm12 2 3 6.5 7 1-5 5 1.2 7-6.2-3.4-6.2 3.4 1.2-7-5-5 7-1Z',
  shop: 'M4 10v11h16V10M2 8l2-5h16l2 5a3.33 3.33 0 0 1-6.67 0 3.33 3.33 0 0 1-6.66 0A3.33 3.33 0 0 1 2 8ZM9 21v-6h6v6',
  globe: 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0M2 12h20M12 2q-8 10 0 20 8-10 0-20Z',
  search: 'M18 10a8 8 0 1 1-16 0 8 8 0 0 1 16 0M16 16l6 6',
  sort: 'M4 6h16M4 12h11M4 18h6',
  sky: 'M2 16h20M5 19h14M8 22h8M5 15a7 7 0 0 1 14 0M12 2v2M3 5l2 2M21 5l-2 2M8 12h8',
  weight: 'M6 9v6M18 9v6M2 10v4M22 10v4M8 12h8M4 6h4v12H4zM16 6h4v12h-4z',
  party: 'M13 8a4 4 0 1 1-8 0 4 4 0 0 1 8 0M2 20a7 6 0 0 1 14 0M16 4a4 4 0 0 1 0 8M18 15q4 1 4 5',
  lens: 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0M4 6h11l6 10M16 3l-6 10H2M8 21l6-10h8M3 8l6 10h11',
  wave: 'M2 11v3M6 7v10M10 3v17M14 7v8M18 5v14M22 10v5',
  bag: 'M3 9h18v11H3zm5 0V5h8v4M3 13h18M8 13v3M16 13v3',
  vehicle: 'M2 17v-5l3-7h14l3 7v5ZM5 11h14M5 14h2M17 14h2M5 17v3M19 17v3',
  shirt: 'M8 3q4 6 8 0l6 4-3 5-2-1v10H7V11l-2 1-3-5Z',
  plugin: 'M4 4h5a3 3 0 0 1 6 0h5v6a3 3 0 1 0 0 6v4h-6a3 3 0 1 0-6 0H4V4Z',
  paint: 'M12 2a10 10 0 0 0 0 20c5 0-3-7 4-7 8 0 8-13-4-13ZM6 12h.5M9 7h.5M14 6h.5M18 10h.5',
  basket: 'M2 9h20l-3 11H5ZM6 9l4-6m8 6-4-6M10 13v3m4-3v3'
});

const nearbySamples = [
  ['night', 'Night Drive', 'NightDrive.asi', 'vehicle', '#6ab4ff'],
  ['photo', 'Photo Tools', 'PhotoTools.asi', 'lens', '#ffae62'],
  ['neon', 'Neon Glass', 'neon_glass.ini', 'sky', '#2ef2ff'],
  ['midnight', 'Midnight Gold', 'midnight_gold.ini', 'sky', '#ffc94a']
].map(([id, name, file, icon, color]) => ({
  id, name, file, icon, color, kind: file.endsWith('.ini') ? 'theme' : 'addon',
  local: true, example: true
}));
const wsSettings = ['updates', 'consentWorkshop', 'checkWorkshop', 'autoThemes', 'autoAddons'];
const mixedPreferences = () => wsSettings.some(id => setting(id) === null);
let ws, localSerial = 0;
function resetWorkshop() {
  ws = {offline: false, kind: 'all', onlineKind: 'all', localKind: 'addon', staff: false, checked: false, picks: new Map(), files: [], query: '', order: 'popular',
        active: null, notice: ''}
}
const chosen = () => [...ws.picks.values()];
const needsTrust = () => chosen().some(i => i.kind === 'addon');
const allItems = () => [...snapshot, ...ws.files];
const looks = i => i.looks || [i.name];
const sourceName = i => i.example ? 'Example' : i.local ? 'Local' : 'Online';
const itemSize = i => !i.bytes ? '' : i.bytes < 1000000 ?
    Math.ceil(i.bytes / 1000) + ' KB' : (i.bytes / 1000000).toFixed(1) + ' MB';
const olderThan = (v, min) => {
  const a = v.split('.'), b = min.split('.');
  for (let j = 0; j < 3; j++) {
    const diff = parseInt(a[j] || 0, 10) - parseInt(b[j] || 0, 10);
    if (diff) return diff < 0
  }
  return false
};
function browseOnly(i) {
  return !i.local && !i.version
}
function previousBuild(i) {
  return !i.local && i.version && i.version !== i.latest
}
function blockedBy(i) {
  if (browseOnly(i)) return i.sourceOnly ? 'Source only' : 'Awaiting verification';
  return i.min && selected().some(t => olderThan(action === 'addons' ? t.v : version, i.min)) ?
      'Needs Kerosene ' + i.min + ' or later. Update the older copy first.' : ''
}
function targetWarning(i) {
  return i.larp && selected().some(t => pack(t.n) !== 'LARP') ?
      'Listed for the LARP family. Check compatibility with your other targets.' : ''
}
const readyWorkshop = () => (action !== 'addons' || ws.picks.size > 0) && !chosen().some(blockedBy);
const wsBtn = (a, text, cls = '', disabled = false) => btn('ws:' + a, text, cls, disabled);
const choiceBtn = (a, title, active) =>
    '<button type="button" data-a="ws:' + a + '" aria-pressed="' + active + '">' + title + '</button>';
function wsTally() {
  const n = ws.picks.size;
  return wsBtn('tray', ic('basket') + '<span>' + n + ' selected</span>' + ic('chev'), 'tray' + (n ? ' filled' : ''))
}
function renderWorkshop() {
  const solo = action === 'addons';
  const source = '<div class="ws-switch" role="group" aria-label="Content source">' +
      choiceBtn('online', ic('globe') + 'Online', !ws.offline) +
      choiceBtn('offline', ic('folder') + 'Offline', ws.offline) + '</div>';
  const tabs = (ws.offline ? ['addon', 'theme'] : ['all', 'addon', 'theme']).map(k =>
      choiceBtn(k, (k === 'all' ? '' : ic(k === 'theme' ? 'paint' : 'plugin')) +
          ({all: 'All', theme: 'Themes', addon: 'Addons'})[k] + '<span id="count-' + k + '"></span>', ws.kind === k)
  ).join('');
  const filters = '<div class="ws-filters" role="group" aria-label="Filter the website releases">' +
      choiceBtn('staff', ic('star') + 'Staff pick', ws.staff) +
      choiceBtn('checked', ic('shield') + 'Verified by the team', ws.checked) +
      '<span id="ws-results"></span></div>';
  const search = '<label class="ws-search">' + ic('search') +
      '<input id="ws-query" type="search" aria-label="Search Workshop" placeholder="Search ' +
      (ws.kind === 'all' ? 'Workshop' : ws.kind + 's') + '" value="' + esc(ws.query) + '"></label>' +
      '<label class="ws-sort">' + ic('sort') + '<select id="ws-order" aria-label="Sort listings">' +
      [['popular', 'Popular'], ['updated', 'Updated'], ['name', 'Name']].map(([id, label]) =>
          '<option value="' + id + '" ' + (id === ws.order ? 'selected' : '') + '>' + label + '</option>'
      ).join('') + '</select></label>';
  const hint = ws.offline ? (chosen().some(i => !i.local) ? 'Online picks kept. Check your selection below.' :
      'Pick local files or try the example folders.') : 'kerosene.gg · Catalogue saved 20 Dec 2026';
  const name = selected().map(t => t.n).join(', ');
  panel(solo ? 'Workshop only' : 'Optional extras',
        '<div class="ws-head"><h1 tabindex="-1">Workshop</h1>' + source + '</div>' +
        '<div class="ws-sub"><span>' + hint + '</span>' +
        (solo ? '<span class="ws-locations" title="' + esc(name) + '">' + esc(name) + '</span>' :
                wsBtn('settings', ic('sliders') + ' Updates', 'link')) + '</div>' +
        '<div class="ws-tabs" role="group" aria-label="Content type">' + tabs + '</div>' +
        (ws.offline ? localPicker() : '<div class="ws-find">' + search + '</div>' + filters) +
        '<div id="ws-items" tabindex="0" aria-label="Workshop listings"></div>' +
        '<div id="ws-count" class="sr" role="status"></div>',
        '<div id="ws-tray">' + wsTally() + '</div>' + space + btn('back', 'Back', 'secondary') +
        btn('review', 'Review ' + ic('right'), 'primary', !readyWorkshop()));
  showListings();
}
function showListings() {
  const offline = ws.offline;
  const q = ws.query.toLowerCase().trim().split(/\s+/);
  const matches = offline ? ws.files : snapshot.filter(i =>
      (!ws.staff || i.staff) && (!ws.checked || i.checked) &&
      q.every(s => [i.name, i.author, i.tags, i.about, ...(i.looks || [])].join(' ').toLowerCase().includes(s)));
  const byKind = k => matches.filter(i => k === 'all' || i.kind === k);
  for (const k of ['all', 'addon', 'theme']) {
    if ($('count-' + k)) $('count-' + k).textContent = byKind(k).length;
  }
  const items = byKind(ws.kind);
  if (!offline) {
    $('ws-results').textContent = items.length + (items.length === 1 ? ' result' : ' results');
    for (const key of ['staff', 'checked'])
      document.querySelector('[data-a="ws:' + key + '"]').setAttribute('aria-pressed', String(ws[key]));
  }
  if (!offline) items.sort((a, b) => ws.order === 'name' ? a.name.localeCompare(b.name) :
      ws.order === 'updated' ? b.updated.localeCompare(a.updated) : b.downloads - a.downloads);
  $('ws-items').innerHTML = items.length ? items.map(listing).join('') :
      '<div class="ws-empty">' + (offline ?
          'No local ' + (ws.kind === 'theme' ? 'themes' : 'addons') + ' yet. Try <b>Find nearby</b> for examples.' :
          'No matches. ' + wsBtn('clear', 'Reset filters', 'link')) + '</div>';
  const pack = items.find(i => i.looks);
  if (pack && ws.kind === 'theme') {
    $('ws-items').querySelector('[data-item="' + pack.id + '"]').insertAdjacentHTML('afterend', '<div class="ws-samples">' +
        pack.looks.map((look, j) => {
          const [a, b, c, h] = palettes.get(look);
          return wsBtn('look:' + pack.id + ':' + j,
              '<span style="--hue:' + h + 'deg;--hot:' + a + ';--cool:' + b + ';--lit:' + c +
              '"><canvas width="320" height="156" aria-hidden="true"></canvas><i></i></span>' +
              '<strong>' + esc(look) + ' ' + ic('chev') + '</strong>')
        }).join('') + '</div>');
    for (const el of document.querySelectorAll('.ws-samples canvas'))
      el.getContext('2d').drawImage($('bay'), 0, 610, 1140, 734, 0, 0, 320, 156);
  }
  $('ws-count').textContent = items.length + ' results';
  $('ws-tray').innerHTML = wsTally();
  document.querySelector('[data-a="review"]').disabled = !readyWorkshop();
}
function badges(i, long = false) {
  const badge = (icon, title) => '<span class="ws-' + icon + '" role="img" aria-label="' + title +
      '" title="' + title + '">' + ic(icon) + (long ? title : '') + '</span>';
  return (i.staff ? badge('star', 'Staff pick') : '') +
      (i.checked ? badge('shield', 'Verified by the team · Checked & scanned') : '')
}
function siteMeta(i) {
  return esc(i.author) + ' · v' + i.latest + (i.bytes && !previousBuild(i) ? ' · ' + itemSize(i) : '')
}
function listing(i) {
  const on = ws.picks.has(i.id), theme = i.kind === 'theme', blocked = blockedBy(i);
  const active = ws.active?.id === i.id;
  const meta = i.local ? (i.example ? 'Example' : 'Local') + ' · ' + esc(i.file) : siteMeta(i);
  const desc = blocked || (previousBuild(i) ? 'Checked build available · v' + i.version : targetWarning(i)) ||
      (active ? 'On launch · ' + ws.active.look : theme ? (i.looks ? 'Preview 3 looks' : 'Preview theme') : i.about);
  const already = selected().every(t => t.items?.has(i.id));
  const detail = '<span class="ws-cover">' + ic(i.icon) + '</span><span class="ws-desc">' +
      '<span class="ws-name"><strong>' + esc(i.name) + '</strong>' + badges(i) +
      (already ? ' <small>Installed</small>' : '') + '</span>' +
      '<span>' + meta + '</span>' + (desc ? '<span class="' + (blocked || targetWarning(i) ? 'amber' :
           theme || previousBuild(i) ? 'ws-see' : 'ws-blurb') + '">' + esc(desc) +
           (theme && !blocked ? ' ' + ic('chev') : '') + '</span>' : '') + '</span>';
  // The user sees the older version in the detail view before adding it.
  const more = browseOnly(i) || (previousBuild(i) && !on);
  const control = more ?
      wsBtn('details:' + i.id, ic('chev') + '<span class="sr">Details for ' + esc(i.name) + '</span>', 'ws-more') :
      wsBtn('pick:' + i.id, ic(on ? 'check' : blocked ? 'lock' : 'add') +
          '<span class="sr">' + (on ? 'Remove ' : 'Add ') + esc(i.name) + '</span>', 'ws-pick', !!blocked && !on);
  const colors = i.swatches ? ';--other:' + i.swatches[1] + ';--base:' + i.swatches[3] : '';
  return '<div data-item="' + i.id + '" class="ws-item' + (on ? ' picked' : '') + (theme ? ' ws-theme' : '') +
      '" style="--tint:' + i.color + colors + '">' + wsBtn('info:' + i.id, detail, 'ws-about') + control + '</div>'
}
function localPicker() {
  const themes = ws.kind === 'theme';
  return '<div class="ws-local" id="drop-zone"><strong>' + ic('folder') +
      (themes ? 'Drop .ini themes here' : 'Drop .asi addons here') + '</strong>' +
      '<p>Only names are used. Nothing is uploaded or installed.</p><div>' +
      wsBtn('files', 'Add files…', 'small') + wsBtn('folder', 'Add folder…', 'small') +
      wsBtn('nearby', ic('scan') + 'Find nearby', 'small') + '</div>' +
      '<input type="file" hidden multiple id="ws-files" accept="' + (themes ? '.ini' : '.asi') + '">' +
      '<input type="file" hidden multiple webkitdirectory id="ws-folder">' +
      '</div><p class="ws-notice" role="status">' + esc(ws.notice) + '</p>';
}

// Use representative colours and the wizard artwork for a lightweight in-menu mock-up.
const palettes = new Map([
  ['Vice Sunset', ['#ff277b', '#ff8b3f', '#4df3ff', 0]],
  ['Pastel Dusk', ['#c89eff', '#ffb397', '#87ffd0', -46]],
  ['Soft Sunset', ['#ff8874', '#c894f9', '#8eecd2', 28]],
  ['Neon Glass', ['#2ef2ff', '#b45cff', '#2ef2ff', -92]],
  ['Midnight Gold', ['#ffc94a', '#ff7a3d', '#ffc94a', 65]]
]);
function sampleMenu(look, swatches) {
  const [a, b, c, h] = palettes.get(look) || (swatches ?
      [swatches[0], swatches[1], swatches[0], 0] : palettes.get('Vice Sunset'));
  const backdrop = swatches ? 'background:' + swatches[3] + ';' : '';
  return '<div class="ws-scene' + (swatches ? ' palette' : '') + '" style="' + backdrop + '--hot:' + a + ';--cool:' + b + ';--lit:' + c + ';--hue:' + h + 'deg">' +
      '<canvas width="750" height="420" aria-hidden="true" id="ws-backdrop"></canvas>' +
      '<div class="ws-menu"><div><img src="' + document.querySelector('.logo').src + '" alt="Kerosene"></div>' +
      '<span>Main Menu <small>1 / 16</small></span>' +
      '<span>Player ' + ic('chev') + '</span><span>Vehicle ' + ic('chev') + '</span>' +
      '<span>Workshop ' + ic('chev') + '</span></div></div>'
}
function detailPage(i, index) {
  const theme = i.kind === 'theme', on = ws.picks.has(i.id), blocked = blockedBy(i);
  const status = i.local ? (i.example ? 'Offline example' : 'Local selection') + ' · ' + esc(i.file) :
      siteMeta(i);
  let body = '<p class="muted">' + status + '</p>';
  if (i.staff || i.checked) body += '<div class="ws-badges">' + badges(i, true) + '</div>';
  if (previousBuild(i)) body += info('The website lists v' + i.latest +
      '. Only v' + i.version + ' (' + itemSize(i) + ') is checked and scanned in the signed catalogue. ' +
      'Setup will use v' + i.version + '.', 'warn');
  let actions = '';
  if (theme) {
    const variants = looks(i), current = index ?? Math.max(0, variants.indexOf(ws.active?.look));
    const look = variants[current];
    body += sampleMenu(look, i.looks ? null : i.swatches) + (variants.length > 1 ?
        '<div class="ws-looks" role="group" aria-label="Preview a look">' +
        variants.map((s, j) => choiceBtn('look:' + i.id + ':' + j, esc(s), j === current)).join('') + '</div>' : '') +
        '<p class="muted">' + (browseOnly(i) ? 'Illustration based on the listing’s colour swatches.' :
            i.local && !i.example ? 'Placeholder colours. Setup preview only uses file names.' :
        'Illustrative preview. ' + (variants.length > 1 ? 'One pack installs all three looks.' : 'Colours based on the bundled preset.')) +
        (browseOnly(i) ? '' : ' Only one look can be active.') + '</p>';
    if (!browseOnly(i) && ws.active?.id === i.id && ws.active.look === look)
      actions += wsBtn('deactivate', 'Keep current theme', 'secondary');
    else if (!browseOnly(i))
      actions += wsBtn('use:' + i.id + ':' + current, 'Use on launch ' + ic('check'), 'primary', !!blocked)
  } else {
    body += '<p class="lead">' + esc(i.about || 'This is a local addon. Check its source and version before using it.') + '</p>';
    if (!i.local) {
      body += '<div class="lines">' +
          line('Package family', i.larp ? 'LARP' : 'No restriction listed', 'layers', 'muted') +
          line('Kerosene minimum', i.min || 'Unspecified', 'pc', 'muted') +
          line('Catalogue downloads', i.downloads.toLocaleString('en-US'), 'update', 'muted') + '</div>'
    }
    if (!browseOnly(i)) body += info('Addons run native code. Only choose authors you trust. New addons load at the next game start or plugin reload.')
  }
  if (browseOnly(i)) {
    body += info(i.sourceOnly ? 'Source only. The author has not published an installable package.' :
        'Awaiting verification. This release has no package in the signed catalogue.');
    const page = 'https://kerosene.gg/workshop/' + i.kind + 's/' + i.id + '/';
    actions = link(page, 'Workshop page') + btn('dismiss', 'Done', 'primary')
  } else if (blocked || targetWarning(i)) body += info(blocked || targetWarning(i), 'warn');
  if (selected().some(t => t.items?.has(i.id))) body += info('Already present on at least one target. Selecting it again simulates a reinstall.');
  const add = browseOnly(i) ? '' : wsBtn('pick:' + i.id, on ? 'Remove selection' : previousBuild(i) ?
      'Add v' + i.version : theme ? (i.looks ? 'Add pack' : 'Add theme') :
      'Add to selection', theme ? 'secondary' : 'primary', !!blocked && !on);
  modal(esc(i.name), body, add + actions);
  if (theme) {
    $('ws-backdrop').getContext('2d').drawImage($('bay'), 0, 505, 1140, 850, 0, 0, 750, 420);
    if (index != null) dialog.querySelector('.ws-looks [aria-pressed=true]')?.focus({preventScroll: true})
  }
}
function selectedLines(edit) {
  return chosen().map(i => {
    const warn = blockedBy(i) || targetWarning(i), active = ws.active?.id === i.id;
    return line('<b>' + esc(i.name) + '</b><div class="muted">' + sourceName(i) + ' · ' +
        (i.kind === 'addon' ? 'Addon' : 'Theme') + (i.version ? ' · v' + i.version : '') +
        (active ? ' · <span class="ok">On launch · ' + esc(ws.active.look) + '</span>' : '') + '</div>' +
        (warn ? '<span class="amber">' + esc(warn) + '</span>' : ''),
        edit ? wsBtn('drop:' + i.id, 'Remove', 'link') : itemSize(i), i.icon, 'muted')
  }).join('')
}
function workshopSummary(finished = false) {
  if (!ws.picks.size) return '';
  const online = chosen().filter(i => !i.local);
  const download = online.reduce((a, i) => a + i.bytes, 0);
  const lead = finished ? 'Workshop selection' : 'Workshop';
  return '<div class="lines ws-summary"><div class="h"><strong>' + lead + ' · ' + ws.picks.size +
      '</strong><span class="muted">' + (download ? itemSize({bytes: download}) + ' · Online content' : 'Local only') +
      '</span></div>' + selectedLines(false) + '</div>'
}
function openTray() {
  const no = '<p class="lead">Pick addons and themes from either source. Your choices stay here when you switch.</p>';
  const list = '<div class="lines">' + selectedLines(true) + '</div>' +
      (ws.active ? wsBtn('keep', 'Keep my current theme instead', 'link') : '') +
      (chosen().some(i => !i.local) ? info('Online picks stay selected when you browse Offline. Remove them here for a local-only install.') : '') +
      '<p class="muted">Applies to ' + selected().map(t => esc(t.n)).join(', ') + '.</p>';
  modal('Your selection', ws.picks.size ? list : no, btn('dismiss', 'Done', 'primary'))
}
function openSettings(focusId) {
  const locked = !setting('consentWorkshop'), manual = locked || !setting('checkWorkshop');
  function option(id, title, note, disabled = false) {
    return '<div class="ws-pref"><label class="agree"><input type="checkbox" id="' + id +
        '" data-pref ' + (setting(id) ? 'checked ' : '') + (disabled ? 'disabled' : '') + '>' + title +
        '</label><p class="muted optionHelp">' + note + '</p></div>'
  }
  modal('Update preferences',
      '<p class="muted">In-game preferences for ' + selected().map(t => esc(t.n)).join(', ') + '.' +
      (mixedPreferences() ? ' Leave a dash unchanged to keep each copy’s setting.' : '') + '</p>' +
      option('updates', 'Check for Kerosene updates', 'Show a notice in game. You decide when to install.') +
      option('consentWorkshop', 'Allow Workshop to connect in game', 'Allow requests to kerosene.gg. Leave off to ask on first use.') +
      option('checkWorkshop', 'Check Workshop at startup', 'Only content managed by Workshop is eligible.', locked) +
      option('autoThemes', 'Update themes automatically', 'Apply new versions at startup.', manual) +
      option('autoAddons', 'Update addons automatically', 'Allow new versions of native plugins at startup.', manual),
      btn('dismiss', 'Done', 'primary'));
  for (const id of wsSettings) $(id).indeterminate = setting(id) === null;
  if (focusId) $(focusId).focus({preventScroll: true})
}
function chooseItem(i, add) {
  if (add && blockedBy(i)) return;
  if (i.kind === 'addon') trust = false;
  if (add) ws.picks.set(i.id, i);
  else {
    ws.picks.delete(i.id);
    if (ws.active?.id === i.id) ws.active = null
  }
  $('announcer').textContent = i.name + (add ? ' selected' : ' removed') + '. ' + ws.picks.size + ' selected.'
}
function workshopAction([cmd, id, n]) {
  const i = allItems().find(x => x.id === id);
  if (cmd === 'settings') return openSettings();
  if (cmd === 'tray') return openTray();
  if (cmd === 'info' || cmd === 'details' || cmd === 'look') return detailPage(i, n == null ? null : Number(n));
  if (cmd === 'files' || cmd === 'folder') return $('ws-' + cmd).click();
  if (cmd === 'staff' || cmd === 'checked') {
    ws[cmd] = !ws[cmd];
    showListings();
    $('ws-items').scrollTop = 0;
    return
  }
  if (cmd === 'clear') {
    ws.staff = ws.checked = false;
    ws.query = $('ws-query').value = '';
    showListings();
    $('ws-query').focus();
    return
  }
  if (cmd === 'nearby') {
    for (const file of nearbySamples) if (!ws.files.includes(file)) ws.files.push(file);
    ws.notice = 'Found 2 sample addons and 2 example themes.';
    renderWorkshop();
    return
  }
  if (['online', 'offline', 'all', 'addon', 'theme'].includes(cmd)) {
    if (cmd === 'online' || cmd === 'offline') {
      if (cmd === 'offline' && ws.kind !== 'all') ws.localKind = ws.kind;
      ws.offline = cmd === 'offline';
      ws.kind = ws.offline ? ws.localKind : ws.onlineKind
    } else {
      ws.kind = cmd;
      if (ws.offline) ws.localKind = cmd;
      else ws.onlineKind = cmd
    }
    ws.notice = '';
    renderWorkshop();
    document.querySelector('[data-a="ws:' + cmd + '"]').focus({preventScroll: true});
    return
  }
  if (dialog.open) dialog.close();
  const pos = $('ws-items').scrollTop;
  if (cmd === 'keep' || cmd === 'deactivate') ws.active = null;
  if (cmd === 'use' && !blockedBy(i)) {
    chooseItem(i, true);
    ws.active = {id, look: looks(i)[Number(n)]}
  }
  if (cmd === 'pick' || cmd === 'drop') chooseItem(i, cmd === 'pick' && !ws.picks.has(id));
  showListings();
  $('ws-items').scrollTop = pos;
  if (cmd === 'drop' || cmd === 'keep') return openTray();
  const button = document.querySelector('[data-a="ws:pick:' + id + '"]') ||
      document.querySelector('[data-a="ws:info:' + id + '"]');
  button?.focus({preventScroll: true})
}

// Never retain a File or its path. Use the name only so people can try their own selections.
function importNames(files, folder) {
  const theme = ws.kind === 'theme', ext = theme ? /\.ini$/i : /\.asi$/i;
  let added = 0, matching = 0;
  for (const f of files) {
    if (!ext.test(f.name)) continue;
    const bits = folder ? f.webkitRelativePath.split('/') : [];
    if (folder && theme && bits.length > 2 && !/^theme\.ini$/i.test(f.name)) continue;
    const name = folder && /^theme\.ini$/i.test(f.name) ? bits.at(-2) : f.name.slice(0, -4);
    if (!name) continue;
    matching++;
    const existing = ws.files.find(i => i.name.toLowerCase() === name.toLowerCase() && i.kind === ws.kind);
    if (existing) continue;
    const file = {name, id: 'file' + ++localSerial, file: f.name, kind: ws.kind, local: true,
                  icon: theme ? 'sky' : 'plugin', color: theme ? '#ff97bc' : '#a09eff'};
    ws.files.push(file);
    chooseItem(file, true);
    added++;
  }
  ws.notice = matching ? added + ' added' + (matching === added ? '.' :
      ' · ' + (matching - added) + ' duplicate ' + (matching - added === 1 ? 'name' : 'names') + ' skipped.') :
      'Choose ' + (theme ? 'an .ini theme' : 'an .asi addon') + ' or use Add folder for extracted files.';
  renderWorkshop();
  $('ws-items').scrollTop = $('ws-items').scrollHeight
}
document.addEventListener('input', e => {
  if (e.target.id === 'ws-query') {
    ws.query = e.target.value;
    showListings();
    $('ws-items').scrollTop = 0
  }
});
document.addEventListener('change', e => {
  const el = e.target;
  if (el.id === 'ws-order') {
    ws.order = el.value;
    showListings();
    $('ws-items').scrollTop = 0
  }
  if (el.hasAttribute('data-pref')) {
    const y = dialog.scrollTop;
    for (const t of selected()) preferences(t)[el.id] = el.checked;
    openSettings(el.id);
    dialog.scrollTop = y
  }
  if (el.id === 'ws-folder' || el.id === 'ws-files') importNames(el.files, el.id === 'ws-folder')
});
document.addEventListener('dragover', e => {
  e.preventDefault();
  if (!dialog.open) e.target.closest('#drop-zone')?.classList.add('hover')
});
document.addEventListener('dragleave', e => {
  if (!e.target.closest('#drop-zone')?.contains(e.relatedTarget)) $('drop-zone')?.classList.remove('hover')
});
document.addEventListener('drop', e => {
  e.preventDefault();
  $('drop-zone')?.classList.remove('hover');
  if (!dialog.open && e.target.closest('#drop-zone')) importNames(e.dataTransfer.files, false)
});
