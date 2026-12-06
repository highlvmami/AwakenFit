import { Stars } from '@react-three/drei'
import { useFrame } from '@react-three/fiber'
import { useRef } from 'react'
import * as THREE from 'three'
import type { Part } from '../features/character/types'
import type { Quality } from '../features/character/logic'

/** K7 — 3D backdrop for a background part: gradient, stars, gate, city or pillars. */
export function Backdrop({ part, quality }: { part: Part | undefined; quality: Quality }) {
  const base = part?.color ?? '#0b1a33'
  const glow = part?.color2 ?? '#38bdf8'
  const shape = part?.shape ?? 'gradient'
  const ring = useRef<THREE.Mesh>(null)
  useFrame((_, dt) => {
    if (ring.current) ring.current.rotation.z += dt * 0.3
  })
  return (
    <group>
      <color attach="background" args={[base]} />
      <fog attach="fog" args={[base, 6, 16]} />
      {/* floor disc with a soft glow under the feet */}
      <mesh rotation={[-Math.PI / 2, 0, 0]} receiveShadow>
        <circleGeometry args={[6, 48]} />
        <meshStandardMaterial color={base} roughness={1} />
      </mesh>
      <mesh rotation={[-Math.PI / 2, 0, 0]} position={[0, 0.002, 0]}>
        <ringGeometry args={[0.55, 0.62, 48]} />
        <meshBasicMaterial color={glow} transparent opacity={0.6} />
      </mesh>
      {shape === 'gradient' && (
        <mesh position={[0, 2, -4]}>
          <circleGeometry args={[3.5, 48]} />
          <meshBasicMaterial color={glow} transparent opacity={0.12} />
        </mesh>
      )}
      {shape === 'stars' && <Stars radius={30} depth={20} count={quality === 'low' ? 800 : 3000} factor={3} fade speed={0.5} />}
      {shape === 'gate' && (
        <group position={[0, 1.6, -3]}>
          <mesh ref={ring}>
            <torusGeometry args={[1.7, 0.08, 12, 64]} />
            <meshBasicMaterial color={glow} />
          </mesh>
          <mesh>
            <circleGeometry args={[1.65, 48]} />
            <meshBasicMaterial color={glow} transparent opacity={0.18} />
          </mesh>
        </group>
      )}
      {shape === 'city' && (
        <group position={[0, 0, -5]}>
          {Array.from({ length: 14 }, (_, i) => {
            const x = -6.5 + i
            const hgt = 1.5 + ((i * 37) % 7) * 0.5
            return (
              <group key={i} position={[x, hgt / 2, -((i * 13) % 3)]}>
                <mesh><boxGeometry args={[0.8, hgt, 0.8]} /><meshStandardMaterial color="#020617" /></mesh>
                {quality === 'high' && Array.from({ length: Math.floor(hgt * 2) }, (_, w) => (
                  <mesh key={w} position={[((w % 2) - 0.5) * 0.3, -hgt / 2 + 0.3 + w * 0.25, 0.41]}>
                    <planeGeometry args={[0.1, 0.08]} />
                    <meshBasicMaterial color={glow} transparent opacity={(w * 7 + i) % 3 === 0 ? 0.9 : 0.15} />
                  </mesh>
                ))}
              </group>
            )
          })}
        </group>
      )}
      {shape === 'pillars' && (
        <group>
          {[-2.4, -1.4, 1.4, 2.4].map((x) => (
            <mesh key={x} position={[x, 2, -2.5 - Math.abs(x) * 0.3]}>
              <cylinderGeometry args={[0.22, 0.26, 4, 12]} />
              <meshStandardMaterial color="#18181b" emissive={glow} emissiveIntensity={0.15} />
            </mesh>
          ))}
          <mesh position={[0, 2.2, -3.6]}>
            <planeGeometry args={[3, 4.4]} />
            <meshBasicMaterial color={glow} transparent opacity={0.15} />
          </mesh>
        </group>
      )}
    </group>
  )
}
