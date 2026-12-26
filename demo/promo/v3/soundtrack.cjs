// The V3 soundtrack: music and interface sounds, synthesized here from timeline.js. No samples, no
// libraries, no third-party audio.
//
//   node v3/soundtrack.cjs            writes .capture/v3-out/soundtrack.wav, mastered to -14 LUFS
//
// D major, 120 BPM. The music does what the picture does: the opening hits are pitched by how much
// each account has left, everything becomes small with the mini widget, the run-down falls through
// the scale and loses its top, nothing left is silence, and the reset is the first full chord.
'use strict';
const fs = require('fs');
const path = require('path');
const { spawnSync } = require('child_process');
const film = require('./timeline.js');

const RATE = 48000, TAU = Math.PI * 2, BEAT = 60 / film.bpm, SIXTEENTH = BEAT / 4;
const LENGTH = Math.ceil((film.duration + 0.25) * RATE);
const hz = note => 440 * 2 ** ((note - 69) / 12);
const clamp = (value, low = 0, high = 1) => Math.min(high, Math.max(low, value));
const mix = (a, b, part) => a + (b - a) * part;
const smooth = u => { u = clamp(u); return u * u * (3 - 2 * u); };

let state = 20260;
const noise = () => { state = (state * 48271) % 2147483647; return state / 1073741823.5 - 1; };

const bus = () => [new Float64Array(LENGTH), new Float64Array(LENGTH)];
const music = bus(), drums = bus(), effects = bus(), room = bus(), effectsRoom = bus(), echo = bus();
const duck = new Float64Array(LENGTH).fill(1);

/// State-variable filter that can be swept without clicking.
function filter() {
  let a = 0, b = 0;
  return (x, cutoff, q = 0.707, kind = 'low') => {
    const g = Math.tan(Math.PI * clamp(cutoff, 10, 21000) / RATE), k = 1 / q, a1 = 1 / (1 + g * (g + k)), a2 = g * a1, a3 = g * a2;
    const c = x - b, band = a1 * a + a2 * c, low = b + a2 * a + a3 * c;
    a = 2 * band - a; b = 2 * low - b;
    return kind === 'low' ? low : kind === 'band' ? band * k : x - k * band - low;
  };
}

/// A sawtooth without the aliasing a plain one has.
function saw(frequency, phase = 0) {
  return (bend = 1) => {
    const step = frequency * bend / RATE;
    phase += step;
    if (phase >= 1) phase -= 1;
    let value = 2 * phase - 1;
    if (phase < step) { const u = phase / step; value -= u + u - u * u - 1; } else if (phase > 1 - step) { const u = (phase - 1) / step; value -= u * u + u + u + 1; }
    return value;
  };
}

/// Adds a voice at `time`. `voice(x)` returns a sample, or a left and right pair, at x seconds.
function play(target, time, length, voice, { gain = 1, pan = 0, send = 0, delay = 0, space = target === effects ? effectsRoom : room } = {}) {
  const first = Math.round(time * RATE), count = Math.round(length * RATE);
  const left = gain * Math.cos((pan + 1) * Math.PI / 4), right = gain * Math.sin((pan + 1) * Math.PI / 4);
  for (let at = 0; at < count; at++) {
    const index = first + at, value = voice(at / RATE);
    if (index < 0 || index >= LENGTH) continue;
    const [l, r] = Array.isArray(value) ? [value[0] * left, value[1] * right] : [value * left, value * right];
    target[0][index] += l; target[1][index] += r;
    if (send) { space[0][index] += l * send; space[1][index] += r * send; }
    if (delay) { echo[0][index] += l * delay; echo[1][index] += r * delay; }
  }
}

// ---- Instruments ----------------------------------------------------------------------------

/// The film's voice: a short, round synth pulse.
function pulse(time, note, { gain = 1, pan = 0, bright = 1, length = 0.42, delay = 0.22, send = 0.16 } = {}) {
  const f = hz(note), a = saw(f, 0.13), b = saw(f * 1.004, 0.61), low = filter(), low2 = filter();
  play(music, time, length + 0.2, x => {
    const open = 320 + (1300 + 4200 * bright) * Math.exp(-x * 15) + 620 * bright * Math.exp(-x * 4);
    const body = 0.5 * (a() + b()) + 0.55 * Math.sin(TAU * f * x);
    return low2(low(body, open, 0.9), open * 1.7, 0.6) * Math.min(1, x / 0.003) * Math.exp(-x * 6.5) * (1 - smooth((x - length) / 0.2));
  }, { gain: 0.46 * gain, pan, send, delay });
}

