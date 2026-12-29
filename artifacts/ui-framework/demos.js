// XenoAtom.UI: the proposal. The demos. Each one starts from the picture that is in the page, so the page also works without them.
'use strict';

/* A window in two themes ------------------------------------------------------------------ */
for (const cut of $$('[data-cut]')) $('input', cut).addEventListener('input', e => cut.style.setProperty('--p', e.target.value + '%'));

/* What runs again ---------------------------------------------------------------------------
   The rules of the proposal in a small engine: a run is a function whose reads are recorded, a link keeps the version that it saw,
   a write only marks, and a frame goes through the phases until nothing is out of date. */
(function whatRunsAgain() {
  class Value {
    constructor(name, value) { this.name = name; this.now = value; this.version = 1; }
    get value() { Run.current?.links.push({ value: this, seen: this.version, was: this.now }); return this.now; }
    set value(value) { if (value === this.now) return; this.now = value; this.version++; }
  }
  class Run {
    static current = null;
    links = []; first = true;
    constructor(visual, phase, body) { this.visual = visual; this.phase = phase; this.body = body; }
    get stale() { return this.first || this.links.some(l => l.seen !== l.value.version); }
    get cause() { return this.links.find(l => l.seen !== l.value.version); }
    start() { this.first = false; this.links = []; Run.current = this; try { this.body(); } finally { Run.current = null; } }
  }
  const PHASES = ['Update', 'Measure', 'Arrange', 'Record', 'Compose'];
  const NAMES = ['Window', 'VStack', 'TextBlock, name', 'TextBlock, memory', 'Button', 'TextBlock, label', 'If', 'ScrollViewer'];
  const [WINDOW, STACK, NAME, MEMORY, BUTTON, LABEL, IF, SCROLL] = NAMES.keys();
  const say = i => ['the window', 'the stack', 'the name', 'the number', 'the button', 'the label', 'the details', 'the log'][i];
  const part = Object.fromEntries($$('#mini [data-v]').map(e => [e.dataset.v, e]));

  // What the app knows
  const hovered = new Value('IsHovered', false), memory = new Value('Memory', 26.1), label = new Value('Label', 'Restart'), isOpen = new Value('IsOpen', false), offset = new Value('Offset', 0);
  // What the framework knows: sizes and places are values like the others
  const size = NAMES.map((n, i) => new Value('Size of ' + say(i), '')), extent = NAMES.map((n, i) => new Value('Extent of ' + say(i), '')), place = NAMES.map((n, i) => new Value('Place of ' + say(i), ''));
  const text = { memory: new Value('Text of the number', ''), label: new Value('Text of the label', '') }, child = new Value('Child of If', '');
  const [w, h] = [s => +s.split('×')[0], s => +s.split('×')[1]];

  let drawn = new Set();
  const draw = e => drawn.add(e);
  const runs = [
    new Run(LABEL, 'Update', () => { text.label.value = label.value; }),
    new Run(MEMORY, 'Update', () => { text.memory.value = memory.value.toFixed(1) + ' MiB'; }),
    new Run(IF, 'Update', () => { child.value = isOpen.value ? 'details' : ''; part.if.textContent = child.now ? 'Wi-Fi 7, channel 36, −51 dBm' : ''; }),
    // Measure goes from the leaves to the root
    new Run(NAME, 'Measure', () => { size[NAME].value = '112×18'; }),
    new Run(MEMORY, 'Measure', () => { size[MEMORY].value = '80×18'; }),                       // a fixed width: the text is not read
    new Run(LABEL, 'Measure', () => { size[LABEL].value = text.label.value.length * 7 + '×18'; }),
    new Run(BUTTON, 'Measure', () => { size[BUTTON].value = w(size[LABEL].value) + 24 + '×28'; }),
    new Run(IF, 'Measure', () => { size[IF].value = child.value ? '240×34' : '0×0'; }),
    new Run(SCROLL, 'Measure', () => { size[SCROLL].value = '400×76'; }),
    new Run(STACK, 'Measure', () => { const s = [NAME, MEMORY, BUTTON, IF, SCROLL].map(i => size[i].value); size[STACK].value = Math.max(...s.map(w)) + '×' + s.reduce((sum, x) => sum + h(x) + 10, 0); }),
    new Run(WINDOW, 'Measure', () => { size[WINDOW].value = '440×260'; }),
    // Arrange goes from the root to the leaves
    new Run(WINDOW, 'Arrange', () => { extent[STACK].value = size[WINDOW].value; place[STACK].value = '0×0'; }),
    new Run(STACK, 'Arrange', () => { extent[STACK].value; let y = 0; for (const i of [NAME, MEMORY, BUTTON, IF, SCROLL]) { const s = size[i].value; extent[i].value = s; place[i].value = '0×' + y; y += h(s) + 10; } }),
    new Run(BUTTON, 'Arrange', () => { extent[LABEL].value = w(extent[BUTTON].value) - 24 + '×18'; place[LABEL].value = '12×5'; }),
    new Run(IF, 'Arrange', () => { extent[IF].value; }),
    new Run(SCROLL, 'Arrange', () => { extent[SCROLL].value; }),
    new Run(WINDOW, 'Record', () => { size[WINDOW].value; }),
    new Run(NAME, 'Record', () => { extent[NAME].value; draw(part.name); }),
    new Run(MEMORY, 'Record', () => { extent[MEMORY].value; part.memory.textContent = text.memory.value; draw(part.memory); }),
    new Run(BUTTON, 'Record', () => { extent[BUTTON].value; hovered.value; draw(part.button); }),
    new Run(LABEL, 'Record', () => { extent[LABEL].value; part.label.textContent = text.label.value; draw(part.button); }),
    new Run(SCROLL, 'Record', () => { extent[SCROLL].value; draw(part.scroll); }),
    ...NAMES.map((n, i) => new Run(i, 'Compose', () => { place[i].value; if (i === SCROLL) offset.value; })),
  ];

  function frame() {
    const ran = [];
    drawn = new Set();
    for (let round = 0; round < 8 && runs.some(r => r.stale); round++)
      for (const phase of PHASES) for (const r of runs) if (r.phase === phase && r.stale) { const l = r.cause; ran.push({ r, name: l?.value.name, before: l?.was, now: l?.value.now }); r.start(); }
    return ran;
  }
  frame();

  const cells = $$('[data-runs] tr').map(tr => $$('td', tr));
  $('[data-run-all]').textContent = runs.length;
  function show(ran, what) {
    for (const row of cells) for (const td of row) if (td.firstChild) td.firstChild.className = 'lamp off';
    for (const { r } of ran) cells[r.visual][PHASES.indexOf(r.phase)].firstChild.className = 'lamp busy';
    $('[data-run-count]').textContent = ran.length;
    $('[data-run-what]').textContent = what;
    const list = $('[data-why]');
    list.replaceChildren(...(ran.length ? ran.slice(0, 8) : [null]).map(x => {
      const li = document.createElement('li');
      if (!x) { li.textContent = 'It did not. An equal value is no change, so nobody was told'; return li; }
      const code = document.createElement('code'); code.textContent = x.name;
      const print = v => typeof v === 'string' && v.length > 24 ? v.slice(0, 22) + '…' : String(v === '' ? 'nothing' : v);
      li.append(`${x.r.phase} of ${say(x.r.visual)} read `, code, `: ${print(x.before)} → ${print(x.now)}`);
      return li;
    }));
    if (ran.length > 8) { const li = document.createElement('li'); li.textContent = `and ${ran.length - 8} more`; list.append(li); }
    for (const e of Object.values(part)) e.classList.remove('drawn');
    for (const e of drawn) { e.classList.add('drawn'); requestAnimationFrame(() => requestAnimationFrame(() => e.classList.remove('drawn'))); }
  }

  const LABELS = ['Restart', 'Restart in a minute', 'Stop'];
  let next = 0, quiet = false;
  const events = {
    hover() { hovered.value = !hovered.now; return hovered.now ? 'a pointer that comes over the button' : 'a pointer that leaves the button'; },
    memory() { memory.value = +(20 + Math.random() * 12).toFixed(1); return 'a new number in a column with a fixed width'; },
    label() { label.value = LABELS[++next % LABELS.length]; return 'another label'; },
    same() { label.value = String(label.now); return 'the same label again'; },
    open() { isOpen.value = !isOpen.now; return isOpen.now ? 'a part that comes' : 'a part that goes'; },
    scroll() { quiet = true; const e = part.scroll; e.scrollTop = e.scrollTop > 30 ? 0 : 54; offset.value = e.scrollTop; return 'a scroll. No code of the app runs'; },
    many() { for (let i = 1; i <= 100; i++) memory.value = +(20 + i / 10 + Math.random()).toFixed(1); return '100 writes in one handler'; },
  };
  function happen(name) { const what = events[name](); show(frame(), what); }
  for (const b of $$('#run-events [data-do]')) b.addEventListener('click', () => {
    happen(b.dataset.do);
    if (b.dataset.do === 'hover') b.textContent = hovered.now ? 'Leave the button' : 'Point at the button';
    if (b.dataset.do === 'open') b.textContent = isOpen.now ? 'Close the details' : 'Open the details';
  });
  const over = on => { if (hovered.now !== on) happen('hover'); };
  part.button.addEventListener('pointerenter', () => over(true));
  part.button.addEventListener('pointerleave', () => over(false));
  part.button.addEventListener('click', () => happen('label'));
  part.scroll.addEventListener('scroll', () => { if (quiet) { quiet = false; return; } offset.value = Math.round(part.scroll.scrollTop); const ran = frame(); if (ran.length) show(ran, 'a scroll. No code of the app runs'); });
})();

