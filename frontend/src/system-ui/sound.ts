import { useUiPrefs } from './prefs'

/**
 * G5 — sound effects and background music, synthesized with the Web Audio API.
 * No audio files: nothing to download, nothing to license, works offline. Volumes are separate (effects / music).
 */
export type SoundEffect = 'click' | 'notify' | 'success' | 'warning' | 'danger' | 'quest' | 'levelUp' | 'record' | 'open' | 'chest' | 'loot' | 'jackpot' | 'coin' | 'hit' | 'victory' | 'defeat'
  | 'slash' | 'magic' | 'heal' | 'block' | 'gate' | 'equip' | 'tick'

/** 'noise' notes are band-passed white noise centred on the given frequency. */
type Note = [freq: number, start: number, length: number, wave?: OscillatorType | 'noise']

/** Note sequences per effect (seconds). Exported for tests. */
export const EFFECTS: Record<SoundEffect, Note[]> = {
  click: [[880, 0, 0.04, 'square']],
  open: [[440, 0, 0.08], [660, 0.06, 0.12]],
  notify: [[660, 0, 0.1], [990, 0.08, 0.16]],
  success: [[523, 0, 0.1], [659, 0.08, 0.1], [784, 0.16, 0.22]],
  warning: [[440, 0, 0.14, 'triangle'], [440, 0.2, 0.14, 'triangle']],
  danger: [[220, 0, 0.25, 'sawtooth'], [165, 0.22, 0.35, 'sawtooth']],
  quest: [[587, 0, 0.1], [784, 0.09, 0.1], [988, 0.18, 0.1], [1175, 0.27, 0.3]],
  record: [[784, 0, 0.08], [988, 0.07, 0.08], [1319, 0.14, 0.35, 'triangle']],
  coin: [[1319, 0, 0.05, 'square'], [1760, 0.05, 0.12, 'square']],
  chest: [[196, 0, 0.12, 'triangle'], [247, 0.12, 0.12, 'triangle'], [294, 0.24, 0.12, 'triangle'], [392, 0.36, 0.25, 'triangle']],
  loot: [[659, 0, 0.1], [880, 0.08, 0.1], [1047, 0.16, 0.3, 'triangle']],
  jackpot: [[523, 0, 0.12], [659, 0.1, 0.12], [784, 0.2, 0.12], [1047, 0.3, 0.12], [1319, 0.4, 0.15], [1568, 0.5, 0.7, 'triangle'], [2093, 0.5, 0.7]],
  hit: [[180, 0, 0.06, 'square'], [120, 0.04, 0.08, 'sawtooth']],
  victory: [[392, 0, 0.12], [523, 0.1, 0.12], [659, 0.2, 0.12], [784, 0.3, 0.4, 'triangle'], [1047, 0.3, 0.4]],
  defeat: [[330, 0, 0.25, 'triangle'], [262, 0.22, 0.25, 'triangle'], [196, 0.44, 0.6, 'sawtooth']],
  slash: [[2600, 0, 0.14, 'noise'], [900, 0, 0.1, 'sawtooth'], [420, 0.05, 0.1, 'sawtooth']],
  magic: [[523, 0, 0.5, 'sine'], [784, 0.05, 0.45, 'sine'], [1175, 0.1, 0.4, 'triangle'], [1568, 0.18, 0.4, 'sine'], [5200, 0.02, 0.3, 'noise']],
  heal: [[523, 0, 0.18, 'triangle'], [659, 0.1, 0.18, 'triangle'], [784, 0.2, 0.18, 'triangle'], [1047, 0.3, 0.4, 'sine']],
  block: [[140, 0, 0.1, 'square'], [1800, 0, 0.08, 'noise'], [2100, 0.01, 0.12, 'triangle']],
  gate: [[55, 0, 0.9, 'sawtooth'], [82, 0.05, 0.8, 'triangle'], [400, 0, 0.5, 'noise']],
  equip: [[1568, 0, 0.06, 'triangle'], [2093, 0.05, 0.12, 'triangle'], [3200, 0, 0.05, 'noise']],
  tick: [[1200, 0, 0.02, 'square']],
  levelUp: [[392, 0, 0.18], [523, 0.15, 0.18], [659, 0.3, 0.18], [784, 0.45, 0.2], [1047, 0.6, 0.6, 'triangle'], [1568, 0.6, 0.6]],
}