/// A struck glass tone for values and answers.
function glass(time, note, { gain = 1, pan = 0, length = 1.8, target = effects, send = 0.4, delay = 0.12, hard = 1 } = {}) {
  const f = hz(note);
  play(target, time, length, x => {
    const strike = 1.5 * hard * Math.exp(-x * 13) + 0.1;
    const tone = Math.sin(TAU * f * x + strike * Math.sin(TAU * f * 3.004 * x)) + 0.32 * Math.sin(TAU * f * 2.001 * x) * Math.exp(-x * 5);
    return tone * Math.min(1, x / 0.0025) * Math.exp(-x * 3.4) * (1 - smooth((x - length + 0.25) / 0.25));
  }, { gain: 0.2 * gain, pan, send, delay });
}

function pad(from, to, notes, { gain = 1, bright = 900, rise = 0.5, fall = 0.6 } = {}) {
  notes.forEach((note, index) => {
    const f = hz(note), voices = [-0.075, -0.02, 0.03, 0.08].map((cents, at) => saw(f * 2 ** (cents / 12), (index * 0.29 + at * 0.37) % 1));
    const left = filter(), right = filter(), length = to - from + fall;
    play(music, from, length, x => {
      const level = smooth(x / rise) * (1 - smooth((x - (to - from)) / fall)), open = bright * (0.75 + 0.25 * Math.sin(x * 0.9 + index)) * (0.55 + 0.45 * smooth(x / (rise * 2)));
      const [a, b, c, d] = voices.map(voice => voice());
      return [left(a + c * 0.7, open, 0.6) * level, right(d + b * 0.7, open, 0.6) * level];
    }, { gain: 0.076 * gain, send: 0.35 });
  });
}

function bass(time, note, length, { gain = 1, bright = 1 } = {}) {
  const f = hz(note), tooth = saw(f), low = filter();
  play(music, time, length + 0.08, x => {
    const level = Math.min(1, x / 0.006) * (1 - smooth((x - length) / 0.08)) * (0.72 + 0.28 * Math.exp(-x * 6));
    // The upper part is what a laptop plays of this note.
    return (0.8 * Math.sin(TAU * f * x) + 0.85 * low(tooth(), 260 + 900 * bright * Math.exp(-x * 7), 0.9)) * level;
  }, { gain: 0.19 * gain });
}

function kick(time, gain = 1) {
  const click = filter();
  play(drums, time, 0.4, x => {
    const phase = 47 * x + 105 / 34 * (1 - Math.exp(-x * 34));
    const body = Math.sin(TAU * phase);
    return (body + 0.22 * body * body * body) * Math.exp(-x * 9.5) * (1 - smooth((x - 0.3) / 0.1)) + click(noise(), 2900, 0.8, 'band') * 0.45 * Math.exp(-x * 230);
  }, { gain: 0.52 * gain });
  const first = Math.round(time * RATE);
  for (let at = 0; at < 0.32 * RATE; at++) if (first + at < LENGTH) {
    const x = at / RATE;
    duck[first + at] = Math.min(duck[first + at], 1 - 0.5 * gain * Math.min(1, x / 0.004) * Math.exp(-x * 11));
  }
}

function hat(time, gain = 1, pan = 0.2, open = false) {
  const high = filter(), band = filter();
  play(drums, time, open ? 0.22 : 0.07, x => band(high(noise(), 7200, 0.7, 'high'), 10500, 0.8) * Math.min(1, x / 0.0008) * Math.exp(-x * (open ? 20 : 85)), { gain: 0.34 * gain, pan });
}

function rim(time, gain = 1, pan = -0.15, note = 84) {
  const f = hz(note), band = filter();
  play(drums, time, 0.12, x => (Math.sin(TAU * f * x) * Math.exp(-x * 90) + band(noise(), 3400, 2.4, 'band') * 0.6 * Math.exp(-x * 130)) * Math.min(1, x / 0.0006), { gain: 0.26 * gain, pan, send: 0.25 });
}

// ---- Interface and movement -----------------------------------------------------------------

