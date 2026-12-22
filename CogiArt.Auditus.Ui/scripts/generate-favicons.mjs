// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Generates every derived image of the Auditus logo from the two ear paths of
 * src/app/presentation/icons/icon-logo.component.ts: in public/ favicon.svg, favicon.ico (one 32 px PNG inside) and
 * apple-touch-icon.png (180 px, opaque square because iOS paints transparent corners black); src/assets/icons/auditus.svg
 * (ring and ear in currentColor); the vault extension's icon-16/32/48/128.png; the Windows setup's auditus.ico. The raster
 * icons are a badge: a teal disc with a white ring and ear, readable on light and dark tab strips. Up to SMALL_ICON_LIMIT
 * pixels, and in favicon.svg (which browsers show in the tab strip), the ring is left out and the ear is larger and thicker, so that it stays recognisable (the disc is the round shape).
 * Pure Node (zlib), no image library.
 * --check compares the committed files in public/ with a fresh drawing (SVG text and decoded pixels) without writing anything;
 * --check --all compares every derived file, including those outside this project.
 */
import { readFileSync, writeFileSync } from 'node:fs';
import { basename, dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { crc32, deflateSync, inflateSync } from 'node:zlib';

const UI_ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const REPO_ROOT = join(UI_ROOT, '..');
const PUBLIC_FOLDER = join(UI_ROOT, 'public');
const LOGO_COMPONENT_FILE = join(UI_ROOT, 'src', 'app', 'presentation', 'icons', 'icon-logo.component.ts');
const VECTOR_LOGO_FILE = join(UI_ROOT, 'src', 'assets', 'icons', 'auditus.svg');
const EXTENSION_ICON_FOLDER = join(REPO_ROOT, 'CogiArt.Auditus.Extension', 'static', 'icons');
const SETUP_ICON_FILE = join(REPO_ROOT, 'deploy', 'windows', 'installer', 'auditus.ico');
const VIEW_BOX = 24;
const CENTRE = 12;
const DISC_RADIUS = 12;
const RING_RADIUS = 9.65;
const RING_WIDTH = 1;
const BADGE_COLOUR = [0x0e, 0x6e, 0x6b];
const MARK_COLOUR = [0xff, 0xff, 0xff];
const BADGE_HEX = '#0e6e6b';
const MARK_HEX = '#ffffff';
const PATH_TOKEN = /[A-Za-z]|-?(?:\d*\.\d+|\d+)/g;
const PATH_DATA = /\sd="([^"]+)"/g;
const CURVE_STEPS = 24;
const BADGE_LARGE = { earScale: 0.85, earStroke: 1.7, ring: true };
const BADGE_SMALL = { earScale: 1.2, earStroke: 1.9, ring: false };
const SMALL_ICON_LIMIT = 24;
const VECTOR_SIZE = 24;
const VECTOR_RING_RADIUS = 10.75;
const VECTOR_RING_WIDTH = 1.5;
const VECTOR_EAR = { earScale: 0.85, earStroke: 1.6 };
const EXTENSION_ICON_SIZES = [16, 32, 48, 128];
const SETUP_ICON_SIZES = [16, 20, 24, 32, 40, 48, 64, 256];
const ICO_LARGEST_SIZE = 256;
const SAMPLES_PER_AXIS = 8;
const FAVICON_SIZE = 32;
const TOUCH_ICON_SIZE = 180;
const FILE_SVG = 'favicon.svg';
const FILE_ICO = 'favicon.ico';
const FILE_TOUCH_ICON = 'apple-touch-icon.png';
const PNG_SIGNATURE = Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
const PNG_BIT_DEPTH = 8;
const PNG_COLOUR_TYPE_RGBA = 6;
const RGBA_BYTES = 4;
const ICO_HEADER_BYTES = 6;
const ICO_ENTRY_BYTES = 16;
const ICO_TYPE_ICON = 1;
const ICO_BITS_PER_PIXEL = 32;
const MAX_CHANNEL = 255;
const PIXEL_CENTRE = 0.5;
const DEFLATE_LEVEL = 9;
const UINT32_BYTES = 4;
const CHUNK_TYPE_BYTES = 4;
const CHUNK_DATA_OFFSET = UINT32_BYTES + CHUNK_TYPE_BYTES;
const CHUNK_OVERHEAD_BYTES = CHUNK_DATA_OFFSET + UINT32_BYTES;
const IHDR_BYTES = 13;
const IHDR_HEIGHT_OFFSET = 4;
const IHDR_BIT_DEPTH_OFFSET = 8;
const IHDR_COLOUR_TYPE_OFFSET = 9;
const ICO_TYPE_OFFSET = 2;
const ICO_COUNT_OFFSET = 4;
const ICO_ENTRY_HEIGHT_OFFSET = 1;
const ICO_ENTRY_PLANES_OFFSET = 4;
const ICO_ENTRY_BIT_COUNT_OFFSET = 6;
const ICO_ENTRY_SIZE_OFFSET = 8;
const ICO_ENTRY_IMAGE_OFFSET = 12;

