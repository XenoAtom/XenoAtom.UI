// The launch of XenoAtom.UI 1.0: 16 bars of 130 beats in a minute, 29.5 seconds, and an end card. The music has its hits at bar 4 (the logo) and bar 16 (the end).
import { clamp, ease, el, keys, lerp, progress, random, splitLetters, start } from "/shared/promo.js";

const $ = selector => document.querySelector(selector);
const colors = ["#ee2560", "#fb5526", "#ffa32b", "#2aa3ff", "#1454dc"];

const code = `var count = new State<int>(0);

return new Window("Counter")
{
    Width = 320,
    Height = 180,
    Content = new VStack(
        new TextBlock(() =>
            $"Clicked {count.Value} times"),
        new Button("Click")
            .Primary()
            .Click(() => count.Value++)),
};`;

/** The colors of the code, as the website has them. */
function paintCode(text) {
  const rules = [["s", /\$?"[^"]*"/y], ["k", /\b(?:var|new|return|int)\b/y], ["t", /\b(?:State|Window|VStack|TextBlock|Button)\b/y], ["f", /(?<=\.)(?:Primary|Click)\b/y], ["n", /\b\d+\b/y]];
  const parts = [];
  for (let i = 0; i < text.length;) {
    const found = rules.map(([name, rule]) => { rule.lastIndex = i; return [name, rule.exec(text)?.[0]]; }).find(([, match]) => match);
    const [name, match] = found ?? ["", text[i]];
    parts.push(...[...match].map(letter => [name, letter]));
    i += match.length;
  }

  return parts;
}

/** Puts each line of a title into a box of its own, from which it rises. */
function createTitle(element) {
  const lines = element.innerHTML.split("<br>");
  element.innerHTML = lines.map(line => `<span class="line"><span class="text">${line}</span></span>`).join("");
  const texts = [...element.querySelectorAll(".text")];
  texts.forEach(text => { text.style.display = "inline-block"; });
  return (time, end) => texts.forEach((text, i) => {
    const share = progress(time, i * .09, i * .09 + .5, ease.outExpo) - progress(time, end - .26 + i * .03, end - .02, ease.in);
    text.style.transform = `translateY(${(1 - share) * 150}%)`;
  });
}

/** Adds a window with a clip to a world. */
function addWindow(promo, parent, name, { isSmall = false, className = "window" } = {}) {
  const element = el("div", className, parent);
  const clip = promo.clip(element, name, { isSmall });
  const shine = isSmall ? null : el("i", "shine", element);
  return {
    element, clip,
    place({ x = 0, y = 0, z = 0, rx = 0, ry = 0, rz = 0, scale = 1, opacity = 1 }) {
      element.style.transform = `translate3d(${x}px, ${y}px, ${z}px) rotateX(${rx}deg) rotateY(${ry}deg) rotateZ(${rz}deg) scale(${scale})`;
      element.style.opacity = opacity;
      if (shine) {
        shine.style.backgroundPosition = `${50 + ry * 2.4 + rx}% 0`;
      }
    },
  };
}

/** Draws a logo whose three parts come from their sides. */
function createMark(host, svg) {
  host.innerHTML = svg;
  const paths = [...host.querySelectorAll("svg > path")];
  const ways = [[-1, -.375], [1, -.375], [0, -1], [0, -1]];
  return distance => paths.forEach((path, i) => path.setAttribute("transform", `translate(${ways[i][0] * distance} ${ways[i][1] * distance})`));
}

/** A window that flies in from one side, turns slowly, and leaves to the other. The title of its scene goes with it. */
function addHero(promo, selector, name, from, to, { at = 0, rate = 1, camera, title = true, during = () => { } }) {
  const window = addWindow(promo, $(`${selector} .world`), name);
  const move = title ? createTitle($(`${selector} .title`)) : () => { };

  // The next scene is there already while this one leaves.
  const overlap = .14;
  promo.scene(selector, from, to + overlap, (time, length) => {
    const end = length - overlap * promo.bar;
    window.clip.at(at + time * rate);
    window.place(camera(time, end, window));

    // Everything moves a little with the drum.
    $(`${selector} .world`).style.transform = `translateZ(${Math.exp(-(time % promo.beat) * 9) * 26}px)`;
    move(time, end);
    during(time, end);
  });
  promo.blur(from, from + .3);
  promo.blur(to - .12, to + overlap);
}

/** The way of a window through the picture: it comes, drifts from one place to another, and goes. */
const fly = (from, a, b, to, enter = .55, leave = .3) => (time, end) => {
  const names = new Set([from, a, b, to].flatMap(Object.keys));
  const [come, drift, go] = [progress(time, 0, enter, ease.outExpo), clamp(time / end), progress(time, end - leave * .55, end + leave * .45, ease.in)];
  return Object.fromEntries([...names].map(name => {
    const [w, x, y, z] = [from, a, b, to].map(place => place[name] ?? (name === "scale" || name === "opacity" ? 1 : 0));
    return [name, lerp(lerp(w, lerp(x, y, drift), come), z, go)];
  }));
};

const logo = await (await fetch("/img/XenoAtom.UI.svg")).text();
const bandsBelow = await (await fetch("/bands/bands-end.html")).text();

start(promo => {
  const { beat, bar } = promo;
  const names = Object.keys(promo.clips);

  // The ground is behind everything after the first words.
  {
    const [blue, rose, floor] = [".glow.blue", ".glow.rose", ".floor"].map($);
    promo.scene("#ground", 1.25, 16, time => {
      const pulse = Math.exp(-((time + 1.25 * bar) % beat) * 7);
      blue.style.transform = `translate(${Math.sin(time * .5) * 260}px, ${Math.cos(time * .4) * 160}px) scale(${1 + pulse * .07})`;
      rose.style.transform = `translate(${Math.cos(time * .45) * 260}px, ${Math.sin(time * .6) * 160}px) scale(${1 + pulse * .07})`;
      floor.style.transform = `translateY(620px) rotateX(90deg) translateY(${time * 260 % 200}px)`;
    });
  }

  // Bar 0: four words on four beats, and the clips are seen through their letters. Then the picture goes through the last one.
  {
    const words = [...document.querySelectorAll("#words p")];
    const clips = [["gallery-3d-scene", 1.4], ["gallery-synthesizer", 1.5], ["gallery-tiles", 2], ["gallery-code-editor", .6]].map(([name, at]) => ({ clip: promo.clip($("#words .clips"), name), at }));
    const tint = $("#words .tint");
    const tints = [["#1454dc", "#2aa3ff"], ["#ee2560", "#ff6482"], ["#fb5526", "#ffa32b"], ["#1454dc", "#7be0ff"]];
    const sizes = [440, 560, 560, 860];
    promo.scene("#words", 0, 1.375, time => {
      const index = Math.min(3, Math.floor(time / beat));
      const dive = progress(time, 4 * beat, 5.4 * beat, ease.in);
      words.forEach((word, i) => {
        word.hidden = i !== index;
        const local = time - i * beat;
        const scale = lerp(1.5, 1, progress(local, 0, .22, ease.outExpo)) * (1 + local * .07) * (i === 3 ? 1 + dive * dive * 60 : 1);
        word.style.fontSize = `${sizes[i]}px`;

        // The stroke of the C on its left side, in which the picture ends.
        word.style.transformOrigin = i === 3 ? "12.5% 54%" : "50% 50%";
        word.style.transform = `translateX(${i === 3 ? dive * 330 : 0}px) scale(${scale})`;
      });
      clips.forEach(({ clip, at }, i) => {
        clip.video.hidden = i !== index;
        clip.video.style.transform = `scale(${1.35 - .06 * time})`;
        if (i === index) {
          clip.at(at + time);
        }
      });
      tint.style.background = `linear-gradient(105deg, ${tints[index].join(", ")})`;
      tint.style.opacity = .82 * (1 - dive);
      $("#words").style.opacity = 1 - progress(time, 5.1 * beat, 5.5 * beat, ease.linear);
    });
    promo.blur(0, .1);
    promo.blur(.25, .3);
    promo.blur(.5, .55);
    promo.blur(.75, .8);
    promo.blur(1, 1.375);
  }

  // Bar 1.25: the first app of the guide, and the window that it makes.
  {
    const letters = paintCode(code).map(([name, letter]) => el("span", name, $("#code pre"), letter));
    const world = $("#code .world");
    const counter = $("#code .counter");
    const clip = promo.clip(counter, "counter");
    const title = createTitle($("#code .title"));
    promo.scene("#code", 1.25, 3, (time, length) => {
      const count = Math.floor(progress(time, .05, 3.6 * beat, ease.linear) * letters.length);
      letters.forEach((letter, i) => { letter.style.visibility = i < count ? "" : "hidden"; });
      const [turn, leave] = [clamp(time / length), progress(time, length - .3, length, ease.in)];
      world.style.transform = `translateZ(${lerp(-500, 60, progress(time, 0, .8, ease.outExpo)) + leave * 1500}px) rotateY(${lerp(26, 9, turn)}deg) rotateX(${lerp(9, 2, turn)}deg) rotateZ(${lerp(-3, 0, turn)}deg)`;
      const come = progress(time, 3.4 * beat, 3.4 * beat + .5, ease.outBack);
      counter.style.opacity = clamp(come * 3);
      counter.style.transform = `translate3d(${lerp(1200, 0, come)}px, 0, 240px) rotateY(${lerp(-60, -14, come)}deg)`;
      clip.at(.1 + Math.max(0, time - 3.2 * beat) * 1.6);
      title(time - 4 * beat, length - 4 * beat);
    });
    promo.blur(2.1, 2.22);
    promo.blur(2.85, 3);
  }

  // Bar 3: faster and faster cuts, and a moment of nothing before the hit.
  {
    const host = $("#cuts");
    const list = [
      ["gallery-windows", 2.5], ["gallery-line-chart", 2], ["files", 3.4], ["gallery-canvas", 3], ["gallery-tiles", 2.2], ["gallery-svg", 2], ["gallery-gauge", 2],
      ["gallery-dock-view", 3], ["gallery-spinner", 2], ["gallery-sketch", 5],
    ];
    const starts = [0, .5, 1, 1.5, 2, 2.25, 2.5, 2.75, 3, 3.25, 3.5];
    const cuts = list.map(([name, at], i) => {
      const element = el("div", "cut", host);
      return { element, clip: promo.clip(element, name), at, i };
    });
    const line = el("i", "line", host);
    promo.scene("#cuts", 3, 4, time => {
      const now = time / beat;
      cuts.forEach(({ element, clip, at, i }) => {
        const isShown = now >= starts[i] && now < starts[i + 1];
        element.hidden = !isShown;
        if (isShown) {
          const local = (now - starts[i]) * beat;
          const side = i % 2 ? 1 : -1;
          const punch = 1 - progress(local, 0, .2, ease.outExpo);
          element.style.transform = `perspective(1600px) rotateY(${side * (8 + punch * 26)}deg) rotateZ(${side * (1 + punch * 4)}deg) scale(${1.2 + punch * .35 + local * .3})`;
          clip.at(at + local * 1.5);
        }
      });
      const close = progress(now, 3.5, 3.95, ease.out);
      line.hidden = now < 3.5;
      line.style.transform = `scaleX(${1 - close}) scaleY(${1 - close * .6})`;
    });
    promo.blur(3, 3.875);
  }

  // Bar 4, the hit: the logo, while all windows fly apart behind it.
  {
    const world = $("#logo .world");
    const tiles = names.slice(0, 30).map((name, i) => ({ tile: addWindow(promo, world, name, { isSmall: true, className: "tile" }), i }));
    const mark = createMark($("#logo .mark"), logo);
    const letters = splitLetters($("#logo .title"));
    const [flash, ring, sign, version] = ["#logo .flash", "#logo .ring", "#logo .sign", "#logo .version"].map($);
    promo.scene("#logo", 4, 5.5, (time, length) => {
      const burst = progress(time, 0, .9, ease.outExpo);
      const leave = progress(time, length - .36, length, ease.in);
      const way = burst * .8 + time * .09 + leave * 1.2;
      world.style.transform = `rotateZ(${time * 5}deg)`;
      tiles.forEach(({ tile, i }) => {
        const angle = i * 2.39996;
        const reach = 700 + 1500 * random(i + 1);
        tile.place({
          x: Math.cos(angle) * reach * way, y: Math.sin(angle) * reach * .72 * way, z: lerp(-2600, 500 * random(i + 40) - 500, way) + leave * 900,
          rx: (random(i + 9) - .5) * 70 * way, ry: (random(i + 19) - .5) * 90 * way, rz: -time * 5 + (random(i + 29) - .5) * 30,
        });
        tile.clip.at(1 + i % 3 + time);
      });
      flash.style.opacity = 1 - progress(time, 0, .4, ease.inOut);
      const wave = progress(time, 0, .75, ease.out);
      ring.style.transform = `scale(${wave * 7})`;
      ring.style.opacity = 1 - wave;
      const pulse = Math.exp(-(time % beat) * 8) * .025;
      mark(160 * (1 - progress(time, .02, .42, ease.outExpo)));
      sign.style.transform = `scale(${lerp(1.7, 1, progress(time, 0, .45, ease.outExpo)) * (1 + time * .025 + pulse) + leave * 9})`;
      sign.style.transformOrigin = "50% 33%";
      sign.style.opacity = 1 - progress(leave, .45, 1, ease.linear);
      letters.forEach((letter, i) => {
        const share = progress(time, .5 * beat + i * .025, .5 * beat + i * .025 + .4, ease.outExpo);
        letter.style.transform = `translateY(${(1 - share) * 120}px) rotateX(${(1 - share) * 80}deg)`;
        letter.style.opacity = share;
      });
      const big = progress(time, 2 * beat, 2 * beat + .3, ease.outExpo);
      version.style.opacity = clamp(big * 2);
      version.style.transform = `scale(${lerp(3.4, 1, big)})`;
    });
    promo.blur(4, 4.25);
    promo.blur(5.25, 5.5);
  }

  // Bars 5.5 to 9.5: three windows that fill the picture.
  addHero(promo, "#synthesizer", "gallery-synthesizer", 5.5, 7, {
    at: .9, rate: 1.7,
    camera: fly({ y: 500, z: -3200, rx: 70, rz: -50 }, { x: 110, y: -70, z: -260, rx: 24, ry: -22, rz: 6 }, { x: 60, y: -40, z: 60, rx: 9, ry: -11, rz: 2 }, { x: -3000, ry: -60, z: 200 }, .9),
  });
  addHero(promo, "#engine", "gallery-3d-scene", 7, 8, {
    at: .6, rate: 2.1,
    camera: fly({ x: 2800, ry: 60, z: 200 }, { x: -60, y: -50, z: -120, ry: 20, rx: 8, rz: -2 }, { x: 120, y: -20, z: 330, ry: 7, rx: 3 }, { x: -3000, ry: -60, z: 200 }),
  });
  {
    const count = $("#points .count");
    addHero(promo, "#points", "gallery-million-points", 8, 9.5, {
      at: 1.6, rate: 1.25,
      camera: fly({ x: 2800, ry: 60, z: 200 }, { x: 260, y: 40, z: 60, ry: -22, rx: 10, rz: 2 }, { x: 560, y: 190, z: 620, ry: -9, rx: 4 }, { y: 1500, rx: -70, z: -600 }),
      during: time => { document.querySelector("#points .count").textContent = Math.round(progress(time, .15, 2 * beat, ease.inOut) * 1e6).toLocaleString("en-US"); },
    });
    count.textContent = "0";
  }

  // Bar 9.5: the same window in five looks at once, in stripes with the slope of the logo.
  {
    const host = $("#themes .strips");
    const looks = [.2, 3.6, 2.6, 4.8, 1];
    const strips = looks.map((at, i) => {
      const element = el("div", "strip", host);
      const edge = el("i", "edge", element);
      const inner = el("div", "strip", element);
      return { element, edge, inner, at, i, clip: promo.clip(inner, "gallery-themes") };
    });
    const [first, second] = ["#themes .first", "#themes .second"].map(selector => ({ element: $(selector), letters: splitLetters($(selector)) }));
    promo.scene("#themes", 9.5, 11.14, (time, length) => {
      const end = length - .14 * bar;
      const merge = progress(time, 4 * beat, 5 * beat, ease.inOutExpo);
      const leave = progress(time, end - .16, end + .14, ease.in);
      host.style.transform = `scale(${1.06 - time * .01 - leave * .5}) translateY(${-leave * 130}%)`;
      strips.forEach(({ element, edge, inner, at, i, clip }) => {
        const come = progress(time, i * beat / 2, i * beat / 2 + .42, ease.outExpo);
        const width = 2400 / 5;
        const slant = 202;
        const left = lerp(-240 + i * width, i === 2 ? -400 : i < 2 ? -900 + i : 2400 + i, merge);
        const right = lerp(-240 + (i + 1) * width, i === 2 ? 2400 : i < 2 ? -900 + i : 2400 + i, merge);
        const shape = gap => `polygon(${left + slant + gap}px 0, ${right + slant + gap}px 0, ${right - slant + gap}px 1080px, ${left - slant + gap}px 1080px)`;
        element.style.clipPath = shape(0);
        edge.style.opacity = 1 - merge;
        inner.style.clipPath = shape(6);
        element.style.transform = `translateY(${(1 - come) * (i % 2 ? 1 : -1) * 1300}px)`;
        clip.at(i === 2 ? at + Math.max(0, time - 4 * beat) * 2.4 : at + time * .3);
      });
      [[first, .4 * beat, 3.9 * beat], [second, 4.2 * beat, end]].forEach(([{ element, letters }, from, to]) => {
        element.hidden = time < from || time > to + .25;
        letters.forEach((letter, i) => {
          const share = progress(time, from + i * .02, from + i * .02 + .35, ease.outExpo) - progress(time, to - .15, to, ease.in);
          letter.style.transform = `translateY(${(1 - share) * 160}px) scale(${.6 + .4 * share})`;
          letter.style.opacity = share;
        });
      });
    });
    promo.blur(9.5, 10.2);
    promo.blur(10.5, 10.75);
    promo.blur(10.9, 11.14);
  }

  // Bar 11: four apps on a ring that turns to the next one.
  {
    const apps = [["sheets", 1.2, 1.7], ["files", 1.6, 1.7], ["editor", 2.4, 1.7], ["system", 1.2, 1.5]].map(([name, at, rate]) => ({ window: addWindow(promo, $("#apps .world"), name), at, rate }));
    const labels = [...document.querySelectorAll("#apps .names span")];
    const title = createTitle($("#apps .title"));
    promo.scene("#apps", 11, 13.14, (time, length) => {
      const end = length - .14 * bar;
      const place = time / (2 * beat);
      const turn = Math.min(3, Math.floor(place) + progress(place % 1, .72, 1, ease.inOut) - (place >= 3 ? progress(place % 1, .72, 1, ease.inOut) : 0));
      const come = 1 - progress(time, 0, .6, ease.outExpo);
      const leave = progress(time, end - .16, end + .14, ease.in);
      $("#apps .world").style.transform = `translate3d(0, ${20 + come * 1300}px, ${lerp(-240, -60, clamp(time / end)) - 1900 + leave * 2300}px) rotateX(${4 + come * 40}deg) rotateY(${-turn * 62}deg)`;
      apps.forEach(({ window, at, rate }, i) => {
        const angle = i * 62;
        const [x, z] = [Math.sin(angle * Math.PI / 180) * 1900, Math.cos(angle * Math.PI / 180) * 1900];
        const isNear = Math.abs(i - turn) < 1.3;
        window.element.style.visibility = isNear ? "" : "hidden";
        window.place({ x, z, ry: angle });
        if (isNear) {
          window.clip.at(at + Math.max(0, time - (i - .4) * 2 * beat) * rate);
        }
      });
      labels.forEach((label, i) => {
        const offset = clamp(i - turn, -1, 1);
        label.style.transform = `translateY(${offset * 90}px)`;
        label.style.opacity = (1 - Math.abs(offset)) * (1 - leave) * (1 - come);
      });
      title(time, end);
    });
    promo.blur(11, 11.3);
    for (const at of [11.36, 11.86, 12.36]) {
      promo.blur(at, at + .14);
    }

    promo.blur(12.9, 13.14);
  }

  // Bar 13: a person and an agent. The wall goes on with this window.
  const agentsAt = 1.6, agentsRate = 1.6;
  addHero(promo, "#agents", "gallery-agents", 13, 14, {
    at: agentsAt, rate: agentsRate,
    camera: (time, end) => {
      const come = progress(time, 0, .6, ease.outExpo);
      const flat = progress(time, end - .4, end, ease.inOut);
      return { z: lerp(lerp(-2600, lerp(-120, 80, time / end), come), 0, flat), y: lerp(-40, 0, flat), ry: lerp(lerp(-50, lerp(-12, -5, time / end), come), 0, flat), rx: lerp(6 * come, 0, flat) };
    },
  });

  // Bar 14: the picture goes back, and the window is one of many.
  {
    const world = $("#wall .world");
    const [columns, rows] = [9, 7];
    const middle = Math.floor(rows / 2) * columns + Math.floor(columns / 2);
    // The page of the agents is the one of the canvas.
    const others = names.filter(name => name !== "gallery-agents" && name !== "gallery-canvas");
    const center = addWindow(promo, world, "gallery-agents");
    const tiles = Array.from({ length: columns * rows }, (_, i) => i).filter(i => i !== middle).map(i => {
      // No clip is beside itself: the step has no common factor with the number of clips.
      const name = others[(i * 11) % others.length];
      return { tile: addWindow(promo, world, name, { isSmall: true, className: "tile" }), column: i % columns - (columns - 1) / 2, row: Math.floor(i / columns) - (rows - 1) / 2, i };
    });
    const facts = [...document.querySelectorAll("#wall .facts p")];
    promo.scene("#wall", 14, 16, (time, length) => {
      const back = progress(time, 0, 2.2 * beat, ease.inOut);
      const suck = progress(time, length - .8 * beat, length, ease.in);
      const drift = time / length;
      world.style.transform = `translateZ(${lerp(0, lerp(-6400, -3600, drift), back)}px) rotateX(${lerp(0, lerp(34, 16, drift), back)}deg) rotateY(${lerp(0, lerp(-22, 20, drift), back)}deg) rotateZ(${lerp(0, lerp(14, -8, drift), back) + suck * 120}deg)`;
      const place = (x, y, scale, i) => {
        const bend = back * .00016;
        const pull = progress(suck, random(i) * .25, 1, ease.in);
        return { x: x * (1 - pull), y: y * (1 - pull), z: (x * x + y * y * .6) * bend - pull * 1200, ry: -x * bend * 2 * 57.3 * .8 * (1 - pull), rx: y * bend * 57.3 * (1 - pull), scale: scale * (1 - pull * .97) };
      };
      center.place(place(0, 0, lerp(1, 1 / 3, 0), 0));
      center.clip.at(agentsAt + (time + bar) * agentsRate);
      tiles.forEach(({ tile, column, row, i }) => {
        tile.place(place(column * 1990, row * 1150, 3, i));
        tile.clip.at((i * .37) % 2.5 + time);
      });
      facts.forEach((fact, i) => {
        const from = (1.5 + i * 1.5) * beat;
        const to = i === facts.length - 1 ? length - .5 * beat : from + 1.5 * beat;
        const share = progress(time, from, from + .2, ease.outExpo);
        fact.hidden = time < from || time >= to;
        fact.style.transform = `scale(${lerp(1.7, 1, share) + (time - from) * .05})`;
        fact.style.opacity = clamp(share * 1.6);
      });
    });
    promo.blur(14, 14.5);
    promo.blur(15.75, 16);
  }

  // Bar 16, the second hit: how to begin.
  {
    const mark = createMark($("#end .mark"), logo.replaceAll(/id="(.*?)"/g, 'id="end-$1"').replaceAll("url(#", "url(#end-"));
    const host = $("#end > .bands");
    host.innerHTML = bandsBelow;
    const bands = [...host.querySelectorAll("path")];
    const letters = [...$("#end .title").childNodes].flatMap(node => {
      const part = node.nodeType === Node.TEXT_NODE ? el("span", "", null, node.textContent.trim()) : node;
      if (part !== node) {
        node.replaceWith(part, " ");
      }

      return [part];
    });
    const [flash, sign, tagline, command, text, caret, address] = ["#end .flash", "#end .sign", "#end .tagline", "#end .command", "#end .command span", "#end .caret", "#end .address"].map($);
    const typed = text.textContent;
    promo.scene("#end", 16, 18.25, (time, length) => {
      flash.style.opacity = 1 - progress(time, 0, .5);
      mark(160 * (1 - progress(time, 0, .5, ease.outExpo)));
      bands.forEach((band, i) => {
        band.style.strokeDasharray = "1 1";
        band.style.strokeDashoffset = 1 - progress(time, i * .05, 1.1 + i * .05, ease.inOut);
      });
      sign.style.transform = `scale(${lerp(1.25, 1, progress(time, 0, .5, ease.outExpo)) + time * .006})`;
      letters.forEach((letter, i) => {
        letter.style.display = "inline-block";
        const share = progress(time, .1 + i * .12, .55 + i * .12, ease.outExpo);
        letter.style.transform = `translateY(${(1 - share) * 90}px)`;
        letter.style.opacity = share;
      });
      [[tagline, 1], [command, 1.5], [address, 3]].forEach(([element, at]) => {
        const share = progress(time, at * beat, at * beat + .4, ease.outExpo);
        element.style.opacity = share;
        element.style.transform = `${element === command ? "translateX(-50%) " : ""}translateY(${(1 - share) * 50}px)`;
      });
      text.textContent = typed.slice(0, Math.round(progress(time, 1.75 * beat, 3.5 * beat, ease.linear) * typed.length)).padEnd(typed.length);
      caret.hidden = true;
      $("#frame").style.opacity = 1 - progress(time, length - .45, length - .05, ease.linear);
    });
    promo.blur(16, 16.2);
  }

  // The five bands of the logo sweep over the cuts where the picture changes its subject.
  {
    const bands = colors.map((color, i) => Object.assign(el("i", "band", $("#wipes")), { style: `background: linear-gradient(90deg, ${color}, color-mix(in srgb, ${color}, white 35%))` }));
    const sweeps = [5.5, 13];
    promo.scene("#wipes", 0, 18.25, time => {
      const now = time / bar;
      const at = sweeps.find(at => Math.abs(now - at) < .2);
      bands.forEach((band, i) => {
        band.hidden = at === undefined;
        if (at !== undefined) {
          const share = progress(now, at - .17 + i * .012, at + .12 + i * .012, ease.inOut);
          band.style.transform = `translateX(${share * 4600 - i * 150}px) skewX(-20.6deg)`;
        }
      });
    });
    sweeps.forEach(at => promo.blur(at - .2, at + .2));
  }
});
