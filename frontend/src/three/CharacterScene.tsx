import { ContactShadows, OrbitControls } from '@react-three/drei'
import { Canvas, useThree } from '@react-three/fiber'
import { useEffect, useMemo, useRef } from 'react'
import * as THREE from 'three'
import type { OrbitControls as OrbitControlsImpl } from 'three-stdlib'
import type { CharacterAppearance, Part, VisualState } from '../features/character/types'
import { CAMERA_PRESETS, resolveParts, type CameraPreset, type Quality } from '../features/character/logic'
import { Backdrop } from './Backdrop'
import { characterHeight } from './CharacterModel'
import { RealisticCharacter } from './RealisticCharacter'
import { Aura, SpeedLines, Sweat } from './Effects'
import { Companion } from './Companion'
import { applyGear } from '../features/economy/logic'
import type { CompanionLook, LookOverride } from '../features/economy/types'

export type CaptureFn = (width: number, height: number) => string

export interface CharacterSceneProps {
  appearance: CharacterAppearance
  parts: Part[]
  visual: VisualState
  quality: Quality
  camera?: CameraPreset
  /** Rotate and zoom with mouse or fingers. */
  interactive?: boolean
  autoRotate?: boolean
  pose?: string
  expression?: string
  /** Photo mode background override (part key). */
  background?: string
  still?: boolean
  onCapture?: (capture: CaptureFn) => void
  className?: string
  label?: string
  /** Stage 7 — worn gear and cosmetics (slot → look) drawn over the appearance, and the pet beside the character. */
  gear?: Record<string, LookOverride> | null
  companion?: CompanionLook | null
}

/** Moves the camera when the preset changes, keeping orbit controls in sync. */
function CameraRig({ preset, controls }: { preset: CameraPreset; controls: React.RefObject<OrbitControlsImpl | null> }) {
  const camera = useThree((s) => s.camera)
  useEffect(() => {
    const p = CAMERA_PRESETS[preset]
    camera.position.set(...(p.position as [number, number, number]))
    const target = new THREE.Vector3(...(p.target as [number, number, number]))
    camera.lookAt(target)
    if (controls.current) {
      controls.current.target.copy(target)
      controls.current.update()
    }
  }, [preset, camera, controls])
  return null
}

/** K6 — renders one frame at the requested size and returns it as a PNG data URL. */
function Capture({ onCapture }: { onCapture?: (fn: CaptureFn) => void }) {
  const { gl, scene, camera } = useThree()
  useEffect(() => {
    if (!onCapture) return
    onCapture((width, height) => {
      const size = gl.getSize(new THREE.Vector2())
      const ratio = gl.getPixelRatio()
      const cam = camera as THREE.PerspectiveCamera
      const aspect = cam.aspect
      gl.setPixelRatio(1)
      gl.setSize(width, height, false)
      cam.aspect = width / height
      cam.updateProjectionMatrix()
      gl.render(scene, cam)
      const url = gl.domElement.toDataURL('image/png')
      gl.setPixelRatio(ratio)
      gl.setSize(size.x, size.y, false)
      cam.aspect = aspect
      cam.updateProjectionMatrix()
      return url
    })
  }, [gl, scene, camera, onCapture])
  return null
}

/**
 * The 3D stage used by the editor, the profile showcase (C6) and photo mode (K6). Loaded lazily so three.js only
 * downloads when a character is on screen.
 */
export default function CharacterScene(props: CharacterSceneProps) {
  const { parts, visual, quality, camera = 'front', interactive = true, autoRotate = false, still } = props
  const appearance = useMemo(() => applyGear(props.appearance, props.gear), [props.appearance, props.gear])
  const controls = useRef<OrbitControlsImpl | null>(null)
  const height = characterHeight(appearance)
  const background = useMemo(() => {
    if (props.background) return parts.find((p) => p.key === props.background)
    return resolveParts(appearance, parts).single.background
  }, [props.background, appearance, parts])
  const high = quality === 'high'

  return (
    <div className={props.className} role="img" aria-label={props.label}>
      <Canvas
        shadows={high}
        dpr={high ? [1, 2] : [1, 1]}
        gl={{ antialias: high, preserveDrawingBuffer: !!props.onCapture, powerPreference: high ? 'high-performance' : 'low-power' }}
        camera={{ fov: 35, position: CAMERA_PRESETS[camera].position as unknown as [number, number, number], near: 0.1, far: 60 }}
        frameloop={still ? 'demand' : 'always'}
        // Measure layout size, not the on-screen box: windows open with a scale animation that would shrink the canvas.
        resize={{ offsetSize: true }}
      >
        <Backdrop part={background} quality={quality} />
        <ambientLight intensity={0.55} />
        <hemisphereLight args={['#bfdbfe', '#0f172a', 0.5]} />
        <directionalLight position={[2.5, 4, 3]} intensity={1.4} castShadow={high} shadow-mapSize={[1024, 1024]} />
        <pointLight position={[-2, 1.5, -1.5]} intensity={6} color={visual.auraColor} />
        <RealisticCharacter appearance={appearance} parts={parts} visual={visual} quality={quality} pose={props.pose} expression={props.expression} still={still} />
        {props.companion && <Companion look={props.companion} quality={quality} still={still} />}
        <Aura visual={visual} quality={quality} height={height} />
        <SpeedLines speed={visual.speed} quality={quality} />
        {visual.sweat && !still && <Sweat height={height} />}
        {high && <ContactShadows position={[0, 0.005, 0]} opacity={0.5} scale={4} blur={2.5} far={2} />}
        <OrbitControls ref={controls} makeDefault enabled={interactive} enablePan={false} minDistance={1} maxDistance={6}
          minPolarAngle={0.3} maxPolarAngle={Math.PI / 2 + 0.1} autoRotate={autoRotate} autoRotateSpeed={1.2} />
        <CameraRig preset={camera} controls={controls} />
        <Capture onCapture={props.onCapture} />
      </Canvas>
    </div>
  )
}