/// A mouse button, down and up.
function click(time, gain = 1) {
  for (const [at, level, pitch] of [[0, 1, 1650], [0.075, 0.5, 2150]]) {
    const band = filter(), body = filter();
    play(effects, time + at, 0.05, x => (band(noise(), pitch * 1.7, 1.1, 'band') * Math.exp(-x * 330) + body(noise(), 520, 1.4, 'band') * 0.55 * Math.exp(-x * 170) + Math.sin(TAU * pitch * x) * 0.16 * Math.exp(-x * 420)) * Math.min(1, x / 0.0004),
      { gain: 0.95 * level * gain, send: 0.05 });
  }
}

function tick(time, gain = 1, pitch = 3200, pan = 0) {
  const band = filter();
  play(effects, time, 0.02, x => (band(noise(), pitch, 2.6, 'band') * 0.8 + Math.sin(TAU * pitch * 0.62 * x) * 0.35) * Math.exp(-x * 420) * Math.min(1, x / 0.0003), { gain: 0.32 * gain, pan, send: 0.04 });
}

/// Something small appearing: two quick steps up.
function pop(time, note, gain = 1, pan = 0) {
  glass(time, note, { gain: 0.42 * gain, pan, length: 0.5, hard: 0.5, delay: 0.05 });
  glass(time + 0.055, note + 7, { gain: 0.3 * gain, pan, length: 0.5, hard: 0.5, delay: 0.05 });
}

/// Air moved by the camera: louder and brighter where it is fastest.
function air(time, length, { gain = 1, low = 240, high = 2600, peak = 0.32, from = -0.35, to = 0.35 } = {}) {
  const left = filter(), right = filter(), left2 = filter(), right2 = filter();
  play(effects, time, length, x => {
    const u = x / length, level = u < peak ? smooth(u / peak) : (1 - smooth((u - peak) / (1 - peak))) ** 1.3, open = low * (high / low) ** level, side = mix(from, to, u);
    return [left2(left(noise(), open, 0.8, 'band'), open * 2.2, 0.6) * level * (1 - side), right2(right(noise(), open * 1.07, 0.8, 'band'), open * 2.2, 0.6) * level * (1 + side)];
  }, { gain: 0.32 * gain, send: 0.22 });
}

/// A deep, round arrival.
function land(time, note = 26, gain = 1, length = 1.6) {
  const f = hz(note), low = filter();
  play(effects, time, length, x => Math.sin(TAU * (f * x + f * 0.9 / 16 * (1 - Math.exp(-x * 16)))) * Math.min(1, x / 0.004) * Math.exp(-x * 2.6) * (1 - smooth((x - length + 0.3) / 0.3)) + low(noise(), 320, 0.7) * 0.5 * Math.exp(-x * 14), { gain: 0.34 * gain, send: 0.08 });
}

/// A breath in that ends exactly at `time`.
function inhale(time, length, { gain = 1, high = 5200 } = {}) {
  const left = filter(), right = filter();
  play(effects, time - length, length, x => {
    const u = x / length, level = u ** 3 * (1 - smooth((u - 0.985) / 0.015)), open = 300 * (high / 300) ** u;
    return [left(noise(), open, 0.9, 'band') * level, right(noise(), open * 1.1, 0.9, 'band') * level];
  }, { gain: 0.42 * gain, send: 0.2 });
}

// ---- The piece ------------------------------------------------------------------------------

const SCALE = [0, 2, 4, 7, 9];                                             // D E F# A B
const step = index => 50 + Math.floor(index / 5) * 12 + SCALE[((index % 5) + 5) % 5];
/// How much is left, as a pitch: nothing is a low D, everything the D three octaves up.
const pitchOf = left => step(Math.round(left / 100 * 15));

const CHORDS = {
  D: { root: 38, notes: [57, 61, 64, 66], run: [62, 66, 69, 73, 76, 73, 69, 66] },
  Bm: { root: 35, notes: [57, 61, 62, 66], run: [59, 66, 69, 73, 74, 73, 69, 66] },
  G: { root: 31, notes: [57, 59, 62, 66], run: [59, 62, 66, 69, 74, 69, 66, 62] },
  A: { root: 33, notes: [57, 59, 62, 64], run: [57, 64, 66, 69, 71, 69, 66, 64] },
  Gm: { root: 31, notes: [57, 58, 62, 64], run: [58, 62, 64, 67, 70, 67, 64, 62] }
};
const { open, taskbar, popup, widget, mini, together, close } = film;