function cubic(start, c1, c2, end, t) {
  const u = 1 - t;
  return [0, 1].map(
    (axis) => u * u * u * start[axis] + 3 * u * u * t * c1[axis] + 3 * u * t * t * c2[axis] + t * t * t * end[axis],
  );
}

/** Points of a circular SVG arc without x-axis rotation (the only kind the ear uses). */
function arcPoints(start, radius, largeArc, sweep, end) {
  const half = [(start[0] - end[0]) / 2, (start[1] - end[1]) / 2];
  const chordSquare = half[0] * half[0] + half[1] * half[1];
  const r = Math.max(radius, Math.sqrt(chordSquare));
  const factor = (largeArc === sweep ? -1 : 1) * Math.sqrt(Math.max(0, (r * r - chordSquare) / chordSquare));
  const centre = [(start[0] + end[0]) / 2 + factor * half[1], (start[1] + end[1]) / 2 - factor * half[0]];
  const from = Math.atan2(start[1] - centre[1], start[0] - centre[0]);
  let span = Math.atan2(end[1] - centre[1], end[0] - centre[0]) - from;
  if (sweep && span < 0) span += 2 * Math.PI;
  if (!sweep && span > 0) span -= 2 * Math.PI;
  return Array.from({ length: CURVE_STEPS }, (_, index) => {
    const angle = from + (span * (index + 1)) / CURVE_STEPS;
    return [centre[0] + r * Math.cos(angle), centre[1] + r * Math.sin(angle)];
  });
}

/** Flattens a path of the commands M, a and c (with implicit repetition) into one polyline. */
function polyline(data) {
  const tokens = data.match(PATH_TOKEN);
  const points = [];
  let command = '';
  let index = 0;
  let current = [0, 0];
  const number = () => Number(tokens[index++]);
  const relative = () => [current[0] + number(), current[1] + number()];
  while (index < tokens.length) {
    if (/[A-Za-z]/.test(tokens[index])) command = tokens[index++];
    if (command === 'M') {
      current = [number(), number()];
      points.push(current);
    } else if (command === 'c') {
      const c1 = relative();
      const c2 = relative();
      const end = relative();
      for (let step = 1; step <= CURVE_STEPS; step++) points.push(cubic(current, c1, c2, end, step / CURVE_STEPS));
      current = end;
    } else if (command === 'a') {
      const radius = number();
      index += 2;
      const largeArc = number();
      const sweep = number();
      const end = relative();
      points.push(...arcPoints(current, radius, largeArc, sweep, end));
      current = end;
    } else {
      throw new Error(`Unsupported path command: ${command}`);
    }
  }
  return points;
}

const EAR_PATHS = [...readFileSync(LOGO_COMPONENT_FILE, 'utf8').matchAll(PATH_DATA)].map((match) => match[1]);
const EAR_LINES = EAR_PATHS.map(polyline);

