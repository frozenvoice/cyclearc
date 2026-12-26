// Every moment of the V3 film, in seconds, and every word in it. The picture (film.js), the sound
// (soundtrack.cjs), the renderer and the site's chapter list all read this one file.
//
// 120 BPM: a beat is half a second, a bar two seconds. Things happen on the grid.
(function (root) {
  'use strict';
  const film = {
    fps: 60, bpm: 120, duration: 34,

    // One ring, three accounts, then the number it leaves behind.
    open: {
      hits: [{ at: 0, id: 'cursor' }, { at: 0.75, id: 'codex' }, { at: 1.5, id: 'claude' }],
      settle: 2, leave: 3.25, join: 3.62
    },
    // The number sits in the taskbar.
    taskbar: { at: 4, copy: 'Right in your taskbar.', in: 3.9, out: 5.2, pointer: 4.55, arrive: 5.3, click: 5.5 },
    // A click opens the popup; three more look at each account.
    popup: {
      at: 5.5, copy: ['One click for', 'the full picture.'], in: 6.08, out: 7.4,
      close: 7.25, rack: 8.25, wide: 9, clicks: [{ at: 9.5, id: 'codex' }, { at: 10, id: 'cursor' }, { at: 10.75, id: 'claude' }]
    },
    // Its three small rings leave, one after another, and become the widget.
    widget: {
      lift: 11.25, order: ['cursor', 'claude', 'codex'], apart: 0.05, at: 12,
      copy: 'Every account, side by side.', in: 12.05, out: 13.42, travel: 13.5, tools: 15.25, click: 16
    },
    // The widget's own button turns it into the mini widget.
    mini: {
      at: 16, copy: 'Or just this much.', in: 16.35, out: 17.75, close: 17.75,
      help: ['Point to peek.', 'Click to switch.'], helpIn: 18.5, helpOut: 21.6,
      hovers: [{ id: 'codex', at: 18.4, open: 18.7, leave: 19.35 }, { id: 'cursor', at: 19.45, open: 19.75, leave: 20.3 }, { id: 'codex', at: 20.4, open: null, leave: 21.9 }],
      click: { at: 20.75, id: 'codex' }
    },
    // All four together: one click changes them all, then the hero's five hours run out and refill.
    together: {
      at: 22, copy: 'Always in sync.', in: 22.85, out: 24.35, click: 23.5,
      drain: 24, down: 'Down to the last percent.', downIn: 24.6, downOut: 27.6,
      zero: 27.75, reset: 29, back: 'And back again.', backIn: 29.05, backOut: 30.3
    },
    // The full ring opens into the mark.
    close: { at: 30.25, mark: 31, name: 'CycleArc', line: 'Know what’s left.', note: 'For Codex, Claude and Cursor on Windows', out: 33.55 },

    chapters: [
      { at: 0, id: 'number' }, { at: 5.5, id: 'popup' }, { at: 12, id: 'widget' }, { at: 16, id: 'mini' }, { at: 22, id: 'together' }
    ],
    /// The still that stands for the film: all four surfaces, one account.
    poster: 23.98
  };

  /// How much the hero has left while its five hours run out: slow to start, faster, then the last
  /// few percent one by one.
  film.left = function (time) {
    const { drain, zero, reset } = film.together;
    if (time >= reset) return 100;
    if (time <= drain) return 72;
    if (time >= zero) return 0;
    const u = (time - drain) / (zero - drain);
    const eased = u < 0.12 ? u * u / 0.24 : u > 0.7 ? null : u - 0.06;
    // Straight in the middle; the end slows to a stop.
    const knee = 0.7 - 0.06, slope = 1 / (0.94 - 0.15);
    const part = eased !== null ? eased * slope : knee * slope + (1 - knee * slope) * (1 - (1 - (u - 0.7) / 0.3) ** 1.9);
    return Math.max(0, Math.min(72, Math.ceil(72 * (1 - part) - 1e-6)));
  };

  if (typeof module !== 'undefined' && module.exports) module.exports = film;
  else root.TIMELINE = film;
})(typeof window === 'undefined' ? globalThis : window);