function chord(name, from, to, options = {}) {
  const { root, notes } = CHORDS[name];
  pad(from, to, notes, options);
  if (options.root !== false) bass(from, root, Math.min(to - from, options.hold || 0.9), { gain: options.low ?? 1 });
}
/// The arpeggio, on the sixteenth grid between two moments. `keep(index)` thins it out.
function run(name, from, to, { gain = 1, bright = 1, keep = () => true, up = 0, rate = SIXTEENTH } = {}) {
  const { run: notes } = CHORDS[name];
  for (let index = 0, time = from; time < to - 1e-6; index++, time = from + index * rate) {
    if (!keep(index)) continue;
    const accent = index % 4 === 0 ? 1 : index % 2 === 0 ? 0.78 : 0.6;
    pulse(time, notes[index % notes.length] + up, { gain: gain * accent, bright, pan: 0.45 * Math.sin(index * 1.9) });
  }
}

// The opening: three accounts, three heights.
const values = { cursor: 12, codex: 24, claude: 72 };
open.hits.forEach(({ at, id }, index) => {
  const note = pitchOf(values[id]) + 12;
  land(at + 0.004, [26, 33, 38][index], [0.95, 0.75, 0.9][index], 1.1);
  glass(at + 0.004, note, { gain: 1.25, length: 2.2 });
  pulse(at + 0.004, note - 12, { gain: 1.3, bright: 0.9, length: 0.7 });
  // The digits rolling into place.
  for (let turn = 0; turn < 6; turn++) tick(at + 0.02 + turn * turn * 0.006 + turn * 0.02, 0.42 - turn * 0.05, 2600 + turn * 160, turn % 2 ? 0.2 : -0.2);
});
air(0, 0.9, { gain: 0.8, peak: 0.12, high: 3200 });
chord('D', open.settle, open.leave + 0.35, { gain: 0.95, rise: 0.8, bright: 760, hold: 1.1 });
for (const [index, note] of [78, 73, 69, 66].entries()) pulse(open.settle + index * SIXTEENTH * 2, note, { gain: 0.5 - index * 0.07, bright: 0.5, pan: index % 2 ? 0.3 : -0.3 });

// Down into the taskbar.
inhale(open.join, 0.5, { gain: 0.45, high: 3000 });
air(open.leave, 1.1, { gain: 0.95, peak: 0.36 });
glass(open.join, 78, { gain: 0.55, length: 1 });
land(taskbar.at, 38, 0.5, 0.9);
chord('D', taskbar.at, 6, { gain: 0.8, bright: 700 });
run('D', taskbar.at, 6, { gain: 0.72, bright: 0.45, keep: index => [0, 3, 6, 8, 11, 14].includes(index % 16) });
for (let beat = 0; beat < 4; beat++) hat(taskbar.at + beat * BEAT + BEAT / 2, 0.5);

// The popup, and what is in it.
click(taskbar.click, 1);
air(popup.at + 0.02, 1.15, { gain: 0.9, peak: 0.3, from: 0.3, to: -0.3 });
pop(popup.at + 0.06, 74, 1);
chord('Bm', 6, 8, { gain: 0.85, bright: 850 });
run('Bm', 6, 8, { gain: 0.78, bright: 0.6, keep: index => [0, 2, 3, 6, 8, 10, 11, 14].includes(index % 16) });
air(popup.close, 1, { gain: 0.7, peak: 0.45 });
chord('G', 8, 10, { gain: 0.9, bright: 950 });
run('G', 8, 10, { gain: 0.8, bright: 0.7, keep: index => index % 16 !== 5 && index % 16 !== 13 });
for (let beat = 4; beat < 12; beat++) { hat(taskbar.at + beat * BEAT + BEAT / 2, 0.62); if (beat % 2 === 0) kick(taskbar.at + beat * BEAT, 0.5); }
air(popup.wide - 0.1, 0.9, { gain: 0.6, peak: 0.4 });
popup.clicks.forEach(({ at, id }) => {
  click(at, 0.95);
  glass(at + 0.012, pitchOf(values[id]) + 12, { gain: 0.95, length: 1.2, pan: { codex: -0.35, claude: 0, cursor: 0.35 }[id] });
});
chord('A', 10, 12, { gain: 0.95, bright: 1100 });
run('A', 10, 12, { gain: 0.85, bright: 0.8 });
for (let beat = 12; beat < 16; beat++) { kick(taskbar.at + beat * BEAT, 0.5); hat(taskbar.at + beat * BEAT + BEAT / 2, 0.7); }

