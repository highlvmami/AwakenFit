import { Sparkles } from '@react-three/drei'
import { useFrame } from '@react-three/fiber'
import { useRef } from 'react'
import * as THREE from 'three'
import type { VisualState } from '../features/character/types'
import type { Quality } from '../features/character/logic'

/**
 * K2 aura in the rank colour, brighter with END (H2). S rank gets a dark core with a purple edge.
 * Additive and transparent, so it costs one draw call in light mode.
 */
export function Aura({ visual, quality, height }: { visual: VisualState; quality: Quality; height: number }) {
  const outer = useRef<THREE.Mesh>(null)
  const strength = 0.1 + 0.25 * visual.glow
  const isS = visual.rank === 'S'
  useFrame((s) => {
    if (!outer.current) return
    const p = 1 + Math.sin(s.clock.elapsedTime * 2) * 0.03
    outer.current.scale.set(p, 1 + (p - 1) * 0.5, p)
    ;(outer.current.material as THREE.MeshBasicMaterial).opacity = strength * (0.85 + Math.sin(s.clock.elapsedTime * 3) * 0.15)
  })
  return (
    <group position={[0, height / 2, 0]}>
      {isS && (
        <mesh>
          <capsuleGeometry args={[0.42, height * 0.75, 4, 12]} />
          <meshBasicMaterial color="#000000" transparent opacity={0.35} depthWrite={false} />
        </mesh>
      )}
      <mesh ref={outer}>
        <capsuleGeometry args={[0.5, height * 0.8, 4, quality === 'low' ? 10 : 20]} />
        <meshBasicMaterial color={visual.auraColor} transparent opacity={strength} blending={THREE.AdditiveBlending} depthWrite={false} side={THREE.BackSide} />
      </mesh>
      {quality === 'high' && (
        <Sparkles count={Math.round(20 + 40 * visual.glow)} scale={[1.2, height * 1.1, 1.2]} size={2.5} speed={0.5} color={visual.auraColor} opacity={0.8} />
      )}
    </group>
  )
}

/** H2 — AGI shows as streaks circling the legs. */
export function SpeedLines({ speed, quality }: { speed: number; quality: Quality }) {
  const group = useRef<THREE.Group>(null)
  const count = quality === 'low' ? 4 : 8
  useFrame((_, dt) => {
    if (group.current) group.current.rotation.y += dt * (2 + speed * 6)
  })
  if (speed <= 0.02) return null
  return (
    <group ref={group}>
      {Array.from({ length: count }, (_, i) => {
        const a = (i / count) * Math.PI * 2
        const y = 0.15 + (i % 4) * 0.22
        return (
          <mesh key={i} position={[Math.cos(a) * 0.45, y, Math.sin(a) * 0.45]} rotation={[0, -a, 0]}>
            <boxGeometry args={[0.005, 0.01, 0.25 + speed * 0.3]} />
            <meshBasicMaterial color="#e0f2fe" transparent opacity={0.25 + speed * 0.5} blending={THREE.AdditiveBlending} depthWrite={false} />
          </mesh>
        )
      })}
    </group>
  )
}

/** K1 — sweat drops for a while after a workout. */
export function Sweat({ height }: { height: number }) {
  const drops = useRef<THREE.Group>(null)
  useFrame((_, dt) => {
    drops.current?.children.forEach((d, i) => {
      d.position.y -= dt * (0.15 + i * 0.03)
      if (d.position.y < height * 0.78) d.position.y = height * 0.98
    })
  })
  return (
    <group ref={drops}>
      {[[-0.1, 0.12], [0.11, 0.1], [0.06, 0.13], [-0.13, 0.04], [0.14, 0.02]].map(([x, z], i) => (
        <mesh key={i} position={[x, height * (0.8 + i * 0.04), z]} scale={[1, 1.6, 1]}>
          <sphereGeometry args={[0.012, 6, 6]} />
          <meshStandardMaterial color="#bae6fd" transparent opacity={0.85} roughness={0.05} metalness={0.2} />
        </mesh>
      ))}
    </group>
  )
}
