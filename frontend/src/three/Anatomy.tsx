import { createContext, useContext, useMemo, type ReactNode } from 'react'
import * as THREE from 'three'

/**
 * Stage 15 — body and face detail on top of the modular character: pecs, abs, obliques, serratus, delts, biceps, triceps,
 * forearms, quads, hamstrings, calves, glutes, back muscles, neck muscles, and a face with brow ridge, eyelids, nose,
 * lips, cheekbones, jaw and smile lines. Everything is a flattened primitive in the skin tone (a little lighter or darker
 * for highlights and grooves), so it needs no model file and moves with the rig. `m` is the server's muscle value (0..1).
 */
export const shade = (hex: string, l: number, s = 0) => {
  const c = new THREE.Color(hex)
  const hsl = { h: 0, s: 0, l: 0 }
  c.getHSL(hsl)
  c.setHSL(hsl.h, THREE.MathUtils.clamp(hsl.s + s, 0, 1), THREE.MathUtils.clamp(hsl.l + l, 0, 1))
  return `#${c.getHexString()}`
}

type V3 = [number, number, number]

/** The base skin carries the aura glow as emissive light; the anatomy pieces share it so they do not look pinker than the head. */
const SkinGlow = createContext<{ color: string; glow: number }>({ color: '#000000', glow: 0 })
export function SkinGlowProvider({ color, glow, children }: { color: string; glow: number; children: ReactNode }) {
  const value = useMemo(() => ({ color, glow }), [color, glow])
  return <SkinGlow.Provider value={value}>{children}</SkinGlow.Provider>
}

function Blob({ p, r, c, rot, rough = 0.62, seg = 10, opacity, ol }: { p: V3; r: V3; c: string; rot?: V3; rough?: number; seg?: number; opacity?: number; ol?: string }) {
  const g = useContext(SkinGlow)
  if (ol) {
    // cel-style outline: a slightly larger dark shape behind the muscle gives a readable edge under flat lighting
    return (
      <group>
        <mesh position={p} scale={[r[0] * 1.045, r[1] * 1.045, r[2] * 0.96]} rotation={rot}>
          <sphereGeometry args={[1, seg, Math.max(4, Math.round(seg * 0.7))]} />
          <meshStandardMaterial color={ol} roughness={0.9} emissive={g.color} emissiveIntensity={g.glow * 0.5} />
        </mesh>
        <Blob p={p} r={r} c={c} rot={rot} rough={rough} seg={seg} opacity={opacity} />
      </group>
    )
  }
  return (
    <mesh position={p} scale={r} rotation={rot}>
      <sphereGeometry args={[1, seg, Math.max(4, Math.round(seg * 0.7))]} />
      <meshStandardMaterial color={c} roughness={rough} metalness={0} emissive={g.color} emissiveIntensity={g.glow} transparent={opacity !== undefined} opacity={opacity ?? 1} />
    </mesh>
  )
}

/** A flat bump hugging a round surface: placed along `dir` from the centre, thin along the normal so it reads as bone, not as a lump. */
function Surf({ dir, depth, r, c, seg = 10 }: { dir: V3; depth: number; r: V3; c: string; seg?: number }) {
  const g = useContext(SkinGlow)
  const { position, quaternion } = useMemo(() => {
    const n = new THREE.Vector3(...dir).normalize()
    const m = new THREE.Matrix4().lookAt(n, new THREE.Vector3(), new THREE.Vector3(0, 1, 0))
    return { position: n.clone().multiplyScalar(depth), quaternion: new THREE.Quaternion().setFromRotationMatrix(m) }
  }, [dir, depth])
  return (
    <mesh position={position} quaternion={quaternion} scale={r}>
      <sphereGeometry args={[1, seg, Math.max(4, Math.round(seg * 0.7))]} />
      <meshStandardMaterial color={c} roughness={0.62} emissive={g.color} emissiveIntensity={g.glow} />
    </mesh>
  )
}

function Groove({ p, s, c, rot, opacity = 0.85 }: { p: V3; s: V3; c: string; rot?: V3; opacity?: number }) {
  return (
    <mesh position={p} rotation={rot}>
      <boxGeometry args={s} />
      <meshStandardMaterial color={c} roughness={0.9} transparent opacity={opacity} />
    </mesh>
  )
}

