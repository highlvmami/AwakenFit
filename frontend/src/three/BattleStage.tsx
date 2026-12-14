import { Canvas, useFrame } from '@react-three/fiber'
import { useEffect, useMemo, useRef, useState } from 'react'
import * as THREE from 'three'
import type { CharacterAppearance, Part, VisualState } from '../features/character/types'
import type { Quality } from '../features/character/logic'
import type { CombatEvent, Unit } from '../features/combat/types'
import { rankColor } from '../features/combat/logic'
import { monsterKind, type MonsterKind } from '../design/MonsterArt'
import { applyGear } from '../features/economy/logic'
import type { LookOverride } from '../features/economy/types'
import { RealisticCharacter } from './RealisticCharacter'
import { loadMonster, modelFile, MonsterInstance } from './monsterModels'

export interface BattleStageProps {
  appearance: CharacterAppearance
  parts: Part[]
  visual: VisualState
  quality: Quality
  gear?: Record<string, LookOverride> | null
  units: Unit[]
  defeated: string[]
  enraged: string[]
  event: CombatEvent | null
  /** Frame index: changes on every step so repeated identical events still animate. */
  tick: number
  className?: string
}

const BODY: Record<MonsterKind, string> = {
  slime: '#2f6b5a', rat: '#4b4038', bat: '#2b2540', wolf: '#4a5260', humanoid: '#3f5a3a', undead: '#c9c4b0', reptile: '#3c6a45', spider: '#2a2230',
  fey: '#6b4b8a', golem: '#5c6472', minotaur: '#6b4a38', giant: '#6f7a86', demon: '#6a1f2a', dragon: '#7a2a24', mushroom: '#7a4b5a', imp: '#8a3030',
}

