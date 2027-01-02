// What the pages of all promotional videos have in common: the time in beats, scenes, clips and easing. A page is a function of the time. In the browser of a
// person it plays with the music (player.js), and for the finished video the tool calls promo.seek(time) for each frame, see ../../README.md.

export const clamp = (value, min = 0, max = 1) => Math.min(max, Math.max(min, value));
export const lerp = (from, to, share) => from + (to - from) * share;

/** Curves from 0 to 1. */
export const ease = {
  linear: x => x,
  in: x => x * x * x,
  out: x => 1 - (1 - x) ** 3,
  inOut: x => (x < .5 ? 4 * x ** 3 : 1 - (-2 * x + 2) ** 3 / 2),
  inExpo: x => (x <= 0 ? 0 : 2 ** (10 * x - 10)),
  outExpo: x => (x >= 1 ? 1 : 1 - 2 ** (-10 * x)),
  inOutExpo: x => (x <= 0 ? 0 : x >= 1 ? 1 : x < .5 ? 2 ** (20 * x - 10) / 2 : (2 - 2 ** (-20 * x + 10)) / 2),
  outBack: x => 1 + 2.2 * (x - 1) ** 3 + 1.2 * (x - 1) ** 2,
  spring: x => (x >= 1 ? 1 : 1 - Math.exp(-6.5 * x) * Math.cos(11 * x)),
};

/** The share of the way from one time to another, along a curve. */
export const progress = (time, from, to, curve = ease.out) => curve(clamp((time - from) / (to - from)));

/** A value that goes from one key to the next: keys(time, [0, 1], [.5, 3, ease.out]). The curve of a key is the one of the way to it. */
export function keys(time, ...list) {
  if (time <= list[0][0]) {
    return list[0][1];
  }

  for (let i = 1; i < list.length; i++) {
    const [[from, before], [to, after, curve = ease.inOut]] = [list[i - 1], list[i]];
    if (time < to) {
      return lerp(before, after, curve((time - from) / (to - from)));
    }
  }

  return list.at(-1)[1];
}

/** The same number between 0 and 1 for the same seed, in each browser that renders a part. */
export function random(seed) {
  const x = Math.sin(seed * 127.1 + 311.7) * 43758.5453;
  return x - Math.floor(x);
}

/** Creates an element: el("div", "window", parent, "text"). */
export function el(tag, className = "", parent = null, text = null) {
  const element = document.createElement(tag);
  element.className = className;
  if (text !== null) {
    element.textContent = text;
  }

  parent?.append(element);
  return element;
}

/** Splits the text of an element into letters that move alone. */
export function splitLetters(element) {
  const text = element.textContent;
  element.textContent = "";
  element.setAttribute("aria-label", text);
  return text.split(" ").flatMap((word, i, all) => {
    const box = el("span", "word", element);
    const letters = [...word].map(letter => el("span", "letter", box, letter));
    if (i < all.length - 1) {
      element.append(" ");
    }

    return letters;
  });
}

/** A video in the page. A scene asks for a moment of it each time it is drawn, and a clip that nobody asks for is at rest. */
class Clip {
  constructor(promo, name, isSmall) {
    const data = promo.clips[name];
    if (!data) {
      throw new Error(`There is no clip "${name}". Record it with: videos run ${name}`);
    }

    this.promo = promo;
    this.length = data.length;
    this.video = document.createElement("video");
    Object.assign(this.video, { muted: true, playsInline: true, preload: "auto", src: `/clips/${name}${isSmall ? ".small" : ""}.mp4` });
    this.wanted = null;
  }

  /** Asks for a moment in seconds. After the end comes the last frame. */
  at(time) {
    const rate = this.promo.frameRate;
    const frame = clamp(Math.floor(time * rate + .001), 0, Math.round((this.video.duration || this.length) * rate) - 1);

    // The middle of a frame, so that rounding never gives the one before.
    this.wanted = (frame + .5) / rate;
  }

