// Prepare the game sprites from the original pixels and their existing alpha
// mattes. The plate is estimated from matching pixels in the other source icons.
const fs = require("node:fs");
const path = require("node:path");
const [pngPackage, originals, mattes, output, preview] = process.argv.slice(2);
const { PNG } = require(pngPackage);
const files = fs.readdirSync(originals).filter(name => name.endsWith(".png")).sort();
const size = 128;
const count = size * size;
const clamp = (v, low, high) => Math.max(low, Math.min(high, v));
const read = (dir, name) => {
  const image = PNG.sync.read(fs.readFileSync(path.join(dir, name)));
  if (image.width !== size || image.height !== size) throw new Error(name + " is not 128x128");
  return image.data;
};
const rgb = (pixels, at) => [pixels[at], pixels[at + 1], pixels[at + 2]];
const distance = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]);
const icons = files.map(name => ({ name, art: read(originals, name), matte: read(mattes, name) }));

function choosePeers(icon) {
  // Different H6 discs share a radial texture but come in several color
  // variants. Match each item to the discs that agree in exposed areas.
  return icons.filter(other => other !== icon).map(other => {
    const errors = [];
    for (let p = 0; p < count; p += 7) {
      const k = p * 4;
      if (icon.matte[k + 3] > 5 || other.matte[k + 3] > 5 ||
          icon.art[k + 3] < 250 || other.art[k + 3] < 250) continue;
      const a = rgb(icon.art, k);
      const b = rgb(other.art, k);
      if (a[2] < a[0] + 12 || b[2] < b[0] + 12) continue;
      errors.push(distance(a, b));
    }
    errors.sort((a, b) => a - b);
    return { other, error: errors[Math.floor(errors.length * 0.55)] ?? 1000 };
  }).sort((a, b) => a.error - b.error).slice(0, 12);
}

function estimateDisc(peers, k, pixel) {
  const candidates = peers.filter(({ other }) => other.matte[k + 3] <= 12 &&
    other.art[k + 3] >= 245).map(({ other, error }) => {
    const color = rgb(other.art, k);
    return { color, error };
  }).filter(({ color }) => color[2] > color[0] + 12 && color[2] > color[1] + 8);
  if (!candidates.length) return null;
  const first = candidates[0];
  const similar = candidates.filter(v => distance(first.color, v.color) <= 7);
  const credible = candidates.filter(v => v.error <= Math.max(10, peers[0].error + 6));
  const matching = credible.filter(v => distance(pixel, v.color) <= 10);
  if (matching.length >= 2) return matching.reduce((best, fit) =>
    distance(fit.color, pixel) < distance(best.color, pixel) ? fit : best).color;
  return first.error <= 16 || similar.length >= 2 ? first.color : null;
}

function interiorColor(icon, x, y, background) {
  let color = [0, 0, 0];
  let weight = 0;
  for (let dy = -3; dy <= 3; dy++) for (let dx = -3; dx <= 3; dx++) {
    const xx = x + dx, yy = y + dy;
    if ((!dx && !dy) || xx < 0 || yy < 0 || xx >= size || yy >= size) continue;
    const k = (yy * size + xx) * 4;
    if (icon.art[k + 3] < 230 || icon.matte[k + 3] < 245) continue;
    const pixel = rgb(icon.art, k);
    const contrast = distance(pixel, background);
    if (contrast < 24) continue;
    const w = Math.min(contrast / 68, 1) / (Math.abs(dx) + Math.abs(dy));
    for (let c = 0; c < 3; c++) color[c] += pixel[c] * w;
    weight += w;
  }
  return weight > 0 ? color.map(v => v / weight) : null;
}

function refine(icon) {
  const result = new PNG({ width: size, height: size });
  const peers = choosePeers(icon);
  for (let p = 0; p < count; p++) {
    const k = p * 4, x = p % size, y = Math.floor(p / size);
    const artAlpha = icon.art[k + 3] / 255;
    const matte = icon.matte[k + 3] / 255;
    if (matte < 0.025 || artAlpha < 0.025) continue;
    const pixel = rgb(icon.art, k);
    const bg = estimateDisc(peers, k, pixel);
    let alpha = Math.min(matte, artAlpha);
    let color = pixel;
    if (bg) {
      const contrast = distance(pixel, bg);
      const confident = peers[0].error <= 9;
      // Remove isolated disc colors even inside holes that the old matte filled.
      alpha *= clamp((contrast - (confident ? 5 : 11)) / (confident ? 15 : 22), 0, 1);
      if (alpha > 0.025 && alpha < 0.97) {
        const fg = interiorColor(icon, x, y, bg);
        let unmixAlpha = alpha;
        if (fg) {
          const vector = fg.map((v, c) => v - bg[c]);
          const dot = vector.reduce((s, v, c) => s + v * (pixel[c] - bg[c]), 0);
          const span = vector.reduce((s, v) => s + v * v, 0);
          if (span > 900 && dot > 0) {
            const projected = clamp(dot / span, 0.07, 1);
            const residual = distance(pixel, bg.map((v, c) => v + projected * vector[c]));
            if (residual < 20) {
              alpha = Math.min(alpha, projected + 0.10);
              unmixAlpha = Math.max(alpha, projected);
            }
          }
        }
        // Unblend the photographed edge against its known background; leave
        // opaque pixels as the original RGB, even where the art itself is blue.
        color = pixel.map((v, c) => clamp(bg[c] + (v - bg[c]) / Math.max(0.26, unmixAlpha), 0, 255));
      }
    } else if (alpha < 0.96) {
      // With no reliable disc sample, fall back to the previous decontaminated
      // edge instead of copying its original disc color into a translucent pixel.
      color = rgb(icon.matte, k);
    }
    if (alpha <= 0.025) continue;
    for (let c = 0; c < 3; c++) result.data[k + c] = Math.round(color[c]);
    result.data[k + 3] = Math.round(alpha * 255);
  }
  return result;
}

fs.mkdirSync(output, { recursive: true });
const comparison = new PNG({ width: 8 * size, height: 8 * size });
function compose(pixels, col, row, background) {
  for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
    const k = (y * size + x) * 4;
    const to = ((row * size + y) * comparison.width + col * size + x) * 4;
    const a = pixels[k + 3] / 255;
    for (let c = 0; c < 3; c++) comparison.data[to + c] = Math.round(a * pixels[k + c] + (1 - a) * background[c]);
    comparison.data[to + 3] = 255;
  }
}
for (const [i, icon] of icons.entries()) {
  const next = refine(icon);
  fs.writeFileSync(path.join(output, icon.name), PNG.sync.write(next));
  const col = 2 * (i % 4), row = Math.floor(i / 4);
  const background = row % 2 ? [50, 52, 57] : [216, 205, 180];
  compose(icon.matte, col, row, background);
  compose(next.data, col + 1, row, background);
}
if (preview) fs.writeFileSync(preview, PNG.sync.write(comparison));
console.log(icons.length + " original-art icons processed");