/** One procedural creature per silhouette; every part is a primitive, so there is nothing to download. */
function buildMonster(kind: MonsterKind, rank: string | null, boss: boolean) {
  const g = new THREE.Group()
  const mats: THREE.MeshStandardMaterial[] = []
  const mat = (color: string, o: { glow?: string; rough?: number; metal?: number; opacity?: number } = {}) => {
    const m = new THREE.MeshStandardMaterial({ color, roughness: o.rough ?? 0.7, metalness: o.metal ?? 0.1, emissive: o.glow ?? '#000000', emissiveIntensity: o.glow ? 1.2 : 0, transparent: o.opacity != null, opacity: o.opacity ?? 1 })
    mats.push(m)
    return m
  }
  const add = (geo: THREE.BufferGeometry, m: THREE.Material, x = 0, y = 0, z = 0, sx = 1, sy = 1, sz = 1) => {
    const mesh = new THREE.Mesh(geo, m)
    mesh.position.set(x, y, z)
    mesh.scale.set(sx, sy, sz)
    g.add(mesh)
    return mesh
  }
  const accent = rankColor(rank ?? (boss ? 'A' : 'E'))
  const body = mat(BODY[kind], { rough: kind === 'golem' || kind === 'giant' ? 0.9 : 0.6 })
  const dark = mat('#10131c')
  const eye = mat(accent, { glow: accent })
  const sph = (r: number) => new THREE.SphereGeometry(r, 18, 14)
  const cyl = (rt: number, rb: number, h: number) => new THREE.CylinderGeometry(rt, rb, h, 12)
  const cone = (r: number, h: number) => new THREE.ConeGeometry(r, h, 10)
  const eyes = (y: number, z: number, gap: number, r = 0.035) => { add(sph(r), eye, -gap, y, z); add(sph(r), eye, gap, y, z) }

  const biped = (s: { w: number; h: number; head: number; arms: number; horns?: boolean; tusks?: boolean; skull?: boolean; wings?: boolean; tail?: boolean }) => {
    add(cyl(0.2 * s.w, 0.26 * s.w, 0.2), dark, -0.12 * s.w, 0.1, 0, 1, 1, 1).scale.set(0.9, 1, 0.9)
    add(cyl(0.12 * s.w, 0.14 * s.w, 0.5 * s.h), body, -0.13 * s.w, 0.25 * s.h, 0)
    add(cyl(0.12 * s.w, 0.14 * s.w, 0.5 * s.h), body, 0.13 * s.w, 0.25 * s.h, 0)
    add(cyl(0.26 * s.w, 0.3 * s.w, 0.6 * s.h), body, 0, 0.78 * s.h, 0)
    for (const side of [-1, 1]) {
      const arm = add(cyl(0.07 * s.arms, 0.09 * s.arms, 0.62 * s.h), body, side * 0.38 * s.w, 0.78 * s.h, 0.12)
      arm.rotation.z = side * 0.18
      arm.rotation.x = -0.5
      add(sph(0.1 * s.arms), body, side * 0.44 * s.w, 0.5 * s.h, 0.3)
    }
    add(sph(0.2 * s.head), s.skull ? mat('#d8d3c0') : body, 0, 1.2 * s.h, 0.02)
    eyes(1.22 * s.h, 0.17 * s.head, 0.075 * s.head)
    if (s.horns) for (const side of [-1, 1]) { const h = add(cone(0.05 * s.head, 0.26), mat('#cfc7b0'), side * 0.15 * s.head, 1.42 * s.h, 0); h.rotation.z = -side * 0.5 }
    if (s.tusks) for (const side of [-1, 1]) { const h = add(cone(0.02, 0.1), mat('#e8e2cc'), side * 0.07, 1.12 * s.h, 0.17 * s.head); h.rotation.x = Math.PI }
    if (s.wings) for (const side of [-1, 1]) { const w = add(new THREE.ConeGeometry(0.28, 0.7, 3), mat('#3a0f18'), side * 0.5, 0.95 * s.h, -0.2, 1, 1, 0.2); w.rotation.z = side * 1.1 }
    if (s.tail) { const t = add(cone(0.05, 0.5), body, 0, 0.35, -0.3); t.rotation.x = -1.2 }
  }
  const beast = (len: number, h: number, snout: number, tail = true, scale = 1) => {
    add(sph(0.3), body, 0, h, 0, 1.3 * len, 0.85, 0.85)
    add(sph(0.2), body, 0.42 * len, h + 0.1, 0, 1, 0.9, 0.9)
    add(cone(0.1, snout), body, 0.58 * len + snout * 0.3, h + 0.07, 0).rotation.z = -Math.PI / 2
    eyes(h + 0.18, 0.15, 0.07, 0.03)
    for (const [x, z] of [[-0.25, -0.14], [-0.25, 0.14], [0.2, -0.14], [0.2, 0.14]] as const) add(cyl(0.05, 0.04, h), dark, x * len, h * 0.5, z)
    for (const side of [-1, 1]) add(cone(0.05, 0.14), body, 0.38 * len, h + 0.35, side * 0.1)
    if (tail) { const t = add(cone(0.05, 0.55 * scale), body, -0.45 * len, h + 0.1, 0); t.rotation.z = 1.2 }
  }

  switch (kind) {
    case 'slime': {
      add(sph(0.42), mat('#3fae8c', { opacity: 0.78, rough: 0.2 }), 0, 0.34, 0, 1.15, 0.8, 1.15)
      add(sph(0.12), dark, 0.0, 0.3, 0.1)
      eyes(0.42, 0.36, 0.13, 0.05)
      break
    }
    case 'mushroom': {
      add(cyl(0.12, 0.16, 0.45), mat('#e8dcc8'), 0, 0.22, 0)
      add(new THREE.SphereGeometry(0.4, 20, 12, 0, Math.PI * 2, 0, Math.PI / 2), body, 0, 0.45, 0, 1, 0.9, 1)
      for (const [x, z] of [[0.15, 0.2], [-0.2, 0.1], [0.05, -0.25]] as const) add(sph(0.05), mat('#f2e8d8'), x, 0.7, z)
      eyes(0.3, 0.12, 0.06, 0.03)
      break
    }
    case 'rat': beast(0.8, 0.22, 0.2, true, 1.2); break
    case 'wolf': beast(1.2, 0.5, 0.26); break
    case 'reptile': beast(1.5, 0.28, 0.3, true, 1.6); break
    case 'bat': {
      add(sph(0.18), body, 0, 0.9, 0, 1, 1.15, 1)
      for (const side of [-1, 1]) { const w = add(new THREE.ConeGeometry(0.4, 0.8, 3), mat('#201a33'), side * 0.45, 0.95, 0, 1, 1, 0.12); w.rotation.z = side * 1.45 }
      eyes(0.95, 0.15, 0.06, 0.03)
      for (const side of [-1, 1]) add(cone(0.04, 0.12), body, side * 0.1, 1.12, 0)
      break
    }
    case 'dragon': {
      add(sph(0.38), body, 0, 0.6, 0, 1.5, 0.9, 0.9)
      add(sph(0.2), body, 0.65, 0.95, 0)
      add(cone(0.1, 0.3), body, 0.9, 0.9, 0).rotation.z = -Math.PI / 2
      eyes(1.03, 0.16, 0.07, 0.035)
      for (const side of [-1, 1]) {
        const w = add(new THREE.ConeGeometry(0.5, 1.0, 3), mat('#5a1c18'), side * 0.2, 1.05, side * 0.55, 1, 1, 0.1); w.rotation.set(side * 0.4, 0, side * 0.2)
        add(cone(0.05, 0.22), mat('#d8c8a0'), 0.62, 1.2, side * 0.12)
      }
      for (const [x, z] of [[-0.3, -0.2], [-0.3, 0.2], [0.3, -0.2], [0.3, 0.2]] as const) add(cyl(0.07, 0.06, 0.4), dark, x, 0.2, z)
      const t = add(cone(0.12, 0.9), body, -0.85, 0.55, 0); t.rotation.z = 1.35
      break
    }
    case 'spider': {
      add(sph(0.3), body, 0, 0.42, -0.1, 1, 0.8, 1.2)
      add(sph(0.18), body, 0, 0.45, 0.3)
      eyes(0.5, 0.45, 0.07, 0.03); eyes(0.43, 0.46, 0.04, 0.02)
      for (let i = 0; i < 8; i++) {
        const side = i % 2 ? 1 : -1, z = 0.22 - Math.floor(i / 2) * 0.17
        const leg = add(cyl(0.025, 0.02, 0.6), dark, side * 0.34, 0.28, z)
        leg.rotation.z = side * 0.9
      }
      break
    }
    case 'undead': biped({ w: 0.8, h: 1, head: 1, arms: 0.55, skull: true }); break
    case 'fey': biped({ w: 0.6, h: 0.85, head: 0.9, arms: 0.5, wings: true }); break
    case 'golem': biped({ w: 1.3, h: 1.05, head: 0.8, arms: 1.7 }); break
    case 'giant': biped({ w: 1.25, h: 1.3, head: 0.85, arms: 1.4 }); break
    case 'minotaur': biped({ w: 1.1, h: 1.1, head: 1.1, arms: 1.2, horns: true }); break
    case 'demon': biped({ w: 1.0, h: 1.15, head: 1, arms: 1, horns: true, wings: true, tail: true }); break
    case 'imp': biped({ w: 0.55, h: 0.7, head: 1.1, arms: 0.6, horns: true, tail: true }); break
    default: biped({ w: 0.95, h: 1, head: 1, arms: 1, tusks: true })
  }
  g.traverse((o) => { o.castShadow = false })
  if (boss) {
    const crown = new THREE.Mesh(new THREE.TorusGeometry(0.16, 0.025, 8, 5), mat('#facc15', { glow: '#b45309', metal: 0.8 }))
    crown.rotation.x = Math.PI / 2
    crown.position.y = 1.9
    crown.name = 'crown'
    g.add(crown)
  }
  return { group: g, mats, bodyMat: body }
}