/* One link --------------------------------------------------------------------------------------- */
(function link() {
  const figure = $('#link'), put = (n, v) => { $(`[data-${n}]`, figure).textContent = v; };
  let count = 3, version = 8, seen = 8;
  const state = (lamp, text) => { const e = $('[data-run-state]', figure), i = document.createElement('i'); i.className = 'lamp ' + lamp; e.replaceChildren(i, ' ' + text); };
  const act = {
    write() { count++; version++; state('busy', 'is out of date'); },
    same() { if (version === seen) state('off', 'was not told'); },
    frame() { if (version === seen) return state('off', 'has nothing to do'); seen = version; state('off', 'ran once'); },
  };
  for (const b of $$('[data-link]')) b.addEventListener('click', () => {
    act[b.dataset.link]();
    put('count', count); put('version', version); put('seen', seen);
    put('link-state', version === seen ? 'the same version' : 'the value has another one');
    figure.classList.toggle('is-stale', version !== seen);
  });
})();

/* One thread, two threads ---------------------------------------------------------------------------- */
(function lanes() {
  const LENGTH = 1500, BLOCK = 250;
  const [one, two] = ['one', 'two'].map(n => $(`[data-lane=${n}]`));
  let start = 0, sleep = 250;
  const put = (e, at) => e.style.setProperty('--x', at / LENGTH);
  function step(now) {
    start ||= now;
    const t = Math.min(LENGTH, now - start);
    put(two, t);
    put(one, t > BLOCK && t < BLOCK + sleep ? BLOCK : t);
    one.style.setProperty('--len', t >= BLOCK + sleep ? sleep / LENGTH : 0);
    if (t === LENGTH) { done(); return false; }
  }
  function done() {
    put(one, LENGTH); put(two, LENGTH);
    one.style.setProperty('--len', sleep / LENGTH);
    const missed = Math.round(sleep / 1000 * 120);
    $('[data-missed]', one).textContent = `${missed} frames missed` + (sleep === 250 ? ', 258 ms without a new one' : '');
    $('[data-missed]', two).textContent = '0 frames missed';
    $('[data-block]').disabled = false;
  }
  $('[data-block]').addEventListener('click', e => {
    sleep = +$('input[name=sleep]:checked').value;
    one.style.setProperty('--from', BLOCK / LENGTH);
    if (reduced.matches) return done();
    start = 0; e.target.disabled = true;
    for (const l of [one, two]) $('[data-missed]', l).textContent = '…';
    Clock.run(step);
  });
})();

