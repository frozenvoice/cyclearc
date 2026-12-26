// The V3 film as one uncut camera move through a single space.
//
// Every product surface is a still from the capture host. Values, colours and the places a pointer
// can click come from scene.js, never from here. What moves inside a surface moves the way the app
// moves it; the free movement belongs to the camera, the light and the rings between surfaces.
(function () {
  'use strict';

  const { WIDTH, HEIGHT, LENS, clamp, mix, color, blend } = window.Engine;
  const T = window.TIMELINE, SCENE = window.SCENE, S = SCENE.surfaces, HERO = SCENE.hero;

  // ---- Motion -------------------------------------------------------------------------------

  function bezier(x1, y1, x2, y2) {
    const curve = (a, b, u) => ((1 - 3 * b + 3 * a) * u + (3 * b - 6 * a)) * u * u + 3 * a * u;
    const table = Array.from({ length: 257 }, (_, at) => {
      const x = at / 256;
      let low = 0, high = 1;
      for (let step = 0; step < 24; step++) { const middle = (low + high) / 2; if (curve(x1, x2, middle) < x) low = middle; else high = middle; }
      return curve(y1, y2, (low + high) / 2);
    });
    return u => { const at = clamp(u) * 256, base = Math.min(255, Math.floor(at)); return mix(table[base], table[base + 1], at - base); };
  }
  const EASE = {
    line: u => u,
    out: u => 1 - (1 - u) ** 3,                // the app's own CubicEase
    swing: u => u * u * u * (u * (u * 6 - 15) + 10),
    glide: bezier(0.62, 0, 0.12, 1),           // leaves gently, lands gently
    settle: bezier(0.14, 1, 0.3, 1),           // answers at once, then takes its time
    fall: bezier(0.5, 0, 0.9, 0.6)
  };
  const span = (time, from, length, curve = 'glide') => EASE[curve](clamp((time - from) / length));

  /// A value that takes eased steps. Overlapping steps add up, so it never stops abruptly.
  function steps(start, ...moves) {
    return time => {
      let value = start, from = start;
      for (const [at, length, to, curve] of moves) {
        if (time <= at) break;
        value += (to - from) * span(time, at, length, curve);
        from = to;
      }
      return value;
    };
  }
  function tones(start, ...moves) {
    return time => moves.reduce((value, [at, length, to]) => time <= at ? value : blend(value, to, span(time, at, length, 'out')), start);
  }

  /// How present something is between two moments: everything comes into focus and leaves it again.
  function presence(time, from, to, { enter = 0.5, leave = 0.3, rise = 0, blur = 22 } = {}) {
    const a = span(time, from, enter, 'settle'), b = to === undefined ? 0 : span(time, to, leave, 'swing');
    return { alpha: clamp((time - from) / (enter * 0.55)) * (1 - b), soft: blur * (1 - a) + blur * 0.8 * b, rise: rise * (1 - a) - rise * 0.35 * b };
  }

  // ---- Places -------------------------------------------------------------------------------
  // The desktop: the taskbar's top edge is y = 0 and the screen's right edge is x = 0.

  const ICON = { x: -156, y: 24 };
  const POPUP = { x: -8 - S['popup-claude'].width, y: -8 - S['popup-claude'].height };
  const WIDGET = { x: -2 - S['widget-claude'].width, y: -720 };
  const PILL = { x: -2 - S['mini-claude'].width, y: WIDGET.y };          // the right edge stays when it shrinks
  const TOOLS_FULL = { x: -2 - S['tools-full'].width, y: WIDGET.y - S['tools-full'].regions.gap - S['tools-full'].height };
  const TOOLS_MINI = { x: PILL.x - S['tools-mini'].regions.gap - S['tools-mini'].width, y: PILL.y };

  // The four together, in the popup's own units; the pill is already in its place there.
  const GAP = 14, COLUMN = S['popup-claude'].width + GAP, NARROW = S['stack-claude'].width;
  const UNIT = S['mini-claude'].width / NARROW;
  const ROWS = { stack: 0, pill: S['stack-claude'].height + GAP };
  ROWS.taskbar = ROWS.pill + S['mini-claude'].height / UNIT + GAP;
  const BOARD = { x: PILL.x - COLUMN * UNIT, y: PILL.y - ROWS.pill * UNIT, width: COLUMN + NARROW, height: S['popup-claude'].height };
  BOARD.taskbar = BOARD.height - ROWS.taskbar;
  const board = (x, y) => ({ x: BOARD.x + x * UNIT, y: BOARD.y + y * UNIT });

  const within = (place, x, y, size = 1) => ({ x: place.x + x * size, y: place.y + y * size });
  const middle = box => ({ x: box[0] + box[2] / 2, y: box[1] + box[3] / 2 });
  const ringOf = (surface, id) => { const { regions } = S[surface]; return id ? (regions.modules || regions.segments)[id].ring : regions.ring; };

  // ---- Colour -------------------------------------------------------------------------------

  const C = SCENE.colors;
  const BANDS = { Normal: C.AccentBrush, Caution: C.RingCautionBrush, NearLimit: C.RingNearLimitBrush, Exhausted: C.RingExhaustedBrush };
  const INK = Object.fromEntries(Object.entries(BANDS).map(([band, hex]) => [band, color(hex)]));
  const TEXT = color(C.TextBrush), MUTED = color(C.MutedBrush), WHITE = [1, 1, 1];
  const TRACK = color(C.LineBrush), WIDE_TRACK = color(C.SwitcherTrackBrush);
  const inkOf = id => INK[SCENE.accounts[id].band];
  const session = Object.fromEntries(SCENE.session.map(moment => [moment.left, moment]));
  const three = value => String(value).padStart(3, '0');
  /// Light on a wall is paler than the ring that throws it, but a pale, dim amber is only brown.
  const glow = ink => {
    const grey = ink[0] * 0.2126 + ink[1] * 0.7152 + ink[2] * 0.0722, warm = clamp((ink[0] - ink[2]) * 2);
    return ink.map(value => mix(value, grey + 0.12, mix(0.42, 0.12, warm)) * mix(1, 0.8, warm));
  };

  // ---- What each surface shows --------------------------------------------------------------

  const switched = (time, start, clicks) => clicks.reduce((id, click) => time >= click.at ? click.id : id, start);
  /// The account every surface shows. One click anywhere changes all of them.
  function shown(time) {
    return switched(time, HERO, [...T.popup.clicks, T.mini.click, { at: T.together.click, id: HERO }]);
  }

  function pillState(time) {
    for (const { at, id, was } of [{ ...T.mini.click, was: HERO }, { at: T.together.click, id: HERO, was: T.mini.click.id }]) {
      const frame = Math.floor((time - at) * 60);
      if (frame >= 0 && frame <= 17) return `switch-${was}-${id}-${String(frame).padStart(2, '0')}`;
    }
    if (time >= T.together.drain) return 'mini-' + three(T.left(time));
    const id = shown(time);
    const over = T.mini.hovers.find(hover => time >= hover.at && time < hover.leave);
    const pointed = over ? over.id : time >= T.together.click - 0.35 && time < T.together.click + 0.36 ? HERO : null;
    return pointed ? `mini-${id}-on-${pointed}` : 'mini-' + id;
  }

  // ---- Camera -------------------------------------------------------------------------------

  const popupAt = (x, y) => within(POPUP, x, y), widgetAt = (x, y) => within(WIDGET, x, y);
  const boardMiddle = board(BOARD.width / 2, BOARD.height / 2);
  const SHOTS = [
    // Close enough to the ring that it is only a line, then back until it is a number.
    { at: 0, x: ICON.x + 4.5, y: ICON.y - 17.6, scale: 128, yaw: 0.34, pitch: -0.2, roll: -0.5, aperture: 70, sharp: 0 },
    { at: 0.02, length: 1.25, x: ICON.x, y: ICON.y + 0.3, scale: 23.5, yaw: 0, pitch: 0, roll: 0, aperture: 40, curve: 'settle' },
    { at: 1.4, length: 2.4, scale: 25, curve: 'swing' },
    // The number stays; the taskbar appears around it.
    { at: T.open.leave - 0.05, length: 1.15, x: -127, y: -29, scale: 9.3, yaw: -0.1, pitch: 0.03, aperture: 50 },
    { at: 4.2, length: 1.6, yaw: -0.04, scale: 9.6, curve: 'swing' },
    // Up with the popup.
    { at: T.popup.at + 0.02, length: 1.08, x: POPUP.x + 62, y: POPUP.y + 200, scale: 3.25, yaw: 0.11, pitch: -0.02, aperture: 40 },
    // Into the ring, and across to when it comes back.
    { at: T.popup.close, length: 1.05, ...popupAt(196, 152), scale: 6.7, yaw: 0.32, pitch: 0.07, aperture: 150, sharp: -105 },
    { at: 8.1, length: 1.1, ...popupAt(226, 156), yaw: 0.22, curve: 'swing' },
    { at: T.popup.rack - 0.15, length: 0.55, sharp: 62, curve: 'swing' },
    { at: T.popup.wide - 0.1, length: 0.9, ...popupAt(208, 132), scale: 4.7, yaw: -0.09, pitch: -0.04, aperture: 60, sharp: 0 },
    { at: 9.6, length: 1.8, yaw: 0.05, curve: 'swing' },
    // After the rings.
    { at: T.widget.lift - 0.05, length: 1.15, ...widgetAt(370, 20), scale: 2.95, yaw: 0, pitch: 0, aperture: 45 },
    { at: 12.2, length: 1.6, scale: 3.05, curve: 'swing' },
    { at: T.widget.travel - 0.1, length: 0.95, ...widgetAt(150, 47), scale: 6.1, yaw: 0.3, pitch: 0.05, aperture: 95, sharp: -70 },
    { at: T.widget.travel + 0.35, length: 1.75, ...widgetAt(598, 22), yaw: -0.2, pitch: -0.03, sharp: 0, curve: 'swing' },
    // Suddenly small.
    { at: T.mini.at, length: 0.95, x: PILL.x - 9, y: PILL.y + 14, scale: 4.6, yaw: 0, pitch: 0, aperture: 40 },
    { at: T.mini.close - 0.05, length: 1, x: PILL.x + 58.4, y: PILL.y - 8, scale: 5.3, yaw: -0.1, pitch: 0.03, aperture: 60 },
    { at: 18.9, length: 2.9, yaw: 0.1, scale: 5.4, curve: 'swing' },
    // Room for all four.
    { at: T.together.at - 0.1, length: 1.35, x: boardMiddle.x, y: boardMiddle.y - 19, scale: 3.42, yaw: 0.1, pitch: -0.05, aperture: 40 },
    { at: T.together.drain, length: T.together.zero - T.together.drain, yaw: -0.05, scale: 3.6, curve: 'swing' },
    { at: T.together.reset - 0.02, length: 0.9, scale: 3.4, yaw: 0, pitch: 0, curve: 'settle' }
  ];

  function camera(time) {
    const first = SHOTS[0], now = { ...first, zoom: Math.log(first.scale) };
    let from = first;
    for (const shot of SHOTS.slice(1)) {
      const to = { ...from, ...shot };
      if (time > shot.at) {
        const part = span(time, shot.at, shot.length, shot.curve), change = Math.log(to.scale / from.scale);
        // While zooming, one point of the frame stays put; that keeps the path straight on screen.
        const pan = Math.abs(change) > 0.02 ? (Math.exp(-change * part) - 1) / (Math.exp(-change) - 1) : part;
        now.x += (to.x - from.x) * pan;
        now.y += (to.y - from.y) * pan;
        now.zoom += change * part;
        for (const key of ['yaw', 'pitch', 'roll', 'aperture', 'sharp']) now[key] += (to[key] - from[key]) * part;
      }
      from = to;
    }
    // A hand holds it, barely.
    now.yaw += 0.006 * Math.sin(time * 0.9);
    now.pitch += 0.004 * Math.sin(time * 0.7 + 1);
    // `sharp` is how far beside the middle, in DIP, the lens is focused.
    return { x: now.x, y: now.y, scale: Math.exp(now.zoom), yaw: now.yaw, pitch: now.pitch, roll: now.roll, aperture: now.aperture, focus: [now.x + now.sharp, now.y] };
  }

  // ---- Light --------------------------------------------------------------------------------

  const BASE = [0.0040, 0.0041, 0.0045];
  const heroRing = within(POPUP, ringOf('popup-claude').x, ringOf('popup-claude').y);
  const boardRing = board(ringOf('popup-claude').x, ringOf('popup-claude').y);
  const lampX = steps(ICON.x, [T.popup.at, 0.9, heroRing.x], [T.widget.lift, 0.9, widgetAt(293, 0).x], [T.mini.at, 0.6, PILL.x + 60], [T.together.at, 1.1, boardRing.x + 60], [T.close.at, 1.4, boardMiddle.x]);
  const lampY = steps(ICON.y, [T.popup.at, 0.9, heroRing.y], [T.widget.lift, 0.9, widgetAt(0, 48).y], [T.mini.at, 0.6, PILL.y + 14], [T.together.at, 1.1, boardRing.y + 10], [T.close.at, 1.4, boardMiddle.y - 22]);
  const lampSize = steps(620, [0.1, 1.4, 980], [T.open.leave, 1, 900], [T.popup.at, 1, 1250], [T.popup.close, 1, 1500], [T.widget.lift, 1, 1300], [T.mini.at, 0.8, 900], [T.together.at, 1.2, 1500]);
  const lampTone = tones(glow(inkOf('cursor')), [0.75, 0.3, glow(inkOf('codex'))], [1.5, 0.3, glow(inkOf('claude'))],
    ...[...T.popup.clicks, T.mini.click, { at: T.together.click, id: HERO }].map(({ at, id }) => [at, 0.35, glow(inkOf(id))]));

  function lamps(time, scale) {
    const { drain, zero, reset } = T.together;
    let tone = lampTone(time), power = 0.05;
    power *= steps(0, [0, 0.5, 1, 'settle'], [T.open.leave, 0.9, 0.62], [T.popup.at, 0.9, 1], [T.popup.close, 1, 0.8], [T.widget.lift, 0.8, 0.95], [T.mini.at, 0.5, 0.7], [T.together.at, 1.2, 1.15])(time);
    if (time > drain) {
      // The room runs down with the ring: every colour the app gives it, and less and less light.
      const left = T.left(time), wide = 1.2;
      const order = [[72, 'Normal'], [30 + wide, 'Normal'], [30 - wide, 'Caution'], [15 + wide, 'Caution'], [15 - wide, 'NearLimit'], [1, 'NearLimit'], [0, 'Exhausted']];
      let at = order.findIndex(([value]) => left >= value);
      at = Math.max(1, at);
      const [high, a] = order[at - 1], [low, b] = order[at];
      tone = blend(glow(INK[b]), glow(INK[a]), clamp((left - low) / (high - low)));
      power *= mix(0.2, 1, (left / 72) ** 0.7);
      if (time > zero) power *= 1 - 0.55 * span(time, zero, 0.5, 'out') + 0.1 * Math.sin((time - zero) * 5) * (1 - span(time, zero, 1.25, 'line'));
      if (time >= reset) {
        const back = span(time, reset, 0.5, 'settle'), flash = Math.exp(-(time - reset) * 3.2);
        tone = glow(INK.Normal);
        power = 0.05 * 1.15 * (0.1 + 0.9 * back + 1.1 * flash * back);
      }
    }
    power *= 1 - 0.55 * span(time, T.close.at, 0.9);
    return [{ x: lampX(time), y: lampY(time), radius: lampSize(time) / scale, strength: power, color: tone }];
  }

  // ---- Pieces -------------------------------------------------------------------------------

  function surface(stage, name, { x, y, z = 0, size = 1, alpha = 1, soft = 0, shadow = 1, radius = 14 }) {
    const { width, height } = S[name], tall = Math.min(1, height / 90);
    stage.shadow({
      x: x + width * size / 2, y: y + (height / 2 + 9 * tall) * size, z: z - 4 * size, width: width * size * 0.98, height: height * size * 0.96,
      radius: radius * size, blur: 20 * tall * size, alpha: alpha * shadow * 0.62, soft
    });
    stage.picture(name, { x, y, z, size, alpha, soft, rect: [0, 0, width, height] });
  }

  /// A line that comes into focus letter by letter and leaves as one.
  function caption(stage, line, time, from, to, place) {
    if (time < from - 0.02 || (to !== undefined && time > to + 0.35)) return;
    const out = to === undefined ? 0 : span(time, to, 0.28, 'swing');
    stage.write(line, {
      ink: TEXT, ...place, alpha: (place.alpha ?? 1) * (1 - out), soft: 16 * out,
      letter: index => {
        const start = from + index * 0.013, part = span(time, start, 0.62, 'settle');
        return { alpha: clamp((time - start) / 0.26), soft: 20 * (1 - part), dy: 0.34 * (1 - part) };
      }
    });
  }

  /// One rolling column of a number: the old digit leaves upwards while the new one follows it.
  function column(stage, line, from, to, part, place) {
    const rows = from === to ? [[to, 0]] : [[from, -part], [to, 1 - part]], pitch = 0.92;
    for (const [digit, shift] of rows) {
      if (digit === null || Math.abs(shift) >= 1) continue;
      const { from: left, to: right } = line.letters[digit];
      stage.write(line, {
        ...place, x: place.x - line.letters[digit].start * place.size, y: place.y + shift * pitch * place.size, piece: [left, right],
        clip: [left - 0.1, -0.84 - shift * pitch, right + 0.1, 0.09 - shift * pitch]
      });
    }
  }

  // ---- The opening: one ring, three accounts ------------------------------------------------

  const RING = { r: 18, stroke: 18 * ringOf('popup-claude').stroke / ringOf('popup-claude').r };
  const openLeft = steps(0, [0, 0.7, SCENE.accounts.cursor.left, 'settle'], [0.75, 0.6, SCENE.accounts.codex.left, 'settle'], [1.5, 0.75, SCENE.accounts.claude.left, 'settle']);
  /// The ring takes the next account's colour on the beat, as the app does; only the light follows softly.
  const openTone = time => inkOf(T.open.hits.reduce((id, hit) => time >= hit.at ? hit.id : id, T.open.hits[0].id));

  function opening(stage, time, view) {
    const { hits, leave } = T.open;
    if (time > leave + 1.2) return;
    const gone = span(time, leave, 0.5, 'glide'), ink = openTone(stage.now), left = openLeft(time) / 100;
    const dialIn = span(time, 0.25, 1, 'settle');
    stage.dial({
      ...ICON, inner: RING.r + RING.stroke / 2 + 1.35, outer: RING.r + RING.stroke / 2 + 2.35, width: 0.13, longer: 0.55, left: left * (1 - gone), softness: 1.2,
      drawn: 1, lit: ink, litAlpha: 0.85, unlit: WHITE, unlitAlpha: 0.085, alpha: dialIn * (1 - span(time, leave + 0.05, 0.4)), soft: 10 * gone
    });
    stage.ring({
      ...ICON, r: RING.r, stroke: RING.stroke, from: left * gone, left: left * (1 - gone), ink, track: TRACK, trackAlpha: 1 - span(time, leave + 0.1, 0.35), round: 1,
      alpha: 1 - span(time, leave + 0.35, 0.15, 'line'), shade: 0.5 * clamp((view.scale - 28) / 50)
    });

    // "72% left on Claude": the digits roll, the words change with them.
    // On the way out they grow into the taskbar's own digits: as wide as the icon, and centred on it.
    const line = DIGITS, start = 0.12, join = span(time, leave - 0.05, T.open.join - leave), match = clamp((time - T.open.join) / 0.1);
    const size = mix(11.6, 15.55, join), base = ICON.y + mix(2.35, 5.45, join);
    const away = span(time, leave - 0.1, 0.3, 'swing');
    const values = hits.map(({ id }) => String(SCENE.accounts[id].left));
    const columns = [0, 1].map(digit => {
      let from = null, to = +values[0][digit], part = span(time, start + digit * 0.04, 0.55, 'settle');
      for (let index = 1; index < hits.length; index++) if (time >= hits[index].at) {
        from = +values[index - 1][digit]; to = +values[index][digit]; part = span(time, hits[index].at + digit * 0.035, 0.5, 'settle');
      }
      return { from, to, part, width: mix(line.letters[from ?? to].advance, line.letters[to].advance, part) };
    });
    // The sign goes first, and the number closes up to the middle.
    const across = columns[0].width + columns[1].width + PERCENT.width * (1 - span(time, leave, 0.6));
    const focus = span(time, start, 0.6, 'settle');
    const place = { size, ink: TEXT, alpha: clamp((time - start) / 0.25) * (1 - match), soft: 14 * (1 - focus) };
    let x = ICON.x - across / 2 * size;
    for (const { from, to, part, width } of columns) {
      column(stage, line, from, to, part, { ...place, x, y: base });
      x += width * size;
    }
    stage.write(PERCENT, { ...place, x, y: base, alpha: place.alpha * (1 - away) });

    const words = 2.45, below = ICON.y + 7.9;
    const widths = hits.map(({ id }) => NAMES[id].width);
    const wide = steps(widths[0], [hits[1].at, 0.4, widths[1], 'settle'], [hits[2].at, 0.4, widths[2], 'settle'])(time);
    const lead = ICON.x - (LEFT_ON.width + 0.27 + wide) / 2 * words;
    const calm = { size: words, y: below, ink: MUTED, alpha: clamp((time - start - 0.08) / 0.25) * (1 - away), soft: 14 * (1 - span(time, start + 0.08, 0.6, 'settle')) + 10 * away };
    stage.write(LEFT_ON, { ...calm, x: lead });
    hits.forEach(({ at, id }, index) => {
      const next = hits[index + 1], inn = index ? span(time, at, 0.45, 'settle') : 1, out = next ? span(time, next.at, 0.45, 'settle') : 0;
      if ((index && time < at) || out >= 1) return;
      const shift = 1.35 * (1 - inn - out);
      stage.write(NAMES[id], { ...calm, ink: TEXT, x: lead + (LEFT_ON.width + 0.27) * words, y: below + shift * words, clip: [-0.2, -0.92 - shift, 9, 0.3 - shift] });
    });
  }

  // ---- The taskbar --------------------------------------------------------------------------

  function trayNumber(stage, value, { x, y, z = 0, size = 1, alpha = 1, soft = 0 }) {
    stage.picture('tray-' + three(value), { x: x - 8 * size, y: y - 8 * size, z, size: size / 16, alpha, soft, rect: [0, 0, 256, 256] });
  }

  function clock(stage, stamp, { x, y, size = 1, ...rest }) {
    for (const [text, base] of [[stamp, -3.4], [SCENE.date, 12.6]]) stage.write(CLOCK[text], { ...rest, x, y: y + base * size, size: 12 * size, ink: WHITE, align: 1 });
  }

  function taskbar(stage, time) {
    const { leave } = T.open;
    if (time < leave || time > T.widget.at) return;
    const here = span(time, leave + 0.1, 0.75, 'swing');
    const strip = { y: 0, alpha: here, soft: 26 * (1 - here) };
    stage.picture('taskbar', { ...strip, x: TASKBAR.x, rect: [0, 0, TASKBAR.width, TASKBAR.height] });
    stage.picture('taskbar', { ...strip, x: TASKBAR.x, rect: [-1400, 0, 1400, TASKBAR.height], part: [0.001, 0, 0.0001, 1] });
    clock(stage, session[SCENE.opening].clock, { x: -14, y: 24, alpha: here, soft: 26 * (1 - here) });
    const over = presence(time, T.taskbar.arrive - 0.1, T.popup.at + 0.7, { enter: 0.18, blur: 0 });
    stage.picture('hover', { x: ICON.x - 14, y: ICON.y - 20, alpha: over.alpha, rect: [0, 0, 28, 40] });
    trayNumber(stage, SCENE.accounts[shown(stage.now)].left, { ...ICON, alpha: clamp((time - T.open.join) / 0.1) });
  }

  // ---- The popup ----------------------------------------------------------------------------

  function popup(stage, time) {
    const { at } = T.popup, { lift } = T.widget;
    if (time < at || time > lift + 0.9) return;
    const open = span(time, at, 0.55, 'settle'), gone = span(time, lift + 0.05, 0.6, 'swing');
    const place = { ...POPUP, y: POPUP.y + 46 * (1 - open) + 26 * gone, z: -60 * gone, alpha: clamp((time - at) / 0.16) * (1 - gone), soft: 16 * (1 - open) + 34 * gone };
    surface(stage, stage.now >= lift ? 'popup-ringless' : 'popup-' + shown(stage.now), { ...place, radius: 12 });
  }

  // ---- The widget ---------------------------------------------------------------------------

  function widget(stage, time) {
    const { lift, order, apart, at, click } = T.widget;
    if (stage.now < lift || time > click + 0.25) return;
    const here = span(time, at - 0.12, 0.42, 'swing'), leave = clamp((time - click) / 0.22), landed = stage.now >= at + 0.35;
    if (here > 0) surface(stage, landed ? 'widget-claude' : 'widget-ringless', { ...WIDGET, alpha: here * (1 - leave), soft: 18 * (1 - here), radius: 20 });

    // The popup's three small rings travel, and grow into the widget's. The nearest leaves first, so
    // the camera has room for the one with the longest way.
    if (!landed) order.forEach((id, index) => {
      const a = ringOf('popup-claude', id), b = ringOf('widget-claude', id), start = lift + index * apart;
      const part = span(time, start, 0.98), size = span(time, start + 0.05, 0.9);
      const from = popupAt(a.x, a.y), to = widgetAt(b.x, b.y), arc = Math.sin(Math.PI * part);
      stage.ring({
        x: mix(from.x, to.x, part), y: mix(from.y, to.y, part) - 26 * arc, z: 46 * arc, r: mix(a.r, b.r, size), stroke: mix(a.stroke, b.stroke, size), round: clamp(size * 1.6 - 0.4),
        left: SCENE.accounts[id].left / 100, ink: inkOf(id), track: blend(color(SCENE.markTracks[id]), WIDE_TRACK, size), trackAlpha: 1
      });
    });
  }

  function tools(stage, time) {
    const { tools: opens, click } = T.widget;
    if (time >= opens && time < click + 0.22) {
      const slide = span(time, opens, 0.18, 'out'), leave = clamp((time - click) / 0.22), over = stage.now > click - 0.35;
      surface(stage, over ? 'tools-full-on' : 'tools-full', { ...TOOLS_FULL, y: TOOLS_FULL.y + 10 * (1 - slide), alpha: clamp((time - opens) / 0.18) * (1 - leave), shadow: 0.8 });
    }
    // They leave with the words, so the popup has their place to itself.
    const hover = T.mini.hovers[0].at + 0.3, leave = T.mini.helpOut + 0.05;
    if (time >= hover && time < leave + 0.4) {
      const slide = span(time, hover, 0.18, 'out'), gone = span(time, leave, 0.3, 'swing');
      surface(stage, 'tools-mini', { ...TOOLS_MINI, x: TOOLS_MINI.x + 10 * (1 - slide), alpha: clamp((time - hover) / 0.18) * (1 - gone), soft: 14 * gone, shadow: 0.8 });
    }
  }

  // ---- The mini widget ----------------------------------------------------------------------

  function pill(stage, time) {
    if (time < T.mini.at) return;
    const gone = leaving(time, 0.08);
    if (gone.alpha <= 0) return;
    surface(stage, pillState(stage.now), { ...PILL, z: gone.z, alpha: clamp((time - T.mini.at) / 0.22) * gone.alpha, soft: gone.soft, shadow: 0.8 });
    for (const { id, open, leave } of T.mini.hovers) {
      if (open === null || time < open || time > leave + 0.12) continue;
      const card = S['preview-' + id], ring = S['mini-claude'].regions.segments[id].ring;
      const part = span(time, open, 0.16, 'out'), out = clamp((time - leave) / 0.1);
      surface(stage, 'preview-' + id, {
        x: PILL.x + ring.x - card.width / 2, y: PILL.y - card.regions.gap - card.height, alpha: part * (1 - out), shadow: 0.8, radius: 10
      });
    }
  }

  // ---- All four -----------------------------------------------------------------------------

  /// How the board leaves when the ring does.
  function leaving(time, delay = 0) {
    const part = span(time, T.close.at + delay, 0.6, 'swing');
    return { alpha: 1 - part, soft: 40 * part, z: -50 * part };
  }

  function together(stage, time) {
    const { at, click, drain, reset } = T.together;
    if (time < at - 0.1) return;
    const id = shown(stage.now), left = T.left(stage.now), running = stage.now >= drain;
    const enter = delay => {
      const start = at + 0.05 + delay, part = span(time, start, 1, 'settle');
      return { alpha: clamp((time - start) / 0.3), soft: 40 * (1 - part), z: 70 * (1 - part), rise: 30 * (1 - part) };
    };
    const place = (x, y, delay) => {
      const inn = enter(delay), out = leaving(time, delay * 0.4), spot = board(x, y);
      return { x: spot.x, y: spot.y + inn.rise, z: inn.z + out.z, size: UNIT, alpha: inn.alpha * out.alpha, soft: inn.soft + out.soft };
    };

    // The closing mark is this popup's own ring, so it leaves the popup without one.
    surface(stage, stage.now >= T.close.at ? 'popup-reset' : 'popup-' + (running ? three(left) : id), { ...place(0, 0, 0), radius: 12 });

    const stack = place(COLUMN, ROWS.stack, 0.14);
    if (stage.now >= reset) {
      // The widget eases its ring to a new value in 0.4 s; the popup and the pill show it at once.
      surface(stage, 'stack-reset', { ...stack, radius: 20 });
      const ring = ringOf('stack-claude', HERO);
      stage.ring({
        x: stack.x + ring.x * UNIT, y: stack.y + ring.y * UNIT, z: stack.z, size: UNIT, r: ring.r, stroke: ring.stroke, left: span(time, reset, 0.4, 'out'),
        ink: INK.Normal, alpha: stack.alpha, soft: stack.soft
      });
    } else {
      surface(stage, 'stack-' + (running ? three(left) : id), { ...stack, radius: 20 });
      if (stage.now >= click && time < click + 0.2) surface(stage, 'stack-' + T.mini.click.id, { ...stack, radius: 20, shadow: 0, alpha: stack.alpha * (1 - (time - click) / 0.2) });
    }

    const bar = place(COLUMN, ROWS.taskbar, 0.26);
    stage.shadow({ x: bar.x + NARROW / 2 * UNIT, y: bar.y + (BOARD.taskbar / 2 + 6) * UNIT, z: bar.z - 3, width: NARROW * UNIT, height: BOARD.taskbar * UNIT, radius: 10 * UNIT, blur: 11 * UNIT, alpha: bar.alpha * 0.5, soft: bar.soft });
    stage.picture('bar', { ...bar, rect: [0, 0, NARROW, BOARD.taskbar] });
    const half = BOARD.taskbar / 2, dx = NARROW - 14;
    trayNumber(stage, running ? left : SCENE.accounts[id].left, { x: bar.x + (dx + 14 + ICON.x) * UNIT, y: bar.y + half * UNIT, z: bar.z, size: UNIT, alpha: bar.alpha, soft: bar.soft });
    clock(stage, session[running ? left : SCENE.opening].clock, { x: bar.x + dx * UNIT, y: bar.y + half * UNIT, z: bar.z, size: UNIT, alpha: bar.alpha, soft: bar.soft });
  }

  /// A hundred marks on the wall behind the board, going out one by one.
  function wallDial(stage, time, view) {
    const { at, click, drain, reset } = T.together;
    if (time < at) return;
    const here = span(time, at + 0.4, 1.2, 'settle') * (1 - span(time, T.close.at, 0.5)), id = shown(stage.now);
    const left = time >= reset ? span(time, reset, 0.75, 'settle') * 100 : time >= drain ? T.left(stage.now)
      : steps(SCENE.accounts[T.mini.click.id].left, [click, 0.5, SCENE.accounts[HERO].left, 'settle'])(time);
    const band = stage.now >= reset ? 'Normal' : stage.now >= drain ? session[T.left(stage.now)].band : SCENE.accounts[id].band;
    const centre = { x: boardMiddle.x, y: boardMiddle.y };
    stage.dial({
      ...centre, z: -0.12 * view.distance, inner: 352, outer: 372, width: 1.7, longer: 9, left: left / 100, softness: 1.5, lit: INK[band], litAlpha: 0.6, unlit: WHITE, unlitAlpha: 0.05, alpha: here
    });
  }

  // ---- The mark -----------------------------------------------------------------------------

  const MARK = { size: 1.86, gap: 70 / 360 };        // the svg's 140-unit circle, open for 70 degrees at three o'clock
  function closing(stage, time) {
    const { at, mark, out } = T.close;
    if (time < at) return;
    const ring = ringOf('popup-claude'), spot = board(ring.x, ring.y), from = stage.project(spot.x, spot.y);
    stage.flat();
    const part = span(time, at, 0.95), open = span(time, at + 0.42, 0.8), fade = span(time, out, 0.4, 'swing');
    const r = 70 * MARK.size, name = NAME.width * 192, left = (WIDTH - (r * 2 + 24 * MARK.size + 70 + name)) / 2, centre = { x: left + r + 12 * MARK.size, y: 624 };
    const place = { x: mix(from.x, centre.x, part), y: mix(from.y, centre.y, part) };
    const scale = UNIT * from.scale;
    const tint = span(time, at + 0.35, 0.8, 'swing');
    // cyclearc.svg's gradient, (0, 0) to (0.65, 1) of the arc's own box, written for a point of the circle.
    stage.ring({
      ...place, r: Math.exp(mix(Math.log(ring.r * scale), Math.log(r), part)), stroke: Math.exp(mix(Math.log(ring.stroke * scale), Math.log(24 * MARK.size), part)),
      from: mix(0.25 - 0.0001, 0.25 + MARK.gap / 2, open) - 0.6 * (1 - part) * part, left: 1 - MARK.gap * open, ink: blend(INK.Normal, color('#65F0CF'), tint), middle: blend(INK.Normal, color('#38BDF8'), tint), end: blend(INK.Normal, color('#4B7BFF'), tint),
      fade: [0.2191, 0.3704, 0.5895, 1], round: 1, track: TRACK, trackAlpha: 1 - span(time, at, 0.4), alpha: 1 - fade, soft: 24 * fade
    });
    const dot = span(time, mark, 0.45, 'settle');
    stage.ring({ x: centre.x + 73 * MARK.size, y: centre.y, r: 6 * MARK.size * dot, stroke: 12 * MARK.size * dot, ink: color('#D9FFF5'), alpha: clamp((time - mark) / 0.1) * (1 - fade), soft: 24 * fade });

    const x = left + r * 2 + 24 * MARK.size + 70;
    caption(stage, NAME, time, mark - 0.12, out, { x, y: centre.y + 67, size: 192 });
    caption(stage, LINE, time, mark + 0.5, out, { x: WIDTH / 2, y: centre.y + 342, size: 100, align: 0.5 });
    caption(stage, NOTE, time, mark + 0.95, out, { x: WIDTH / 2, y: centre.y + 446, size: 44, align: 0.5, ink: MUTED });
  }

  // ---- The pointer --------------------------------------------------------------------------

  const target = {
    icon: { x: ICON.x + 2, y: ICON.y + 3 },
    segment: id => { const spot = middle(S['popup-claude'].regions.segments[id].box); return popupAt(spot.x + 8, spot.y + 5); },
    shrink: () => { const spot = middle(S['tools-full'].regions.switchButton); return within(TOOLS_FULL, spot.x + 1, spot.y + 1); },
    dot: (surfaceName, id) => { const { ring } = S[surfaceName].regions.segments[id]; return within(PILL, ring.x + 1, ring.y + 2); }
  };
  const PATH = [
    { at: 0, x: -20, y: 70 },
    { at: T.taskbar.pointer, length: T.taskbar.arrive - T.taskbar.pointer, ...target.icon },
    { at: 8.75, length: 0.65, ...target.segment('codex'), from: popupAt(120, 330) },
    { at: 9.6, length: 0.34, ...target.segment('cursor') },
    { at: 10.15, length: 0.5, ...target.segment('claude') },
    { at: 14.15, length: 0.8, ...widgetAt(640, 64), from: widgetAt(500, 170) },
    { at: 15.35, length: 0.5, ...target.shrink() },
    { at: 17.75, length: 0.72, ...target.dot('mini-claude', 'codex') },
    { at: 19.2, length: 0.36, ...target.dot('mini-claude', 'cursor') },
    { at: 20.1, length: 0.4, ...target.dot('mini-claude', 'codex') },
    { at: 22.5, length: 0.8, ...target.dot('mini-codex', 'claude') },
    { at: T.together.click + 0.13, length: 0.75, x: PILL.x + 232, y: PILL.y + 84 }
  ];
  const SEEN = [[T.taskbar.pointer, 6.3], [8.75, 11.45], [14.15, 16.55], [17.75, 23.95]];
  const CLICKS = [T.taskbar.click, ...T.popup.clicks.map(click => click.at), T.widget.click, T.mini.click.at, T.together.click];

  function pointer(stage, time) {
    const seen = SEEN.find(([from, to]) => time >= from && time <= to);
    if (!seen) return;
    let now = PATH[0], place = { x: now.x, y: now.y };
    for (const move of PATH.slice(1)) {
      if (time < move.at) break;
      const from = move.from || now, part = span(time, move.at, move.length, 'glide'), bow = Math.sin(Math.PI * part) * 0.07;
      const dx = move.x - from.x, dy = move.y - from.y;
      place = { x: from.x + dx * part - dy * bow, y: from.y + dy * part + dx * bow };
      now = move;
    }
    const press = CLICKS.reduce((most, at) => Math.max(most, time < at - 0.09 || time > at + 0.22 ? 0 : time < at ? span(time, at - 0.09, 0.09, 'out') : 1 - span(time, at, 0.22, 'out')), 0);
    const alpha = clamp((time - seen[0]) / 0.2) * clamp((seen[1] - time) / 0.25);
    // Drawn at Windows' own size in the scene, a little smaller in the closest shots.
    const size = Math.min(1, 7.4 / stage.camera.scale) * (1 - 0.13 * press);
    stage.picture('pointer', { ...place, z: 3, size, alpha, rect: [-3, -3, POINTER.width, POINTER.height] });
  }

  // ---- Lettering ----------------------------------------------------------------------------

  let DIGITS, PERCENT, LEFT_ON, NAMES, CLOCK, NAME, LINE, NOTE, WORDS;
  const TASKBAR = { x: -400, width: 460, height: 64 };
  const POINTER = { width: 24, height: 30 };

  function captions(stage, time) {
    const { taskbar, popup, widget, mini, together } = T, edge = 160, size = 112;
    stage.flat();
    caption(stage, WORDS.taskbar, time, taskbar.in, taskbar.out, { x: edge, y: 600, size });
    popup.copy.forEach((_, row) => caption(stage, WORDS.popup[row], time, popup.in + row * 0.12, popup.out, { x: edge, y: 700 + row * 128, size }));
    caption(stage, WORDS.widget, time, widget.in, widget.out, { x: 190, y: 496, size });
    caption(stage, WORDS.mini, time, mini.in, mini.out, { x: 355, y: 758, size });
    mini.help.forEach((_, part) => caption(stage, WORDS.help[part], time, mini.helpIn + part * 1.75, mini.helpOut, { x: 186 + part * (WORDS.help[0].width + 0.3) * 88, y: 1176, size: 88 }));
    const row = { x: 352, y: 218, size: 100 };
    caption(stage, WORDS.step, time, together.in, together.out, row);
    caption(stage, WORDS.down, time, together.downIn, together.downOut, row);
    caption(stage, WORDS.back, time, together.backIn, together.backOut, row);
  }

  // ---- Our own drawings ---------------------------------------------------------------------

  function drawings(stage) {
    const rounded = (pen, x, y, width, height, radius) => { pen.beginPath(); pen.roundRect(x, y, width, height, radius); };
    const icons = (pen, right) => {
      // A generic network, volume and overflow mark; none of them is anyone's asset.
      pen.strokeStyle = pen.fillStyle = '#ffffff';
      pen.lineCap = pen.lineJoin = 'round';
      pen.lineWidth = 1.15;
      const wave = (x, y, radius, from, to) => { pen.beginPath(); pen.arc(x, y, radius, from, to); pen.stroke(); };
      const net = right - 124, y = 24;
      for (const radius of [4.2, 7.4, 10.6]) wave(net, y + 6, radius, -Math.PI * 0.75, -Math.PI * 0.25);
      pen.beginPath(); pen.arc(net, y + 5.4, 1.3, 0, 7); pen.fill();
      const sound = right - 97;
      pen.beginPath(); pen.moveTo(sound - 7, y - 2.2); pen.lineTo(sound - 4.2, y - 2.2); pen.lineTo(sound - 0.8, y - 5.4); pen.lineTo(sound - 0.8, y + 5.4); pen.lineTo(sound - 4.2, y + 2.2); pen.lineTo(sound - 7, y + 2.2); pen.closePath(); pen.stroke();
      for (const radius of [3.4, 6.2]) wave(sound - 0.4, y, radius, -Math.PI * 0.27, Math.PI * 0.27);
      const more = right - 188;
      pen.lineWidth = 1.3;
      pen.beginPath(); pen.moveTo(more - 4.2, y + 2); pen.lineTo(more, y - 2.2); pen.lineTo(more + 4.2, y + 2); pen.stroke();
    };
    stage.drawing('taskbar', TASKBAR.width, TASKBAR.height, 14, pen => {
      pen.fillStyle = '#1b1b1d'; pen.fillRect(0, 0, TASKBAR.width, TASKBAR.height);
      pen.fillStyle = 'rgba(255,255,255,0.09)'; pen.fillRect(0, 0, TASKBAR.width, 0.8);
      icons(pen, -TASKBAR.x);
    });
    stage.drawing('bar', NARROW, BOARD.taskbar, 8, pen => {
      rounded(pen, 0, 0, NARROW, BOARD.taskbar, 10); pen.fillStyle = '#1b1b1d'; pen.fill();
      rounded(pen, 0.5, 0.5, NARROW - 1, BOARD.taskbar - 1, 9.5); pen.strokeStyle = C.LineBrush; pen.lineWidth = 1; pen.stroke();
      pen.translate(0, BOARD.taskbar / 2 - 24);
      icons(pen, NARROW);
    });
    stage.drawing('hover', 28, 40, 14, pen => { rounded(pen, 0, 0, 28, 40, 5); pen.fillStyle = 'rgba(255,255,255,0.022)'; pen.fill(); });
    stage.drawing('pointer', POINTER.width, POINTER.height, 24, pen => {
      pen.translate(3, 3);
      const arrow = () => { pen.beginPath(); for (const [x, y] of [[0, 0], [0, 17], [3.95, 13.3], [6.6, 19.3], [9.35, 18.1], [6.75, 12.2], [12.2, 12.2]]) pen.lineTo(x, y); pen.closePath(); };
      pen.lineJoin = 'round';
      pen.save(); pen.shadowColor = 'rgba(0,0,0,0.55)'; pen.shadowBlur = 2.2 * 24; pen.shadowOffsetY = 1.1 * 24; arrow(); pen.fillStyle = '#000'; pen.fill(); pen.restore();
      arrow(); pen.strokeStyle = '#101010'; pen.lineWidth = 2; pen.stroke(); pen.fillStyle = '#fff'; pen.fill();
    });
  }

  function lettering(stage) {
    const ui = { family: '"Segoe UI"', weight: 600 }, tight = { tracking: -0.022 };
    DIGITS = stage.line('0123456789', { ...ui, density: 420, kerning: 'none' });
    PERCENT = stage.line('%', { ...ui, density: 420 });
    LEFT_ON = stage.line('left on', { ...ui, weight: 400 });
    NAMES = Object.fromEntries(SCENE.ids.map(id => [id, stage.line(SCENE.accounts[id].name, ui)]));
    CLOCK = Object.fromEntries([SCENE.date, ...SCENE.session.map(({ clock }) => clock)].map(text => [text, stage.line(text, { family: '"Segoe UI Variable Text", "Segoe UI"', weight: 400, density: 120 })]));
    const say = text => stage.line(text, tight);
    WORDS = {
      taskbar: say(T.taskbar.copy), popup: T.popup.copy.map(say), widget: say(T.widget.copy), mini: say(T.mini.copy), help: T.mini.help.map(say),
      step: say(T.together.copy), down: say(T.together.down), back: say(T.together.back)
    };
    NAME = stage.line(T.close.name, { tracking: -0.03, density: 300 });
    LINE = say(T.close.line);
    NOTE = stage.line(T.close.note, { weight: 400, tracking: 0 });
  }

  // ---- The film -----------------------------------------------------------------------------

  /// Every captured picture the film uses.
  function pictures() {
    const names = new Set(['stack-reset', 'popup-reset', 'popup-ringless', 'widget-ringless', 'mini-100', 'tools-mini', 'tools-full', 'tools-full-on', 'widget-claude']);
    for (const id of SCENE.ids) for (const kind of ['popup-', 'stack-', 'mini-', 'preview-']) names.add(kind + id);
    for (const { left } of SCENE.session) for (const kind of ['popup-', 'stack-', 'mini-', 'tray-']) names.add(kind + three(left));
    for (const id of SCENE.ids) names.add('tray-' + three(SCENE.accounts[id].left));
    for (const name of Object.keys(S)) if (/^mini-\w+-on-/.test(name)) names.add(name);
    for (const [from, to] of [[HERO, T.mini.click.id], [T.mini.click.id, HERO]]) for (let frame = 0; frame <= 17; frame++) names.add(`switch-${from}-${to}-${String(frame).padStart(2, '0')}`);
    return [...names];
  }

  async function prepare(stage, folder) {
    await document.fonts.ready;
    drawings(stage);
    lettering(stage);
    const list = pictures();
    for (let at = 0; at < list.length; at += 8) await Promise.all(list.slice(at, at + 8).map(name => stage.load(name, `${folder}/${name}.png`)));
    return list.length;
  }

  function draw(stage, time) {
    const view = camera(time);
    view.distance = LENS / view.scale;
    stage.world(view);
    // The wall is always the same way behind what is being looked at, so it drifts as the camera does.
    const far = view.distance * 2.2;
    stage.wall({ z: -0.3 * view.distance, x: view.x, y: view.y, rect: [-far, -far, far * 2, far * 2], base: BASE, lamps: lamps(time, view.scale).map(lamp => ({ ...lamp, x: lamp.x - view.x, y: lamp.y - view.y })) });
    wallDial(stage, time, view);
    popup(stage, time);        // comes up from behind the taskbar
    taskbar(stage, time);
    opening(stage, time, view);
    widget(stage, time);
    tools(stage, time);
    together(stage, time);
    pill(stage, time);
    pointer(stage, time);
    captions(stage, time);
    stage.world(view);
    closing(stage, time);
  }

  // ---- The site's pictures ------------------------------------------------------------------

  /// The same corner of the same desktop, straight on: the taskbar with its number, and above it the
  /// widget, the mini widget, or the mini widget with the pointer on another account. Sizes in DIP.
  const MARGIN = 14, wideWidget = S['widget-claude'], tallWidget = S['stack-claude'], small = S['mini-claude'];
  const GROUP = small.width + S['tools-mini'].regions.gap + S['tools-mini'].width;
  const PICTURES = {
    'widget': { width: wideWidget.width + MARGIN * 2, height: 48 + MARGIN + wideWidget.height + 40 },
    'widget-tall': { width: tallWidget.width + MARGIN * 2, height: 48 + MARGIN + tallWidget.height + 34 },
    'mini-widget': { width: GROUP + MARGIN * 2, height: (GROUP + MARGIN * 2) * 9 / 16 },
    'mini-widget-preview': { width: GROUP + MARGIN * 2, height: (GROUP + MARGIN * 2) * 9 / 16 }
  };

  function picture(stage, name) {
    const { width, height } = PICTURES[name], scale = Math.min(WIDTH / width, HEIGHT / height);
    const view = { x: -width / 2, y: 48 - height / 2, scale }, bottom = -MARGIN;
    stage.world(view);
    const light = { widget: [-width / 2, bottom - 60], 'widget-tall': [-width / 2, bottom - 170] }[name] || [-MARGIN - small.width / 2 - 20, bottom - 40];
    stage.wall({ x: view.x, y: view.y, rect: [-width, -height, width * 2, height * 2], base: BASE, lamps: [{ x: light[0] - view.x, y: light[1] - view.y, radius: 1050 / scale, strength: 0.05, color: glow(inkOf(HERO)) }] });

    stage.picture('taskbar', { x: TASKBAR.x, y: 0, rect: [0, 0, TASKBAR.width, TASKBAR.height] });
    stage.picture('taskbar', { x: TASKBAR.x, y: 0, rect: [-1400, 0, 1400, TASKBAR.height], part: [0.001, 0, 0.0001, 1] });
    clock(stage, session[SCENE.opening].clock, { x: -14, y: 24 });
    trayNumber(stage, SCENE.accounts[HERO].left, ICON);

    if (name === 'widget') surface(stage, 'widget-claude', { x: -MARGIN - wideWidget.width, y: bottom - wideWidget.height, radius: 20 });
    else if (name === 'widget-tall') surface(stage, 'stack-claude', { x: -MARGIN - tallWidget.width, y: bottom - tallWidget.height, radius: 20 });
    else {
      const place = { x: -MARGIN - small.width, y: bottom - small.height }, over = name === 'mini-widget-preview' ? 'codex' : null;
      if (over) surface(stage, 'tools-mini', { x: place.x - S['tools-mini'].regions.gap - S['tools-mini'].width, y: place.y, shadow: 0.8 });
      surface(stage, over ? `mini-${HERO}-on-${over}` : 'mini-' + HERO, { ...place, shadow: 0.8 });
      if (over) {
        const card = S['preview-' + over], { ring } = small.regions.segments[over];
        surface(stage, 'preview-' + over, { x: place.x + ring.x - card.width / 2, y: place.y - card.regions.gap - card.height, shadow: 0.8, radius: 10 });
        stage.picture('pointer', { x: place.x + ring.x + 1, y: place.y + ring.y + 2, rect: [-3, -3, POINTER.width, POINTER.height] });
      }
    }
    return { width: Math.round(width * scale), height: Math.round(height * scale) };
  }

  window.FILM = { prepare, draw, camera, picture, pictures: Object.keys(PICTURES), duration: T.duration };
})();
