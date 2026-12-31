'use strict';
const {kind, number} = document.body.dataset;
const get = id => document.getElementById(id);
const items = get('items');
const names = [items.dataset.first, items.dataset.second];
const feature = get('feature');
const action = get('action');
const main = document.querySelector('main');
const add = (parent, tag, text, id) => {
  const node = document.createElement(tag);
  node.textContent = text;
  if (id) node.id = id;
  parent.append(node);
  return node;
};
const button = (parent, id, title, fn) => {
  const node = add(parent, 'button', title, id);
  node.onclick = fn;
  return node;
};
const result = add(main, 'output', 'Ready', 'result');
const show = text => { result.textContent = text; };
const log = add(document.body, 'ol', '', 'log');
window.events = [];
function record(type, target, value) {
  const event = {type, target: target.id || target.localName, value};
  window.events.push(event);
  add(log, 'li', JSON.stringify(event));
  log.scrollTop = log.scrollHeight;
}
for (const type of ['click', 'input', 'change', 'keydown']) {
  document.addEventListener(type, e => {
    if (!log.contains(e.target)) record(type, e.target, e.key ?? e.target.value);
  }, true);
}

if (kind === 'video') {
  // A local live stream keeps the media controls usable without codecs or downloads.
  const video = add(feature, 'video', '', 'film');
  video.controls = video.muted = video.autoplay = true;
  const canvas = document.createElement('canvas');
  canvas.width = 480;
  canvas.height = 180;
  const ctx = canvas.getContext('2d');
  function frame(t) {
    ctx.fillStyle = '#162840';
    ctx.fillRect(0, 0, 480, 180);
    ctx.fillStyle = '#ffd583';
    ctx.beginPath();
    ctx.arc(t / 25 % 540 - 30, 76 + 23 * Math.sin(t / 600), 24, 0, 2 * Math.PI);
    ctx.fill();
    requestAnimationFrame(frame);
  }
  frame(0);
  for (const type of ['playing', 'pause']) video.addEventListener(type, () => record(type, video));
  video.srcObject = canvas.captureStream(24);
  const toggle = button(feature, 'toggle', 'Pause', () => video.paused ? video.play() : video.pause());
  video.onpause = () => toggle.textContent = 'Play';
  video.onplaying = () => toggle.textContent = 'Pause';
} else if (kind === 'maps') {
  feature.innerHTML = '<svg viewBox="0 0 400 120"><rect width="400" height="120" fill="#cee3ca"/><path d="M0 20L400 92M90 120L275 0" stroke="white" stroke-width="12"/><circle cx="80" cy="34" r="6"/><circle cx="320" cy="78" r="6"/></svg>';
} else if (kind === 'settings' || kind === 'forms') {
  feature.innerHTML = '<label><input type="checkbox" id="updates"> Weekly updates</label>';
}
const descriptions = {
  shop: ['$18', '$24'], mail: ['From Nell • Yesterday', 'From Jay • Today'],
  chat: ['Nell • See you there!', 'Jay • Any updates?'], calendar: ['09:00 – 10:00', '14:00 – 15:00'],
  forum: ['12 replies', '3 replies'], news: ['By Luz • 4 min read', 'By Finn • 2 min read'],
  tables: ['28', '14'], maps: ['2 km', '7 km'], video: ['Part one', 'Part two']
};
const table = kind === 'tables' ? add(items, 'table', '') : null;
const rows = names.map((name, i) => {
  const row = add(table || items, table ? 'tr' : 'article', '');
  add(row, table ? 'td' : 'strong', name);
  add(row, table ? 'td' : 'span', ' · ' + (descriptions[kind]?.[i] || ['Available', 'Suggested'][i]));
  const cell = table ? add(row, 'td', '') : row;
  button(cell, 'open' + i, 'Open', () => show(name));
  const star = button(cell, 'star' + i, '', () => show('Starred ' + name));
  add(star, 'span', '★', 'glyph' + i).setAttribute('aria-hidden', 'true');
  return row;
});
action.onclick = () => {
  if (action.textContent.startsWith('Sort')) (table || items).append(rows[0]);
  if (action.textContent === 'Zoom in') feature.firstChild.setAttribute('viewBox', '40 10 320 100');
  show(action.textContent + ' · ' + names.join(' / '));
};
if (['mail','chat','shop'].includes(kind)) {
  button(main, 'sensitive', kind === 'shop' ? 'Buy' : 'Send', () => show('Simulated action only'));
}
const menu = button(main, 'view', 'View', () => {
  options.hidden = !options.hidden;
  menu.setAttribute('aria-expanded', String(!options.hidden));
});
menu.setAttribute('aria-expanded', 'false');
const options = add(main, 'div', '', 'options');
options.hidden = true;
for (const mode of ['Compact', 'Spacious']) {
  button(options, mode, mode, () => {
    rows.forEach(row => row.style.lineHeight = mode === 'Compact' ? '1' : '3');
    options.hidden = true;
    menu.setAttribute('aria-expanded', 'false');
    show(mode);
  });
}
const dialog = add(main, 'dialog', names.join(' • '), 'details');
button(dialog, 'close', 'Close', () => dialog.close());
button(main, 'more', 'Details', () => dialog.showModal());
if (number % 4 === 0) {
  const banner = add(document.body, 'aside', 'Cookie preferences');
  for (const choice of ['Essential only', 'Accept all']) {
    button(banner, choice.replace(' ', '-'), choice, () => banner.remove());
  }
}
if (number % 3 === 0) {
  get('field').addEventListener('input', () => {
    (table || items).prepend(rows[1]);
    show('Updated results');
  }, {once: true});
}