/* One window, three readers ------------------------------------------------------------------------------
   The window is a real form. Each change of it becomes a new tree, and the difference is what an agent gets. */
(function probe() {
  const win = $('.probe-win'), host = win.elements.host, dhcp = win.elements.dhcp, save = $('[type=submit]', win), error = $('.probe-error', win);
  const pane = Object.fromEntries($$('[data-reading]').map(f => [f.dataset.reading, $('code', f)]));
  const saved = { host: 'melody', dhcp: true }, steps = [], calls = [];
  const quote = s => JSON.stringify(s);

  function tree() {
    const bad = /\s/.test(host.value) || !host.value, same = host.value === saved.host && dhcp.checked === saved.dhcp;
    error.hidden = !bad; $('span', error).textContent = host.value ? 'A host name has no spaces.' : 'A host needs a name.';
    host.setAttribute('aria-invalid', bad); save.disabled = bad || same;
    return ['Window "Network"', `  TextBox "Host name" [15] = ${quote(host.value)}${bad ? ' (Invalid)' : ''}`, `  Switch "Use DHCP" [18] = ${dhcp.checked ? 'on' : 'off'}`, `  Button "Save" [21]${save.disabled ? ' (Disabled)' : ''}`];
  }
  function put(code, lines, isNew) {       // Strings get their color, new lines a mark
    code.replaceChildren(...lines.flatMap((line, i) => {
      const parts = line.split(/("(?:[^"\\]|\\.)*")/).map((s, k) => { if (k % 2 === 0) return s; const e = document.createElement('span'); e.className = 'st'; e.textContent = s; return e; });
      if (!isNew(i)) return [...parts, '\n'];
      const m = document.createElement('mark'); m.append(...parts); return [m, '\n'];
    }));
    const box = code.parentElement; box.scrollTop = box.scrollHeight;
  }
  let now = [], before = [];
  function happen(test, call, goesOn = false) {      // goesOn: more of the last step, so it is told again as a whole
    if (goesOn) { steps.pop(); calls.pop(); } else before = now;
    const next = tree(), isNew = i => next[i] !== before[i], changed = next.filter((l, i) => isNew(i));
    steps.push(test); calls.push([call, ...(changed.length ? changed : ['nothing changed']).map((l, i) => (i ? '  ' : '→ ') + l.trim())]);
    if (steps.length > 8) steps.shift(); if (calls.length > 5) calls.shift();
    put(pane.tree, next, isNew);
    put(pane.test, ['using var app = new TestApplication(() => new NetworkWindow());', ...steps], i => i === steps.length);
    put(pane.agent, calls.flat(), i => i >= calls.flat().length - calls.at(-1).length);
    now = next;
  }
  host.value = saved.host; now = tree(); host.value = 'my host'; dhcp.checked = true;
  const fill = goesOn => happen(`app.Find(Role.TextBox, "Host name").Fill(${quote(host.value)});`, `ui_act { node: 15, action: "fill", value: ${quote(host.value)} }`, goesOn);
  fill(false);
  let isTyping = false;
  host.addEventListener('input', () => { fill(isTyping); isTyping = true; });
  host.addEventListener('blur', () => { isTyping = false; });
  dhcp.addEventListener('change', () => { isTyping = false; happen('app.Find(Role.Switch, "Use DHCP").Toggle();', 'ui_act { node: 18, action: "toggle" }'); });
  win.addEventListener('submit', e => {
    e.preventDefault(); if (save.disabled) return;
    isTyping = false; saved.host = host.value; saved.dhcp = dhcp.checked;
    happen('app.Find(Role.Button, "Save").Press();', 'ui_act { node: 21, action: "press" }');
  });
  for (const r of $$('input[name=reader]')) r.addEventListener('change', () => { for (const f of $$('[data-reading]')) f.classList.toggle('is-on', f.dataset.reading === r.value); });
})();