  /** Waits for an event of the video, which can also have failed already. */
  wait(name, act = () => { }) {
    const { video } = this;
    return new Promise((resolve, reject) => {
      const fail = () => reject(new Error(`${video.src} cannot be played: ${video.error?.message}`));
      if (video.error) {
        fail();
        return;
      }

      const end = new AbortController();
      video.addEventListener(name, () => { end.abort(); resolve(); }, { signal: end.signal });
      video.addEventListener("error", () => { end.abort(); fail(); }, { signal: end.signal });
      act();
    });
  }
}

class Promo {
  #scenes = [];
  #clips = [];
  #blurs = [];

  constructor(data, isRendering) {
    Object.assign(this, data);
    this.isRendering = isRendering;
    this.beat = 60 / data.beatsPerMinute;
    this.bar = 4 * this.beat;
    this.length = 0;
  }

  /**
   * Adds a part of the video. Its element is only there from one bar to another, and draw gets the time since its start in seconds.
   * @param {string} selector The element.
   * @param {number} from The bar at which it begins.
   * @param {number} to The bar at which it ends.
   * @param {(time: number, length: number) => void} draw Gives its elements their places for a moment. It may only depend on the time.
   */
  scene(selector, from, to, draw) {
    const element = document.querySelector(selector);
    element.classList.add("scene");
    element.hidden = true;
    this.#scenes.push({ element, from: from * this.bar, to: to * this.bar, draw });
    this.length = Math.max(this.length, to * this.bar);
  }

  /** Says that something moves fast from one bar to another, so that the finished video gets blurred movements there. */
  blur(from, to) {
    this.#blurs.push([from * this.bar, to * this.bar]);
  }

  /** Puts a clip into an element. */
  clip(host, name, { isSmall = false } = {}) {
    const clip = new Clip(this, name, isSmall);
    host.prepend(clip.video);
    this.#clips.push(clip);
    return clip;
  }

  /** Waits until all clips and fonts can be shown. */
  async load() {
    await Promise.all([...document.fonts].map(font => font.load()));
    await Promise.all(this.#clips.map(clip => clip.video.readyState >= 1 || clip.wait("loadedmetadata")));
    await Promise.all([...document.images].map(image => image.decode()));
  }

  /** Shows a moment of the video, and waits until all its clips are there. Returns whether something moves fast. */
  async seek(time) {
    this.draw(time);
    await Promise.all(this.#clips.filter(clip => clip.wanted !== null).map(clip => {
      const { video, wanted } = clip;
      return !video.seeking && Math.abs(video.currentTime - wanted) < .001 && video.readyState >= 2 ? null : clip.wait("seeked", () => { video.currentTime = wanted; });
    }));
    await new Promise(requestAnimationFrame);
    return this.#blurs.some(([from, to]) => time >= from && time < to);
  }

  /** Shows a moment while the clips play. */
  play(time, isPlaying) {
    this.draw(time);
    for (const clip of this.#clips) {
      const { video, wanted } = clip;
      if (wanted === null || !isPlaying) {
        video.pause();
        if (wanted !== null && Math.abs(video.currentTime - wanted) > .02) {
          video.currentTime = wanted;
        }
      } else {
        const rate = clip.last != null && time > this.last ? (wanted - clip.last) / (time - this.last) : 1;
        if (Math.abs(video.currentTime - wanted) > .15) {
          video.currentTime = wanted;
        }

        video.playbackRate = clamp(rate || 1, .1, 8);
        if (video.paused && rate > 0) {
          video.play().catch(() => { });
        }
      }

      clip.last = wanted;
    }

    this.last = time;
  }

  draw(time) {
    for (const clip of this.#clips) {
      clip.wanted = null;
    }

    for (const { element, from, to, draw } of this.#scenes) {
      const isShown = time >= from && time < to;
      element.hidden = !isShown;
      if (isShown) {
        draw(time - from, to - from);
      }
    }
  }
}

/**
 * Starts the page.
 * @param {(promo: Promo) => void} build Adds the scenes.
 */
export async function start(build) {
  const isRendering = location.search.includes("render");
  try {
    const answer = await fetch("/promo.json");
    const promo = new Promo(await answer.json(), isRendering);
    build(promo);
    promo.ready = promo.load();
    window.promo = promo;
    await promo.ready;
    if (!isRendering) {
      (await import("./player.js")).createPlayer(promo);
    }
  } catch (error) {
    window.promoError = error;
    throw error;
  }
}