/** Clothing does not carry the skin glow. */
export function GlowIf({ on, children }: { on: boolean; children: ReactNode }) {
  const g = useContext(SkinGlow)
  const value = useMemo(() => (on ? g : { color: g.color, glow: 0 }), [on, g])
  return <SkinGlow.Provider value={value}>{children}</SkinGlow.Provider>
}

/** Muscle prominence: lean people keep a hint of definition, trained ones show it clearly. */
const prom = (m: number) => 0.55 + 0.6 * m

export interface TorsoAnatomyProps { skin: string; torsoW: number; bottomW: number; torsoLen: number; muscle: number; bare: boolean; /** a close-fitting top: soft relief in the fabric colour */ fabric?: boolean; seg: number; detailed: boolean }

export function TorsoAnatomy({ skin, torsoW, bottomW, torsoLen, muscle, bare, fabric, seg, detailedRaw }: Omit<TorsoAnatomyProps, 'detailed'> & { detailedRaw: boolean }) {
  const detailed = detailedRaw
  const k = prom(muscle) * (fabric ? 0.8 : 1)
  const lit = useMemo(() => shade(skin, 0.045), [skin])
  const dark = useMemo(() => shade(skin, -0.3, 0.06), [skin])
  const ring = useMemo(() => shade(skin, -0.13, 0.04), [skin])
  const mid = useMemo(() => shade(skin, -0.03), [skin])
  if (!bare && !fabric) return null
  const rAt = (y: number) => bottomW + (torsoW * 1.18 - bottomW) * (y / torsoLen)
  // point on the torso ellipse (z squashed to 0.62): phi = 0 is the front, PI the back
  const on = (y: number, phi: number, out = 0): V3 => {
    const r = rAt(y)
    return [Math.sin(phi) * (r + out), y, Math.cos(phi) * (r + out) * 0.62]
  }
  const pecY = torsoLen * 0.8
  const absY = [0.585, 0.465, 0.345].map((f) => torsoLen * f)
  const z0 = (x: number, y: number) => 0.62 * Math.sqrt(Math.max(0, rAt(y) ** 2 - x * x))
  const back = (x: number, y: number) => -z0(x, y)
  return (
    <group>
      {/* chest */}
      {[1, -1].map((s) => (
        <group key={`pec${s}`}>
          <Blob p={[s * torsoW * 0.5, pecY, z0(torsoW * 0.5, pecY) - 0.004]} r={[torsoW * 0.5, torsoW * 0.32 * k + 0.01, torsoW * 0.4 * k + 0.012]} c={lit} seg={seg} ol={ring} />
          {detailed && <Groove p={[s * torsoW * 0.5, pecY - torsoW * 0.3 * k, z0(torsoW * 0.5, pecY) + 0.02 * k]} s={[torsoW * 0.78, 0.004, 0.006]} c={dark} rot={[0.35, 0, s * -0.16]} />}
          {detailed && <Blob p={[s * torsoW * 0.12, pecY + torsoW * 0.45, z0(torsoW * 0.12, pecY + torsoW * 0.45) + 0.002]} r={[torsoW * 0.5, 0.008, 0.012]} c={mid} rot={[0, 0, s * 0.18]} />}
        </group>
      ))}
      {detailed && <Groove p={[0, pecY - torsoW * 0.05, z0(0, pecY) + 0.014]} s={[0.006, torsoW * 0.8, 0.006]} c={dark} />}
      {/* clavicles and trapezius */}
      {detailed && bare && [1, -1].map((s) => (
        <group key={`cl${s}`}>
          <Blob p={[s * torsoW * 0.62, torsoLen * 0.955, z0(torsoW * 0.62, torsoLen * 0.955)]} r={[torsoW * 0.55, 0.009, 0.011]} c={lit} rot={[0, s * -0.12, s * 0.12]} />
          <Blob p={[s * torsoW * 0.5, torsoLen * 1.0, -0.012]} r={[torsoW * 0.78, 0.03 * k + 0.012, 0.055]} c={skin} rot={[0, 0, s * -0.62]} seg={seg} />
        </group>
      ))}
      {/* abs */}
      {absY.map((y, i) => [1, -1].map((s) => (
        <Blob key={`ab${i}${s}`} p={[s * torsoW * 0.2, y, z0(torsoW * 0.2, y) - 0.002]} r={[torsoW * 0.2, 0.03 * k + 0.004, 0.03 * k + 0.008]} c={lit} seg={seg} ol={ring} />
      )))}
      {detailed && <Groove p={[0, torsoLen * 0.46, z0(0, torsoLen * 0.46) + 0.016]} s={[0.005, torsoLen * 0.34, 0.006]} c={dark} />}
      {detailed && absY.slice(0, 2).map((y, i) => <Groove key={`ag${i}`} p={[0, (y + absY[i + 1]) / 2, z0(0, y) + 0.016]} s={[torsoW * 0.78, 0.004, 0.006]} c={dark} />)}
      {/* obliques, serratus, hip line */}
      {bare && [1, -1].map((s) => (
        <group key={`ob${s}`}>
          <Blob p={on(torsoLen * 0.34, s * 0.95, -0.004)} r={[0.026 * k + 0.008, torsoLen * 0.16, 0.03 * k + 0.01]} c={mid} rot={[0, s * 0.95, s * 0.12]} seg={seg} />
          {detailed && [0.7, 0.62, 0.54].map((f, i) => (
            <Blob key={i} p={on(torsoLen * f, s * (1.08 + i * 0.03), -0.003)} r={[0.012, 0.012, 0.016]} c={lit} rot={[0, s * 1.1, 0]} seg={6} />
          ))}
          {detailed && <Groove p={on(torsoLen * 0.1, s * 0.62, 0.001)} s={[torsoW * 0.5, 0.004, 0.006]} c={dark} rot={[0, s * 0.6, s * -0.5]} />}
        </group>
      ))}
      {/* back */}
      {bare && [1, -1].map((s) => (
        <group key={`bk${s}`}>
          <Blob p={[s * torsoW * 0.72, torsoLen * 0.6, back(torsoW * 0.72, torsoLen * 0.6) + 0.004]} r={[torsoW * 0.5, torsoLen * 0.3, 0.03 * k + 0.008]} c={mid} rot={[0, 0, s * 0.18]} seg={seg} />
          <Blob p={[s * torsoW * 0.5, torsoLen * 0.82, back(torsoW * 0.5, torsoLen * 0.82) + 0.002]} r={[torsoW * 0.32, torsoLen * 0.07, 0.014 * k + 0.006]} c={lit} rot={[0, 0, s * -0.3]} seg={seg} />
          {detailed && <Blob p={[s * torsoW * 0.14, torsoLen * 0.4, back(torsoW * 0.14, torsoLen * 0.4) + 0.002]} r={[0.022 * k + 0.008, torsoLen * 0.22, 0.012]} c={lit} seg={8} />}
        </group>
      ))}
      {detailed && bare && <Groove p={[0, torsoLen * 0.5, back(0, torsoLen * 0.5) - 0.003]} s={[0.006, torsoLen * 0.7, 0.006]} c={dark} />}
    </group>
  )
}