const HERO_X = -2.1

function Monster({ unit, x, defeated, enraged, struckAt, actAt }: { unit: Unit; x: number; defeated: boolean; enraged: boolean; struckAt: React.RefObject<Map<string, number>>; actAt: React.RefObject<Map<string, number>> }) {
  const kind = monsterKind(unit.key)
  const procedural = useMemo(() => buildMonster(kind, unit.rank, unit.boss), [kind, unit.rank, unit.boss])
  const [inst, setInst] = useState<MonsterInstance | null>(null)
  const ref = useRef<THREE.Group>(null)
  const death = useRef(0)
  const lastHit = useRef(-9)
  const lastAct = useRef(-9)
  const diedPlayed = useRef(false)
  const size = unit.boss ? 1.5 : 1
  const accent = rankColor(unit.rank ?? (unit.boss ? 'A' : 'E'))

  useEffect(() => {
    let alive = true
    let made: MonsterInstance | null = null
    loadMonster(modelFile(kind, unit.boss)).then((asset) => {
      if (!alive) return
      made = new MonsterInstance(asset, unit.boss ? 1.5 : 1.15)
      setInst(made)
    }).catch(() => {})
    return () => { alive = false; made?.dispose(); setInst(null) }
  }, [kind, unit.boss])
  useEffect(() => () => { procedural.mats.forEach((m) => m.dispose()); procedural.group.traverse((o) => { (o as THREE.Mesh).geometry?.dispose?.() }) }, [procedural])

  useFrame(({ clock }, dt) => {
    const g = ref.current
    if (!g) return
    const now = clock.elapsedTime
    const bob = inst ? 0 : Math.sin(now * 2.2 + x) * 0.025
    const struck = struckAt.current.get(unit.id) ?? -9
    const acted = actAt.current.get(unit.id) ?? -9
    const hit = now - struck
    const act = now - acted
    if (inst) {
      if (struck !== lastHit.current && hit >= 0 && hit < 0.5) { lastHit.current = struck; if (!defeated) inst.play('HitReact') }
      if (acted !== lastAct.current && act >= 0 && act < 0.5) { lastAct.current = acted; inst.play('Punch') }
      if (defeated && !diedPlayed.current) { diedPlayed.current = true; inst.play('Death') }
      inst.update(dt)
    }
    let px = x
    if (hit < 0.35) px += 0.2 * (1 - hit / 0.35)
    if (act < 0.45) px -= Math.sin((act / 0.45) * Math.PI) * 1.0
    g.position.set(px, bob, 0)
    death.current = THREE.MathUtils.lerp(death.current, defeated ? 1 : 0, inst ? 0.035 : 0.12)
    const shrink = inst ? Math.max(0, death.current - 0.55) / 0.45 : death.current
    g.scale.setScalar(Math.max(0.001, (inst ? 1 : size) * (1 - shrink * 0.95)))
    if (!inst) { g.rotation.z = death.current * 1.2; g.position.y -= death.current * 0.25 }
    const flash = hit < 0.25 ? 1 - hit / 0.25 : 0
    const mats = inst ? inst.mats : [procedural.bodyMat]
    for (const m of mats) {
      if (flash > 0 || enraged) {
        m.emissive.set(enraged ? '#ff5a1f' : '#ff2a2a')
        m.emissiveIntensity = flash * 1.2 + (enraged ? 0.3 + Math.sin(now * 8) * 0.12 : 0)
      } else {
        // a faint rank-coloured glow ties the bright cartoon models to the dark scene
        m.emissive.set(accent)
        m.emissiveIntensity = 0.16
      }
    }
    const crown = g.getObjectByName('crown')
    if (crown) crown.rotation.z = now
  })
  return (
    <group ref={ref} position={[x, 0, 0]}>
      <mesh rotation={[-Math.PI / 2, 0, 0]} position={[0, 0.02, 0]}>
        <ringGeometry args={[unit.boss ? 0.7 : 0.45, unit.boss ? 0.76 : 0.5, 40]} />
        <meshBasicMaterial color={accent} transparent opacity={defeated ? 0 : 0.55} />
      </mesh>
      <group rotation={[0, -Math.PI / 2, 0]}>
        <primitive object={inst ? inst.root : procedural.group} />
        {inst && unit.boss && (
          <mesh name="crown" position={[0, 1.95, 0]} rotation={[Math.PI / 2, 0, 0]}>
            <torusGeometry args={[0.18, 0.03, 8, 5]} />
            <meshStandardMaterial color="#facc15" emissive="#b45309" emissiveIntensity={1} metalness={0.8} roughness={0.3} />
          </mesh>
        )}
      </group>
    </group>
  )
}

