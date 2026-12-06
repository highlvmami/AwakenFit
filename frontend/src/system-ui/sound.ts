import { useUiPrefs } from './prefs'

/**
 * G5 — sound effects and background music, synthesized with the Web Audio API.
 * No audio files: nothing to download, nothing to license, works offline. Volumes are separate (effects / music).
 */
export type SoundEffect = 'click' | 'notify' | 'success' | 'warning' | 'danger' | 'quest' | 'levelUp' | 'record' | 'open' | 'chest' | 'loot' | 'jackpot' | 'coin' | 'hit' | 'victory' | 'defeat'

type Note = [freq: number, start: number, length: number, wave?: OscillatorType]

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
      const osc = ac.createOscillator()
      const env = ac.createGain()
      osc.type = wave
      osc.frequency.value = freq
      env.gain.setValueAtTime(0.0001, t0 + start)
      env.gain.exponentialRampToValueAtTime(1, t0 + start + 0.01)
      env.gain.exponentialRampToValueAtTime(0.0001, t0 + start + length)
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
const CHORD_SECONDS = 8

let music: { gain: GainNode; timer: number; voices: OscillatorNode[] } | null = null

function scheduleChord(ac: AudioContext, gain: GainNode, index: number) {
  const chord = MUSIC_CHORDS[index % MUSIC_CHORDS.length]
  const t0 = ac.currentTime
  const voices: OscillatorNode[] = []
  for (const f of chord) {
    for (const detune of [-6, 6]) {
      const osc = ac.createOscillator()
      const env = ac.createGain()
      osc.type = 'sawtooth'
      osc.frequency.value = f
      osc.detune.value = detune
      env.gain.setValueAtTime(0.0001, t0)
      env.gain.linearRampToValueAtTime(0.05, t0 + 2.5)
      env.gain.linearRampToValueAtTime(0.0001, t0 + CHORD_SECONDS + 1.5)
      osc.connect(env).connect(gain)
      osc.start(t0)
      osc.stop(t0 + CHORD_SECONDS + 1.6)
      voices.push(osc)
    }
  }
  return voices
}

/** Starts, stops or re-levels the background music to match the current preferences. */
export function syncMusic() {
  const { musicOn, musicVolume } = useUiPrefs.getState().prefs
  if (!musicOn || musicVolume <= 0) {
    if (music) {
      window.clearInterval(music.timer)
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
  filter.frequency.value = 700
  const gain = ac.createGain()
  gain.gain.value = musicVolume * 0.5
  gain.connect(filter).connect(ac.destination)
  let i = 0
  const voices = scheduleChord(ac, gain, i++)
  const timer = window.setInterval(() => { scheduleChord(ac, gain, i++) }, CHORD_SECONDS * 1000)
  music = { gain, timer, voices }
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
  useUiPrefs.subscribe(() => { if (ctx) syncMusic() })
}