export interface ArmAnatomyProps { skin: string; color: string; armR: number; upperArm: number; forearm: number; muscle: number; showSkin: boolean; side: 1 | -1; seg: number; detailed: boolean }

/** Shoulder cap on the upper-arm group; biceps and triceps on it. */
export function UpperArmAnatomy({ color, armR, upperArm, muscle, showSkin, side, seg, detailed }: ArmAnatomyProps) {
  const k = prom(muscle)
  const dk = useMemo(() => shade(color, -0.12, 0.03), [color])
  const lit = useMemo(() => shade(color, 0.04), [color])
  const dark = useMemo(() => shade(color, -0.18, 0.04), [color])
  if (!showSkin) return null
  return (
    <group>
      <Blob p={[side * 0.006, -0.035, 0]} r={[armR * 1.55 * k + 0.01, armR * 1.9 * k + 0.012, armR * 1.45 * k + 0.01]} c={color} seg={seg} ol={dk} />
      <Blob p={[0, -upperArm * 0.4, armR * 0.5]} r={[armR * 0.95 * k + 0.004, upperArm * 0.2 * k + 0.02, armR * 0.75 * k + 0.006]} c={lit} seg={seg} ol={dk} />
      <Blob p={[0, -upperArm * 0.4, -armR * 0.5]} r={[armR * 1.0 * k + 0.004, upperArm * 0.24 * k + 0.02, armR * 0.72 * k + 0.006]} c={color} seg={seg} ol={dk} />
      {detailed && <Groove p={[side * armR * 0.55, -upperArm * 0.36, armR * 0.1]} s={[0.004, upperArm * 0.34, 0.006]} c={dark} />}
    </group>
  )
}