// Three rings leave together and land one after another.
inhale(widget.at, 0.75, { gain: 0.8 });
air(widget.lift, 1.05, { gain: 1, peak: 0.42 });
widget.order.forEach((id, index) => {
  const pan = { codex: -0.4, claude: 0, cursor: 0.4 }[id];
  glass(widget.lift + index * widget.apart, pitchOf(values[id]) + 24, { gain: 0.45, pan, length: 0.7, hard: 0.6 });
  glass(widget.at + index * widget.apart, pitchOf(values[id]) + 12, { gain: 0.9, pan, length: 1.6 });
});
land(widget.at, 31, 0.85, 1.2);
for (let beat = 0; beat < 8; beat++) {
  const time = widget.at + beat * BEAT;
  kick(time, 0.86);
  hat(time + BEAT / 2, 1, 0.2, beat % 4 === 3);
  hat(time + SIXTEENTH, 0.35, -0.3); hat(time + SIXTEENTH * 3, 0.45, -0.3);
  if (beat % 2 === 1) rim(time, 0.8);
}
chord('G', 12, 14, { gain: 1.05, bright: 1500, hold: 0.42 });
chord('A', 14, 16, { gain: 1.05, bright: 1800, hold: 0.42 });
for (const [root, from] of [[31, 12], [33, 14]]) for (const at of [0.75, 1, 1.75]) bass(from + at, root + (at === 1.75 ? 12 : 0), 0.2, { gain: 0.9 });
run('G', 12, 14, { gain: 0.95, bright: 1 });
run('A', 14, 16, { gain: 0.95, bright: 1.1 });
air(widget.travel - 0.1, 2.3, { gain: 0.55, peak: 0.45, from: -0.5, to: 0.5 });
tick(widget.tools, 0.6, 3600, 0.3);
pop(widget.tools + 0.02, 78, 0.55, 0.3);

// One click, and everything is small.
click(widget.click, 1);
air(mini.at, 0.9, { gain: 0.8, peak: 0.2, high: 4200, low: 500, from: 0.4, to: 0 });
[90, 85, 81, 78].forEach((note, index) => glass(mini.at + 0.01 + index * 0.05, note, { gain: 0.5 - index * 0.06, length: 0.6, hard: 0.5, pan: 0.3 - index * 0.15 }));
chord('Bm', 16, 18, { gain: 0.9, bright: 1200, low: 0.8 });
chord('G', 18, 20, { gain: 0.9, bright: 1200, low: 0.8 });
chord('A', 20, 22, { gain: 0.95, bright: 1400, low: 0.8 });
run('Bm', 16.25, 18, { gain: 0.8, bright: 0.9, keep: index => [0, 3, 6, 8, 11].includes(index % 16) });
run('G', 18, 20, { gain: 0.85, bright: 0.9, keep: index => index % 16 !== 7 && index % 4 !== 1 });
run('A', 20, 22, { gain: 0.95, bright: 1.1 });
for (let beat = 0; beat < 12; beat++) {
  const time = mini.at + beat * BEAT;
  if (beat >= 2) hat(time + BEAT / 2, 0.8);
  if (beat >= 4) { rim(time, beat % 2 ? 0.75 : 0.35); hat(time + SIXTEENTH * 3, 0.4, -0.3); }
  if (beat >= 8) kick(time, 0.7);
}
air(mini.close, 1, { gain: 0.5, peak: 0.4 });
mini.hovers.forEach(({ id, at, open: opens }) => {
  tick(at, 0.5, 3000, id === 'codex' ? -0.25 : 0.3);
  if (opens) pop(opens, pitchOf(values[id]) + 24, 0.75, id === 'codex' ? -0.25 : 0.3);
});
click(mini.click.at, 1);
glass(mini.click.at + 0.012, pitchOf(values[mini.click.id]) + 12, { gain: 0.95, length: 1.2, pan: -0.2 });

