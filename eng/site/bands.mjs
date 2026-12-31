// Writes the bands of the front page, the five colors of the logo that bend behind the windows: node eng/site/bands.mjs
// They have the form, the colors and the shadow of the banner of the gallery (samples/Gallery/Looks/BannerShape.cs).
import { writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const colors = [['#EE2560', '#FF6482'], ['#FB5526', '#FF8648'], ['#FFA32B', '#FFD36B'], ['#2AA3FF', '#7BE0FF'], ['#1454DC', '#3C95FF']];
const overlap = 2; // How far a band goes under the next one, so that the ground does not shine through
const slope = 3 / 8; // Of all slanted edges of the logo

/** A line with round corners. All lines with another distance stay parallel to it, in the corners too. */
function createLine(points, radii, distance) {
  const direction = (a, b) => { const [x, y] = [b[0] - a[0], b[1] - a[1]], l = Math.hypot(x, y); return [x / l, y / l]; };
  const text = (x, y) => `${+x.toFixed(1)} ${+y.toFixed(1)}`;
  let before = direction(points[0], points[1]);
  let path = `M${text(points[0][0] - before[1] * distance, points[0][1] + before[0] * distance)}`;
  for (let i = 1; i < points.length - 1; i++) {
    const after = direction(points[i], points[i + 1]);
    const dot = before[0] * after[0] + before[1] * after[1];
    const isRight = before[0] * after[1] - before[1] * after[0] > 0;
    const x = points[i][0] - (before[1] + after[1]) * distance / (1 + dot), y = points[i][1] + (before[0] + after[0]) * distance / (1 + dot);
    const radius = radii[i - 1] + (isRight ? -distance : distance);
    const way = radius * Math.sqrt((1 - dot) / (1 + dot));
    path += `L${text(x - before[0] * way, y - before[1] * way)}A${+radius.toFixed(1)} ${+radius.toFixed(1)} 0 0 ${isRight ? 1 : 0} ${text(x + after[0] * way, y + after[1] * way)}`;
    before = after;
  }
  const [x, y] = points.at(-1);
  return `${path}L${text(x - before[1] * distance, y + before[0] * distance)}`;
}

/** The colors along a band, from the places where it is deep to those where it is light. They follow a wave, so that no line shows between two of them. */
function createStops([deep, light], places) {
  const steps = 6, [from, to] = [places[0].at, places.at(-1).at];
  const parse = color => [1, 3, 5].map(i => parseInt(color.slice(i, i + 2), 16));
  const [a, b] = [parse(deep), parse(light)];
  const stops = [];
  for (let i = 0; i < places.length - 1; i++) {
    for (let s = i ? 1 : 0; s <= steps; s++) {
      const [p, q] = [places[i], places[i + 1]], wave = (1 - Math.cos(Math.PI * s / steps)) / 2;
      const share = p.light + (q.light - p.light) * wave;
      const at = (p.at + (q.at - p.at) * s / steps - from) / (to - from);
      stops.push(`<stop offset="${+at.toFixed(3)}" stop-color="#${a.map((v, c) => Math.round(v + (b[c] - v) * share).toString(16).padStart(2, '0')).join('')}"/>`);
    }
  }
  return stops.join('');
}

function create({ name, width, height, band, points, radii, axis, places }) {
  const [from, to] = [places[0].at, places.at(-1).at];
  const line = axis === 'y' ? `x1="0" y1="${from}" x2="0" y2="${to}"` : `x1="${from}" y1="0" x2="${to}" y2="0"`;
  const gradients = colors.map((pair, i) => `<linearGradient id="${name}-${i}" ${line} gradientUnits="userSpaceOnUse">${createStops(pair, places)}</linearGradient>`);
  const paths = colors.map((_, i) => {
    const [a, b] = [i * band, (i + 1) * band + (i < colors.length - 1 ? overlap : 0)];
    return `<path d="${createLine(points, radii, (a + b) / 2)}" stroke="url(#${name}-${i})" stroke-width="${b - a}" pathLength="1"/>`;
  });
  const all = colors.length * band;
  const svg = `<svg class="bands bands-${name}" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}" fill="none" aria-hidden="true">
<defs>${gradients.join('\n')}
<filter id="${name}-soft" filterUnits="userSpaceOnUse" x="-100" y="-100" width="${width + 200}" height="${height + 200}"><feGaussianBlur stdDeviation="${band * .55}"/></filter></defs>
<path class="bands-shadow" d="${createLine(points, radii, all / 2 + .9 * band)}" stroke="#040720" stroke-width="${all}" filter="url(#${name}-soft)"/>
${paths.join('\n')}
</svg>
`;
  writeFileSync(fileURLToPath(new URL(`../../site/.lunet/includes/bands-${name}.html`, import.meta.url)), svg);
  console.log(`${name}: ${(svg.length / 1024).toFixed(1)} KB`);
}

// Around the lower edges of the logo, level behind the windows, and up at the right.
{
  const logo = { x: 138, y: 188, size: 172 }, band = 17, gap = 12;
  const corner = logo.x + logo.size * .56, level = logo.y + logo.size / 2 + gap - logo.size * .56 * slope, turn = 985;
  const bottom = level + (corner - logo.x) * slope;
  create({
    name: 'level', width: 2600, height: 900, band,
    points: [[logo.x - 600, bottom - 600 * slope], [logo.x, bottom], [corner, level], [turn, level], [turn + 440, level - 748]],
    radii: [logo.size * .18, logo.size, 330],
    axis: 'x', places: [{ at: 0, light: 0 }, { at: logo.x, light: 1 }, { at: 560, light: 0 }, { at: turn, light: 1 }, { at: 1240, light: 0 }],
  });
}

// From the right above the windows, around their left side, and out below them.
create({
  name: 'arc', width: 2600, height: 900, band: 22,
  points: [[2140, 552.5], [600, 1130], [600, 402.5], [2140, -175]],
  radii: [330, 330],
  axis: 'y', places: [{ at: 60, light: 0 }, { at: 400, light: 1 }, { at: 660, light: 0 }, { at: 900, light: 1 }],
});

// Below the closing call, once more: in from the left, down, and out at the right.
create({
  name: 'end', width: 2600, height: 520, band: 17,
  points: [[-300, -135], [1100, 390], [1500, 390], [2900, -135]],
  radii: [700, 700],
  axis: 'x', places: [{ at: 0, light: 0 }, { at: 900, light: 1 }, { at: 1300, light: 0 }, { at: 1700, light: 1 }, { at: 2600, light: 0 }],
});