export function ForearmAnatomy({ color, armR, forearm, muscle, showSkin, side, seg, detailed }: ArmAnatomyProps) {
  const k = prom(muscle)
  const dk = useMemo(() => shade(color, -0.12, 0.03), [color])
  const lit = useMemo(() => shade(color, 0.035), [color])
  const vein = useMemo(() => shade(color, -0.12, 0.02), [color])
  if (!showSkin) return null
  return (
    <group>
      <Blob p={[side * armR * 0.15, -forearm * 0.24, armR * 0.28]} r={[armR * 0.88 * k + 0.003, forearm * 0.24 * k + 0.02, armR * 0.72 * k + 0.004]} c={lit} seg={seg} ol={dk} />
      <Blob p={[0, -forearm * 0.62, -armR * 0.1]} r={[armR * 0.7, forearm * 0.22, armR * 0.6]} c={color} seg={seg} ol={dk} />
      {detailed && muscle > 0.45 && <Groove p={[side * armR * 0.2, -forearm * 0.35, armR * 0.88]} s={[0.004, forearm * 0.5, 0.004]} c={vein} rot={[0, 0, side * 0.08]} opacity={0.45} />}
    </group>
  )
}

export interface LegAnatomyProps { color: string; shinColor: string; legR: number; thigh: number; shin: number; muscle: number; side: 1 | -1; seg: number; detailed: boolean }

export function ThighAnatomy({ color, legR, thigh, muscle, side, seg, detailed }: LegAnatomyProps) {
  const k = prom(muscle)
  const dk = useMemo(() => shade(color, -0.12, 0.03), [color])
  const lit = useMemo(() => shade(color, 0.035), [color])
  const dark = useMemo(() => shade(color, -0.16, 0.03), [color])
  return (
    <group>
      <Blob p={[side * legR * 0.22, -thigh * 0.4, legR * 0.4]} r={[legR * 0.92 * k + 0.004, thigh * 0.28 * k + 0.02, legR * 0.7 * k + 0.008]} c={lit} seg={seg} ol={dk} />
      <Blob p={[-side * legR * 0.28, -thigh * 0.78, legR * 0.5]} r={[legR * 0.5 * k + 0.004, legR * 0.62 * k + 0.01, legR * 0.5 * k + 0.004]} c={lit} seg={seg} ol={dk} />
      <Blob p={[0, -thigh * 0.42, -legR * 0.48]} r={[legR * 0.88 * k + 0.004, thigh * 0.28 * k + 0.02, legR * 0.62 * k + 0.006]} c={color} seg={seg} ol={dk} />
      {detailed && <Groove p={[side * legR * 0.62, -thigh * 0.42, legR * 0.34]} s={[0.004, thigh * 0.46, 0.006]} c={dark} />}
    </group>
  )
}

