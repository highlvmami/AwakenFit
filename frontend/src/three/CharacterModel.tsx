import { useFrame } from '@react-three/fiber'
import { useMemo, useRef } from 'react'
import * as THREE from 'three'
import type { CharacterAppearance, Part, VisualState } from '../features/character/types'
import { FaceAnatomy, ForearmAnatomy, GlowIf, GluteAnatomy, NeckAnatomy, ShinAnatomy, ThighAnatomy, SkinGlowProvider, TorsoAnatomy, UpperArmAnatomy, shade } from './Anatomy'
import { EXPRESSIONS, poseFor, resolveParts, slotColor, type PoseAngles, type Quality } from '../features/character/logic'

/**
 * Stage 6 — the modular low-poly character (spec §8). Built from primitives so it needs no model files, stays light on
 * phones and every part is just a renderer picked by the part's `shape`. Proportions come from the body sliders,
 * muscle/glow/eye glow from the server's visual state (H2), animation from pose and mood (K1).
 */
export interface CharacterModelProps {
  appearance: CharacterAppearance
  parts: Part[]
  visual: VisualState
  quality: Quality
  /** Photo mode overrides. */
  pose?: string
  expression?: string
  /** Freeze animation (photo capture). */
  still?: boolean
}

const TYPE_WIDTH = { slim: 0.88, athletic: 1, heavy: 1.2 } as const
const lerp = THREE.MathUtils.lerp

function Mat({ color, metal = 0, rough = 0.75, emissive, glow = 0, transparent, opacity, side }: {
  color: string; metal?: number; rough?: number; emissive?: string; glow?: number; transparent?: boolean; opacity?: number; side?: THREE.Side
}) {
  return <meshStandardMaterial color={color} metalness={metal} roughness={rough} emissive={emissive ?? '#000000'} emissiveIntensity={glow}
    transparent={transparent} opacity={opacity ?? 1} side={side ?? THREE.FrontSide} />
}

