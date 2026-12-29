// XenoAtom.UI: the proposal. What the whole page shares: one clock for all motion, the look, the commands, the palette.
'use strict';
const $ = (selector, from = document) => from.querySelector(selector);
const $$ = (selector, from = document) => [...from.querySelectorAll(selector)];
const root = document.documentElement;
const reduced = matchMedia('(prefers-reduced-motion: reduce)');

/* One clock ------------------------------------------------------------------
   A part that moves gives a function. When the last one is done, no frame is asked any more. The bar at the bottom counts. */
const Clock = (() => {
  const steps = new Set(), seen = [];
  let asked = false, later = 0;
  function show() {
    const now = performance.now();
    while (seen.length && seen[0] < now - 1000) seen.shift();
    const busy = steps.size > 0;
    $('[data-frames]').textContent = seen.length;
    $('[data-lamp]').className = busy ? 'lamp busy' : 'lamp off';
    $('[data-state]').textContent = busy ? 'something moves' : 'idle, nothing draws';
    clearTimeout(later);
    if (!busy && seen.length) later = setTimeout(show, 200);
  }
  function frame(time) {
    asked = false;
    seen.push(time);
    for (const step of steps) if (step(time) === false) steps.delete(step);
    show();
    if (steps.size) ask();
  }
  function ask() { if (!asked) { asked = true; requestAnimationFrame(frame); } }
  return { run(step) { steps.add(step); ask(); }, stop(step) { steps.delete(step); } };
})();
// What the style sheet moves counts too.
document.addEventListener('transitionrun', () => Clock.run(cssMoves));
function cssMoves() { return document.getAnimations().some(a => a.playState === 'running'); }
for (const live of $$('.live[data-moves]')) live.addEventListener('pointerenter', () => Clock.run(() => live.matches(':hover')));

/* Color ---------------------------------------------------------------------- */
const encode = v => 255 * Math.min(1, Math.max(0, v <= .0031308 ? 12.92 * v : 1.055 * v ** (1 / 2.4) - .055));
const decode = v => (v /= 255) <= .04045 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4;
function linear(l, c, h) {
  const a = c * Math.cos(h * Math.PI / 180), b = c * Math.sin(h * Math.PI / 180);
  const L = (l + .3963377774 * a + .2158037573 * b) ** 3, M = (l - .1055613458 * a - .0638541728 * b) ** 3, S = (l - .0894841775 * a - 1.291485548 * b) ** 3;
  return [4.0767416621 * L - 3.3077115913 * M + .2309699292 * S, -1.2684380046 * L + 2.6097574011 * M - .3413193965 * S, -.0041960863 * L - .7034186147 * M + 1.707614701 * S];
}
const fits = rgb => Math.min(...rgb) > -1e-4 && Math.max(...rgb) < 1 + 1e-4;
function toHex(l, c, h) {                     // keeps the lightness, and takes chroma away until the screen can show it
  let rgb = linear(l, c, h);
  if (!fits(rgb)) {
    let low = 0, high = c;
    for (let i = 0; i < 20; i++) { const mid = (low + high) / 2; if (fits(linear(l, mid, h))) low = mid; else high = mid; }
    rgb = linear(l, low, h);
  }
  return '#' + rgb.map(v => Math.round(encode(v)).toString(16).padStart(2, '0')).join('').toUpperCase();
}
function toLch(hex) {
  const [r, g, b] = [1, 3, 5].map(i => decode(parseInt(hex.slice(i, i + 2), 16)));
  const l = Math.cbrt(.4122214708 * r + .5363325363 * g + .0514459929 * b), m = Math.cbrt(.2119034982 * r + .6806995451 * g + .1073969566 * b), s = Math.cbrt(.0883024619 * r + .2817188376 * g + .6299787005 * b);
  const A = 1.9779984951 * l - 2.428592205 * m + .4505937099 * s, B = .0259040371 * l + .7827717662 * m - .808675766 * s;
  return [.2104542553 * l + .793617785 * m - .0040720468 * s, Math.hypot(A, B), (Math.atan2(B, A) * 180 / Math.PI + 360) % 360];
}

