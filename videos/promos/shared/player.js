// Plays a promotional video in the browser of a person, and lets them choose where the music starts.
import { clamp } from "./promo.js";

const style = `
  #player { position: fixed; inset: auto 0 0; padding: 12px 20px 14px; display: grid; gap: 10px; background: #0b0f1ff2; color: #dfe6ff; font: 15px Sans, sans-serif; user-select: none; }
  #player .row { display: flex; gap: 12px; align-items: center; }
  #player button { font: inherit; color: inherit; background: #ffffff14; border: 1px solid #ffffff24; border-radius: 8px; padding: 6px 14px; cursor: pointer; }
  #player button:hover { background: #ffffff26; }
  #player output { font-family: Mono, monospace; min-width: 15ch; }
  #player .hint { color: #93a2cc; margin-left: auto; }
  #player code { font-family: Mono, monospace; color: #7be0ff; user-select: text; }
  #player canvas { width: 100%; display: block; border-radius: 6px; background: #ffffff0a; cursor: pointer; touch-action: none; }
`;

/** Adds the controls below the picture. */
export function createPlayer(promo) {
  const frame = document.querySelector("#frame");
  document.head.append(Object.assign(document.createElement("style"), { textContent: style }));
  const player = Object.assign(document.createElement("div"), { id: "player" });
  player.innerHTML = `
    <canvas class="timeline" height="20"></canvas>
    <div class="music">The music: drag the frame to the part that plays. It stops at bars, and with Shift at beats.
    <canvas class="wave" height="84" style="margin-top:8px"></canvas></div>
    <div class="row"><button class="play"></button><output class="time"></output><button class="earlier">− 1 bar</button><button class="later">+ 1 bar</button>
    <code></code><span class="hint">Space plays · ← → one beat · Home · F full screen</span></div>`;
  document.body.append(player);
  const find = selector => player.querySelector(selector);
  const [timeline, wave, playButton, output, code] = [".timeline", ".wave", ".play", ".time", "code"].map(find);
  const music = promo.hasMusic ? Object.assign(new Audio("/music"), { preload: "auto" }) : null;
  let [time, isPlaying, start, last, peaks, duration, drawn] = [0, false, promo.musicStart, 0, null, 0, null];
  find(".music").hidden = !music;
  find(".earlier").hidden = find(".later").hidden = code.hidden = !music;

  function setStart(value, step = promo.bar) {
    const snapped = promo.firstBeat + Math.round((value - promo.firstBeat) / step) * step;
    start = clamp(snapped, 0, Math.max(0, duration - promo.length));
    drawn = null;
    sync();
  }

  function sync() {
    if (music) {
      music.currentTime = start + time;
    }
  }

  function setPlaying(value) {
    isPlaying = value;
    if (isPlaying && time >= promo.length - .05) {
      time = 0;
    }

    sync();
    if (music) {
      isPlaying ? music.play().catch(() => { isPlaying = false; }) : music.pause();
    }

    last = performance.now();
    drawn = null;
  }

  function goTo(value) {
    time = clamp(value, 0, promo.length - .001);
    drawn = null;
    sync();
  }

  function layout() {
    const isFull = document.fullscreenElement !== null;
    player.hidden = isFull;
    for (const canvas of isFull ? [] : [timeline, wave]) {
      canvas.width = canvas.clientWidth * devicePixelRatio;
      canvas.height = canvas.getAttribute("data-height") * devicePixelRatio;
      canvas.style.height = `${canvas.getAttribute("data-height")}px`;
    }

    const height = innerHeight - player.offsetHeight;
    const scale = Math.min(innerWidth / 1920, height / 1080);
    frame.style.transform = `translate(${(innerWidth - 1920 * scale) / 2}px, ${(height - 1080 * scale) / 2}px) scale(${scale})`;
    drawn = null;
  }

  function paint() {
    playButton.textContent = isPlaying ? "Pause" : "Play";
    output.textContent = `${time.toFixed(2)} s · bar ${(time / promo.bar + 1).toFixed(2)}`;
    code.textContent = `dotnet run -c Release -- render --sound-only --music-start ${start.toFixed(2)}`;
    const line = timeline.getContext("2d");
    const [width, height] = [timeline.width, timeline.height];
    line.clearRect(0, 0, width, height);
    for (let bar = 0; bar * promo.bar < promo.length; bar++) {
      line.fillStyle = bar % 4 ? "#ffffff30" : "#ffffff80";
      line.fillRect(bar * promo.bar / promo.length * width, 0, devicePixelRatio, height);
    }

    line.fillStyle = "#ff6482";
    line.fillRect(time / promo.length * width - 1, 0, 3 * devicePixelRatio, height);
    if (peaks) {
      const context = wave.getContext("2d");
      const middle = wave.height / 2;
      context.clearRect(0, 0, wave.width, wave.height);
      const [from, to] = [start / duration * wave.width, (start + promo.length) / duration * wave.width];
      context.fillStyle = "#2aa3ff30";
      context.fillRect(from, 0, to - from, wave.height);
      for (let x = 0; x < wave.width; x++) {
        const peak = peaks[Math.floor(x / wave.width * peaks.length)] * middle;
        context.fillStyle = x >= from && x < to ? "#7be0ff" : "#8ea0d080";
        context.fillRect(x, middle - peak, 1, 2 * peak);
      }

      context.fillStyle = "#ff6482";
      context.fillRect((start + time) / duration * wave.width - 1, 0, 2 * devicePixelRatio, wave.height);
    }
  }

  function tick(now) {
    if (isPlaying) {
      // The music is the clock, when there is one.
      time = music && !music.paused && music.currentTime > 0 ? music.currentTime - start : time + (now - last) / 1000;
      if (time >= promo.length) {
        goTo(promo.length);
        setPlaying(false);
      }
    }

    last = now;
    const state = `${time} ${isPlaying} ${start}`;
    if (state !== drawn) {
      drawn = state;
      promo.play(Math.max(0, time), isPlaying);
      paint();
    }

    requestAnimationFrame(tick);
  }

  function drag(canvas, move) {
    canvas.addEventListener("pointerdown", down => {
      canvas.setPointerCapture(down.pointerId);
      const act = e => move(clamp(e.offsetX / canvas.clientWidth), e);
      act(down);
      canvas.addEventListener("pointermove", act);
      canvas.addEventListener("lostpointercapture", () => canvas.removeEventListener("pointermove", act), { once: true });
    });
  }

  for (const canvas of [timeline, wave]) {
    canvas.setAttribute("data-height", canvas.getAttribute("height"));
  }

  playButton.addEventListener("click", () => setPlaying(!isPlaying));
  find(".earlier").addEventListener("click", () => setStart(start - promo.bar));
  find(".later").addEventListener("click", () => setStart(start + promo.bar));
  drag(timeline, share => goTo(share * promo.length));
  drag(wave, (share, e) => setStart(share * duration - promo.length / 2, e.shiftKey ? promo.beat : promo.bar));
  addEventListener("keydown", e => {
    const actions = {
      " ": () => setPlaying(!isPlaying),
      ArrowLeft: () => goTo(time - promo.beat),
      ArrowRight: () => goTo(time + promo.beat),
      Home: () => goTo(0),
      f: () => (document.fullscreenElement ? document.exitFullscreen() : document.documentElement.requestFullscreen()),
    };
    if (actions[e.key]) {
      e.preventDefault();
      actions[e.key]();
    }
  });
  addEventListener("resize", layout);
  document.addEventListener("fullscreenchange", layout);
  layout();
  requestAnimationFrame(tick);
  if (music) {
    readPeaks().then(([found, length]) => { [peaks, duration, drawn] = [found, length, null]; });
  }
}

/** The loudest sample of each of 4000 parts of the music. */
async function readPeaks() {
  const data = await (await fetch("/music")).arrayBuffer();
  const buffer = await new OfflineAudioContext(1, 1, 22050).decodeAudioData(data);
  const samples = buffer.getChannelData(0);
  const size = samples.length / 4000;
  return [Array.from({ length: 4000 }, (_, i) => samples.subarray(i * size, (i + 1) * size).reduce((peak, x) => Math.max(peak, Math.abs(x)), 0)), buffer.duration];
}