export function CharacterModel({ appearance: a, parts, visual, quality, pose, expression, still }: CharacterModelProps) {
  const seg = quality === 'low' ? 6 : 12
  const detailed = quality !== 'low'
  const { single, marks, accessories } = useMemo(() => resolveParts(a, parts), [a, parts])
  const shape = (slot: string) => single[slot]?.shape

  // ---------------------------------------------------------------- proportions
  const b = a.body
  const h = b.height
  const typeW = TYPE_WIDTH[b.type] ?? 1
  const muscle = visual.muscle
  const footH = 0.07
  const thigh = 0.44 * b.legs * h
  const shin = 0.42 * b.legs * h
  const hipY = thigh + shin + footH
  const torsoLen = 0.56 * h
  const shoulderY = hipY + torsoLen
  const torsoW = 0.155 * b.width * typeW * (1 + 0.12 * muscle)
  const shoulderX = 0.185 * b.shoulders * b.width + 0.03 * muscle + (typeW - 1) * 0.05
  const armR = 0.043 * typeW + 0.02 * muscle
  const legR = 0.062 * typeW * (1 + 0.15 * muscle)
  const upperArm = 0.29 * h
  const forearm = 0.27 * h
  const headR = 0.115 * b.head * h
  const neck = 0.07 * h

  // ---------------------------------------------------------------- colours
  const skin = a.skinColor
  const torsoShape = shape('torso') ?? 'tank'
  const torsoColor = slotColor(a, 'torso', single.torso)
  const accent = single.torso?.color2 ?? '#38bdf8'
  const legsShape = shape('legs') ?? 'shorts'
  const legsColor = slotColor(a, 'legs', single.legs)
  const feetColor = slotColor(a, 'feet', single.feet)
  const handsShape = shape('hands')
  const handsColor = slotColor(a, 'hands', single.hands)
  const fullSleeves = ['hoodie', 'jacket', 'armor', 'cloak'].includes(torsoShape)
  const metalTorso = torsoShape === 'armor'
  const armColor = fullSleeves ? torsoColor : skin
  const forearmColor = handsShape === 'gauntlets' ? handsColor : armColor
  const thighColor = legsColor
  const shinColor = legsShape === 'shorts' ? skin : legsColor
  const skinGlow = visual.glow * 0.18
  const lips = useMemo(() => shade(skin, -0.1, 0.1), [skin])
  const bareTorso = torsoShape === 'bare' || (torsoShape === 'tank' && !single.torso)
  const expr = EXPRESSIONS[expression ?? shape('expression') ?? 'neutral'] ?? EXPRESSIONS.neutral

  // ---------------------------------------------------------------- rig refs
  const root = useRef<THREE.Group>(null)
  const spine = useRef<THREE.Group>(null)
  const head = useRef<THREE.Group>(null)
  const sL = useRef<THREE.Group>(null)
  const sR = useRef<THREE.Group>(null)
  const eL = useRef<THREE.Group>(null)
  const eR = useRef<THREE.Group>(null)
  const hL = useRef<THREE.Group>(null)
  const hR = useRef<THREE.Group>(null)
  const kL = useRef<THREE.Group>(null)
  const kR = useRef<THREE.Group>(null)
  const chest = useRef<THREE.Mesh>(null)

  const target: PoseAngles = poseFor(pose ?? shape('pose'), visual.mood)
  const mood = (pose ?? shape('pose') ?? 'stand') === 'stand' ? visual.mood : 'Idle'

  useFrame((state, dt) => {
    const t = state.clock.elapsedTime
    const k = still ? 1 : 1 - Math.pow(0.001, dt) // smooth pose changes
    const breath = still ? 0 : Math.sin(t * (mood === 'Tired' ? 1.2 : 1.8)) * (mood === 'Tired' ? 0.03 : 0.015)
    const bounce = !still && mood === 'Celebrate' ? Math.abs(Math.sin(t * 5)) * 0.08 : 0
    const wave = !still && mood === 'Celebrate' ? Math.sin(t * 10) * 0.25 : 0
    const sway = still ? 0 : Math.sin(t * 0.7) * 0.03
    const set = (g: THREE.Group | null, x: number, z: number, y = 0) => {
      if (!g) return
      g.rotation.x = lerp(g.rotation.x, x, k)
      g.rotation.z = lerp(g.rotation.z, z, k)
      g.rotation.y = lerp(g.rotation.y, y, k)
    }
    if (root.current) {
      root.current.position.y = lerp(root.current.position.y, -target.drop + bounce, k)
      root.current.rotation.y = lerp(root.current.rotation.y, sway, k)
    }
    set(spine.current, target.spine + breath * 0.5, 0)
    set(head.current, mood === 'Tired' ? 0.35 : mood === 'Celebrate' ? -0.2 : -breath, 0, still ? 0 : Math.sin(t * 0.5) * 0.08)
    set(sL.current, target.shoulderL[0], target.shoulderL[1] + wave)
    set(sR.current, target.shoulderR[0], -(target.shoulderR[1] + wave))
    set(eL.current, -target.elbowL[0], target.elbowL[1])
    set(eR.current, -target.elbowR[0], -target.elbowR[1])
    set(hL.current, target.hipL, target.spreadL)
    set(hR.current, target.hipR, -target.spreadR)
    set(kL.current, target.kneeL, 0)
    set(kR.current, target.kneeR, 0)
    if (chest.current) chest.current.scale.set(1 + breath, 1, 0.62 * (1 + breath * 1.5))
  })

  // ---------------------------------------------------------------- limbs
  const limb = (len: number, r: number, color: string, metal = 0) => (
    <mesh position={[0, -len / 2, 0]} castShadow>
      <capsuleGeometry args={[r, Math.max(0.01, len - r * 2), 4, seg]} />
      <Mat color={color} metal={metal} rough={metal ? 0.35 : 0.75} emissive={color === skin ? visual.auraColor : undefined} glow={color === skin ? skinGlow : 0} />
    </mesh>
  )

  // ---------------------------------------------------------------- stage 7 gear: weapon in the right hand, pendant
  const weaponPart = single.weapon
  const weaponColor = (a.colors as Record<string, string | undefined>).weapon ?? weaponPart?.color ?? '#cbd5e1'
  const weaponAccent = weaponPart?.color2 ?? '#475569'
  const weapon = weaponPart && (() => {
    const w = weaponPart.shape
    const glow = weaponPart.color2 && ['#a855f7', '#ef4444', '#38bdf8'].includes(weaponPart.color2) ? 0.9 : 0.15
    const blade = (len: number, width: number) => (
      <>
        <mesh position={[0, 0.06, 0]}><cylinderGeometry args={[0.018, 0.018, 0.13, 6]} /><Mat color={weaponAccent} /></mesh>
        <mesh position={[0, 0.13, 0]}><boxGeometry args={[width * 3.2, 0.025, 0.04]} /><Mat color={weaponAccent} metal={0.6} rough={0.4} /></mesh>
        <mesh position={[0, 0.14 + len / 2, 0]} castShadow><boxGeometry args={[width, len, 0.012]} /><Mat color={weaponColor} metal={0.35} rough={0.35} emissive={weaponAccent} glow={glow} /></mesh>
        <mesh position={[0, 0.14 + len + width * 0.35, 0]} rotation={[0, 0, Math.PI / 4]}><boxGeometry args={[width * 0.7, width * 0.7, 0.012]} /><Mat color={weaponColor} metal={0.35} rough={0.35} /></mesh>
      </>
    )
    return (
      <group position={[0, -forearm - 0.03, 0.02]} rotation={[w === 'staff' ? 0.15 : 1.15, 0, 0]} scale={h}>
        {w === 'sword' && blade(0.55, 0.045)}
        {w === 'dagger' && blade(0.26, 0.035)}
        {w === 'greatsword' && blade(0.9, 0.075)}
        {w === 'axe' && (
          <>
            <mesh position={[0, 0.25, 0]}><cylinderGeometry args={[0.018, 0.02, 0.62, 6]} /><Mat color={weaponAccent} /></mesh>
            <mesh position={[0.06, 0.5, 0]}><boxGeometry args={[0.14, 0.16, 0.015]} /><Mat color={weaponColor} metal={0.8} rough={0.3} /></mesh>
          </>
        )}
        {w === 'staff' && (
          <>
            <mesh position={[0, 0.2, 0]}><cylinderGeometry args={[0.016, 0.022, 1.3, 6]} /><Mat color={weaponColor} /></mesh>
            <mesh position={[0, 0.9, 0]}><icosahedronGeometry args={[0.06, 0]} /><Mat color={weaponAccent} emissive={weaponAccent} glow={1.4} /></mesh>
          </>
        )}
      </group>
    )
  })()
  const necklacePart = single.necklace
  const pendant = necklacePart && (
    <group>
      <mesh position={[0, torsoLen + 0.01, 0.02]} rotation={[Math.PI / 2 - 0.3, 0, 0]}><torusGeometry args={[headR * 0.62, 0.006, 4, seg * 2]} /><Mat color={necklacePart.color2 ?? '#e5e7eb'} metal={0.9} rough={0.2} /></mesh>
      <mesh position={[0, torsoLen * 0.86, torsoW * 0.8]} rotation={[0, 0, Math.PI / 4]}>
        <octahedronGeometry args={[0.028, 0]} />
        <Mat color={(a.colors as Record<string, string | undefined>).necklace ?? necklacePart.color ?? '#38bdf8'} emissive={necklacePart.color ?? '#38bdf8'} glow={0.9} metal={0.5} rough={0.2} />
      </mesh>
    </group>
  )

  const arm = (side: 1 | -1) => {
    const sleeve = torsoShape === 'tshirt' || torsoShape === 'hoodie'
    return (
      <group ref={side === 1 ? sL : sR} position={[side * shoulderX, shoulderY - hipY - 0.04, 0]}>
        {limb(upperArm, armR, armColor, metalTorso ? 0.6 : 0)}
        <GlowIf on={armColor === skin}><UpperArmAnatomy skin={skin} color={armColor} armR={armR} upperArm={upperArm} forearm={forearm} muscle={muscle} showSkin={armColor === skin && torsoShape !== 'tshirt'} side={side} seg={seg} detailed={detailed} /></GlowIf>
        {sleeve && torsoShape === 'tshirt' && (
          <mesh position={[0, -0.06, 0]}><cylinderGeometry args={[armR * 1.35, armR * 1.3, 0.13, seg]} /><Mat color={torsoColor} /></mesh>
        )}
        {torsoShape === 'jacket' && (
          <mesh position={[side * armR * 0.9, -upperArm / 2, 0]}><boxGeometry args={[0.012, upperArm * 0.8, armR]} /><Mat color={accent} emissive={accent} glow={0.6} /></mesh>
        )}
        {(torsoShape === 'armor' || torsoShape === 'cloak') && (
          <mesh position={[side * 0.02, 0.02, 0]} scale={[1.2, 0.8, 1.1]}><sphereGeometry args={[armR * 1.9, seg, seg / 2]} /><Mat color={single.torso?.color2 ?? '#94a3b8'} metal={0.7} rough={0.3} /></mesh>
        )}
        {marks.some((m) => m.shape === 'tattoo-arm') && side === 1 && !fullSleeves && (
          <>
            {[0.12, 0.17].map((y) => (
              <mesh key={y} position={[0, -y, 0]} rotation={[Math.PI / 2, 0, 0]}>
                <torusGeometry args={[armR * 1.02, 0.008, 4, seg]} /><Mat color={marks.find((m) => m.shape === 'tattoo-arm')?.color ?? '#1e293b'} />
              </mesh>
            ))}
          </>
        )}
        <group ref={side === 1 ? eL : eR} position={[0, -upperArm, 0]}>
          {limb(forearm, armR * 0.92, forearmColor, handsShape === 'gauntlets' ? 0.7 : metalTorso ? 0.6 : 0)}
          <GlowIf on={forearmColor === skin}><ForearmAnatomy skin={skin} color={forearmColor} armR={armR} upperArm={upperArm} forearm={forearm} muscle={muscle} showSkin={forearmColor === skin} side={side} seg={seg} detailed={detailed} /></GlowIf>
          {accessories.some((x) => x.shape === 'watch') && side === 1 && (
            <mesh position={[0, -forearm + 0.05, 0]}><boxGeometry args={[armR * 2.3, 0.035, armR * 2.3]} /><Mat color={accessories.find((x) => x.shape === 'watch')?.color ?? '#0f172a'} metal={0.5} /></mesh>
          )}
          <mesh position={[0, -forearm - 0.02, 0]} castShadow>
            <sphereGeometry args={[armR * (handsShape === 'gauntlets' ? 1.45 : 1.2), seg, seg]} />
            <Mat color={handsShape ? handsColor : skin} metal={handsShape === 'gauntlets' ? 0.7 : 0} />
          </mesh>
          {side === -1 && weapon}
        </group>
      </group>
    )
  }

  const leg = (side: 1 | -1) => (
    <group ref={side === 1 ? hL : hR} position={[side * (torsoW * 0.5), 0, 0]}>
      {limb(thigh, legR, thighColor)}
      <GlowIf on={thighColor === skin}><ThighAnatomy color={thighColor} shinColor={shinColor} legR={legR} thigh={thigh} shin={shin} muscle={muscle} side={side} seg={seg} detailed={detailed} /></GlowIf>
      {legsShape === 'cargo' && <mesh position={[side * legR, -thigh * 0.55, 0.01]}><boxGeometry args={[0.03, 0.1, 0.08]} /><Mat color={legsColor} /></mesh>}
      <group ref={side === 1 ? kL : kR} position={[0, -thigh, 0]}>
        {limb(shin, legR * 0.85, shinColor, legsShape === 'greaves' ? 0.7 : 0)}
        {legsShape !== 'greaves' && <GlowIf on={shinColor === skin}><ShinAnatomy color={thighColor} shinColor={shinColor} legR={legR * 0.85} thigh={thigh} shin={shin} muscle={muscle} side={side} seg={seg} detailed={detailed} /></GlowIf>}
        {(() => {
          const boots = shape('feet') === 'boots'
          return (
            <mesh position={[0, -shin - footH / 2 + (boots ? 0.04 : 0), 0.05]} castShadow>
              <boxGeometry args={[legR * 2, footH + (boots ? 0.08 : 0), 0.24]} />
              <Mat color={feetColor} rough={0.6} />
            </mesh>
          )
        })()}
      </group>
    </group>
  )

  // ---------------------------------------------------------------- head and face
  const faceZ = headR * 0.9
  const eyeShape = shape('eyes') ?? 'round'
  const eyeScaleY = (eyeShape === 'narrow' ? 0.55 : eyeShape === 'sharp' ? 0.65 : 1) * expr.eyes
  const browTilt = (shape('brows') === 'arched' ? -0.2 : 0) + expr.brow * 0.35
  const browThick = shape('brows') === 'thick' ? 0.075 : 0.045
  const mouthW = { thin: 0.32, full: 0.34, wide: 0.46 }[shape('mouth') ?? 'thin'] ?? 0.34
  const mouthTube = shape('mouth') === 'full' ? 0.045 : 0.028

  const face = (
    <group>
      {[1, -1].map((s) => (
        <group key={s} position={[s * headR * 0.36, headR * 0.12, faceZ]} rotation={[0, 0, eyeShape === 'sharp' ? s * 0.25 : 0]}>
          <mesh scale={[1, eyeScaleY, 0.6]}><sphereGeometry args={[headR * 0.17, seg, seg]} /><Mat color="#f8fafc" rough={0.3} /></mesh>
          <mesh position={[0, 0, headR * 0.07]} scale={[1, eyeScaleY, 0.6]}>
            <sphereGeometry args={[headR * 0.09, seg, seg]} />
            <Mat color={a.eyeColor} emissive={visual.eyeGlow > 0.05 ? visual.auraColor : a.eyeColor} glow={visual.eyeGlow * 2.5} rough={0.2} />
          </mesh>
          <mesh position={[0, headR * 0.3, headR * 0.06]} rotation={[0, 0, s * browTilt]}>
            <boxGeometry args={[headR * 0.34, headR * browThick * 2, headR * 0.06]} /><Mat color={a.hairColor} />
          </mesh>
        </group>
      ))}
      {(() => {
        const n = shape('nose') ?? 'small'
        return (
          <mesh position={[0, -headR * 0.08, headR * 0.98]} rotation={[Math.PI / 2, 0, 0]} scale={n === 'wide' ? [1.6, 1, 1] : [1, 1, 1]}>
            <coneGeometry args={[headR * (n === 'wide' ? 0.08 : 0.065), headR * (n === 'pointed' ? 0.32 : 0.2), seg / 2]} />
            <Mat color={skin} />
          </mesh>
        )
      })()}
      {Math.abs(expr.mouth) < 0.15 ? (
        <mesh position={[0, -headR * 0.42, headR * 0.92]}><boxGeometry args={[headR * mouthW, headR * mouthTube * 1.4, headR * 0.05]} /><Mat color="#7f1d1d" /></mesh>
      ) : (
        (() => {
          const arc = Math.PI * (0.35 + 0.35 * Math.abs(expr.mouth))
          const offset = (Math.PI - arc) / 2
          const smile = expr.mouth > 0
          return (
            <mesh position={[expression === 'smirk' || shape('expression') === 'smirk' ? headR * 0.06 : 0, -headR * (smile ? 0.3 : 0.5), headR * 0.9]}
              rotation={[0, 0, smile ? Math.PI + offset : offset]}>
              <torusGeometry args={[headR * mouthW * 0.55, headR * mouthTube, 4, seg, arc]} /><Mat color="#7f1d1d" />
            </mesh>
          )
        })()
      )}
      {marks.some((m) => m.shape === 'scar-eye') && (
        <mesh position={[-headR * 0.36, headR * 0.12, headR * 0.97]} rotation={[0, 0, 0.15]}><boxGeometry args={[headR * 0.04, headR * 0.6, 0.01]} /><Mat color="#b45454" /></mesh>
      )}
      {marks.some((m) => m.shape === 'scar-cheek') && (
        <mesh position={[headR * 0.5, -headR * 0.2, headR * 0.83]} rotation={[0, 0.5, 0.9]}><boxGeometry args={[headR * 0.035, headR * 0.35, 0.01]} /><Mat color="#b45454" /></mesh>
      )}
    </group>
  )

  const hairColor = a.hairColor
  const hairShape = shape('hair')
  // Hair stays above the brows at the front (theta 0.3π) and reaches lower over the back half of the head.
  const cap = (r: number, theta = 0.55, color = hairColor, z = -0.02) => (
    <group position={[0, 0, headR * z]}>
      <mesh><sphereGeometry args={[r, seg, seg, 0, Math.PI * 2, 0, Math.PI * Math.min(theta, 0.3)]} /><Mat color={color} rough={0.9} /></mesh>
      {theta > 0.3 && <mesh><sphereGeometry args={[r, seg, seg, Math.PI, Math.PI, 0, Math.PI * theta]} /><Mat color={color} rough={0.9} side={THREE.DoubleSide} /></mesh>}
    </group>
  )
  const hair = hairShape && (
    <group>
      {hairShape === 'buzz' && cap(headR * 1.02, 0.5)}
      {['short', 'long', 'ponytail', 'bun'].includes(hairShape) && cap(headR * 1.07, 0.56)}
      {hairShape === 'slick' && <group scale={[1, 0.95, 1.12]} position={[0, 0, -headR * 0.06]}>{cap(headR * 1.06, 0.5)}</group>}
      {hairShape === 'spiky' && (
        <>
          {cap(headR * 1.03, 0.5)}
          {Array.from({ length: 9 }, (_, i) => {
            const ang = (i / 9) * Math.PI * 2
            return (
              <mesh key={i} position={[Math.cos(ang) * headR * 0.55, headR * 0.85, Math.sin(ang) * headR * 0.55]} rotation={[Math.sin(ang) * 0.6, 0, -Math.cos(ang) * 0.6]}>
                <coneGeometry args={[headR * 0.2, headR * 0.6, 4]} /><Mat color={hairColor} />
              </mesh>
            )
          })}
        </>
      )}
      {hairShape === 'mohawk' && (
        <>
          {cap(headR * 1.01, 0.45, a.skinColor)}
          {Array.from({ length: 6 }, (_, i) => (
            <mesh key={i} position={[0, headR * (1 - Math.abs(i - 2.5) * 0.05), headR * (0.55 - i * 0.22)]}>
              <boxGeometry args={[headR * 0.16, headR * 0.5, headR * 0.2]} /><Mat color={hairColor} />
            </mesh>
          ))}
        </>
      )}
      {hairShape === 'long' && <mesh position={[0, -headR * 0.6, -headR * 0.55]}><boxGeometry args={[headR * 1.8, headR * 2, headR * 0.5]} /><Mat color={hairColor} rough={0.9} /></mesh>}
      {hairShape === 'ponytail' && (
        <mesh position={[0, -headR * 0.1, -headR * 1.15]} rotation={[0.5, 0, 0]}><capsuleGeometry args={[headR * 0.18, headR * 1.1, 4, seg]} /><Mat color={hairColor} /></mesh>
      )}
      {hairShape === 'bun' && <mesh position={[0, headR * 0.85, -headR * 0.55]}><sphereGeometry args={[headR * 0.38, seg, seg]} /><Mat color={hairColor} /></mesh>}
    </group>
  )

  const beardShape = shape('beard')
  const beard = beardShape && (
    <group>
      {beardShape === 'stubble' && (
        <mesh><sphereGeometry args={[headR * 1.01, seg, seg, Math.PI * 0.1, Math.PI * 0.8, Math.PI * 0.55, Math.PI * 0.4]} /><Mat color={a.beardColor} transparent opacity={0.55} /></mesh>
      )}
      {beardShape === 'goatee' && <mesh position={[0, -headR * 0.78, headR * 0.6]}><boxGeometry args={[headR * 0.3, headR * 0.35, headR * 0.3]} /><Mat color={a.beardColor} /></mesh>}
      {beardShape === 'full' && (
        <mesh><sphereGeometry args={[headR * 1.06, seg, seg, Math.PI * 0.05, Math.PI * 0.9, Math.PI * 0.5, Math.PI * 0.5]} /><Mat color={a.beardColor} rough={0.95} /></mesh>
      )}
    </group>
  )

  const headShape = shape('head')
  const headColor = slotColor(a, 'head', single.head)
  const headwear = headShape && (
    <group>
      {headShape === 'headband' && <mesh position={[0, headR * 0.38, 0]} rotation={[Math.PI / 2, 0, 0]}><torusGeometry args={[headR * 0.98, headR * 0.09, 6, seg * 2]} /><Mat color={headColor} /></mesh>}
      {headShape === 'cap' && (
        <>
          {cap(headR * 1.1, 0.48, headColor, 0)}
          <mesh position={[0, headR * 0.12, headR * 0.95]} rotation={[0.15, 0, 0]}><boxGeometry args={[headR * 1.4, headR * 0.06, headR * 0.8]} /><Mat color={headColor} /></mesh>
        </>
      )}
      {headShape === 'hood' && <mesh position={[0, headR * 0.05, -headR * 0.15]}><sphereGeometry args={[headR * 1.25, seg, seg, Math.PI * 0.65, Math.PI * 1.7]} /><Mat color={headColor} /></mesh>}
      {headShape === 'helmet' && (
        <>
          {cap(headR * 1.14, 0.58, headColor, 0)}
          <mesh position={[0, headR * 0.12, headR * 1.02]}><boxGeometry args={[headR * 1.2, headR * 0.18, headR * 0.06]} /><Mat color={single.head?.color2 ?? '#38bdf8'} emissive={single.head?.color2 ?? '#38bdf8'} glow={0.8} /></mesh>
        </>
      )}
    </group>
  )

  const accessoryHead = (
    <group>
      {accessories.some((x) => x.shape === 'glasses') && (
        <group position={[0, headR * 0.12, headR * 1.0]}>
          {[1, -1].map((s) => <mesh key={s} position={[s * headR * 0.36, 0, 0]}><torusGeometry args={[headR * 0.2, headR * 0.03, 4, seg]} /><Mat color={accessories.find((x) => x.shape === 'glasses')?.color ?? '#111827'} /></mesh>)}
          <mesh><boxGeometry args={[headR * 0.32, headR * 0.03, headR * 0.03]} /><Mat color="#111827" /></mesh>
        </group>
      )}
      {accessories.some((x) => x.shape === 'earring') && (
        <mesh position={[-headR * 0.98, -headR * 0.15, 0]}><sphereGeometry args={[headR * 0.07, 6, 6]} /><Mat color={accessories.find((x) => x.shape === 'earring')?.color ?? '#facc15'} metal={0.9} rough={0.2} /></mesh>
      )}
    </group>
  )

  // ---------------------------------------------------------------- torso
  const bottomW = b.type === 'heavy' ? torsoW * 1.08 : torsoW * 0.82
  const torso = (
    <group>
      <mesh ref={chest} position={[0, torsoLen / 2, 0]} scale={[1, 1, 0.62]} castShadow>
        <cylinderGeometry args={[torsoW * 1.18, bottomW, torsoLen, bareTorso ? seg * 2 : seg]} />
        <Mat color={bareTorso ? skin : torsoColor} metal={metalTorso ? 0.6 : 0} rough={metalTorso ? 0.35 : bareTorso ? 0.62 : 0.8} emissive={bareTorso ? visual.auraColor : undefined} glow={bareTorso ? skinGlow : 0} />
      </mesh>
      {/* pelvis carries the trouser colour */}
      <mesh position={[0, 0.02, 0]} scale={[1, 0.5, 0.62]}><sphereGeometry args={[bottomW * 1.05, seg, seg]} /><Mat color={legsColor} /></mesh>
      <SkinGlowProvider color={visual.auraColor} glow={bareTorso ? skinGlow : 0}>
        <TorsoAnatomy skin={bareTorso ? skin : torsoColor} torsoW={torsoW} bottomW={bottomW} torsoLen={torsoLen} muscle={muscle} bare={bareTorso} fabric={false} seg={seg} detailedRaw={detailed} />
      </SkinGlowProvider>
      <GlowIf on={legsColor === skin}><GluteAnatomy color={legsColor} torsoW={torsoW} bottomW={bottomW} muscle={muscle} seg={seg} /></GlowIf>
      <NeckAnatomy skin={skin} headR={headR} neck={neck} torsoLen={torsoLen} muscle={muscle} seg={seg} />
      {torsoShape === 'jacket' && <mesh position={[0, torsoLen / 2, torsoW * 0.66]}><boxGeometry args={[0.015, torsoLen * 0.95, 0.01]} /><Mat color={accent} emissive={accent} glow={0.8} /></mesh>}
      {torsoShape === 'hoodie' && !headShape && <mesh position={[0, torsoLen + 0.02, -torsoW * 0.55]} scale={[1, 0.6, 0.6]}><sphereGeometry args={[torsoW * 0.9, seg, seg]} /><Mat color={torsoColor} /></mesh>}
      {torsoShape === 'cloak' && (
        <mesh position={[0, torsoLen * 0.35, -torsoW * 0.75]} rotation={[0.08, 0, 0]}>
          <planeGeometry args={[shoulderX * 2.6, torsoLen + thigh + shin * 0.6]} />
          <meshStandardMaterial color={torsoColor} side={THREE.DoubleSide} roughness={0.9} emissive={single.torso?.color2 ?? '#7c3aed'} emissiveIntensity={0.12} />
        </mesh>
      )}
      {marks.some((m) => m.shape === 'tattoo-rune') && (
        <mesh position={[0, torsoLen * 0.72, torsoW * 0.75]}>
          <torusGeometry args={[torsoW * 0.22, 0.008, 4, 6]} />
          <Mat color={marks.find((m) => m.shape === 'tattoo-rune')?.color ?? '#38bdf8'} emissive={marks.find((m) => m.shape === 'tattoo-rune')?.color ?? '#38bdf8'} glow={1.2} />
        </mesh>
      )}
      {arm(1)}
      {arm(-1)}
      {/* neck and head */}
      <mesh position={[0, torsoLen + neck / 2, 0]}><cylinderGeometry args={[headR * 0.45, headR * 0.5, neck + 0.02, seg]} /><Mat color={skin} emissive={visual.auraColor} glow={skinGlow} /></mesh>
      {accessories.some((x) => x.shape === 'necklace') && (
        <mesh position={[0, torsoLen + 0.01, 0.02]} rotation={[Math.PI / 2 - 0.3, 0, 0]}><torusGeometry args={[headR * 0.62, 0.008, 4, seg * 2]} /><Mat color={accessories.find((x) => x.shape === 'necklace')?.color ?? '#e5e7eb'} metal={0.9} rough={0.2} /></mesh>
      )}
      {accessories.some((x) => x.shape === 'scarf') && (
        <mesh position={[0, torsoLen + neck * 0.4, 0]} rotation={[Math.PI / 2, 0, 0]}><torusGeometry args={[headR * 0.6, headR * 0.22, 6, seg]} /><Mat color={accessories.find((x) => x.shape === 'scarf')?.color ?? '#b91c1c'} /></mesh>
      )}
      {pendant}
      <group ref={head} position={[0, torsoLen + neck + headR * 0.9, 0]}>
        <mesh castShadow><sphereGeometry args={[headR, seg * 2, seg * 2]} /><Mat color={skin} emissive={visual.auraColor} glow={skinGlow} /></mesh>
        {[1, -1].map((s) => <mesh key={s} position={[s * headR, -headR * 0.05, 0]} scale={[0.4, 0.8, 0.6]}><sphereGeometry args={[headR * 0.22, 6, 6]} /><Mat color={skin} /></mesh>)}
        {face}
        <FaceAnatomy skin={skin} headR={headR} eyeScaleY={eyeScaleY} mouthOpen={Math.abs(expr.mouth) >= 0.15} browAmount={expr.brow} muscle={muscle} seg={seg} detailed={detailed} lips={lips} />
        {beard}
        {headShape !== 'hood' && headShape !== 'helmet' && hair}
        {headwear}
        {accessoryHead}
      </group>
    </group>
  )

  return (
    <SkinGlowProvider color={visual.auraColor} glow={skinGlow}>
      <group ref={root}>
        <group position={[0, hipY, 0]}>
          {leg(1)}
          {leg(-1)}
          <group ref={spine}>{torso}</group>
        </group>
      </group>
    </SkinGlowProvider>
  )
}

/** Height of the character's head top, for framing. */
export function characterHeight(a: CharacterAppearance) {
  return 1.75 * a.body.height
}
