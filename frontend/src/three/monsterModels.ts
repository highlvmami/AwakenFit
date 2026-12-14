import * as THREE from 'three'
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js'
import { clone as cloneSkinned } from 'three/examples/jsm/utils/SkeletonUtils.js'
import type { MonsterKind } from '../design/MonsterArt'

/**
 * Ready-made animated monsters (CC0 low-poly set) for each silhouette. Bosses use a second model where one fits.
 * The procedural creatures in BattleStage stay as the fallback if a file cannot load.
 */
export const MONSTER_MODEL: Record<MonsterKind, { normal: string; boss?: string }> = {
  slime: { normal: 'X_Slime', boss: 'Blob_GreenSpikyBlob' },
  mushroom: { normal: 'Blob_Mushnub', boss: 'Big_MushroomKing' },
  rat: { normal: 'Blob_Cat' },
  wolf: { normal: 'Blob_Dog' },
  bat: { normal: 'X_Bat', boss: 'Flying_Goleling' },
  humanoid: { normal: 'Big_Orc', boss: 'Big_Orc_Skull' },
  undead: { normal: 'X_Skeleton', boss: 'Flying_Ghost_Skull' },
  reptile: { normal: 'Big_Dino' },
  spider: { normal: 'Flying_Hywirl' },
  fey: { normal: 'Blob_Wizard' },
  golem: { normal: 'Big_Tribal' },
  minotaur: { normal: 'Big_Alien', boss: 'Big_Monkroose' },
  giant: { normal: 'Big_Yeti' },
  demon: { normal: 'Big_Demon', boss: 'Big_BlueDemon' },
  dragon: { normal: 'Flying_Dragon_Evolved' },
  imp: { normal: 'Flying_Demon' },
}

export interface MonsterAsset { scene: THREE.Group; clips: THREE.AnimationClip[]; height: number }
const cache = new Map<string, Promise<MonsterAsset>>()

export function modelFile(kind: MonsterKind, boss: boolean) {
  const m = MONSTER_MODEL[kind]
  return boss && m.boss ? m.boss : m.normal
}

export function loadMonster(file: string): Promise<MonsterAsset> {
  let p = cache.get(file)
  if (!p) {
    p = new GLTFLoader().loadAsync(`/models/monsters/${file}.glb`).then((g) => {
      const box = new THREE.Box3().setFromObject(g.scene)
      return { scene: g.scene, clips: g.animations, height: Math.max(0.01, box.max.y - box.min.y) }
    })
    cache.set(file, p)
    p.catch(() => cache.delete(file))
  }
  return p
}

/** One animated instance of a loaded monster, scaled to a target height and standing on the floor. */
export class MonsterInstance {
  readonly root = new THREE.Group()
  readonly mats: THREE.MeshStandardMaterial[] = []
  private mixer: THREE.AnimationMixer
  private actions = new Map<string, THREE.AnimationAction>()
  private idle: THREE.AnimationAction | null = null

  constructor(asset: MonsterAsset, targetHeight: number) {
    const model = cloneSkinned(asset.scene)
    model.scale.setScalar(targetHeight / asset.height)
    const box = new THREE.Box3().setFromObject(model)
    model.position.y = -box.min.y
    model.traverse((o) => {
      const m = o as THREE.Mesh
      if (!m.isMesh) return
      m.frustumCulled = false
      const mat = (m.material as THREE.MeshStandardMaterial).clone()
      mat.color.multiplyScalar(0.82)
      mat.roughness = Math.max(mat.roughness, 0.75)
      m.material = mat
      this.mats.push(mat)
    })
    this.root.add(model)
    this.mixer = new THREE.AnimationMixer(model)
    for (const c of asset.clips) this.actions.set(c.name, this.mixer.clipAction(c))
    this.idle = this.actions.get('Idle') ?? null
    this.idle?.play()
  }

  /** Plays a one-shot clip (Punch, HitReact) and returns to idle; Death stays on its last frame. */
  play(name: 'Punch' | 'HitReact' | 'Death') {
    const a = this.actions.get(name)
    if (!a) return
    a.reset().setLoop(name === 'Death' ? THREE.LoopOnce : THREE.LoopOnce, 1)
    a.clampWhenFinished = true
    a.fadeIn(0.08).play()
    if (name !== 'Death') {
      const back = () => { a.fadeOut(0.15); this.mixer.removeEventListener('finished', onDone) }
      const onDone = (e: { action: THREE.AnimationAction }) => { if (e.action === a) back() }
      this.mixer.addEventListener('finished', onDone)
    } else this.idle?.fadeOut(0.1)
  }

  update(dt: number) { this.mixer.update(dt) }
  dispose() { this.mixer.stopAllAction(); for (const m of this.mats) m.dispose() }
}