function Stage(props: BattleStageProps) {
  const appearance = useMemo(() => applyGear(props.appearance, props.gear), [props.appearance, props.gear])
  const struckAt = useRef(new Map<string, number>())
  const actAt = useRef(new Map<string, number>())
  const heroHit = useRef(-9)
  const clockRef = useRef(0)
  const heroRef = useRef<THREE.Group>(null)
  const pending = useRef<CombatEvent | null>(null)
  useEffect(() => { pending.current = props.event }, [props.event, props.tick])
  const xs = props.units.map((_, i) => 0.6 + i * 1.2)

  useFrame(({ clock }) => {
    clockRef.current = clock.elapsedTime
    const e = pending.current
    if (e) {
      pending.current = null
      const now = clock.elapsedTime
      if (e.actor === 'hero') {
        actAt.current.set('hero', now)
        if (e.action === 'Attack' || e.action === 'Skill') struckAt.current.set(e.target, now + 0.18)
      } else if (e.action === 'Attack' || e.action === 'Skill') {
        actAt.current.set(e.actor, now)
        if (e.target === 'hero') heroHit.current = now + 0.18
      }
    }
    const g = heroRef.current
    if (g) {
      const now = clock.elapsedTime
      const act = now - (actAt.current.get('hero') ?? -9)
      const hit = now - heroHit.current
      let x = HERO_X
      if (act < 0.5) x += Math.sin((act / 0.5) * Math.PI) * 1.5
      if (hit > 0 && hit < 0.3) x -= 0.18 * (1 - hit / 0.3)
      g.position.set(x, 0, 0)
    }
  })

  return (
    <>
      <color attach="background" args={['#050a16']} />
      <fog attach="fog" args={['#050a16', 7, 15]} />
      <ambientLight intensity={0.95} />
      <hemisphereLight args={['#bfdbfe', '#0f172a', 0.5]} />
      <directionalLight position={[2, 5, 4]} intensity={1.5} />
      <pointLight position={[3, 1.6, 1.5]} intensity={5} color={rankColor(props.units[0]?.rank ?? 'E')} />
      <pointLight position={[-3, 1.2, 1.5]} intensity={4} color={props.visual.auraColor} />
      <mesh rotation={[-Math.PI / 2, 0, 0]} position={[0.5, 0, 0]}>
        <circleGeometry args={[6, 48]} />
        <meshStandardMaterial color="#0b1424" roughness={0.9} />
      </mesh>
      <mesh rotation={[-Math.PI / 2, 0, 0]} position={[0.5, 0.01, 0]}>
        <ringGeometry args={[3.6, 3.7, 64]} />
        <meshBasicMaterial color={props.visual.auraColor} transparent opacity={0.5} />
      </mesh>
      <group ref={heroRef} position={[HERO_X, 0, 0]}>
        <group rotation={[0, Math.PI / 2, 0]}>
          <RealisticCharacter appearance={appearance} parts={props.parts} visual={props.visual} quality={props.quality} pose="fight" />
        </group>
      </group>
      {props.units.map((u, i) => (
        <Monster key={u.id} unit={u} x={xs[i]} defeated={props.defeated.includes(u.id)} enraged={props.enraged.includes(u.id)} struckAt={struckAt} actAt={actAt} />
      ))}
    </>
  )
}

/** The 3D arena of the battle replay: the hunter on the left, the wave on the right, lunges and hit flashes. */
export default function BattleStage(props: BattleStageProps) {
  const high = props.quality === 'high'
  return (
    <div className={props.className} role="img" aria-hidden>
      <Canvas dpr={high ? [1, 2] : [1, 1]} gl={{ antialias: high, powerPreference: high ? 'high-performance' : 'low-power' }}
        camera={{ fov: 34, position: [0.7, 1.25, 4.8], near: 0.1, far: 40 }} resize={{ offsetSize: true }}
        onCreated={({ camera }) => camera.lookAt(0.55, 0.85, 0)}>
        <Stage {...props} />
      </Canvas>
    </div>
  )
}