/* Popups -------------------------------------------------------------------------------------------------- */
(function popups() {
  const stage = $('#stage'), win = $('.stage-win', stage), menu = $('.stage-menu', stage), height = $('#stage-height'), text = $('[data-say]', stage);
  function place() {
    const melody = $('input[name=platform]:checked').value === 'melody';
    stage.classList.toggle('is-melody', melody);
    height.disabled = melody;
    stage.style.setProperty('--h', height.value + 'px');
    const inside = menu.offsetTop + menu.offsetHeight + 3 <= win.offsetTop + win.offsetHeight;
    stage.classList.toggle('is-out', !inside);
    text.textContent = melody ? 'Melody, today: one window fills the screen, so popups live inside' : inside ? 'Inside the window: one more group in the scene' : 'It would be cut: a borderless window of its own';
  }
  height.addEventListener('input', place);
  for (const r of $$('input[name=platform]')) r.addEventListener('change', place);
  place();
})();

/* Use ------------------------------------------------------------------------------------------------------- */
(function use() {
  const panel = $('#panel'), switches = $$('input[data-line]'), hue = $('#hue');
  const number = $$('.nu', hue.closest('li')).at(-1);
  const scope = () => $('input[name=scope]:checked').value === 'app' ? root : panel;
  function apply(element, on = true) {
    for (const s of switches) Use.set(element, s.dataset.line, on && s.checked);
    const is = name => on && switches.find(s => s.dataset.line === name).checked;
    Look.accent(element, is('accent') ? +hue.value : null);
    if (element === root) { Look.setTempo(is('compact') ? 144 : 120); setFader($('#tempo'), Look.tempo); $('#tempo').dispatchEvent(new Event('input')); }
    else Look.times(element, is('compact') ? 144 : 0);
  }
  for (const s of switches) s.addEventListener('change', () => apply(scope()));
  hue.addEventListener('input', () => {
    number.textContent = hue.value;
    const s = switches.find(s => s.dataset.line === 'accent'); if (!s.checked) s.checked = true;
    apply(scope());
  });
  for (const r of $$('input[name=scope]')) r.addEventListener('change', () => {
    apply(scope() === root ? panel : root, false);
    for (const e of $$('[data-on]')) e.textContent = scope() === root ? 'app' : e.dataset.on || 'panel';
    apply(scope());
  });
  for (const e of $$('[data-on]')) e.textContent = e.dataset.on || 'panel';

  // The same lines as commands, for the whole page
  const NAMES = { accent: ['Another accent', 'eye'], compact: ['Compact, and a faster tempo', 'grid'], style: ['Small keys', 'style'], widecap: ['Wide caps', 'motion'], rail: ['Rail buttons', 'controls'], draft: ['Draft, the second skin', 'timbre'] };
  for (const s of switches) Commands.push({
    id: s.dataset.line, group: 'Theme', icon: NAMES[s.dataset.line][1], name: `Turn on or off: ${NAMES[s.dataset.line][0]}`,
    run() {
      const app = $('input[name=scope][value=app]');
      if (!app.checked) { for (const o of switches) o.checked = o === s ? false : o.checked; app.checked = true; app.dispatchEvent(new Event('change')); }
      s.checked = !s.checked; s.dispatchEvent(new Event('change'));
    },
  });
  Look.onChange(() => { for (const b of $$('[data-command=draft]')) { const on = Use.has(root, 'draft'); b.setAttribute('aria-pressed', on); b.textContent = on ? 'Back to Timbre' : 'Show this page in Draft'; } });
})();