/* The look: theme, accent, tempo, and what is used where ------------------------ */
const Look = (() => {
  const NAMES = { dark: 'Nocturne', light: 'Aubade', 'high-contrast': 'Marcato' };
  const AZURE = ['accent', 'accent-hover', 'accent-down', 'accent-soft', 'accent-edge', 'accent-ink', 'on-accent'];
  const EMBER = ['signal', 'signal-soft', 'signal-ink'];
  const ALIASES = { 'cap-value': 'accent', 'focus-ring': 'accent' };          // the colors of charts stay
  const SHADOWS = ['key-accent', 'lit', 'focus', 'selection', 'live'];
  const BEATS = { grace: .125, sixteenth: .25, eighth: .5, quarter: 1 };
  const listeners = [];
  let mode = root.dataset.dsMode, tempo = 120;
  const hues = new Map();                      // element → hue

  const token = name => getComputedStyle(root).getPropertyValue(name).trim();
  function clear(element) {
    for (const n of [...AZURE, ...EMBER, ...Object.keys(ALIASES), 'glow-accent', 'glow-signal']) element.style.removeProperty('--ds-color-' + n);
    for (const n of SHADOWS) element.style.removeProperty('--ds-shadow-' + n);
  }
  // Turns the hue of the roles that belong to "you" and keeps their lightness, so the contrast stays. As Theme.WithAccent.
  function accent() {
    for (const e of hues.keys()) clear(e);
    const base = Object.fromEntries([...AZURE, ...EMBER].map(n => [n, token('--ds-color-' + n)]));
    const shadows = Object.fromEntries(SHADOWS.map(n => [n, token('--ds-shadow-' + n)]));
    const you = toLch(base.accent)[2], machine = toLch(base.signal)[2];
    for (const [element, hue] of hues) {
      if (hue === null) { hues.delete(element); continue; }
      const now = {}, turn = (names, by) => { for (const n of names) { const [l, c, h] = toLch(base[n]); now[n] = toHex(l, c, h + by); } };
      turn(AZURE, hue - you);
      const apart = Math.abs((hue - machine + 540) % 360 - 180);
      turn(EMBER, apart < 40 ? you - machine : 0);          // you and the machine must stay apart
      for (const n in now) element.style.setProperty('--ds-color-' + n, now[n]);
      for (const n in ALIASES) if (n !== 'cap-value' || mode !== 'high-contrast') element.style.setProperty('--ds-color-' + n, now[ALIASES[n]]);
      const swap = Object.fromEntries(Object.keys(now).map(n => [base[n].toUpperCase(), now[n]]));
      for (const n of SHADOWS) element.style.setProperty('--ds-shadow-' + n, shadows[n].replace(/#[0-9a-f]{6}/gi, x => swap[x.toUpperCase()] ?? x));
    }
  }
  function times(element, bpm) { for (const n in BEATS) bpm ? element.style.setProperty('--ds-duration-' + n, (60000 / bpm * BEATS[n]).toFixed(1) + 'ms') : element.style.removeProperty('--ds-duration-' + n); }
  function changed() { for (const f of listeners) f(); }
  return {
    get mode() { return mode; }, get tempo() { return tempo; },
    beat: beats => 60 / tempo * beats,
    onChange(f) { listeners.push(f); f(); },
    theme(value) { mode = value; root.dataset.dsMode = value; accent(); changed(); },
    accent(element, hue) { hues.set(element, hue); accent(); changed(); },
    times, setTempo(value) { tempo = value; times(root, value === 120 ? 0 : value); changed(); },
    get name() { return NAMES[mode] + (hues.has(root) ? ', another accent' : '') + (Use.has(root, 'draft') ? ', Draft' : ''); },
  };
})();

// `Use` on a visual: the lines of the section about renderers. An element and all below it take them.
const Use = {
  has: (element, what) => (element.dataset.use ?? '').split(' ').includes(what),
  set(element, what, on) {
    const all = new Set((element.dataset.use ?? '').split(' ').filter(Boolean));
    on ? all.add(what) : all.delete(what);
    all.size ? element.dataset.use = [...all].join(' ') : delete element.dataset.use;
  },
};

(function followSystem() {
  const dark = matchMedia('(prefers-color-scheme: dark)'), more = matchMedia('(prefers-contrast: more)');
  const system = () => root.dataset.codealtaTheme || (more.matches ? 'high-contrast' : dark.matches ? 'dark' : 'light');
  const follow = () => Look.theme(system());
  dark.addEventListener('change', follow);
  more.addEventListener('change', follow);
  new MutationObserver(follow).observe(root, { attributes: true, attributeFilter: ['data-codealta-theme'] });
  for (const r of $$('input[name=theme]')) r.addEventListener('change', () => Look.theme(r.value));
  let seen = null;                              // paper is light, and all measurements are open on it
  addEventListener('beforeprint', () => { seen = Look.mode; Look.theme('light'); for (const d of $$('details:not([open])')) { d.open = true; d.dataset.printed = ''; } });
  addEventListener('afterprint', () => { Look.theme(seen); for (const d of $$('[data-printed]')) { d.open = false; delete d.dataset.printed; } });
  Look.onChange(() => {
    for (const r of $$('input[name=theme]')) r.checked = r.value === Look.mode;
    $('[data-look]').textContent = Look.name;
    $('[data-tempo]').textContent = Look.tempo;
  });
})();

/* Faders show their value on the track ---------------------------------------------- */
function fill(input) { input.style.setProperty('--p', (input.value - input.min) / (input.max - input.min) * 100 + '%'); }
for (const f of $$('input.fader')) { fill(f); f.addEventListener('input', () => fill(f)); }
for (const f of $$('input[data-out]')) f.addEventListener('input', () => { f.nextElementSibling.textContent = f.value + ' %'; });
function setFader(input, value) { input.value = value; fill(input); }

/* Where the reader is ------------------------------------------------------------------ */
(function navigation() {
  const links = new Map($$('.nav a').map(a => [a.hash.slice(1), a]));
  const watch = new IntersectionObserver(entries => {
    for (const e of entries) if (e.isIntersecting && links.has(e.target.id)) {
      for (const a of links.values()) a.removeAttribute('aria-current');
      const a = links.get(e.target.id);
      a.setAttribute('aria-current', 'true');
      $('[data-where]').textContent = a.firstChild.nextSibling.textContent.trim();
    }
  }, { rootMargin: '-18% 0px -78% 0px' });
  for (const s of $$('.part')) watch.observe(s);
})();

/* Commands: one object for a key, a button and the palette ------------------------------- */
const mac = /Mac|iPhone|iPad/.test(navigator.platform);
for (const k of $$('[data-mod]')) k.textContent = (mac ? '⌘' : 'Ctrl ') + k.dataset.mod;

const Commands = [
  { group: 'Theme', name: 'Use Nocturne, the dark theme', icon: 'moon', run: () => Look.theme('dark') },
  { group: 'Theme', name: 'Use Aubade, the light theme', icon: 'sun', run: () => Look.theme('light') },
  { group: 'Theme', name: 'Use Marcato, high contrast', icon: 'contrast', run: () => Look.theme('high-contrast') },
];
function command(name) { return Commands.find(c => c.id === name); }
for (const b of $$('[data-command]')) b.addEventListener('click', () => command(b.dataset.command).run());

(function palette() {
  const dialog = $('#palette'), input = $('#palette-input'), list = $('#palette-list');
  const icons = Object.fromEntries($$('.nav a, .title-bar label').map(e => [e.hash?.slice(1) ?? e.firstChild.value, $('.icon', e)]));
  const places = $$('.part[id]').flatMap(part => {
    const where = $('.nav a[href="#' + part.id + '"]')?.firstChild.nextSibling.textContent.trim() ?? 'Sources';
    const own = [{ group: 'Go to', name: where, icon: part.id, to: part }];
    return own.concat($$('h3:not(.sub)', part).map(h => ({ group: 'Go to', name: h.textContent.replace(/\s+/g, ' ').trim(), where, icon: part.id, to: h.closest('.plate') })));
  });
  let shown = [], at = 0;
  function find() {
    const words = input.value.toLowerCase().split(/\s+/).filter(Boolean);
    const all = [...places.filter(p => !p.where), ...Commands, ...places.filter(p => p.where)];
    shown = all.filter(c => words.every(w => (c.name + ' ' + (c.where ?? '') + ' ' + c.group).toLowerCase().includes(w)));
    if (!words.length) shown = shown.filter(c => !c.where);
    // The group with the best match comes first. When two are as good, commands come before places.
    const score = c => words.reduce((sum, w) => { const at = c.name.toLowerCase().search(new RegExp('\\b' + w.replace(/\W/g, '\\$&'))); return sum + (at === 0 ? 0 : at > 0 ? 1 : 2); }, 0);
    const best = {}; for (const c of shown) best[c.group] = Math.min(best[c.group] ?? 99, score(c));
    const first = words.length ? { Theme: 0, 'Go to': 1 } : { 'Go to': 0, Theme: 1 };
    shown.sort((a, b) => a.group !== b.group ? best[a.group] - best[b.group] || first[a.group] - first[b.group] : score(a) - score(b));
    $('[data-found]').textContent = `${shown.length} of ${all.length}`;
    at = 0;
    draw();
  }
  function draw() {
    list.replaceChildren();
    let group = '';
    shown.slice(0, 60).forEach((c, i) => {
      if (c.group !== group) { const g = document.createElement('div'); g.className = 'engraved'; g.textContent = group = c.group; list.append(g); }
      const item = document.createElement('div');
      item.className = 'item'; item.id = 'cmd-' + i; item.setAttribute('role', 'option'); item.setAttribute('aria-selected', i === at);
      const icon = icons[c.icon]?.cloneNode(true); if (icon) item.append(icon);
      const name = document.createElement('span'); name.textContent = c.name; name.style.cssText = 'overflow:hidden;text-overflow:ellipsis'; item.append(name);
      if (c.where) { const w = document.createElement('span'); w.className = 'keys'; w.textContent = c.where; item.append(w); }
      item.addEventListener('pointermove', () => { if (at !== i) choose(i, false); });
      item.addEventListener('click', () => { at = i; run(); });
      list.append(item);
    });
    input.setAttribute('aria-activedescendant', shown.length ? 'cmd-' + at : '');
  }
  function choose(i, scroll = true) {
    const items = $$('.item', list); if (!items.length) return;
    items[at]?.setAttribute('aria-selected', false);
    at = (i + items.length) % items.length;
    items[at].setAttribute('aria-selected', true);
    if (scroll) items[at].scrollIntoView({ block: 'nearest' });
    input.setAttribute('aria-activedescendant', 'cmd-' + at);
  }
  function run() {
    const c = shown[at]; dialog.close(); if (!c) return;
    if (c.run) c.run(); else { c.to.scrollIntoView({ block: 'start' }); c.to.tabIndex = -1; c.to.focus({ preventScroll: true }); }
  }
  function open() { input.value = ''; find(); dialog.showModal(); input.focus(); }
  $('#open-palette').addEventListener('click', open);
  addEventListener('keydown', e => { if ((mac ? e.metaKey : e.ctrlKey) && !e.shiftKey && !e.altKey && e.key.toLowerCase() === 'k') { e.preventDefault(); dialog.open ? dialog.close() : open(); } });
  dialog.addEventListener('click', e => { if (e.target === dialog) dialog.close(); });
  input.addEventListener('input', find);
  input.addEventListener('keydown', e => {
    if (e.key === 'ArrowDown') { e.preventDefault(); choose(at + 1); }
    else if (e.key === 'ArrowUp') { e.preventDefault(); choose(at - 1); }
    else if (e.key === 'Enter') { e.preventDefault(); run(); }
  });
})();