function segmentDistance(x, y, [ax, ay], [bx, by]) {
  const dx = bx - ax;
  const dy = by - ay;
  const lengthSquare = dx * dx + dy * dy;
  const t = lengthSquare === 0 ? 0 : Math.max(0, Math.min(1, ((x - ax) * dx + (y - ay) * dy) / lengthSquare));
  return Math.hypot(x - ax - t * dx, y - ay - t * dy);
}

/**
 * The samples of the scaled ear, row by row. Round caps and joins: a sample is inked when it is at most half a stroke away from
 * any segment; only the samples in the bounding box of a segment are tested.
 */
function earMask(size, { earScale, earStroke }) {
  const samples = size * SAMPLES_PER_AXIS;
  const step = VIEW_BOX / samples;
  const reach = earStroke / 2;
  const mask = new Uint8Array(samples * samples);
  const scaled = (value) => CENTRE + (value - CENTRE) * earScale;
  const first = (value) => Math.max(0, Math.floor(value / step - PIXEL_CENTRE));
  const last = (value) => Math.min(samples - 1, Math.ceil(value / step - PIXEL_CENTRE));
  for (const line of EAR_LINES) {
    for (let i = 1; i < line.length; i++) {
      const start = line[i - 1].map(scaled);
      const end = line[i].map(scaled);
      for (let row = first(Math.min(start[1], end[1]) - reach); row <= last(Math.max(start[1], end[1]) + reach); row++) {
        for (let column = first(Math.min(start[0], end[0]) - reach); column <= last(Math.max(start[0], end[0]) + reach); column++) {
          if (segmentDistance((column + PIXEL_CENTRE) * step, (row + PIXEL_CENTRE) * step, start, end) <= reach) {
            mask[row * samples + column] = 1;
          }
        }
      }
    }
  }
  return mask;
}

function isRing(x, y) {
  return Math.abs(Math.hypot(x - CENTRE, y - CENTRE) - RING_RADIUS) <= RING_WIDTH / 2;
}

function badgeFor(size) {
  return size <= SMALL_ICON_LIMIT ? BADGE_SMALL : BADGE_LARGE;
}

function isDisc(x, y) {
  return Math.hypot(x - CENTRE, y - CENTRE) <= DISC_RADIUS;
}

function drawPixels(size, opaqueSquare) {
  const badge = badgeFor(size);
  const ear = earMask(size, badge);
  const pixels = Buffer.alloc(size * size * RGBA_BYTES);
  const scale = VIEW_BOX / size;
  const sampleCount = SAMPLES_PER_AXIS * SAMPLES_PER_AXIS;
  for (let row = 0; row < size; row++) {
    for (let column = 0; column < size; column++) {
      let disc = 0;
      let mark = 0;
      for (let sy = 0; sy < SAMPLES_PER_AXIS; sy++) {
        for (let sx = 0; sx < SAMPLES_PER_AXIS; sx++) {
          const x = (column + (sx + PIXEL_CENTRE) / SAMPLES_PER_AXIS) * scale;
          const y = (row + (sy + PIXEL_CENTRE) / SAMPLES_PER_AXIS) * scale;
          if (opaqueSquare || isDisc(x, y)) disc++;
          if (ear[(row * SAMPLES_PER_AXIS + sy) * size * SAMPLES_PER_AXIS + column * SAMPLES_PER_AXIS + sx] || (badge.ring && isRing(x, y))) {
            mark++;
          }
        }
      }
      const offset = (row * size + column) * RGBA_BYTES;
      const markShare = disc === 0 ? 0 : mark / disc;
      for (let channel = 0; channel < BADGE_COLOUR.length; channel++) {
        pixels[offset + channel] = Math.round(BADGE_COLOUR[channel] + (MARK_COLOUR[channel] - BADGE_COLOUR[channel]) * markShare);
      }
      pixels[offset + 3] = Math.round((MAX_CHANNEL * disc) / sampleCount);
    }
  }
  return pixels;
}