// All four, then one click on the smallest changes every one of them.
inhale(together.at + 0.35, 0.85, { gain: 0.75 });
air(together.at - 0.1, 1.35, { gain: 1, peak: 0.36 });
[0, 0.14, 0.22, 0.26].forEach((delay, index) => glass(together.at + 0.12 + delay, [62, 69, 74, 78][index], { gain: 0.55, pan: [-0.4, 0.4, 0.3, 0.5][index], length: 1.2, hard: 0.7 }));
chord('D', 22, 24, { gain: 1.1, bright: 1700, hold: 0.42 });
run('D', 22, 24, { gain: 0.95, bright: 1.1 });
for (let beat = 0; beat < 4; beat++) { const time = together.at + beat * BEAT; kick(time, 0.86); hat(time + BEAT / 2, 0.95); hat(time + SIXTEENTH * 3, 0.42, -0.3); if (beat % 2) rim(time, 0.8); }
for (const at of [0.75, 1, 1.75]) bass(22 + at, 38 + (at === 1.75 ? -5 : 0), 0.2, { gain: 0.9 });
click(together.click, 1);
[62, 66, 69, 74, 78].forEach((note, index) => glass(together.click + 0.012, note + 12, { gain: 0.42, pan: index * 0.35 - 0.7, length: 1.6 }));

// The five hours run out.
const { drain, zero, reset } = together;
chord('Bm', drain, 26, { gain: 1, bright: 1500, hold: 0.42 });
chord('Gm', 26, zero, { gain: 1.1, bright: 1300, rise: 0.25, fall: 0.03, hold: 1.7 });
for (let beat = 0; beat < 8; beat++) {
  const time = drain + beat * BEAT;
  if (time < 27.2) kick(time, beat < 4 ? 0.86 : 0.7);
  if (time < 26.6) hat(time + BEAT / 2, 0.9 - beat * 0.1);
}
for (const at of [0.75, 1, 1.75]) bass(drain + at, 35 + (at === 1.75 ? 12 : 0), 0.2, { gain: 0.85 });
let last = film.left(drain);
for (let time = drain; time <= zero + 0.02; time += 1 / film.fps) {
  const left = film.left(time);
  if (left === last) continue;
  last = left;
  // Every percent is heard; the last ones are heard one by one.
  tick(time, left <= 6 ? 1.15 : 0.34, 1500 + left * 26, 0.3 * Math.sin(left));
  if (left > 0 && left <= 5) glass(time, pitchOf(left * 3) + 12, { gain: 0.5, length: 0.35, hard: 0.6, delay: 0 });
}
for (let index = 0, time = drain; time < zero - 0.3; index++, time = drain + index * SIXTEENTH) {
  const left = film.left(time);
  pulse(time, pitchOf(left) + (index % 4 === 3 ? 12 : index % 2 ? 7 : 0) + 12, { gain: 0.95 * (index % 4 ? 0.72 : 1), bright: 0.35 + left / 80, pan: 0.4 * Math.sin(index * 1.7), delay: 0.12 });
}
land(zero, 26, 1.3, 0.5);
rim(zero, 0.8, 0, 62);

// Waiting. Then all of it at once.
tick(28.25, 0.5, 2100, -0.1); tick(28.75, 0.5, 2100, 0.1);
inhale(reset, 0.62, { gain: 1, high: 6500 });
land(reset, 26, 1.25, 1.8);
kick(reset, 1);
[62, 66, 69, 74, 78, 81, 86, 90].forEach((note, index) => glass(reset + 0.4 * (1 - (1 - index / 7) ** (1 / 2.2)), note, { gain: 0.75 - index * 0.04, pan: index % 2 ? 0.4 : -0.4, length: 2.4 }));
chord('D', reset, close.mark, { gain: 1.75, bright: 3400, rise: 0.03, hold: 1.2, low: 1.1 });
run('D', reset, close.at + 0.25, { gain: 1, bright: 1.4, up: 0 });
kick(reset + BEAT, 0.86); kick(reset + BEAT * 2, 0.86);
for (let half = 0; half < 5; half++) hat(reset + BEAT / 2 * half + BEAT / 4, 0.75, half % 2 ? -0.2 : 0.2, half === 0);
rim(reset + BEAT, 0.8);