/* One window, six looks --------------------------------------------------------------------------------------- */
(function looks() {
  const pictures = $$('#look-pictures figure');
  for (const r of $$('input[name=look]')) r.addEventListener('change', () => pictures.forEach((p, i) => p.classList.toggle('is-on', i === +r.value)));
})();

/* Motion ---------------------------------------------------------------------------------------------------------- */
// The place and the speed of a spring after t seconds. y0: the way that is left, v0: the speed, d: duration, b: bounce.
function spring(y0, v0, t, d, b) {
  const w = 2 * Math.PI / d, z = 1 - b;
  if (z >= .9999) { const e = Math.exp(-w * t), k = v0 + w * y0; return [e * (y0 + k * t), e * (v0 - w * k * t)]; }
  const wd = w * Math.sqrt(1 - z * z), e = Math.exp(-z * w * t), k = (v0 + z * w * y0) / wd, c = Math.cos(wd * t), s = Math.sin(wd * t);
  return [e * (y0 * c + k * s), e * ((k * wd - z * w * y0) * c - (y0 * wd + z * w * k) * s)];
}
(function lab() {
  const input = $('#lab-value'), cap = $('.lab-cap'), track = $('.lab-track'), bounce = $('#bounce'), slower = $('#slower'), target = $('.t-you'), picture = $('.t-machine');
  const WINDOW = 2, X = 640, y = v => (220 - 2 * v).toFixed(1);
  let from = 0, speed = 0, begin = 0, now = 0, value = 80, moving = false, samples = [];
  const slow = () => slower.checked ? 4 : 1;
  const duration = () => Look.beat(+$('input[name=note]:checked').value) * slow();
  let d = duration(), b = bounce.value / 100;
  const at = time => spring(from, speed, time - begin, d, b);
  function put(place) { cap.style.setProperty('--x', place / 100); $('[data-picture]').textContent = place.toFixed(1); }
  function curves() {
    const span = WINDOW * slow(), px = t => (X - (now - t) / span * X).toFixed(1);
    samples = samples.filter(s => now - s.t <= span * 1.05);
    if (!samples.length) return;
    let you = `M0 ${y(samples[0].value)}`, last = samples[0].value;
    for (const s of samples) if (s.value !== last) { you += `H${px(s.t)}V${y(s.value)}`; last = s.value; }
    target.setAttribute('d', you + 'H' + X);
    picture.setAttribute('d', 'M0 ' + y(samples[0].place) + samples.map(s => `L${px(s.t)} ${y(s.place)}`).join(''));
  }
  function step(ms) {
    now = ms / 1000;
    if (begin === null) begin = now;
    const [left, v] = at(now), still = Math.abs(left) < .05 && Math.abs(v) < .5;
    const place = still ? value : value + left;
    samples.push({ t: now, value, place });
    put(place); curves();
    if (still) { moving = false; return false; }
  }
  function go(next) {
    const time = performance.now() / 1000;
    let place = value, v = 0;
    if (moving) { const s = begin === null ? [from, speed] : at(time); place = value + s[0]; v = s[1]; }
    else { samples = [{ t: time - WINDOW * slow(), value, place: value }, { t: time - .001, value, place: value }]; }
    d = duration(); b = bounce.value / 100;
    value = next; from = place - next; speed = v; begin = time;
    track.style.setProperty('--target', value / 100);
    $('[data-value]').textContent = value;
    if (reduced.matches) {                                  // the whole way at once, as a curve
      const end = Math.max(d * 2.4, .4); samples.length = Math.min(samples.length, 2);
      for (let t = 0; t <= end; t += end / 160) { now = time + t; samples.push({ t: now, value, place: value + at(now)[0] }); }
      put(value); curves(); return;
    }
    moving = true;
    Clock.run(step);
  }
  input.addEventListener('input', () => go(+input.value));
  bounce.addEventListener('input', () => { bounce.nextElementSibling.textContent = (bounce.value / 100).toFixed(2); });
  const note = $('#lab-reduced'), tell = () => { note.hidden = !reduced.matches; };
  reduced.addEventListener('change', tell); tell();
})();
(function notes() {
  const rows = $$('.notes > div'), tempo = $('#tempo');
  let there = false, begin = 0;
  tempo.addEventListener('input', () => { tempo.nextElementSibling.textContent = tempo.value; if (+tempo.value !== Look.tempo) Look.setTempo(+tempo.value); });
  Look.onChange(() => { for (const r of rows) $('output', r).textContent = Math.floor(Look.beat(+r.dataset.beats) * 1000) + ' ms'; });
  function step(ms) {
    begin ||= ms;
    let moves = false;
    for (const r of rows) {
      const left = spring(-1, 0, (ms - begin) / 1000, Look.beat(+r.dataset.beats), 0)[0], go = Math.abs(left) > .002;
      $('i', r).style.setProperty('--x', there ? 1 + (go ? left : 0) : go ? -left : 0);
      moves ||= go;
    }
    return moves;
  }
  $('#play-notes').addEventListener('click', () => {
    there = !there; begin = 0;
    if (reduced.matches) for (const r of rows) $('i', r).style.setProperty('--x', there ? 1 : 0); else Clock.run(step);
  });
})();

