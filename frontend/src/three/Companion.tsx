import { useFrame } from '@react-three/fiber'
import { useRef } from 'react'
import * as THREE from 'three'
import type { CompanionLook } from '../features/economy/types'
import type { Quality } from '../features/character/logic'

/**
 * C5 — the pet beside the character. Built from primitives like the character; flyers (owl, drake) hover at shoulder
 * height, walkers stand at the feet. It grows a little with its level.
 */
export function Companion({ look, quality, still }: { look: CompanionLook; quality: Quality; still?: boolean }) {
  const root = useRef<THREE.Group>(null)
  const wingL = useRef<THREE.Mesh>(null)
  const wingR = useRef<THREE.Mesh>(null)
  const seg = quality === 'low' ? 6 : 12
  const flyer = look.shape === 'owl' || look.shape === 'drake'
  const baseY = flyer ? 1.35 : 0
  const scale = 1 + Math.min(look.level, 30) * 0.012
  const c = look.color
  const dark = new THREE.Color(c).multiplyScalar(0.55).getStyle()

  useFrame((state) => {
    if (still || !root.current) return
    const t = state.clock.elapsedTime
    if (flyer) root.current.position.y = baseY + Math.sin(t * 2) * 0.06
    else if (look.shape === 'slime') root.current.scale.set(scale * (1 + Math.sin(t * 4) * 0.06), scale * (1 - Math.sin(t * 4) * 0.08), scale)
    root.current.rotation.y = -0.5 + Math.sin(t * 0.6) * 0.15
    const flap = Math.sin(t * 9) * 0.5
    if (wingL.current) wingL.current.rotation.z = 0.3 + flap
    if (wingR.current) wingR.current.rotation.z = -0.3 - flap
  })

  const m = (color: string, glow = 0) => <meshStandardMaterial color={color} roughness={0.7} emissive={glow ? color : '#000000'} emissiveIntensity={glow} />
  const eyes = (y: number, z: number, x = 0.035, r = 0.018, color = '#f8fafc') => [1, -1].map((s) => (
    <mesh key={s} position={[s * x, y, z]}><sphereGeometry args={[r, 6, 6]} />{m(color, 0.6)}</mesh>
  ))

  return (
    <group ref={root} position={[0.72, baseY, 0.15]} scale={scale}>
      {look.shape === 'slime' && (
        <>
          <mesh position={[0, 0.1, 0]} scale={[1, 0.75, 1]} castShadow>
            <sphereGeometry args={[0.14, seg, seg]} /><meshStandardMaterial color={c} transparent opacity={0.85} roughness={0.15} emissive={c} emissiveIntensity={0.25} />
          </mesh>
          {eyes(0.14, 0.12, 0.045, 0.02, '#0f172a')}
        </>
      )}
      {look.shape === 'owl' && (
        <>
          <mesh castShadow><sphereGeometry args={[0.09, seg, seg]} />{m(c)}</mesh>
          <mesh position={[0, 0.1, 0]}><sphereGeometry args={[0.07, seg, seg]} />{m(c)}</mesh>
          {eyes(0.11, 0.06, 0.03, 0.022, '#facc15')}
          <mesh position={[0, 0.09, 0.07]} rotation={[Math.PI / 2, 0, 0]}><coneGeometry args={[0.012, 0.03, 4]} />{m('#f59e0b')}</mesh>
          <mesh ref={wingL} position={[0.08, 0.01, 0]}><boxGeometry args={[0.12, 0.02, 0.07]} />{m(dark)}</mesh>
          <mesh ref={wingR} position={[-0.08, 0.01, 0]}><boxGeometry args={[0.12, 0.02, 0.07]} />{m(dark)}</mesh>
        </>
      )}
      {(look.shape === 'cat' || look.shape === 'wolf' || look.shape === 'bear' || look.shape === 'fox') && (() => {
        const big = look.shape === 'bear' ? 1.9 : look.shape === 'wolf' ? 1.5 : look.shape === 'fox' ? 1.2 : 1
        return (
          <group scale={big}>
            <mesh position={[0, 0.12, 0]} rotation={[Math.PI / 2, 0, 0]} castShadow><capsuleGeometry args={[0.055, 0.14, 4, seg]} />{m(c)}</mesh>
            {[[0.04, 0.07], [-0.04, 0.07], [0.04, -0.07], [-0.04, -0.07]].map(([x, z], i) => (
              <mesh key={i} position={[x, 0.04, z]}><cylinderGeometry args={[0.015, 0.015, 0.09, 6]} />{m(dark)}</mesh>
            ))}
            <mesh position={[0, 0.2, 0.12]}><sphereGeometry args={[0.06, seg, seg]} />{m(c)}</mesh>
            {(look.shape === 'wolf' || look.shape === 'fox') && <mesh position={[0, 0.18, 0.18]} rotation={[Math.PI / 2, 0, 0]}><coneGeometry args={[0.03, 0.07, 6]} />{m(c)}</mesh>}
            {look.shape === 'bear'
              ? [1, -1].map((s) => <mesh key={s} position={[s * 0.04, 0.255, 0.1]}><sphereGeometry args={[0.02, 8, 8]} />{m(dark)}</mesh>)
              : [1, -1].map((s) => <mesh key={s} position={[s * 0.035, 0.26, 0.11]}><coneGeometry args={[0.018, 0.045, 4]} />{m(dark)}</mesh>)}
            {look.shape === 'bear' && <mesh position={[0, 0.185, 0.175]}><sphereGeometry args={[0.025, 8, 8]} />{m('#d6b48c')}</mesh>}
            {eyes(0.215, 0.17, 0.025, 0.012, look.shape === 'wolf' ? '#38bdf8' : '#a3e635')}
            <mesh position={[0, 0.17, -0.14]} rotation={[-0.8, 0, 0]}><capsuleGeometry args={[look.shape === 'fox' ? 0.022 : 0.012, look.shape === 'fox' ? 0.16 : 0.12, 4, 6]} />{m(look.shape === 'fox' ? '#fde68a' : c)}</mesh>
          </group>
        )
      })()}
      {look.shape === 'drake' && (
        <>
          <mesh rotation={[Math.PI / 2.4, 0, 0]} castShadow><capsuleGeometry args={[0.06, 0.12, 4, seg]} />{m(c)}</mesh>
          <mesh position={[0, 0.08, 0.1]}><sphereGeometry args={[0.055, seg, seg]} />{m(c)}</mesh>
          {[1, -1].map((s) => <mesh key={s} position={[s * 0.03, 0.13, 0.08]} rotation={[-0.5, 0, s * -0.3]}><coneGeometry args={[0.01, 0.05, 4]} />{m('#fde68a')}</mesh>)}
          {eyes(0.09, 0.15, 0.025, 0.012, '#fde047')}
          <mesh ref={wingL} position={[0.09, 0.04, -0.02]}><boxGeometry args={[0.16, 0.01, 0.1]} />{m(dark, 0.2)}</mesh>
          <mesh ref={wingR} position={[-0.09, 0.04, -0.02]}><boxGeometry args={[0.16, 0.01, 0.1]} />{m(dark, 0.2)}</mesh>
          <mesh position={[0, -0.06, -0.12]} rotation={[-1, 0, 0]}><coneGeometry args={[0.025, 0.14, 6]} />{m(c)}</mesh>
        </>
      )}
    </group>
  )
}