function scanlines(pixels, size) {
  const rowBytes = size * RGBA_BYTES;
  const raw = Buffer.alloc((rowBytes + 1) * size);
  for (let row = 0; row < size; row++) pixels.copy(raw, row * (rowBytes + 1) + 1, row * rowBytes, (row + 1) * rowBytes);
  return raw;
}

function chunk(type, data) {
  const length = Buffer.alloc(UINT32_BYTES);
  length.writeUInt32BE(data.length);
  const body = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const checksum = Buffer.alloc(UINT32_BYTES);
  checksum.writeUInt32BE(crc32(body));
  return Buffer.concat([length, body, checksum]);
}

function encodePng(size, raw) {
  const header = Buffer.alloc(IHDR_BYTES);
  header.writeUInt32BE(size, 0);
  header.writeUInt32BE(size, IHDR_HEIGHT_OFFSET);
  header[IHDR_BIT_DEPTH_OFFSET] = PNG_BIT_DEPTH;
  header[IHDR_COLOUR_TYPE_OFFSET] = PNG_COLOUR_TYPE_RGBA;
  return Buffer.concat([
    PNG_SIGNATURE,
    chunk('IHDR', header),
    chunk('IDAT', deflateSync(raw, { level: DEFLATE_LEVEL })),
    chunk('IEND', Buffer.alloc(0)),
  ]);
}

function encodeIco(images) {
  const directory = Buffer.alloc(ICO_HEADER_BYTES + ICO_ENTRY_BYTES * images.length);
  directory.writeUInt16LE(ICO_TYPE_ICON, ICO_TYPE_OFFSET);
  directory.writeUInt16LE(images.length, ICO_COUNT_OFFSET);
  let imageOffset = directory.length;
  images.forEach(({ size, png }, index) => {
    const entry = ICO_HEADER_BYTES + ICO_ENTRY_BYTES * index;
    const dimension = size === ICO_LARGEST_SIZE ? 0 : size;
    directory[entry] = dimension;
    directory[entry + ICO_ENTRY_HEIGHT_OFFSET] = dimension;
    directory.writeUInt16LE(1, entry + ICO_ENTRY_PLANES_OFFSET);
    directory.writeUInt16LE(ICO_BITS_PER_PIXEL, entry + ICO_ENTRY_BIT_COUNT_OFFSET);
    directory.writeUInt32LE(png.length, entry + ICO_ENTRY_SIZE_OFFSET);
    directory.writeUInt32LE(imageOffset, entry + ICO_ENTRY_IMAGE_OFFSET);
    imageOffset += png.length;
  });
  return Buffer.concat([directory, ...images.map(({ png }) => png)]);
}

function decodeIco(ico) {
  return Array.from({ length: ico.readUInt16LE(ICO_COUNT_OFFSET) }, (_, index) => {
    const entry = ICO_HEADER_BYTES + ICO_ENTRY_BYTES * index;
    const offset = ico.readUInt32LE(entry + ICO_ENTRY_IMAGE_OFFSET);
    return {
      size: ico[entry] || ICO_LARGEST_SIZE,
      png: ico.subarray(offset, offset + ico.readUInt32LE(entry + ICO_ENTRY_SIZE_OFFSET)),
    };
  });
}

function decodedScanlines(png) {
  const parts = [];
  let offset = PNG_SIGNATURE.length;
  while (offset < png.length) {
    const length = png.readUInt32BE(offset);
    if (png.toString('ascii', offset + UINT32_BYTES, offset + CHUNK_DATA_OFFSET) === 'IDAT') {
      parts.push(png.subarray(offset + CHUNK_DATA_OFFSET, offset + CHUNK_DATA_OFFSET + length));
    }
    offset += length + CHUNK_OVERHEAD_BYTES;
  }
  return inflateSync(Buffer.concat(parts));
}