export function ShinAnatomy({ shinColor, legR, shin, muscle, side, seg, detailed }: LegAnatomyProps) {
  const k = prom(muscle)
  const dk = useMemo(() => shade(shinColor, -0.12, 0.03), [shinColor])
  const lit = useMemo(() => shade(shinColor, 0.04), [shinColor])
  const dark = useMemo(() => shade(shinColor, -0.15, 0.03), [shinColor])
  return (
    <group>
      <Blob p={[side * legR * 0.2, -shin * 0.24, -legR * 0.46]} r={[legR * 0.5 * k + 0.004, shin * 0.19 * k + 0.02, legR * 0.5 * k + 0.006]} c={shinColor} seg={seg} ol={dk} />
      <Blob p={[-side * legR * 0.22, -shin * 0.26, -legR * 0.44]} r={[legR * 0.45 * k + 0.004, shin * 0.17 * k + 0.02, legR * 0.46 * k + 0.006]} c={shinColor} seg={seg} ol={dk} />
      {detailed && <Blob p={[0, -shin * 0.5, legR * 0.62]} r={[0.006, shin * 0.28, 0.008]} c={lit} seg={6} />}
      {detailed && <Groove p={[side * legR * 0.5, -shin * 0.4, legR * 0.3]} s={[0.004, shin * 0.36, 0.005]} c={dark} />}
    </group>
  )
}

/** Glutes sit on the pelvis (trouser colour). */
export function GluteAnatomy({ color, torsoW, bottomW, muscle, seg }: { color: string; torsoW: number; bottomW: number; muscle: number; seg: number }) {
  const k = prom(muscle)
  return (
    <group>
      {[1, -1].map((s) => <Blob key={s} p={[s * torsoW * 0.42, 0.0, -bottomW * 0.5]} r={[torsoW * 0.5 * k + 0.01, torsoW * 0.5 * k + 0.012, torsoW * 0.45 * k + 0.01]} c={color} seg={seg} />)}
    </group>
  )
}

export interface NeckAnatomyProps { skin: string; headR: number; neck: number; torsoLen: number; muscle: number; seg: number }

export function NeckAnatomy({ skin, headR, neck, torsoLen, muscle, seg }: NeckAnatomyProps) {
  const k = prom(muscle)
  const lit = useMemo(() => shade(skin, 0.03), [skin])
  return (
    <group position={[0, torsoLen + neck * 0.5, 0]}>
      {[1, -1].map((s) => <Blob key={s} p={[s * headR * 0.3, 0, headR * 0.2]} r={[headR * 0.1 * k + 0.004, neck * 0.62, headR * 0.14]} c={lit} rot={[-0.25, 0, s * 0.22]} seg={seg} />)}
      <Blob p={[0, neck * 0.02, headR * 0.44]} r={[headR * 0.07, headR * 0.09, headR * 0.07]} c={lit} seg={8} />
    </group>
  )
}

export interface FaceAnatomyProps {
  skin: string; headR: number; eyeScaleY: number; mouthOpen: boolean; browAmount: number; muscle: number; seg: number; detailed: boolean; lips: string
}