// The ring opens into the mark, and the dot is the last note.
air(close.at, 0.95, { gain: 0.95, peak: 0.42 });
inhale(close.mark, 0.6, { gain: 0.6 });
land(close.mark, 26, 0.95, 2.4);
chord('D', close.mark, 33.1, { gain: 1.35, bright: 1500, rise: 0.12, fall: 0.8, hold: 1.8 });
[[0, 74], [0, 81], [0.25, 86], [0.75, 78], [1.25, 81]].forEach(([at, note], index) => glass(close.mark + 0.01 + at, note, { gain: [1.1, 0.8, 0.7, 0.45, 0.4][index], pan: [0, 0.25, -0.25, 0.3, -0.3][index], length: 2.6 }));

// ---- Mixing ---------------------------------------------------------------------------------

/// Sixteen notes of a dotted eighth, bouncing from side to side and getting duller.
function echoes([inL, inR]) {
  const out = bus(), size = Math.round(BEAT * 0.75 * RATE), lines = [new Float64Array(size), new Float64Array(size)], tone = [filter(), filter()], cut = [filter(), filter()];
  for (let at = 0; at < LENGTH; at++) {
    const place = at % size, l = lines[0][place], r = lines[1][place];
    out[0][at] = l; out[1][at] = r;
    lines[0][place] = cut[0](tone[0](inL[at] + r * 0.42, 3600), 260, 0.7, 'high');
    lines[1][place] = cut[1](tone[1](inR[at] + l * 0.42, 3300), 260, 0.7, 'high');
  }
  return out;
}

/// An eight-line feedback network: a mid-sized, dark room.
function reverb([inL, inR], seconds, damp) {
  const out = bus(), sizes = [1423, 1777, 2137, 2473, 2851, 3259, 3581, 3989];
  const lines = sizes.map(size => ({ data: new Float64Array(size + 64), size, at: 0, dull: 0, keep: 10 ** (-3 * size / RATE / seconds) }));
  const wait = Math.round(0.018 * RATE), pre = [new Float64Array(wait), new Float64Array(wait)], low = [filter(), filter()], cut = [filter(), filter()];
  const taps = new Float64Array(8);
  for (let index = 0; index < LENGTH; index++) {
    const place = index % wait, l = pre[0][place], r = pre[1][place];
    pre[0][place] = cut[0](low[0](inL[index], 6500), 170, 0.7, 'high'); pre[1][place] = cut[1](low[1](inR[index], 6500), 170, 0.7, 'high');
    let sum = 0;
    for (let line = 0; line < 8; line++) {
      const it = lines[line], drift = 8 + 7 * Math.sin(index / RATE * TAU * (0.21 + line * 0.07) + line), read = it.at - drift, base = Math.floor(read), part = read - base, size = it.data.length;
      const value = mix(it.data[((base % size) + size) % size], it.data[(((base + 1) % size) + size) % size], part);
      it.dull += (value - it.dull) * damp;
      taps[line] = it.dull * it.keep;
      sum += taps[line];
    }
    sum *= 0.25;
    for (let line = 0; line < 8; line++) {
      const it = lines[line];
      it.data[it.at] = (line % 2 ? r : l) * 0.5 + taps[line] - sum;
      it.at = (it.at + 1) % it.data.length;
    }
    out[0][index] = taps[0] - taps[2] + taps[4] - taps[6] + 0.4 * (taps[1] - taps[5]);
    out[1][index] = taps[1] - taps[3] + taps[5] - taps[7] + 0.4 * (taps[2] - taps[4]);
  }
  return out;
}