function earSvg(colour, { earScale, earStroke }) {
  const transform = `translate(${CENTRE} ${CENTRE}) scale(${earScale}) translate(-${CENTRE} -${CENTRE})`;
  return [
    `  <g fill="none" stroke="${colour}" stroke-width="${(earStroke / earScale).toFixed(3)}" stroke-linecap="round" stroke-linejoin="round" transform="${transform}">`,
    ...EAR_PATHS.map((path) => `    <path d="${path}"/>`),
    '  </g>',
  ];
}

function faviconSvgText() {
  return [
    `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${VIEW_BOX} ${VIEW_BOX}">`,
    `  <circle cx="${CENTRE}" cy="${CENTRE}" r="${DISC_RADIUS}" fill="${BADGE_HEX}"/>`,
    ...earSvg(MARK_HEX, BADGE_SMALL),
    '</svg>',
    '',
  ].join('\n');
}

function vectorLogoText() {
  return [
    `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${VIEW_BOX} ${VIEW_BOX}" width="${VECTOR_SIZE}" height="${VECTOR_SIZE}">`,
    `  <circle cx="${CENTRE}" cy="${CENTRE}" r="${VECTOR_RING_RADIUS}" fill="none" stroke="currentColor" stroke-width="${VECTOR_RING_WIDTH}"/>`,
    ...earSvg('currentColor', VECTOR_EAR),
    '</svg>',
    '',
  ].join('\n');
}

function badgePng(size, opaqueSquare = false) {
  return encodePng(size, scanlines(drawPixels(size, opaqueSquare), size));
}

function textTarget(file, text) {
  return {
    file,
    content: () => text(),
    matches: (bytes) => bytes.toString('utf8').replaceAll('\r\n', '\n') === text(),
  };
}

function pngTarget(file, size, opaqueSquare = false) {
  return {
    file,
    content: () => badgePng(size, opaqueSquare),
    matches: (bytes) => decodedScanlines(bytes).equals(decodedScanlines(badgePng(size, opaqueSquare))),
  };
}

function icoTarget(file, sizes) {
  return {
    file,
    content: () => encodeIco(sizes.map((size) => ({ size, png: badgePng(size) }))),
    matches: (bytes) => {
      const images = decodeIco(bytes);
      return (
        images.length === sizes.length &&
        images.every(
          ({ size, png }, index) => size === sizes[index] && decodedScanlines(png).equals(decodedScanlines(badgePng(size))),
        )
      );
    },
  };
}

const PUBLIC_TARGETS = [
  textTarget(join(PUBLIC_FOLDER, FILE_SVG), faviconSvgText),
  icoTarget(join(PUBLIC_FOLDER, FILE_ICO), [FAVICON_SIZE]),
  pngTarget(join(PUBLIC_FOLDER, FILE_TOUCH_ICON), TOUCH_ICON_SIZE, true),
];
const OTHER_TARGETS = [
  textTarget(VECTOR_LOGO_FILE, vectorLogoText),
  ...EXTENSION_ICON_SIZES.map((size) => pngTarget(join(EXTENSION_ICON_FOLDER, `icon-${size}.png`), size)),
  icoTarget(SETUP_ICON_FILE, SETUP_ICON_SIZES),
];

if (process.argv.includes('--check')) {
  const targets = process.argv.includes('--all') ? [...PUBLIC_TARGETS, ...OTHER_TARGETS] : PUBLIC_TARGETS;
  const problems = targets.filter((target) => !target.matches(readFileSync(target.file))).map((target) => basename(target.file));
  if (problems.length > 0) {
    console.error(`Logo images differ from the generator, run node scripts/generate-favicons.mjs: ${problems.join(', ')}`);
    process.exit(1);
  }
  console.log('logo images match the generator');
} else {
  for (const target of [...PUBLIC_TARGETS, ...OTHER_TARGETS]) writeFileSync(target.file, target.content());
  console.log('logo images written');
}