let ctx: AudioContext | null = null
function audio(): AudioContext | null {
  if (typeof window === 'undefined') return null
  const Ctor = window.AudioContext ?? (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext
  if (!Ctor) return null
  ctx ??= new Ctor()
  if (ctx.state === 'suspended') void ctx.resume().catch(() => {})
  return ctx
}

let noise: AudioBuffer | null = null
function noiseBuffer(ac: AudioContext) {
  if (!noise) {
    noise = ac.createBuffer(1, Math.floor(ac.sampleRate * 0.6), ac.sampleRate)
    const d = noise.getChannelData(0)
    for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1
  }
  return noise
}

export function playSound(effect: SoundEffect) {
  const { soundOn, effectsVolume } = useUiPrefs.getState().prefs
  if (!soundOn || effectsVolume <= 0) return
  const ac = audio()
  if (!ac) return
  try {
    const out = ac.createGain()
    out.gain.value = effectsVolume * 0.25
    out.connect(ac.destination)
    const t0 = ac.currentTime + 0.01
    for (const [freq, start, length, wave = 'sine'] of EFFECTS[effect]) {
      const env = ac.createGain()
      env.gain.setValueAtTime(0.0001, t0 + start)
      env.gain.exponentialRampToValueAtTime(1, t0 + start + 0.01)
      env.gain.exponentialRampToValueAtTime(0.0001, t0 + start + length)
      if (wave === 'noise') {
        const src = ac.createBufferSource()
        src.buffer = noiseBuffer(ac)
        const band = ac.createBiquadFilter()
        band.type = 'bandpass'
        band.frequency.value = freq
        band.Q.value = 0.9
        src.connect(band).connect(env).connect(out)
        src.start(t0 + start)
        src.stop(t0 + start + length + 0.05)
        continue
      }
      const osc = ac.createOscillator()
      osc.type = wave
      osc.frequency.value = freq
      osc.connect(env).connect(out)
      osc.start(t0 + start)
      osc.stop(t0 + start + length + 0.05)
    }
  } catch {
    /* sound is best effort */
  }
}

/** Slow minor chords for the background pad (Hz). */
export const MUSIC_CHORDS = [
  [110, 130.81, 164.81], // Am
  [87.31, 110, 130.81], // F
  [98, 123.47, 146.83], // G
  [82.41, 103.83, 123.47], // E
]
export type MusicMood = 'calm' | 'battle'
/** Seconds per chord: slow pads for the app, a quicker pulse for fights. */
export const CHORD_SECONDS: Record<MusicMood, number> = { calm: 8, battle: 4 }
/** A minor pentatonic for the calm arpeggio (Hz). */
export const MELODY_SCALE = [220, 261.63, 293.66, 329.63, 392, 440, 523.25]

let mood: MusicMood = 'calm'
let music: { gain: GainNode; timer: number; index: number } | null = null

function tone(ac: AudioContext, out: AudioNode, freq: number, at: number, len: number, type: OscillatorType, peak: number) {
  const osc = ac.createOscillator()
  const env = ac.createGain()
  osc.type = type
  osc.frequency.value = freq
  env.gain.setValueAtTime(0.0001, at)
  env.gain.exponentialRampToValueAtTime(peak, at + 0.02)
  env.gain.exponentialRampToValueAtTime(0.0001, at + len)
  osc.connect(env).connect(out)
  osc.start(at)
  osc.stop(at + len + 0.05)
}

function scheduleChord(ac: AudioContext, gain: GainNode, index: number, m: MusicMood) {
  const chord = MUSIC_CHORDS[index % MUSIC_CHORDS.length]
  const secs = CHORD_SECONDS[m]
  const t0 = ac.currentTime + 0.05
  for (const f of chord) {
    for (const detune of [-6, 6]) {
      const osc = ac.createOscillator()
      const env = ac.createGain()
      osc.type = 'sawtooth'
      osc.frequency.value = f
      osc.detune.value = detune
      env.gain.setValueAtTime(0.0001, t0)
      env.gain.linearRampToValueAtTime(m === 'battle' ? 0.035 : 0.05, t0 + secs * 0.3)
      env.gain.linearRampToValueAtTime(0.0001, t0 + secs + 1.5)
      osc.connect(env).connect(gain)
      osc.start(t0)
      osc.stop(t0 + secs + 1.6)
    }
  }
  if (m === 'calm') {
    // a slow arpeggio on top of the pad
    const steps = 8
    for (let i = 0; i < steps; i++) {
      const note = MELODY_SCALE[(index * 3 + i * 2 + (i % 3)) % MELODY_SCALE.length] * 2
      tone(ac, gain, note, t0 + (secs / steps) * i, 1.4, 'sine', 0.05)
    }
  } else {
    // pulsing bass and a hi-hat tick on every eighth
    const beats = 16
    const step = secs / beats
    for (let i = 0; i < beats; i++) {
      tone(ac, gain, chord[0] / 2, t0 + i * step, step * 0.9, 'square', i % 4 === 0 ? 0.11 : 0.06)
      if (i % 2 === 1) {
        const src = ac.createBufferSource()
        src.buffer = noiseBuffer(ac)
        const hp = ac.createBiquadFilter()
        hp.type = 'highpass'
        hp.frequency.value = 6000
        const env = ac.createGain()
        env.gain.setValueAtTime(0.06, t0 + i * step)
        env.gain.exponentialRampToValueAtTime(0.0001, t0 + i * step + 0.06)
        src.connect(hp).connect(env).connect(gain)
        src.start(t0 + i * step)
        src.stop(t0 + i * step + 0.08)
      }
    }
    for (let i = 0; i < 4; i++) tone(ac, gain, MELODY_SCALE[(index + i * 2) % MELODY_SCALE.length] * 2, t0 + i * step * 4, step * 3, 'triangle', 0.06)
  }
}

function loop(ac: AudioContext) {
  if (!music) return
  scheduleChord(ac, music.gain, music.index++, mood)
  music.timer = window.setTimeout(() => loop(ac), CHORD_SECONDS[mood] * 1000)
}

/** Switches between the calm app music and the fight music. */
export function setMusicMood(next: MusicMood) {
  if (mood === next) return
  mood = next
  if (music) {
    window.clearTimeout(music.timer)
    const ac = audio()
    if (ac) loop(ac)
  }
}

/** Starts, stops or re-levels the background music to match the current preferences. */
export function syncMusic() {
  const { musicOn, musicVolume } = useUiPrefs.getState().prefs
  if (!musicOn || musicVolume <= 0) {
    if (music) {
      window.clearTimeout(music.timer)
      music.gain.disconnect()
      music = null
    }
    return
  }
  const ac = audio()
  if (!ac) return
  if (music) {
    music.gain.gain.value = musicVolume * 0.5
    return
  }
  const filter = ac.createBiquadFilter()
  filter.type = 'lowpass'
  filter.frequency.value = 1400
  const gain = ac.createGain()
  gain.gain.value = musicVolume * 0.5
  gain.connect(filter).connect(ac.destination)
  music = { gain, timer: 0, index: 0 }
  loop(ac)
}

/** Browsers only allow audio after a user gesture: start music on the first tap/click/key. */
export function installAudioUnlock() {
  if (typeof window === 'undefined') return
  const unlock = () => {
    audio()
    syncMusic()
    window.removeEventListener('pointerdown', unlock)
    window.removeEventListener('keydown', unlock)
  }
  window.addEventListener('pointerdown', unlock)
  window.addEventListener('keydown', unlock)
  // a soft tick on every system button, so the whole UI answers a tap
  document.addEventListener('click', (e) => {
    const el = (e.target as HTMLElement | null)?.closest?.('button.system-button, button.system-button-ghost, [role="tab"]')
    if (el && !(el as HTMLButtonElement).disabled) playSound('tick')
  })
  useUiPrefs.subscribe(() => { if (ctx) syncMusic() })
}