function master() {
  const wet = echoes(echo);
  for (let at = 0; at < LENGTH; at++) for (const side of [0, 1]) room[side][at] += wet[side][at] * 0.35;
  const hall = reverb(room, 2.3, 0.42), space = reverb(effectsRoom, 1.7, 0.5);
  const highs = [filter(), filter()], lows = [filter(), filter()], floor = [filter(), filter()], shelf = [filter(), filter()], out = bus();
  for (let at = 0; at < LENGTH; at++) {
    const time = at / RATE;
    // Small widget, small sound: no lows and no air until all four are together.
    const small = smooth((time - mini.at) / 0.12) * (1 - smooth((time - together.at + 0.15) / 0.55)), returning = smooth((time - 19.9) / 2);
    const thin = 25 * (430 / 25) ** (small * (1 - 0.55 * returning));
    // The run-down loses its top as the ring loses its arc.
    let top = mix(20000, 3000, small * (1 - returning));
    if (time > drain && time < reset) top = Math.min(top, 380 * (13000 / 380) ** ((film.left(time) / 72) ** 0.8));
    // Nothing left is nothing: the music stops within a few milliseconds.
    const alive = time < zero ? 1 : time < reset - 0.002 ? Math.exp(-(time - zero) * 160) : 1;
    const tail = time < zero ? 1 : time < reset - 0.002 ? Math.exp(-(time - zero) * 4.2) : 1;
    const level = mix(1, 1.3, small);
    for (const side of [0, 1]) {
      let bed = (music[side][at] + wet[side][at] * 0.5) * (0.35 + 0.65 * duck[at]) * duck[at] + drums[side][at];
      bed = highs[side](lows[side](bed, top, 0.7), thin, 0.7, 'high') * alive * level;
      const sum = bed + hall[side][at] * 0.62 * tail * mix(0.6, 1, duck[at]) + effects[side][at] + space[side][at] * 0.55;
      const clean = floor[side](sum, 30, 0.7, 'high');
      out[side][at] = clean + 0.55 * shelf[side](clean, 3200, 0.6, 'high');
    }
  }
  let peak = 0;
  for (const side of out) for (let at = 0; at < LENGTH; at++) peak = Math.max(peak, Math.abs(side[at]));
  // A little saturation holds the peaks, then the whole ends in silence.
  const drive = 1.6 / peak;
  for (const side of out) for (let at = 0; at < LENGTH; at++) side[at] = Math.tanh(side[at] * drive) * 0.9 * (1 - smooth((at / RATE - film.duration + 0.75) / 0.7)) * Math.min(1, at / 48);
  return out;
}

function writeWav(file, [left, right], count) {
  const data = Buffer.alloc(44 + count * 8);
  data.write('RIFF', 0); data.writeUInt32LE(36 + count * 8, 4); data.write('WAVEfmt ', 8); data.writeUInt32LE(16, 16);
  data.writeUInt16LE(3, 20); data.writeUInt16LE(2, 22); data.writeUInt32LE(RATE, 24); data.writeUInt32LE(RATE * 8, 28); data.writeUInt16LE(8, 32); data.writeUInt16LE(32, 34);
  data.write('data', 36); data.writeUInt32LE(count * 8, 40);
  for (let at = 0; at < count; at++) { data.writeFloatLE(left[at], 44 + at * 8); data.writeFloatLE(right[at], 48 + at * 8); }
  fs.writeFileSync(file, data);
}

/// Two passes of ffmpeg's loudness filter: measure, then one fixed gain, so the quiet stays quiet.
function level(from, to) {
  const goal = 'loudnorm=I=-14:TP=-1.6:LRA=12';
  const pass = (filters, out) => {
    const done = spawnSync('ffmpeg', ['-hide_banner', '-y', '-i', from, '-af', filters, ...out], { encoding: 'utf8', windowsHide: true });
    if (done.status !== 0) throw new Error(done.stderr);
    return JSON.parse(done.stderr.slice(done.stderr.lastIndexOf('{'), done.stderr.lastIndexOf('}') + 1));
  };
  const heard = pass(goal + ':print_format=json', ['-f', 'null', '-']);
  const done = pass(`${goal}:measured_I=${heard.input_i}:measured_TP=${heard.input_tp}:measured_LRA=${heard.input_lra}:measured_thresh=${heard.input_thresh}:offset=${heard.target_offset}:linear=true:print_format=json`,
    ['-ar', String(RATE), '-c:a', 'pcm_s24le', to]);
  return { before: `${heard.input_i} LUFS, ${heard.input_tp} dBTP, LRA ${heard.input_lra}`, after: `${done.output_i} LUFS, ${done.output_tp} dBTP, ${done.normalization_type}` };
}

const folder = path.join(__dirname, '..', '.capture', 'v3-out');
fs.mkdirSync(folder, { recursive: true });
const draft = path.join(folder, 'soundtrack-raw.wav'), final = path.join(folder, 'soundtrack.wav');
writeWav(draft, master(), Math.round(film.duration * RATE));
const { before, after } = level(draft, final);
console.log(`Synthesized ${before}\nMastered    ${after}\n${final}`);
