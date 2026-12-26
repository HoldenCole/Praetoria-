// Praetoria: the sound and the music (docs/WEB_CLIENT.md, "Sound and music"). Nothing is played from a file: every sound is made here,
// as it is wanted, with the Web Audio API, from oscillators, noise, envelopes and filters, and sent through one reverb whose impulse is
// generated as the page starts. The register is a restrained classical one: low brass, bells, bowed strings and soft pads, tuned to D.
//
// The page asks for sounds by name (`praetoriaSound.play("year")`, from the C# side through Services/Sound.cs; the names are Core's
// Presentation/Soundscape.cs) and sets the music's mood (`praetoriaSound.mood("war")`). The music is generative: slow chords on a mode,
// led voice to voice, a sparse melody over them, and for war a low pulse; nothing repeats, and a change of mood crossfades over a few
// seconds. Browsers start sound only after a person has touched the page, so nothing is made before the first press of a key or button.
//
// Settings live in this browser under `praetoria.sound` (master, music, effects, from 0 to 100, and muted). N turns the sound off and on.
// Wherever the browser has no audio, or refuses it, every call here is a quiet no-op: the game never waits on its sound.
(() => {
  'use strict';
  const KEY = 'praetoria.sound';
  const DEFAULTS = Object.freeze({ master: 80, music: 50, effects: 70, muted: false });
  const AC = window.AudioContext || window.webkitAudioContext || null;
  const OAC = window.OfflineAudioContext || window.webkitOfflineAudioContext || null;

  // ---------------------------------------------------------------------------------------------------------------- the settings
  const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));
  const clean = s => {
    const n = (v, d) => { const x = Number(v); return Number.isFinite(x) ? Math.round(clamp(x, 0, 100)) : d; };
    return { master: n(s.master, DEFAULTS.master), music: n(s.music, DEFAULTS.music), effects: n(s.effects, DEFAULTS.effects), muted: s.muted === true };
  };
  const read = () => { try { return clean(Object.assign({}, DEFAULTS, JSON.parse(localStorage.getItem(KEY) || '{}'))); } catch (e) { return clean(DEFAULTS); } };
  const save = s => { try { localStorage.setItem(KEY, JSON.stringify(s)); } catch (e) { /* a browser that keeps nothing keeps the sound as it is for this visit */ } };
  let set = read();
  /** A slider's place as a gain: a little steeper than straight, so the lower half of a slider is still a useful range. */
  const level = v => Math.pow(clamp(v, 0, 100) / 100, 1.5);

  // ---------------------------------------------------------------------------------------------------------------- small helpers
  const mtof = m => 440 * Math.pow(2, (m - 69) / 12);
  const rnd = (a, b) => a + Math.random() * (b - a);
  const pick = list => list[Math.floor(Math.random() * list.length)];
  const weighted = pairs => { let sum = 0; for (const p of pairs) sum += p[1]; let r = Math.random() * sum; for (const p of pairs) { r -= p[1]; if (r <= 0) return p[0]; } return pairs[pairs.length - 1][0]; };

  // a struck note: up in `a`, then away to nothing over about `d` seconds; returns when it is silent
  function strike(p, t, peak, a, d) { p.setValueAtTime(0, t); p.linearRampToValueAtTime(peak, t + a); p.setTargetAtTime(0, t + a, d / 5); return t + a + d * 1.15; }
  // a held note: up over `a`, settling to `s` of its peak, held to `t + a + len`, then released over about `r` seconds
  function held(p, t, peak, a, len, r, s = 1) {
    p.setValueAtTime(0, t); p.linearRampToValueAtTime(peak, t + a);
    if (s !== 1) p.setTargetAtTime(peak * s, t + a, .12);
    const off = t + a + len; p.setTargetAtTime(0, off, r / 4.5); return off + r * 1.3;
  }

  /** The nodes of one sound, let go together when its last source has ended (or stopped early, when the music it belongs to is retired). */
  class Kit {
    constructor(ac, owner) { this.ac = ac; this.nodes = []; this.srcs = []; this.owner = owner || null; this.last = null; this.lastAt = -1; }
    keep(n) { this.nodes.push(n); return n; }
    gain(v, to) { const g = this.ac.createGain(); g.gain.value = v; if (to) g.connect(to); return this.keep(g); }
    filter(type, f, q, to) { const n = this.ac.createBiquadFilter(); n.type = type; n.frequency.value = f; n.Q.value = q; if (to) n.connect(to); return this.keep(n); }
    pan(p, to) { if (!p || !this.ac.createStereoPanner) return to; const n = this.ac.createStereoPanner(); n.pan.value = clamp(p, -1, 1); n.connect(to); return this.keep(n); }
    src(s, t0, t1) { s.start(t0); s.stop(t1); this.srcs.push(s); if (t1 > this.lastAt) { this.last = s; this.lastAt = t1; } return this.keep(s); }
    osc(type, f, t0, t1, to, detune = 0) { const o = this.ac.createOscillator(); o.type = type; o.frequency.value = f; o.detune.value = detune; if (to) o.connect(to); return this.src(o, t0, t1); }
    noise(t0, t1, to) {
      const s = this.ac.createBufferSource(); s.buffer = noiseOf(this.ac); s.loop = true; if (to) s.connect(to);
      s.start(t0, Math.random() * 1.5); s.stop(t1); this.srcs.push(s); if (t1 > this.lastAt) { this.last = s; this.lastAt = t1; } return this.keep(s);
    }
    /** Every source is set: free the nodes when the last has ended. */
    done() { if (!this.last) return this; this.last.onended = () => this.free(); if (this.owner) this.owner.kits.add(this); return this; }
    free() { for (const n of this.nodes) { try { n.disconnect(); } catch (e) { } } this.nodes = []; this.srcs = []; if (this.owner) this.owner.kits.delete(this); }
    stop(at) { for (const s of this.srcs) { try { s.stop(at); } catch (e) { } } }
  }
  const noiseBufs = new WeakMap();
  function noiseOf(ac) {
    let b = noiseBufs.get(ac); if (b) return b;
    b = ac.createBuffer(1, Math.floor(ac.sampleRate * 2), ac.sampleRate); const d = b.getChannelData(0);
    for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
    noiseBufs.set(ac, b); return b;
  }

  /** The room every sound is heard in: a stereo impulse of noise that falls away over about three seconds and darkens as it goes, with a
   *  few early reflections, made once for each context. */
  function impulse(ac, seconds = 3.4) {
    const sr = ac.sampleRate, n = Math.floor(sr * seconds), buf = ac.createBuffer(2, n, sr);
    for (let ch = 0; ch < 2; ch++) {
      const d = buf.getChannelData(ch); let lp = 0; const pre = Math.floor(sr * .016);
      for (let i = pre; i < n; i++) {
        const t = (i - pre) / sr, k = .62 * Math.exp(-t * 1.9) + .05;   // the tail's own low-pass: bright at first, dark later
        lp += k * ((Math.random() * 2 - 1) - lp);
        d[i] = lp * Math.exp(-t * 2.05) * (1 / Math.sqrt(k));   // the loss of level the filter brings is given back, so only the colour changes
      }
      for (const [at, g] of [[.011, .55], [.019, .4], [.027, .35], [.041, .3], [.053, .22]]) { const i = Math.floor(sr * (at + (ch ? .0023 : 0))); if (i < n) d[i] += (ch ? -g : g); }
    }
    return buf;
  }

  // ---------------------------------------------------------------------------------------------------------------- the instruments
  // Each takes a kit, the node it plays into, a start time, and its pitch in Hz where it has one, and returns when it falls silent.
  // a tuned bell's partials: the hum an octave below, the prime, the minor third, the fifth, the nominal and the shimmer above it,
  // each as [ratio, level, the share of the bell's decay it lasts]
  // (the nominal, an octave over the prime, is the note the ear names, so it is strong; what lies under the ear's reach is kept low)
  const BELL = [[.5, .32, 1], [1, .5, .72], [1.19, .34, .55], [1.5, .24, .45], [2, .7, .42], [2.52, .24, .3], [2.66, .2, .26], [3.01, .16, .2], [4.07, .12, .14], [5.4, .08, .1], [6.7, .045, .07]];
  const I = {
    bell(k, out, t, f, { gain = .3, decay = 4, bright = 1 } = {}) {
      let end = t;
      for (const [r, a, share] of BELL) {
        const fr = f * r; if (fr > 11000) continue;
        const amp = a * (r > 2 ? bright : 1) * gain * Math.min(1, Math.pow(fr / 160, .7)), g = k.gain(0, out), e = strike(g.gain, t, amp, r > 3 ? .0015 : .004, decay * share);
        k.osc('sine', fr, t, e, g, rnd(-3, 3)); end = Math.max(end, e);
        if (r <= 1) { const g2 = k.gain(0, out); strike(g2.gain, t, amp * .35, .006, decay * share); k.osc('sine', fr + .7 + r, t, e, g2); }   // the slow beat of a real bell
      }
      const bp = k.filter('bandpass', clamp(f * 6, 1200, 4800), 1.1, out), ng = k.gain(0, bp);
      strike(ng.gain, t, gain * .35 * bright, .001, .05); k.noise(t, t + .12, ng);   // the strike
      return end;
    },
    /** A celesta: a struck bar over a resonator, the fundamental with a little of its fourth partial and a touch of metal. */
    glock(k, out, t, f, { gain = .1, decay = 2 } = {}) {
      let end = t;
      for (const [r, a, share] of [[1, 1, 1], [2, .1, .5], [3.98, .13, .28], [2.76, .04, .22]]) {
        if (f * r > 12000) continue; const g = k.gain(0, out), e = strike(g.gain, t, gain * a, r > 1 ? .0015 : .003, decay * share);
        k.osc('sine', f * r, t, e, g); end = Math.max(end, e);
      }
      const hp = k.filter('highpass', 2600, .7, out), ng = k.gain(0, hp); strike(ng.gain, t, gain * .12, .001, .02); k.noise(t, t + .06, ng);
      return end;
    },
    /** A horn: two sawtooths a few cents apart and a soft octave below, through a low-pass that opens on the attack as a player's lips do,
     *  a breath of noise at the start, and a slow vibrato that comes in late. */
    brass(k, out, t, f, len, { gain = .1, bright = .7, a = .06, r = .3, vib = 5 } = {}) {
      const amp = k.gain(0, out), end = held(amp.gain, t, gain, a, len, r, .8);
      const lp = k.filter('lowpass', f * 1.2, .7, amp), top = Math.min(6500, f * (2.5 + 6 * bright)), body = Math.min(4800, f * (1.8 + 3 * bright));
      lp.frequency.setValueAtTime(f * 1.1, t); lp.frequency.linearRampToValueAtTime(top, t + a * 1.3); lp.frequency.setTargetAtTime(body, t + a * 1.3, .18); lp.frequency.setTargetAtTime(f * 1.05, t + a + len, r / 3);
      const o1 = k.osc('sawtooth', f, t, end, lp, -4), o2 = k.osc('sawtooth', f, t, end, lp, 5), sub = k.gain(.3, lp); k.osc('triangle', f / 2, t, end, sub);
      if (vib) { const lg = k.gain(0); lg.gain.setValueAtTime(0, t); lg.gain.linearRampToValueAtTime(0, t + a + .25); lg.gain.linearRampToValueAtTime(6, t + a + .7); lg.connect(o1.detune); lg.connect(o2.detune); k.osc('sine', vib, t, end, lg); }
      const bp = k.filter('bandpass', Math.min(5000, f * 2.4), 1.5, amp), ng = k.gain(0, bp); strike(ng.gain, t, .35, .012, a * 2.2); k.noise(t, t + a * 3 + .05, ng);
      return end;
    },
    /** Bowed strings: detuned sawtooths under a low-pass, slow to speak and slow to leave. A section by default; one player with vibrato. */
    strings(k, out, t, f, len, { gain = .05, cutoff = 1200, a = 1, r = 2, vib = 0, voices = 3 } = {}) {
      const amp = k.gain(0, out), end = held(amp.gain, t, gain, a, len, r);
      const lp = k.filter('lowpass', Math.min(cutoff, 9000), .5, amp), det = [-8, 7, 0, -3];
      const oscs = []; for (let i = 0; i < voices; i++) oscs.push(k.osc('sawtooth', f, t, end, lp, det[i] + rnd(-2, 2)));
      if (vib) { const lg = k.gain(0); lg.gain.setValueAtTime(0, t); lg.gain.linearRampToValueAtTime(vib, t + Math.min(a + .4, len)); for (const o of oscs) lg.connect(o.detune); k.osc('sine', rnd(4.6, 5.4), t, end, lg); }
      return end;
    },
    /** A soft lead: a triangle with a breath of its octave, round and low in the high register, with a late vibrato. */
    flute(k, out, t, f, len, { gain = .05, a = .2, r = .9 } = {}) {
      const amp = k.gain(0, out), end = held(amp.gain, t, gain, a, len, r, .85);
      const lp = k.filter('lowpass', Math.min(5200, f * 3), .4, amp), o = k.osc('triangle', f, t, end, lp), oct = k.gain(.12, lp); k.osc('sine', f * 2, t, end, oct);
      const lg = k.gain(0); lg.gain.setValueAtTime(0, t); lg.gain.linearRampToValueAtTime(0, t + a + .2); lg.gain.linearRampToValueAtTime(8, t + a + .7); lg.connect(o.detune); k.osc('sine', 4.8, t, end, lg);
      const bp = k.filter('bandpass', Math.min(6000, f * 2), 2, amp), ng = k.gain(0, bp); strike(ng.gain, t, .08, .03, a * 2); k.noise(t, t + a * 3, ng);
      return end;
    },
    /** A low pad voice under the chords: a sine and a quiet sawtooth an octave up, kept below a few hundred Hz. */
    bass(k, out, t, f, len, { gain = .08, a = 2, r = 3 } = {}) {
      const amp = k.gain(0, out), end = held(amp.gain, t, gain, a, len, r);
      const lp = k.filter('lowpass', 320, .5, amp); k.osc('sine', f, t, end, amp); const s = k.gain(.25, lp); k.osc('sawtooth', f, t, end, s, 4);
      return end;
    },
    /** A timpani or a war drum: a sine that falls a little in pitch as the skin settles, its first overtone, and the stick's noise. */
    drum(k, out, t, f, { gain = .3, decay = .9, skin = 900 } = {}) {
      const g = k.gain(0, out), e = strike(g.gain, t, gain, .003, decay), o = k.osc('sine', f, t, e, g);
      o.frequency.setValueAtTime(f * 1.55, t); o.frequency.exponentialRampToValueAtTime(f, t + .07);
      const g2 = k.gain(0, out); strike(g2.gain, t, gain * .3, .003, decay * .4); k.osc('sine', f * 1.51, t, t + decay * .6, g2);
      const lp = k.filter('lowpass', skin, .6, out), ng = k.gain(0, lp); strike(ng.gain, t, gain * .9, .001, .1); k.noise(t, t + .2, ng);
      return Math.max(e, t + .2);
    },
    /** A gavel on the block: two wooden modes, a click of noise, and the bench under it. */
    knock(k, out, t, { gain = .25 } = {}) {
      const g1 = k.gain(0, out); k.osc('sine', 470, t, strike(g1.gain, t, gain, .002, .1), g1);
      const g2 = k.gain(0, out); k.osc('sine', 1210, t, strike(g2.gain, t, gain * .4, .001, .05), g2);
      const bp = k.filter('bandpass', 1750, 3, out), ng = k.gain(0, bp); strike(ng.gain, t, gain * 2.2, .001, .035); k.noise(t, t + .08, ng);
      const g3 = k.gain(0, out), o = k.osc('sine', 125, t, strike(g3.gain, t, gain * .9, .003, .16), g3); o.frequency.setValueAtTime(125, t); o.frequency.exponentialRampToValueAtTime(68, t + .12);
      return t + .25;
    },
    /** A coin: the inharmonic ring of a small disc of metal, and its click. */
    coin(k, out, t, { gain = .1, pitch = 1 } = {}) {
      const f = 1850 * pitch; let end = t;
      for (const [r, a, d] of [[1, 1, .34], [1.35, .55, .25], [2.08, .38, .17], [2.74, .22, .1], [3.9, .1, .06]]) { const g = k.gain(0, out), e = strike(g.gain, t, gain * a, .0012, d); k.osc('sine', f * r, t, e, g); end = Math.max(end, e); }
      const hp = k.filter('highpass', 5200, .7, out), ng = k.gain(0, hp); strike(ng.gain, t, gain * 1.2, .0005, .008); k.noise(t, t + .03, ng);
      return end;
    },
    /** Air past a door: noise through a band that sweeps. */
    whoosh(k, out, t, { from = 300, to = 1800, dur = .3, gain = .12, q = 1 } = {}) {
      const g = k.gain(0, out), bp = k.filter('bandpass', from, q, g);
      bp.frequency.setValueAtTime(from, t); bp.frequency.exponentialRampToValueAtTime(to, t + dur);
      g.gain.setValueAtTime(0, t); g.gain.linearRampToValueAtTime(gain, t + dur * .45); g.gain.setTargetAtTime(0, t + dur * .45, dur * .22);
      k.noise(t, t + dur * 1.5, bp); return t + dur * 1.5;
    },
    /** A low thump: a sine that falls fast, as of something heavy set down. */
    thump(k, out, t, { f0 = 150, f1 = 50, gain = .3, decay = .16 } = {}) {
      const g = k.gain(0, out), e = strike(g.gain, t, gain, .003, decay), o = k.osc('sine', f0, t, e, g);
      o.frequency.setValueAtTime(f0, t); o.frequency.exponentialRampToValueAtTime(f1, t + decay * .7); return e;
    },
  };
  const chord = (k, out, t, notes, len, opts, inst = 'strings') => { let end = t; for (const m of notes) end = Math.max(end, I[inst](k, out, t, mtof(m), len, opts)); return end; };
  const shimmer = (k, out, t, { gain = .015, len = 1.4 } = {}) => { const hp = k.filter('highpass', 6500, .5, out), g = k.gain(0, hp), e = held(g.gain, t, gain, .25, .1, len); k.noise(t, e, g); return e; };

  // ---------------------------------------------------------------------------------------------------------------- the cues
  // Each cue plays from `t` into `out` and returns when it ends. The names are Core's Presentation/Soundscape.cs, and its tests read this
  // list. The key is D: D Dorian for what goes well, D minor for loss, and the low A of the war music for war.
  const CUES = {
    // a button pressed: a short soft tap, a little wooden, so that a hundred an hour do not tire the ear
    press(k, out, t) {
      const g = k.gain(0, out), o = k.osc('triangle', 1350, t, strike(g.gain, t, .16, .001, .045), g); o.frequency.setValueAtTime(1350, t); o.frequency.exponentialRampToValueAtTime(820, t + .03);
      const bp = k.filter('bandpass', 3300, 1, out), ng = k.gain(0, bp); strike(ng.gain, t, .2, .0005, .012); k.noise(t, t + .04, ng);
      return t + .08;
    },
    // a tab: a page turned, and a glint
    tab(k, out, t) {
      const hp = k.filter('highpass', 1800, .7, out), bp = k.filter('bandpass', 2600, .9, hp), ng = k.gain(0, bp);
      bp.frequency.setValueAtTime(2400, t); bp.frequency.exponentialRampToValueAtTime(5200, t + .07); strike(ng.gain, t, .22, .004, .07); k.noise(t, t + .12, ng);
      I.glock(k, out, t + .01, mtof(88), { gain: .03, decay: .35 });
      return t + .4;
    },
    // a window opens: air drawn in, and two soft notes a fifth apart
    open(k, out, t) {
      I.whoosh(k, out, t, { from: 320, to: 1900, dur: .3, gain: .13, q: .9 });
      return Math.max(chord(k, out, t + .03, [62, 69], .12, { gain: .022, bright: .35, a: .07, r: .45, vib: 0 }, 'brass'), t + .5);
    },
    // a window closes: the air let out, and a low note
    close(k, out, t) {
      I.whoosh(k, out, t, { from: 1500, to: 260, dur: .26, gain: .16, q: .9 });
      return Math.max(I.strings(k, out, t + .02, mtof(50), .08, { gain: .03, cutoff: 1000, a: .05, r: .5, voices: 2 }), t + .45);
    },
    // a press that cannot be done: two muted low notes, the second a half step down
    deny(k, out, t) {
      for (const [at, m] of [[0, 64], [.12, 63]]) {
        const g = k.gain(0, out), lp = k.filter('lowpass', 1100, .7, g), e = strike(g.gain, t + at, .2, .004, .12), lo = k.gain(.5, g);
        k.osc('triangle', mtof(m), t + at, e, lp); k.osc('sine', mtof(m - 12), t + at, e, lo);
      }
      I.knock(k, out, t, { gain: .06 });
      return t + .4;
    },
    // a report: a letter unrolled, a herald's two notes on a horn, a bell
    report(k, out, t) {
      const bp = k.filter('bandpass', 900, 1.1, out), grain = k.gain(.65, bp), am = k.gain(0, grain), flutter = k.gain(.35, grain.gain);
      bp.frequency.setValueAtTime(900, t); bp.frequency.exponentialRampToValueAtTime(3000, t + .42);
      am.gain.setValueAtTime(0, t); am.gain.linearRampToValueAtTime(.09, t + .08); am.gain.setTargetAtTime(0, t + .3, .07);
      k.osc('square', 23, t, t + .6, flutter); k.noise(t, t + .6, am);   // the paper's grain: the noise's level shaken as it unrolls
      chord(k, out, t + .08, [57, 64], .22, { gain: .05, bright: .45, a: .06, r: .5 }, 'brass');
      I.glock(k, out, t + .26, mtof(76), { gain: .055, decay: 1.6 });
      return t + 2;
    },
    // an answer given: a seal pressed into wax, and the chord it resolves to
    answer(k, out, t) {
      I.thump(k, out, t, { f0: 160, f1: 55, gain: .32, decay: .16 });
      const lp = k.filter('lowpass', 1800, .7, out), ng = k.gain(0, lp); strike(ng.gain, t, .16, .002, .06); k.noise(t, t + .1, ng);
      chord(k, out, t + .05, [62, 66, 69], .2, { gain: .022, cutoff: 2300, a: .05, r: .9 });
      I.glock(k, out, t + .07, mtof(74), { gain: .05, decay: 1.4 });
      return t + 1.6;
    },
    // money spent: a coin set down, with its small bounces
    'coin-spent'(k, out, t) {
      const o = k.pan(.25, out);
      I.coin(k, o, t, { gain: .07, pitch: 1 }); I.coin(k, o, t + .085, { gain: .035, pitch: 1.02 }); I.coin(k, o, t + .14, { gain: .018, pitch: 1.03 });
      return t + .55;
    },
    // money earned: coins falling into a heap, rising
    'coin-earned'(k, out, t) {
      const o = k.pan(.25, out); let at = t;
      [[1, .06], [1.12, .055], [1.26, .055], [1.5, .06]].forEach(([p, g], i) => { I.coin(k, o, at, { gain: g, pitch: p * rnd(.99, 1.01) }); at += .065 + i * .012; });
      I.glock(k, out, at, mtof(86), { gain: .022, decay: 1 });
      return at + 1.1;
    },
    // a vote carried: the gavel twice, and a bright chord on the horns
    carried(k, out, t) {
      I.knock(k, out, t, { gain: .2 }); I.knock(k, out, t + .22, { gain: .26 });
      chord(k, out, t + .3, [50, 57, 62, 66], .65, { gain: .032, bright: .7, a: .08, r: .9 }, 'brass');
      I.glock(k, out, t + .33, mtof(78), { gain: .045, decay: 1.8 });
      return t + 2.2;
    },
    // a vote lost: the gavel once, a low minor chord, and a dull bell
    lost(k, out, t) {
      I.knock(k, out, t, { gain: .26 });
      chord(k, out, t + .15, [45, 52, 57, 60], .6, { gain: .035, cutoff: 900, a: .25, r: 1.3 });
      I.bell(k, out, t + .16, mtof(45), { gain: .1, decay: 2.5, bright: .35 });
      return t + 2.6;
    },
    // a law made, a motion moved, an edict sealed: the heavier seal, and a fifth on the horns
    seal(k, out, t) {
      I.thump(k, out, t, { f0: 130, f1: 44, gain: .36, decay: .22 });
      const lp = k.filter('lowpass', 1500, .7, out), ng = k.gain(0, lp); strike(ng.gain, t, .18, .002, .08); k.noise(t, t + .12, ng);
      chord(k, out, t + .06, [50, 57], .45, { gain: .06, bright: .55, a: .1, r: .8 }, 'brass');
      I.glock(k, out, t + .1, mtof(69), { gain: .05, decay: 1.6 });
      return t + 2;
    },
    // the turn of the year: a low bell, and the low strings swelling under it
    year(k, out, t) {
      const e = I.bell(k, out, t, mtof(43), { gain: .3, decay: 6.5, bright: .8 });
      chord(k, out, t + .05, [43, 50, 55, 59], 1.4, { gain: .02, cutoff: 850, a: 1.1, r: 2.4 });
      return e;
    },
    // a death: a deep bell tolled twice, over a dark minor chord
    toll(k, out, t) {
      I.bell(k, out, t, mtof(38), { gain: .38, decay: 7.5, bright: .55 });
      const e = I.bell(k, out, t + 2.8, mtof(38), { gain: .24, decay: 6.5, bright: .5 });
      chord(k, out, t + .1, [38, 45, 50, 53], 2.4, { gain: .025, cutoff: 650, a: 2, r: 3.5 });
      return e;
    },
    // a birth or a wedding: a celesta rising through the major chord, a warm pad, and a shimmer
    chime(k, out, t) {
      [74, 78, 81, 86].forEach((m, i) => I.glock(k, out, t + i * .11 + (i === 3 ? .04 : 0), mtof(m), { gain: .052, decay: 2.2 }));
      chord(k, out, t, [62, 66, 69], .8, { gain: .016, cutoff: 2400, a: .5, r: 1.6 });
      shimmer(k, out, t + .2, { gain: .01, len: 1.6 });
      return t + 3.2;
    },
    // war declared: a roll on the timpani under a horn call, a fifth rising
    horn(k, out, t) {
      const f = mtof(38);
      for (let i = 0; i < 10; i++) I.drum(k, out, t + i * .1, f, { gain: .04 + i * .016, decay: .5, skin: 700 });
      I.drum(k, out, t + 1.05, f, { gain: .32, decay: 1.5, skin: 600 });
      I.brass(k, out, t + .15, mtof(50), .5, { gain: .09, bright: .85, a: .07, r: .25 });
      I.brass(k, out, t + .75, mtof(57), 1.1, { gain: .1, bright: .9, a: .08, r: .7 });
      return I.brass(k, out, t + .75, mtof(38), 1.1, { gain: .04, bright: .5, a: .1, r: .7, vib: 0 });
    },
    // a battle: the war drums, and a low horn on the last stroke
    drum(k, out, t) {
      const f = mtof(40); let end = t;
      for (const [at, g, d] of [[0, .4, .8], [.42, .26, .6], [.62, .34, .7], [1.05, .5, 1.2]]) end = Math.max(end, I.drum(k, out, t + at, f, { gain: g, decay: d, skin: 1300 }));
      return Math.max(end, I.brass(k, out, t + 1.05, mtof(45), .35, { gain: .06, bright: .65, a: .05, r: .5, vib: 0 }));
    },
    // a volley across the field: three low guns close together, more felt than heard (js/battle.js)
    volley(k, out, t) { let end = t; for (const at of [0, .07, .16]) end = Math.max(end, I.drum(k, out, t + at, mtof(31 + rnd(-1, 2)), { gain: .13, decay: .55, skin: 420 })); return end; },
    // a ship going: a long low burst, and the plates after it
    burst(k, out, t) {
      const lp = k.filter('lowpass', 520, .5, out), g = k.gain(0, lp), e = strike(g.gain, t, .5, .006, 1.9); lp.frequency.setValueAtTime(900, t); lp.frequency.exponentialRampToValueAtTime(90, t + 1.4); k.noise(t, e, g);
      I.drum(k, out, t, mtof(28), { gain: .42, decay: 1.6, skin: 380 }); return e;
    },
    // victory: the horns climb D, A, D over a major chord, the timpani, a bell above
    victory(k, out, t) {
      I.brass(k, out, t, mtof(62), .12, { gain: .07, bright: 1, a: .04, r: .12, vib: 0 });
      I.brass(k, out, t + .18, mtof(69), .12, { gain: .07, bright: 1, a: .04, r: .12, vib: 0 });
      I.brass(k, out, t + .36, mtof(74), 1.2, { gain: .075, bright: 1, a: .05, r: .8 });
      chord(k, out, t + .36, [50, 57, 62, 66], 1.2, { gain: .028, bright: .8, a: .07, r: .9 }, 'brass');
      I.drum(k, out, t + .36, mtof(38), { gain: .3, decay: 1.4, skin: 650 });
      I.glock(k, out, t + .42, mtof(86), { gain: .04, decay: 2.5 });
      shimmer(k, out, t + .36, { gain: .008, len: 2 });
      return t + 3.4;
    },
    // defeat: a low line falling A, G, F to D under a dark chord, and one soft stroke on the timpani
    defeat(k, out, t) {
      [[57, 0, .45], [55, .55, .45], [53, 1.1, 1.5]].forEach(([m, at, len]) => I.strings(k, out, t + at, mtof(m), len, { gain: .075, cutoff: 1400, a: .18, r: 1.2, vib: 7, voices: 2 }));
      chord(k, out, t + .2, [38, 45, 50, 53], 2, { gain: .028, cutoff: 600, a: 1, r: 2.5 });
      I.drum(k, out, t, mtof(38), { gain: .24, decay: 1.6, skin: 500 });
      return t + 5.2;
    },
    // a notification: two soft bell notes a fourth apart
    notify(k, out, t) {
      I.glock(k, out, t, mtof(76), { gain: .05, decay: 1.2 });
      return I.glock(k, out, t + .09, mtof(81), { gain: .045, decay: 1.5 });
    },
  };
  // the share of each cue sent to the room: the small ones dry and near, the bells and the brass far into it
  const WET = { press: .04, tab: .08, deny: .06, 'coin-spent': .14, 'coin-earned': .16, open: .22, close: .2, notify: .3, answer: .28, report: .3, seal: .3, carried: .32, lost: .32, chime: .42, year: .45, toll: .5, horn: .35, drum: .3, volley: .25, burst: .4, victory: .4, defeat: .45 };

  // ---------------------------------------------------------------------------------------------------------------- the music
  // Modes as steps above the tonic; each mood's chords are degrees of its mode, with the degrees each may move to, weighted.
  const MODE = { dorian: [0, 2, 3, 5, 7, 9, 10], aeolian: [0, 2, 3, 5, 7, 8, 10], phrygian: [0, 1, 3, 5, 7, 8, 10], mixolydian: [0, 2, 4, 5, 7, 9, 10] };
  const MOODS = {
    // the title and the Academy: D Dorian, the brightest, with the celesta most often
    title: {
      tonic: 50, mode: 'dorian', keys: [50, 55, 45], span: [15, 22], overlap: 5, pad: .028, cutoff: [1000, 1700], bassGain: .045, rest: .08, wet: .6,
      moves: { 0: [[3, 3], [2, 2], [6, 2.5], [4, 1.5], [1, 1]], 1: [[3, 5], [0, 5]], 2: [[6, 3.5], [3, 3.5], [0, 3]], 3: [[0, 4.5], [6, 2.5], [2, 2], [4, 1]], 4: [[3, 4], [2, 3], [0, 3]], 6: [[0, 4], [3, 3], [2, 3]] },
      melody: { chance: .8, every: [1.5, 5], notes: [3, 6], range: [67, 86], insts: [['glock', 3], ['flute', 1.2]], gain: .05, durs: [.9, 1.3, 1.8, 2.6] },
    },
    // peace: D Dorian and its neighbours, slower, the melody further apart
    peace: {
      tonic: 50, mode: 'dorian', keys: [50, 55, 45, 50], span: [18, 27], overlap: 6, pad: .028, cutoff: [800, 1350], bassGain: .045, rest: .12, wet: .6,
      moves: { 0: [[3, 3], [2, 2], [6, 2.5], [4, 1.5], [1, 1]], 1: [[3, 5], [0, 5]], 2: [[6, 3.5], [3, 3.5], [0, 3]], 3: [[0, 4.5], [6, 2.5], [2, 2], [4, 1]], 4: [[3, 4], [2, 3], [0, 3]], 6: [[0, 4], [3, 3], [2, 3]] },
      melody: { chance: .6, every: [2, 7], notes: [2, 5], range: [64, 81], insts: [['glock', 2], ['flute', 2]], gain: .048, durs: [1.2, 1.8, 2.4, 3.2] },
    },
    // war: A Phrygian, low, the flattened second over the tonic, a slow pulse of timpani, the horns for a melody
    war: {
      tonic: 45, mode: 'phrygian', keys: [45, 43, 45], span: [12, 17], overlap: 4, pad: .03, cutoff: [600, 1000], bassGain: .06, rest: .06, wet: .5,
      moves: { 0: [[1, 3.5], [6, 2.5], [5, 2], [3, 2]], 1: [[0, 6], [6, 2], [2, 2]], 2: [[1, 5], [0, 5]], 3: [[0, 5], [1, 5]], 5: [[1, 3], [6, 4], [0, 3]], 6: [[0, 5], [1, 3], [5, 2]] },
      melody: { chance: .5, every: [2, 6], notes: [2, 4], range: [52, 69], insts: [['horn', 3], ['cello', 1]], gain: .05, durs: [1.2, 1.6, 2.2, 3] },
      pulse: { bpm: [58, 66], note: 33, gain: .11, chance: .8 },
    },
    // grief: D minor, slowest and darkest; a cello alone, and now and then a far bell
    grief: {
      tonic: 50, mode: 'aeolian', keys: [50, 50, 45], span: [20, 30], overlap: 7, pad: .026, cutoff: [600, 950], bassGain: .04, rest: .16, wet: .65,
      moves: { 0: [[5, 3.5], [3, 2.5], [2, 2], [6, 2]], 2: [[6, 4], [3, 3], [0, 3]], 3: [[0, 5], [5, 3], [4, 2]], 4: [[0, 6], [5, 4]], 5: [[2, 3.5], [6, 3], [0, 3.5]], 6: [[0, 4], [5, 4], [2, 2]] },
      melody: { chance: .55, every: [3, 9], notes: [2, 4], range: [50, 67], insts: [['cello', 1]], gain: .055, durs: [1.8, 2.4, 3.2, 4] },
      bell: { chance: .3, note: 38, gain: .06 },
    },
  };
  const MELODY = {
    glock: (k, out, t, f, len, g) => I.glock(k, out, t, f, { gain: g * 1.1, decay: Math.max(2, len * 1.6) }),
    flute: (k, out, t, f, len, g) => I.flute(k, out, t, f, len * .8, { gain: g * .85, a: .25, r: 1 }),
    horn: (k, out, t, f, len, g) => I.brass(k, out, t, f, len * .75, { gain: g * .8, bright: .35, a: .22, r: .9, vib: 4.5 }),
    cello: (k, out, t, f, len, g) => I.strings(k, out, t, f, len * .85, { gain: g, cutoff: 1500, a: .45, r: 1.5, vib: 9, voices: 2 }),
  };

  /** One mood's music: its own gain, so a change of mood crossfades, and everything it has scheduled, so it can be stopped when it is retired. */
  class Layer {
    constructor(name) {
      this.name = name; this.def = MOODS[name] || MOODS.peace; this.kits = new Set(); this.out = null;
      this.next = 0; this.n = 0; this.deg = 0; this.tonic = this.def.tonic; this.voicing = null; this.mel = null; this.cut = (this.def.cutoff[0] + this.def.cutoff[1]) / 2;
    }
    stop(at) { for (const k of this.kits) k.stop(at); }
  }
  const degMidi = (L, d) => { const s = MODE[L.def.mode], o = Math.floor(d / 7), i = ((d % 7) + 7) % 7; return L.tonic + 12 * o + s[i]; };
  /** The voices of a chord led from the last: each pitch class placed where the four voices move least, inside their range. */
  function lead(prev, pcs) {
    const tones = pcs.length >= 4 ? pcs.slice(0, 4) : pcs.concat([pcs[0]]).slice(0, 4);
    if (!prev) prev = [57, 62, 65, 69];
    const near = (pc, v) => { let best = 0, cost = 1e9; for (let m = 52; m <= 76; m++) if (((m % 12) + 12) % 12 === pc && Math.abs(m - v) < cost) { cost = Math.abs(m - v); best = m; } return best; };
    let best = null, bestCost = 1e9;
    const perm = (arr, l = 0) => {
      if (l === arr.length) { const v = arr.map((pc, i) => near(pc, prev[i])); const c = v.reduce((s, m, i) => s + Math.abs(m - prev[i]), 0) + (new Set(v).size < v.length ? 6 : 0); if (c < bestCost) { bestCost = c; best = v; } return; }
      for (let i = l; i < arr.length; i++) { [arr[l], arr[i]] = [arr[i], arr[l]]; perm(arr, l + 1); [arr[l], arr[i]] = [arr[i], arr[l]]; }
    };
    perm(tones.slice());
    return best.sort((a, b) => a - b);
  }
  /** Schedule one chord of a layer from `t`: its bass, its four voices, perhaps a phrase of melody, and the war's pulse. */
  function chordAt(L, ac, out, t) {
    const D = L.def, span = rnd(D.span[0], D.span[1]);
    // now and then the music moves to another of the mood's centres, on a fresh chord of the new tonic
    if (L.n > 0 && L.n % 9 === 0 && Math.random() < .6) { L.tonic = pick(D.keys); L.deg = 0; }
    else L.deg = L.n === 0 ? 0 : weighted(D.moves[L.deg] || D.moves[0]);
    L.cut = clamp(L.cut + rnd(-160, 160), D.cutoff[0], D.cutoff[1]);
    const d = L.deg, root = degMidi(L, d), steps = [d, d + 2, d + 4];
    const colour = Math.random(); if (colour < .3) steps.push(d + 8); else if (colour < .45) steps.push(d + 6);   // an added ninth, or the seventh
    const pcs = steps.map(s => ((degMidi(L, s) % 12) + 12) % 12);
    const rest = L.n > 1 && Math.random() < D.rest, len = span - D.overlap;
    const pad = new Kit(ac, L), a = Math.min(6, span * .32), r = D.overlap + 1;
    let bassNote = root; while (bassNote > 45) bassNote -= 12; while (bassNote < 33) bassNote += 12;
    I.bass(pad, out, t, mtof(bassNote), len - a + 1, { gain: D.bassGain, a: a * .8, r });
    if (!rest) {
      L.voicing = lead(L.voicing, pcs);
      L.voicing.forEach((m, i) => I.strings(pad, out, t + i * rnd(.1, .5), mtof(m), Math.max(1, len - a), { gain: D.pad * (i === 3 ? .8 : 1), cutoff: L.cut * (1 + i * .08), a, r, voices: 3 }));
    }
    pad.done();
    // a phrase of melody over the chord, stepping mostly, resting on a tone of the chord
    const M = D.melody;
    if (Math.random() < M.chance * (rest ? .5 : 1)) {
      const mk = new Kit(ac, L), inst = weighted(M.insts); let at = t + rnd(M.every[0], Math.min(M.every[1], span * .5));
      if (L.mel == null) L.mel = 7 + 2 * Math.floor(Math.random() * 3);
      const n = Math.floor(rnd(M.notes[0], M.notes[1] + 1));
      for (let i = 0; i < n && at < t + span - 2.5; i++) {
        L.mel += weighted([[-2, .12], [-1, .3], [0, .05], [1, .3], [2, .13], [3, .05], [-3, .05]]);
        let m = degMidi(L, L.mel); while (m > M.range[1]) { L.mel -= 7; m = degMidi(L, L.mel); } while (m < M.range[0]) { L.mel += 7; m = degMidi(L, L.mel); }
        if (i === n - 1) { const from = L.mel; for (const o of [0, 1, -1, 2, -2]) { const mm = degMidi(L, from + o); if (pcs.includes(((mm % 12) + 12) % 12)) { L.mel = from + o; m = mm; break; } } }
        const len2 = pick(M.durs) * (i === n - 1 ? 1.5 : 1);
        MELODY[inst](mk, out, at, mtof(m), len2, M.gain);
        at += len2 + (Math.random() < .3 ? rnd(.15, .7) : 0);
      }
      mk.done();
    }
    // the war's pulse: a heartbeat on the low timpani, light then heavy
    if (D.pulse && !rest && Math.random() < D.pulse.chance) {
      const pk = new Kit(ac, L), beat = 60 / rnd(D.pulse.bpm[0], D.pulse.bpm[1]), f = mtof(D.pulse.note + (L.tonic - D.tonic));
      for (let at = t + a * .5; at < t + span - D.overlap; at += beat * 2) { I.drum(pk, out, at - beat * .3, f, { gain: D.pulse.gain * .45, decay: .5, skin: 380 }); I.drum(pk, out, at, f, { gain: D.pulse.gain, decay: .9, skin: 420 }); }
      pk.done();
    }
    // grief's far bell
    if (D.bell && Math.random() < D.bell.chance) { const bk = new Kit(ac, L); I.bell(bk, out, t + rnd(2, span * .6), mtof(D.bell.note + (L.tonic - D.tonic)), { gain: D.bell.gain, decay: 6, bright: .3 }); bk.done(); }
    L.next = t + span - D.overlap; L.n++;
  }
  /** Schedule a layer's chords until `until`. */
  function compose(L, ac, out, until) { if (L.next === 0) L.next = ac.currentTime + .1; let guard = 0; while (L.next < until && guard++ < 50) chordAt(L, ac, out, L.next); }

  // ---------------------------------------------------------------------------------------------------------------- the graph
  /** The buses of a context: effects and music, each with its send to the one room, through a gentle limiter to the speakers. */
  function graph(ac, live) {
    const g = {};
    g.master = ac.createGain(); g.master.gain.value = live ? 0 : 1;
    g.limit = ac.createDynamicsCompressor(); g.limit.threshold.value = -12; g.limit.knee.value = 10; g.limit.ratio.value = 4; g.limit.attack.value = .004; g.limit.release.value = .22;
    g.master.connect(g.limit); g.limit.connect(ac.destination);
    g.room = ac.createConvolver(); g.room.normalize = true; g.room.buffer = impulse(ac);
    g.roomOut = ac.createGain(); g.roomOut.gain.value = .9; g.room.connect(g.roomOut); g.roomOut.connect(g.master);
    // each bus's fader is before its send to the room, so the room falls with the sound it carries
    g.sfx = ac.createGain(); g.sfx.connect(g.master);
    g.sfxRoom = ac.createGain(); g.sfxRoom.connect(g.room);
    g.music = ac.createGain(); g.music.connect(g.master);
    g.musicSend = ac.createGain(); g.musicSend.gain.value = .6; g.music.connect(g.musicSend); g.musicSend.connect(g.room);
    // the music is kept warm: nothing of it above a soft shelf
    g.musicTone = ac.createBiquadFilter(); g.musicTone.type = 'highshelf'; g.musicTone.frequency.value = 3500; g.musicTone.gain.value = -6; g.musicTone.connect(g.music);
    return g;
  }
  /** A cue played into a graph at `t`: dry to the effects bus and a share to the room. */
  function sound(ac, g, name, t) {
    const k = new Kit(ac), dry = k.gain(1, g.sfx), wet = k.gain(WET[name] ?? .25, g.sfxRoom), out = k.gain(1, dry); out.connect(wet);
    const end = CUES[name](k, out, t); k.done(); return end;
  }

  // ---------------------------------------------------------------------------------------------------------------- the live sound
  let ctx = null, G = null, want = 'title', layer = null, old = [], timer = 0, watcher = null, played = 0, busyUntil = 0;
  const lastAt = {}; const heard = [];
  const LOOKAHEAD = 7;   // the music is scheduled this far ahead, so the turn of a year that keeps the page busy for seconds does not starve it
  const usable = () => !!(ctx && G);
  function apply(now = true) {
    if (!usable()) return;
    const t = ctx.currentTime, tc = now ? .04 : .25;
    G.master.gain.setTargetAtTime(set.muted ? 0 : level(set.master), t, tc);
    G.sfx.gain.setTargetAtTime(level(set.effects), t, tc); G.sfxRoom.gain.setTargetAtTime(level(set.effects), t, tc);
    G.music.gain.setTargetAtTime(level(set.music) * 1.0, t, tc);
    if (set.muted) { setTimeout(() => { if (ctx && set.muted && ctx.state === 'running') ctx.suspend().catch(() => { }); }, 400); }
    else wake();
    music();
  }
  /** Make the context, on the first touch of the page (browsers allow sound only after one). */
  function start() {
    if (!AC) return false;
    try {
      if (!ctx) { ctx = new AC({ latencyHint: 'interactive' }); G = graph(ctx, true); ctx.addEventListener && ctx.addEventListener('statechange', () => { if (ctx && ctx.state === 'running') music(); }); apply(); }
      wake(); return true;
    } catch (e) { ctx = null; G = null; return false; }
  }
  function wake() { if (ctx && ctx.state !== 'running' && !set.muted && !document.hidden) ctx.resume().catch(() => { }); }
  const gestures = ['pointerdown', 'keydown', 'touchend'];
  function touched(e) { if (e && e.isTrusted === false) return; if (start() && ctx.state === 'running') for (const g of gestures) removeEventListener(g, touched, true); }
  for (const g of gestures) addEventListener(g, touched, true);
  document.addEventListener('visibilitychange', () => { if (!ctx) return; if (document.hidden) ctx.suspend().catch(() => { }); else wake(); });

  /** Keep the music in the wanted mood: a new layer fades in over the old, which fades out and is let go. */
  function music() {
    if (!usable()) return;
    const silent = set.muted || set.music <= 0 || set.master <= 0;
    if (silent || !want || !MOODS[want]) { if (layer) retire(layer); layer = null; if (timer) { clearInterval(timer); timer = 0; } return; }
    if (!layer || layer.name !== want) {
      if (layer) retire(layer);
      const L = new Layer(want), t = ctx.currentTime; L.out = ctx.createGain(); L.out.gain.value = 0; L.out.connect(G.musicTone);
      L.out.gain.setValueAtTime(0, t); L.out.gain.setTargetAtTime(1, t + (layer ? 1.5 : .3), layer ? 2.2 : 1.6);
      L.next = t + (layer ? 1 : .2); layer = L;
    }
    if (!timer) timer = setInterval(tick, 900);
    tick();
  }
  function retire(L) {
    if (!ctx) return; const t = ctx.currentTime;
    try { L.out.gain.cancelScheduledValues(t); L.out.gain.setValueAtTime(L.out.gain.value, t); L.out.gain.setTargetAtTime(0, t, 2.4); } catch (e) { }
    old.push(L);
    setTimeout(() => { if (!ctx) return; L.stop(ctx.currentTime + .05); setTimeout(() => { try { L.out.disconnect(); } catch (e) { } old = old.filter(x => x !== L); }, 400); }, 12000);
  }
  function tick() {
    if (!usable() || !layer || ctx.state !== 'running') return;
    try { compose(layer, ctx, layer.out, ctx.currentTime + LOOKAHEAD); } catch (e) { /* a note that could not be made is left out */ }
  }

  /** A cue by name, now or after `delay` seconds. A polite cue (a toast) gives way to any other heard in the last few seconds. */
  function play(name, delay, polite) {
    const entry = { cue: String(name), at: Math.round(performance.now()), played: false };
    heard.push(entry); if (heard.length > 60) heard.shift();
    try {
      if (!CUES[name] || !usable() || set.muted || set.effects <= 0 || set.master <= 0 || ctx.state !== 'running') return false;
      const now = ctx.currentTime, t = now + .005 + Math.max(0, Number(delay) || 0);
      if (polite && busyUntil > now) return false;
      if (lastAt[name] && Math.abs(t - lastAt[name]) < .08) return false;   // asked twice at once: once is enough
      lastAt[name] = t; if (!polite && name !== 'press' && name !== 'tab') busyUntil = Math.max(busyUntil, t + 2.5);
      sound(ctx, G, name, t); played++; entry.played = true; return true;
    } catch (e) { return false; }
  }
  // ------------------------------------------------------------------------------------------------------- the battle on the ground (js/ground.js)
  const FIELD = { fire: .05, gun: .22, shell: .3, sky: 0, order: .1, blade: .05, flesh: .1 }, fieldAt = {};
  /** What is heard over the field: "fire" (a few shots), "gun", "shell" (it lands), "sky" (the strike) or "order"; from the left (-1) to the right (1). */
  function ground(what, side) {
    try {
      if (!(what in FIELD) || !usable() || set.muted || set.effects <= 0 || set.master <= 0 || ctx.state !== 'running') return false;
      const t = ctx.currentTime + .005; if (t - (fieldAt[what] || -9) < FIELD[what]) return false; fieldAt[what] = t; const k = new Kit(ctx), dry = k.gain(1, G.sfx), wet = k.gain(what === 'fire' ? .14 : .4, G.sfxRoom), pan = ctx.createStereoPanner(), out = k.gain(1, pan); pan.pan.value = clamp((side || 0) * .8, -1, 1); pan.connect(dry); pan.connect(wet);
      const crack = (at, hz, q, a, len) => { const f = k.filter('bandpass', hz, q, out), g = k.gain(0, f); strike(g.gain, at, a, .001, len); k.noise(at, at + len + .05, g); }, thud = (at, hz, a, len) => { const g = k.gain(0, out), e = strike(g.gain, at, a, .004, len); k.osc('sine', hz, at, e, g); k.osc('sine', hz * .52, at, e, g); };
      if (what === 'fire') { const n = 2 + (Math.random() * 4 | 0), far = .45 + Math.random() * .55, hz = 1100 + Math.random() * 1700; for (let i = 0; i < n; i++) crack(t + i * (.055 + Math.random() * .03), hz * (.94 + Math.random() * .12), .9, .085 * far, .05); }
      else if (what === 'gun') { thud(t, 92, .3, .3); crack(t, 420, .6, .2, .16); }
      else if (what === 'blade') { const hz = 2300 + Math.random() * 900; crack(t, hz, 14, .5, .5); crack(t, hz * 1.52, 18, .3, .35); crack(t, hz * 2.31, 20, .16, .22); crack(t, 5200, 1, .12, .03); }
      else if (what === 'flesh') { thud(t, 120, .32, .12); crack(t, 700, .8, .2, .07); }
      else if (what === 'shell') { thud(t, 58, .5, .7); crack(t, 260, .4, .42, .55); crack(t + .03, 1300, .5, .1, .25); }
      else if (what === 'sky') { for (let i = 0; i < 6; i++) { thud(t + i * .11, 48 + i * 3, .5, 1.1); crack(t + i * .11, 220, .35, .4, .8); } }
      else { crack(t, 2100, 3, .035, .03); crack(t + .07, 2500, 3, .03, .03); }
      k.done(); played++; return true;
    } catch (e) { return false; }
  }
  /** The music's mood: "title", "peace", "war" or "grief". */
  function mood(name) { want = MOODS[name] ? name : null; try { music(); } catch (e) { } return want || ''; }

  /** Say that a setting changed: to the page (an event), and to its .NET side when the change was not its own (the key, a script). */
  function tell(keyed) { const j = JSON.stringify(set); try { dispatchEvent(new CustomEvent('praetoria:sound', { detail: set })); } catch (e) { } if (keyed && watcher) { try { watcher.invokeMethodAsync('SoundSet', j).catch(() => { }); } catch (e) { } } return j; }
  /** Set one setting ("master", "music", "effects" as 0 to 100, or "muted"), keep it in the browser, and hear it at once. */
  function setOne(k, v, keyed) {
    if (!(k in DEFAULTS)) return JSON.stringify(set);
    const s = Object.assign({}, set); s[k] = k === 'muted' ? (v === true || v === 'true') : v; set = clean(s); save(set);
    if (k === 'muted' && !set.muted) start();
    try { apply(); } catch (e) { }
    return tell(!!keyed);
  }
  function toggle() { return setOne('muted', !set.muted, true); }

  /* A press on the page is heard from the page itself, so that every button sounds alike without a line in each: a button or a link
     pressed clicks, a tab turns, and a button that cannot be pressed (disabled, or a locked answer) gives its soft dead knock. A control
     whose act has a sound of its own is left to it: the rail and the windows it opens, End Year and its bell, the answers of a report,
     the moment cards, a window's close, and the sound settings, which play a note of their own as they move. */
  const OWN = '.rail-btn, .rail-standard, .endturn, [data-turn], [data-report], [data-close-window], .ui-close, .ev-x, .ev-next, .ev-ch, .mo-go, [data-tactic], [data-battle-leave], [data-set-sound], [data-volume], [data-set-mute]';
  const PRESSABLE = 'button, [role=button], [role=tab], [role=menuitem], a[href], summary, select, input[type=checkbox], input[type=radio], label.opt';
  const dead = b => !!b && (b.disabled === true || b.getAttribute('aria-disabled') === 'true');
  addEventListener('click', e => {
    try {
      if (!e.isTrusted || !e.target || !e.target.closest) return;
      const b = e.target.closest(PRESSABLE); if (!b || b.closest(OWN) || dead(b)) return;
      play(b.getAttribute('role') === 'tab' || b.classList.contains('ui-tab') ? 'tab' : 'press');
    } catch (err) { }
  }, true);
  addEventListener('pointerdown', e => {
    try {
      if (!e.isTrusted || e.button > 0 || !e.target || !e.target.closest) return;
      const b = e.target.closest(PRESSABLE + ', [aria-disabled=true]'); if (!dead(b) || b.closest('.ev-ch')) return;
      if (!ctx) start();
      play('deny');
    } catch (err) { }
  }, true);

  // N turns the sound off and on, anywhere but in a field that takes words
  const typing = t => !!t && (t.isContentEditable || t.tagName === 'TEXTAREA' || t.tagName === 'SELECT' || (t.tagName === 'INPUT' && !/^(range|checkbox|radio|button|submit)$/i.test(t.type || '')));
  addEventListener('keydown', e => {
    if (e.repeat || e.ctrlKey || e.metaKey || e.altKey || (e.key || '').toLowerCase() !== 'n' || typing(e.target)) return;
    toggle();
  });

  /** Render a cue, or "music:<mood>", in a context of its own and away from the speakers: its level and its length, and with `pcm` the
   *  samples (mono, 16-bit, as base64), for tools/browser/sound.js and for listening to a sound by eye. */
  async function render(what, seconds = 4, pcm = false, rate = 44100) {
    if (!OAC) return null;
    const ac = new OAC(2, Math.ceil(rate * seconds), rate), g = graph(ac, false);
    if (String(what).startsWith('music:')) { const L = new Layer(String(what).slice(6)); L.out = ac.createGain(); L.out.connect(g.musicTone); L.next = .05; compose(L, ac, L.out, seconds); }
    else if (CUES[what]) sound(ac, g, what, .05); else return null;
    const buf = await ac.startRendering(), a = buf.getChannelData(0), b = buf.getChannelData(1);
    let peak = 0, sum = 0, last = 0, bad = 0;
    for (let i = 0; i < a.length; i++) { const x = (a[i] + b[i]) / 2, m = Math.max(Math.abs(a[i]), Math.abs(b[i])); if (!Number.isFinite(x)) { bad++; continue; } if (m > peak) peak = m; sum += x * x; if (m > .001) last = i; }
    const out = { what, peak: +peak.toFixed(4), rms: +Math.sqrt(sum / a.length).toFixed(5), heard: +(last / rate).toFixed(2), bad };
    if (pcm) { const s = new Int16Array(a.length); for (let i = 0; i < a.length; i++) s[i] = clamp(Math.round((a[i] + b[i]) / 2 * 32767), -32768, 32767); let bin = ''; const u = new Uint8Array(s.buffer); for (let i = 0; i < u.length; i += 0x8000) bin += String.fromCharCode.apply(null, u.subarray(i, i + 0x8000)); out.pcm = btoa(bin); out.rate = rate; }
    return out;
  }

  window.praetoriaSound = {
    play, mood, render, ground,
    get: () => JSON.stringify(set),
    set: setOne, toggle,
    /** The page's .NET side, told when the sound is turned off or on by its key. */
    watch: ref => { watcher = ref || null; return JSON.stringify(set); },
    /** What the sound is doing, for the scripts: whether the browser has it, whether it has begun, the mood wanted and the one playing. */
    state: () => JSON.stringify({ supported: !!AC, started: !!ctx, running: !!ctx && ctx.state === 'running', mood: want || '', playing: layer ? layer.name : '', fading: old.length, played, settings: set }),
    heard, cues: Object.keys(CUES), moods: Object.keys(MOODS), defaults: DEFAULTS,
  };
})();