/* Timbre --------------------------------------------------------------------------------------------------------------- */
(function anatomy() {
  const all = $$('#anatomy [data-mark]');
  const light = n => { for (const e of all) e.classList.toggle('is-on', e.dataset.mark === n); };
  for (const e of all) {
    e.addEventListener('pointerenter', () => light(e.dataset.mark));
    e.addEventListener('pointerleave', () => light(null));
    e.addEventListener('focus', () => light(e.dataset.mark));
    e.addEventListener('blur', () => light(null));
  }
  for (const m of $$('.mark')) m.addEventListener('click', e => { e.preventDefault(); $(m.hash).scrollIntoView({ block: 'nearest' }); light(m.dataset.mark); });
})();
(function weights() {
  const input = $('#weight'), rows = $$('#weights .w-row');
  function measure() {
    for (const r of rows) { const t = $('.w-t', r); t.style.fontWeight = input.value; $('output', r).textContent = t.getBoundingClientRect().width.toFixed(1) + ' px'; }
    input.nextElementSibling.textContent = input.value;
  }
  input.addEventListener('input', measure);
  document.fonts.ready.then(measure);
  Look.onChange(() => requestAnimationFrame(measure));
})();

/* Controls ---------------------------------------------------------------------------------------------------------------- */
(function waves() {
  const table = $('.catalog');
  for (const r of $$('input[name=wave]')) r.addEventListener('change', () => {
    let count = 0;
    for (const td of $$('[data-w]', table)) { const later = +td.dataset.w > +r.value; td.classList.toggle('is-later', later); if (!later) count += td.children.length; }
    $$('thead th', table).forEach((th, i) => th.classList.toggle('is-later', i > +r.value));
    $('[data-wave-count]').textContent = count + ' controls';
  });
})();
for (const a of $$('.exps, a[href^="#e"]')) a.addEventListener('click', e => { const d = $(e.target.closest('a')?.hash || null); if (d?.matches('details')) d.open = true; });