/** Everything is placed in head space, in front of the base sphere (faceZ = 0.9 * headR in CharacterModel). */
export function FaceAnatomy({ skin, headR, eyeScaleY, mouthOpen, browAmount, muscle, seg, detailed, lips }: FaceAnatomyProps) {
  const h = headR
  const lit = useMemo(() => shade(skin, 0.04), [skin])
  const dark = useMemo(() => shade(skin, -0.22, 0.06), [skin])
  const lipUpper = useMemo(() => shade(lips, -0.04), [lips])
  const lipLower = useMemo(() => shade(lips, 0.03), [lips])
  const jaw = 0.7 + 0.5 * muscle // a trained face carries a squarer jaw
  return (
    <group>
      {/* brow ridge, eyelids and under-eye */}
      {[1, -1].map((s) => (
        <group key={s}>
          <Blob p={[s * h * 0.36, h * 0.34, h * 0.88]} r={[h * 0.25, h * 0.055, h * 0.1]} c={skin} rot={[0.2, 0, s * -0.1]} seg={seg} />
          <group position={[s * h * 0.36, h * 0.12, h * 0.9]}>
            <mesh scale={[1, Math.max(0.3, eyeScaleY), 0.6]} position={[0, 0, h * 0.005]}>
              <sphereGeometry args={[h * 0.185, seg, seg, 0, Math.PI * 2, 0, Math.PI * (0.34 + (1 - Math.min(1, eyeScaleY)) * 0.14)]} />
              <meshStandardMaterial color={skin} roughness={0.7} side={THREE.DoubleSide} />
            </mesh>
            {detailed && (
              <>
                <mesh position={[0, h * 0.01, h * 0.055]} rotation={[0, 0, 0]} scale={[1, Math.max(0.3, eyeScaleY), 0.5]}>
                  <torusGeometry args={[h * 0.17, h * 0.011, 4, seg * 2, Math.PI]} />
                  <meshStandardMaterial color={dark} roughness={0.8} />
                </mesh>
                <Blob p={[0, -h * 0.2 * Math.max(0.5, eyeScaleY), h * 0.02]} r={[h * 0.17, h * 0.03, h * 0.04]} c={dark} opacity={0.3} seg={8} />
              </>
            )}
          </group>
          {/* cheekbone, smile line, jaw angle, ear detail */}
          <Surf dir={[s * 0.5, -0.1, 0.86]} depth={h * 0.97} r={[h * 0.2, h * 0.12, h * 0.07]} c={skin} seg={seg} />
          {detailed && <Groove p={[s * h * 0.25, -h * 0.28, h * 0.86]} s={[h * 0.02, h * 0.24, h * 0.012]} c={dark} rot={[0, 0, s * 0.42]} opacity={0.35} />}
          <Surf dir={[s * 0.82 * jaw, -0.55, 0.3]} depth={h * 0.97} r={[h * 0.18, h * 0.2, h * 0.07]} c={skin} seg={seg} />
          {detailed && (
            <mesh position={[s * h * 1.02, -h * 0.05, h * 0.02]} rotation={[0, Math.PI / 2, 0]}>
              <torusGeometry args={[h * 0.1, h * 0.022, 4, 10]} />
              <meshStandardMaterial color={dark} roughness={0.9} />
            </mesh>
          )}
        </group>
      ))}
      {/* nose: bridge, tip, wings, nostrils */}
      <Blob p={[0, h * 0.02, h * 0.95]} r={[h * 0.05, h * 0.18, h * 0.06]} c={skin} rot={[-0.22, 0, 0]} seg={8} />
      <Blob p={[0, -h * 0.13, h * 1.02]} r={[h * 0.075, h * 0.07, h * 0.075]} c={lit} seg={8} />
      {[1, -1].map((s) => <Blob key={`w${s}`} p={[s * h * 0.085, -h * 0.15, h * 0.97]} r={[h * 0.05, h * 0.045, h * 0.045]} c={skin} seg={6} />)}
      {detailed && [1, -1].map((s) => <Blob key={`n${s}`} p={[s * h * 0.045, -h * 0.185, h * 1.0]} r={[h * 0.022, h * 0.014, h * 0.02]} c={dark} seg={6} />)}
      {/* lips and chin */}
      {!mouthOpen && (
        <>
          {[1, -1].map((s) => <Blob key={`u${s}`} p={[s * h * 0.07, -h * 0.385, h * 0.92]} r={[h * 0.11, h * 0.03, h * 0.04]} c={lipUpper} seg={8} />)}
          <Blob p={[0, -h * 0.48, h * 0.91]} r={[h * 0.17, h * 0.035, h * 0.045]} c={lipLower} seg={8} />
          {detailed && <Groove p={[0, -h * 0.34, h * 0.93]} s={[h * 0.035, h * 0.07, h * 0.012]} c={dark} opacity={0.3} />}
        </>
      )}
      <Surf dir={[0, -0.74, 0.67]} depth={h * 0.97} r={[h * 0.2 * jaw, h * 0.11, h * 0.07]} c={skin} seg={seg} />
      {detailed && <Blob p={[0, -h * 0.6, h * 0.86]} r={[h * 0.14, h * 0.025, h * 0.03]} c={dark} opacity={0.25} seg={8} />}
      {/* forehead lines for strong brow expressions */}
      {detailed && Math.abs(browAmount) > 0.2 && [0.62, 0.74].map((y) => <Groove key={y} p={[0, h * y, h * 0.81]} s={[h * 0.6, h * 0.012, h * 0.012]} c={dark} opacity={0.3} />)}
    </group>
  )
}
