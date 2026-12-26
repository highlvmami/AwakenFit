import * as THREE from 'three'
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js'
import { clone as cloneSkinned } from 'three/examples/jsm/utils/SkeletonUtils.js'
import type { PoseAngles } from '../features/character/logic'

/**
 * The realistic character: a rigged, muscular base body (CC0 model files in /models/hero), hair pieces pinned to the
 * head bone, clothes cut out of the body mesh by skin weights (so they follow every pose) and gear parts on bones.
 * Pure three.js, no React, so it can be driven by react-three-fiber or a plain page.
 */

const BASE = '/models/hero/'
/** Average colour of the light skin texture; the skin tint is target / average. */
const TEX_AVG = new THREE.Color(0.647, 0.467, 0.341)

export type HairStyle = 'buzz' | 'parted' | 'long' | 'bun'
export type TorsoKind = 'bare' | 'tank' | 'shirt' | 'hoodie' | 'jacket' | 'armor' | 'cloak'
export type LegsKind = 'none' | 'shorts' | 'pants' | 'greaves'
export type FeetKind = 'none' | 'shoes' | 'boots'
export type HandsKind = 'none' | 'wraps' | 'gloves' | 'gauntlets'
export type HeadKind = 'none' | 'helmet' | 'hood' | 'band' | 'crown'
export type WeaponKind = 'none' | 'sword' | 'greatsword' | 'dagger' | 'axe' | 'staff'

export interface HeroLook {
  skin: string; hair: string; beardColor: string; hairStyle: HairStyle | null; beard: boolean
  height: number; width: number; shoulders: number; muscle: number
  torso: TorsoKind; torsoColor: string; accent: string
  legs: LegsKind; legsColor: string
  feet: FeetKind; feetColor: string
  hands: HandsKind; handsColor: string
  head: HeadKind; headColor: string; headAccent: string
  weapon: WeaponKind; weaponColor: string; weaponAccent: string; weaponGlow: number
  glow: number; aura: string; eyeGlow: number
}

interface Template { body: THREE.Group; hair: Partial<Record<HairStyle | 'beard' | 'brows', THREE.Object3D>>; height: number }

export type Gender = 'male' | 'female'
const tplPromises: Partial<Record<Gender, Promise<Template>>> = {}

function loadGltf(url: string) {
  return new GLTFLoader().loadAsync(url)
}

export function loadHeroTemplate(gender: Gender = 'male'): Promise<Template> {
  const cached = tplPromises[gender]
  if (cached) return cached
  const p = (async () => {
    const female = gender === 'female'
    const files: Record<string, string> = {
      buzz: female ? 'Hair_BuzzedFemale' : 'Hair_Buzzed', parted: 'Hair_SimpleParted', long: 'Hair_Long', bun: 'Hair_Buns', beard: 'Hair_Beard',
      brows: female ? 'Eyebrows_Female' : 'Eyebrows_Regular',
    }
    const [body, ...rest] = await Promise.all([loadGltf(`${BASE}${female ? 'body_female' : 'body_male'}.gltf`), ...Object.values(files).map((f) => loadGltf(`${BASE}${f}.gltf`))])
    const hair: Template['hair'] = {}
    Object.keys(files).forEach((k, i) => { hair[k as keyof Template['hair']] = rest[i].scene })
    const box = new THREE.Box3().setFromObject(body.scene)
    return { body: body.scene, hair, height: box.max.y - box.min.y }
  })()
  tplPromises[gender] = p
  p.catch(() => { delete tplPromises[gender] })
  return p
}

/** A ready-made costume model with its own animations (idle, sword idle, wave). */
export interface CostumeAsset { scene: THREE.Group; clips: THREE.AnimationClip[]; height: number }
const costumes = new Map<string, Promise<CostumeAsset>>()
export function loadCostume(name: string): Promise<CostumeAsset> {
  let p = costumes.get(name)
  if (!p) {
    p = loadGltf(`/models/costumes/${name}.glb`).then((g) => {
      const box = new THREE.Box3().setFromObject(g.scene)
      return { scene: g.scene, clips: g.animations, height: box.max.y - box.min.y }
    })
    costumes.set(name, p)
    p.catch(() => costumes.delete(name))
  }
  return p
}

export class CostumeHero {
  readonly root = new THREE.Group()
  private model: THREE.Object3D
  private mixer: THREE.AnimationMixer
  private actions = new Map<string, THREE.AnimationAction>()
  private current: THREE.AnimationAction | null = null
  constructor(asset: CostumeAsset, look: { height: number; skin: string; hair: string }) {
    const model = cloneSkinned(asset.scene)
    const s = (1.75 * look.height) / asset.height
    model.scale.setScalar(s)
    const box = new THREE.Box3().setFromObject(model)
    model.position.y = -box.min.y
    model.traverse((o) => {
      const m = o as THREE.Mesh
      if (!m.isMesh) return
      m.frustumCulled = false
      if (/pistol|gun|rifle/i.test(m.name)) { m.visible = false; return }
      const mat = (m.material as THREE.MeshStandardMaterial).clone()
      if (/^skin$/i.test(mat.name)) mat.color.set(look.skin)
      else if (/^hair$|eyebrow/i.test(mat.name)) mat.color.set(look.hair)
      m.material = mat
    })
    this.model = model
    this.root.add(model)
    this.mixer = new THREE.AnimationMixer(model)
    for (const c of asset.clips) this.actions.set(c.name, this.mixer.clipAction(c))
  }
  /** Puts the worn weapon, headgear and cape on the costume's own skeleton. */
  setGear(l: HeroLook) {
    const find = (n: string) => this.model.getObjectByName(THREE.PropertyBinding.sanitizeNodeName(n))
    const mat: MatFn = (c, o = {}) => new THREE.MeshStandardMaterial({ color: c, metalness: o.metal ?? 0, roughness: o.rough ?? 0.8, emissive: o.emissive ?? '#000000', emissiveIntensity: o.glow ?? 0, side: THREE.DoubleSide })
    this.model.updateMatrixWorld(true)
    const fit = (bone: THREE.Object3D, g: THREE.Object3D) => {
      const ws = bone.getWorldScale(new THREE.Vector3())
      g.scale.set(1 / ws.x, 1 / ws.y, 1 / ws.z)
      bone.add(g)
      this.gear.push(g)
    }
    const hand = find('Wrist.R'), head = find('Head'), chest = find('Chest')
    if (l.weapon !== 'none' && hand) {
      const g = weaponGroup(l, mat)
      const dir = (l.weapon === 'staff' ? new THREE.Vector3(0, 1, 0.12) : new THREE.Vector3(-0.1, 0.55, 0.83)).normalize()
      const q = new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 1, 0), dir)
      const bq = hand.getWorldQuaternion(new THREE.Quaternion())
      g.quaternion.copy(bq.invert().multiply(q))
      fit(hand, g)
    }
    if (l.head !== 'none' && head) {
      const g = headGroup(l, mat)
      fit(head, g)
    }
    this.extras(l, find, mat)
    if (l.torso === 'cloak' && chest) {
      const cape = new THREE.Mesh(new THREE.CylinderGeometry(0.2, 0.34, 1.05, 14, 1, true, Math.PI * 0.32, Math.PI * 1.36), mat(l.torsoColor, { rough: 0.9 }))
      cape.position.set(0, -0.3, -0.06)
      const g = new THREE.Group(); g.add(cape)
      fit(chest, g)
    }
  }
  private gear: THREE.Object3D[] = []

  /** Shoes, glove cuffs and pauldrons on top of the costume, placed from the costume's own bone positions. */
  private extras(l: HeroLook, find: (n: string) => THREE.Object3D | null | undefined, mat: MatFn) {
    const at = (bone: THREE.Object3D) => this.model.worldToLocal(bone.getWorldPosition(new THREE.Vector3()))
    const stick = (bone: THREE.Object3D, o: THREE.Object3D, pos: THREE.Vector3) => {
      o.position.copy(pos)
      this.model.add(o)
      this.model.updateMatrixWorld(true)
      bone.attach(o)
      this.gear.push(o)
      return o
    }
    for (const side of ['L', 'R'] as const) {
      const foot = find(`Foot.${side}`), toe = find(`PT.${side}`)
      if (l.feet !== 'none' && foot && toe) {
        const boots = l.feet === 'boots'
        const pf = at(foot), pt = at(toe)
        const dir = new THREE.Vector3(pt.x - pf.x, 0, pt.z - pf.z)
        const flat = dir.length() || 0.1
        dir.normalize()
        const yaw = Math.atan2(dir.x, dir.z)
        const base = Math.min(pf.y, pt.y) - 0.02
        const upper = mat(l.feetColor, { rough: 0.6, metal: boots ? 0.2 : 0 })
        const sole = new THREE.Mesh(new THREE.BoxGeometry(0.1, 0.03, flat + 0.2), mat('#14171c', { rough: 0.9 }))
        sole.rotation.y = yaw
        stick(foot, sole, new THREE.Vector3(pf.x + dir.x * (flat * 0.5 + 0.02), base + 0.015, pf.z + dir.z * (flat * 0.5 + 0.02)))
        const cap = new THREE.Mesh(new THREE.SphereGeometry(0.058, 14, 10), upper)
        cap.scale.set(1.05, 0.65, 1.3)
        cap.rotation.y = yaw
        stick(foot, cap, new THREE.Vector3(pf.x + dir.x * (flat + 0.02), base + 0.05, pf.z + dir.z * (flat + 0.02)))
        if (boots) stick(foot, new THREE.Mesh(new THREE.CylinderGeometry(0.07, 0.06, 0.16, 16), upper), new THREE.Vector3(pf.x, pf.y + 0.1, pf.z))
      }
      const wrist = find(`Wrist.${side}`), lower = find(`LowerArm.${side}`)
      if (l.hands !== 'none' && wrist && lower) {
        const pw = at(wrist), pl = at(lower)
        const axis = pl.clone().sub(pw).normalize()
        const gaunt = l.hands === 'gauntlets'
        const cuff = new THREE.Mesh(new THREE.CylinderGeometry(0.052, 0.046, gaunt ? 0.16 : 0.07, 16), gaunt ? mat(l.handsColor, { metal: 0.85, rough: 0.3 }) : mat(l.handsColor, { rough: 0.8 }))
        cuff.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), axis)
        stick(wrist, cuff, pw.clone().addScaledVector(axis, gaunt ? 0.07 : 0.03))
      }
      const sh = find(`UpperArm.${side}`)
      if (l.torso === 'armor' && sh) {
        const pad = new THREE.Mesh(new THREE.SphereGeometry(0.115, 18, 12, 0, Math.PI * 2, 0, Math.PI * 0.62), mat(l.torsoColor, { metal: 0.85, rough: 0.3 }))
        pad.scale.set(1.05, 0.8, 1.05)
        stick(sh, pad, at(sh).add(new THREE.Vector3(0, 0.04, 0)))
      }
    }
    const chest = find('Chest')
    if (l.torso === 'armor' && chest) {
      const plate = new THREE.Mesh(new THREE.CylinderGeometry(0.2, 0.18, 0.34, 18, 1, true, -Math.PI * 0.5, Math.PI), mat(l.torsoColor, { metal: 0.85, rough: 0.3 }))
      plate.rotation.y = Math.PI
      plate.scale.z = 0.75
      stick(chest, plate, at(chest).add(new THREE.Vector3(0, 0.02, 0.01)))
    }
    if (l.legs === 'greaves') {
      for (const side of ['L', 'R'] as const) {
        const lo = find(`LowerLeg.${side}`)
        if (lo) stick(lo, new THREE.Mesh(new THREE.CylinderGeometry(0.075, 0.062, 0.3, 14), mat(l.legsColor, { metal: 0.85, rough: 0.3 })), at(lo).add(new THREE.Vector3(0, -0.12, 0)))
      }
    }
  }
  update(dt: number, mood: 'Idle' | 'Tired' | 'Celebrate', pose: string | undefined) {
    const want = mood === 'Celebrate' || pose === 'victory' || pose === 'cheer' ? 'Wave' : pose === 'fight' ? 'Idle_Sword' : 'Idle_Neutral'
    const next = this.actions.get(want) ?? this.actions.get('Idle_Neutral') ?? [...this.actions.values()][0]
    if (next && next !== this.current) {
      next.reset().fadeIn(0.25).play()
      this.current?.fadeOut(0.25)
      this.current = next
    }
    this.mixer.update(dt)
  }
  dispose() { this.mixer.stopAllAction(); for (const g of this.gear) g.removeFromParent() }
}

type MatFn = (c: string, o?: { metal?: number; rough?: number; emissive?: string; glow?: number }) => THREE.Material

/** The held weapon, built along +Y from the grip. */
function weaponGroup(l: HeroLook, mat: MatFn): THREE.Group {
    const g = new THREE.Group()
    const col = mat(l.weaponColor, { metal: 0.3, rough: 0.35, emissive: l.weaponAccent, glow: l.weaponGlow * 0.3 })
    const acc = mat(l.weaponAccent, { metal: 0.4, rough: 0.6 })
    const blade = (len: number, width: number) => {
      const grip = new THREE.Mesh(new THREE.CylinderGeometry(0.016, 0.016, 0.14, 8), acc); grip.position.y = 0
      const guard = new THREE.Mesh(new THREE.BoxGeometry(width * 3.2, 0.024, 0.04), acc); guard.position.y = 0.08
      const bl = new THREE.Mesh(new THREE.BoxGeometry(width, len, 0.012), col); bl.position.y = 0.09 + len / 2
      const tip = new THREE.Mesh(new THREE.ConeGeometry(width * 0.5, width * 0.9, 4), col); tip.position.y = 0.09 + len + width * 0.4; tip.rotation.y = Math.PI / 4; tip.scale.z = 0.25
      g.add(grip, guard, bl, tip)
    }
    switch (l.weapon) {
      case 'sword': blade(0.62, 0.05); break
      case 'greatsword': blade(1.0, 0.09); break
      case 'dagger': blade(0.26, 0.036); break
      case 'axe': {
        const shaft = new THREE.Mesh(new THREE.CylinderGeometry(0.018, 0.02, 0.8, 8), acc); shaft.position.y = 0.25
        const head = new THREE.Mesh(new THREE.BoxGeometry(0.2, 0.2, 0.02), col); head.position.set(0.09, 0.58, 0)
        g.add(shaft, head); break
      }
      case 'staff': {
        const shaft = new THREE.Mesh(new THREE.CylinderGeometry(0.016, 0.022, 1.55, 8), col); shaft.position.y = 0.3
        const orb = new THREE.Mesh(new THREE.IcosahedronGeometry(0.065, 1), mat(l.weaponAccent, { emissive: l.weaponAccent, glow: 1.5 })); orb.position.y = 1.12
        g.add(shaft, orb); break
      }
    }
  return g
}

/** Helmet, hood, band or crown, positioned relative to the head bone. */
function headGroup(l: HeroLook, mat: MatFn): THREE.Group {
    const R = 0.118
    const g = new THREE.Group()
    const metal = (col: string) => mat(col, { metal: 0.85, rough: 0.3 })
    if (l.head === 'helmet') {
      const dome = new THREE.Mesh(new THREE.SphereGeometry(R * 1.12, 24, 16, 0, Math.PI * 2, 0, Math.PI * 0.66), metal(l.headColor))
      dome.position.set(0, 0.075, 0)
      const back = new THREE.Mesh(new THREE.CylinderGeometry(R * 1.1, R * 1.0, R * 1.1, 24, 1, true, Math.PI * 0.55, Math.PI * 1.9), metal(l.headColor))
      back.position.set(0, -0.0, 0)
      const slit = new THREE.Mesh(new THREE.BoxGeometry(R * 1.5, 0.012, 0.01), mat(l.headAccent, { emissive: l.headAccent, glow: 1 }))
      slit.position.set(0, 0.045, R * 1.02)
      const crest = new THREE.Mesh(new THREE.BoxGeometry(0.014, 0.035, R * 1.7), mat(l.headAccent, { metal: 0.5, rough: 0.5 }))
      crest.position.set(0, R * 1.12 + 0.07, 0)
      g.add(dome, back, slit, crest)
    } else if (l.head === 'hood') {
      const hood = new THREE.Mesh(new THREE.SphereGeometry(R * 1.28, 24, 18, 0.6, Math.PI * 2 - 1.2, 0, Math.PI * 0.88), mat(l.headColor, { rough: 0.92 }))
      hood.rotation.y = Math.PI / 2
      hood.position.set(0, 0.095, -0.008)
      g.add(hood)
    } else if (l.head === 'band') {
      const band = new THREE.Mesh(new THREE.TorusGeometry(R * 0.84, 0.013, 8, 28), mat(l.headColor, { rough: 0.8 }))
      band.rotation.x = Math.PI / 2
      band.position.set(0, 0.138, 0.012)
      g.add(band)
    } else {
      const crown = new THREE.Mesh(new THREE.CylinderGeometry(R * 1.0, R * 1.05, 0.05, 8, 1, true), metal('#facc15'))
      crown.position.set(0, 0.17, 0)
      g.add(crown)
    }
  return g
}

const BONES = [
  'pelvis', 'spine_01', 'spine_02', 'spine_03', 'neck_01', 'Head', 'clavicle_l', 'clavicle_r', 'upperarm_l', 'upperarm_r', 'lowerarm_l', 'lowerarm_r',
  'hand_l', 'hand_r', 'thigh_l', 'thigh_r', 'calf_l', 'calf_r', 'foot_l', 'foot_r', 'ball_l', 'ball_r',
] as const
type BoneName = (typeof BONES)[number]

/** Direction from a joint angle pair, using the pose convention (negative forward = to the front). */
function limbDir(forward: number, out: number, side: number) {
  return new THREE.Vector3(side * Math.sin(out), -Math.cos(forward) * Math.cos(out), -Math.sin(forward) * Math.cos(out)).normalize()
}

const tmpA = new THREE.Vector3()
const tmpB = new THREE.Vector3()
const qA = new THREE.Quaternion()
const qB = new THREE.Quaternion()

/** Turns a bone so that the line to its child points along a world direction. */
function aim(bone: THREE.Object3D, child: THREE.Object3D, dir: THREE.Vector3) {
  bone.updateWorldMatrix(true, false)
  child.updateWorldMatrix(true, false)
  tmpA.setFromMatrixPosition(bone.matrixWorld)
  tmpB.setFromMatrixPosition(child.matrixWorld)
  tmpB.sub(tmpA).normalize()
  qA.setFromUnitVectors(tmpB, dir)
  bone.getWorldQuaternion(qB)
  qA.multiply(qB)
  bone.parent!.getWorldQuaternion(qB)
  bone.quaternion.copy(qB.invert().multiply(qA))
  bone.updateMatrixWorld(true)
}

export class Hero {
  readonly root = new THREE.Group()
  private model: THREE.Object3D
  private body!: THREE.SkinnedMesh
  private bones = {} as Record<BoneName, THREE.Bone>
  private rest = new Map<THREE.Bone, THREE.Quaternion>()
  private dyn: THREE.Object3D[] = []
  private weapon: THREE.Object3D | null = null
  private look_weapon: WeaponKind = 'none'
  private skinMats: THREE.MeshStandardMaterial[] = []
  private eyeMat: THREE.MeshStandardMaterial | null = null
  private baseHeight: number
  private footY = 0
  private disposables: Array<{ dispose(): void }> = []

  private tpl: Template
  constructor(tpl: Template) {
    this.tpl = tpl
    this.model = cloneSkinned(tpl.body)
    this.baseHeight = tpl.height
    this.root.add(this.model)
    this.model.traverse((o) => {
      if ((o as THREE.Bone).isBone) { const b = o as THREE.Bone; this.rest.set(b, b.quaternion.clone()) }
      const m = o as THREE.SkinnedMesh
      if (m.isSkinnedMesh) {
        m.frustumCulled = false
        const mat = m.material as THREE.MeshStandardMaterial
        if (/superhero/i.test(mat.name)) { this.body = m; this.skinMats.push(mat) }
        else if (/eye/i.test(mat.name)) this.eyeMat = mat
        else if (/hair/i.test(mat.name)) this.skinMats.push(mat) // eyebrows follow the hair colour
      }
    })
    for (const n of BONES) this.bones[n] = this.model.getObjectByName(n) as THREE.Bone
    this.model.updateMatrixWorld(true)
    const box = new THREE.Box3().setFromObject(this.model)
    this.footY = box.min.y
    // Per-vertex height fraction of the rest pose (0 feet … 1 head) and dominant bone, for cutting clothes.
    this.indexVertices()
  }

  private domBone: string[] = []
  private hf: Float32Array = new Float32Array(0)
  private indexVertices() {
    const g = this.body.geometry
    const pos = g.getAttribute('position'), si = g.getAttribute('skinIndex'), sw = g.getAttribute('skinWeight')
    const names = this.body.skeleton.bones.map((b) => b.name)
    this.hf = new Float32Array(pos.count)
    const v = new THREE.Vector3()
    for (let i = 0; i < pos.count; i++) {
      v.fromBufferAttribute(pos, i).applyMatrix4(this.body.bindMatrix).applyMatrix4(this.body.matrixWorld)
      this.hf[i] = (v.y - this.footY) / this.baseHeight
      let best = 0, bw = -1
      for (let k = 0; k < 4; k++) { const w = sw.getComponent(i, k); if (w > bw) { bw = w; best = si.getComponent(i, k) } }
      this.domBone.push(names[best])
    }
  }

  /** A skinned copy of part of the body, pushed outward along the normals. */
  private garment(pick: (bone: string, hf: number) => boolean, mat: THREE.Material, inflate: number) {
    const g = this.body.geometry
    const index = g.getIndex()!
    const keep: number[] = []
    for (let t = 0; t < index.count; t += 3) {
      const a = index.getX(t), b = index.getX(t + 1), c = index.getX(t + 2)
      if ([a, b, c].every((i) => pick(this.domBone[i], this.hf[i]))) keep.push(a, b, c)
    }
    if (!keep.length) return null
    const geo = new THREE.BufferGeometry()
    const pos = (g.getAttribute('position') as THREE.BufferAttribute).clone()
    const nor = g.getAttribute('normal') as THREE.BufferAttribute
    for (let i = 0; i < pos.count; i++) pos.setXYZ(i, pos.getX(i) + nor.getX(i) * inflate, pos.getY(i) + nor.getY(i) * inflate, pos.getZ(i) + nor.getZ(i) * inflate)
    geo.setAttribute('position', pos)
    geo.setAttribute('normal', nor)
    geo.setAttribute('uv', g.getAttribute('uv'))
    geo.setAttribute('skinIndex', g.getAttribute('skinIndex'))
    geo.setAttribute('skinWeight', g.getAttribute('skinWeight'))
    geo.setIndex(keep)
    const mesh = new THREE.SkinnedMesh(geo, mat)
    mesh.frustumCulled = false
    mesh.bind(this.body.skeleton, this.body.bindMatrix)
    this.body.parent!.add(mesh)
    mesh.position.copy(this.body.position); mesh.quaternion.copy(this.body.quaternion); mesh.scale.copy(this.body.scale)
    this.dyn.push(mesh)
    this.disposables.push(geo)
    return mesh
  }

  private clearDyn() {
    for (const o of this.dyn) o.parent?.remove(o)
    this.dyn = []
    for (const d of this.disposables) d.dispose()
    this.disposables = []
    this.weapon = null
  }

  private mat(color: string, o: { metal?: number; rough?: number; emissive?: string; glow?: number } = {}) {
    const m = new THREE.MeshStandardMaterial({ color, metalness: o.metal ?? 0, roughness: o.rough ?? 0.8, emissive: o.emissive ?? '#000000', emissiveIntensity: o.glow ?? 0, side: THREE.DoubleSide })
    this.disposables.push(m)
    return m
  }

  setLook(l: HeroLook) {
    this.clearDyn()
    const tint = new THREE.Color(l.skin).convertSRGBToLinear()
    const avg = TEX_AVG.clone().convertSRGBToLinear()
    const k = new THREE.Color(Math.min(2, tint.r / avg.r), Math.min(2, tint.g / avg.g), Math.min(2, tint.b / avg.b))
    const mean = (k.r + k.g + k.b) / 3
    k.setRGB(k.r * 0.45 + mean * 0.55, k.g * 0.45 + mean * 0.55, k.b * 0.45 + mean * 0.55)
    ;(this.body.material as THREE.MeshStandardMaterial).color.copy(k)
    ;(this.body.material as THREE.MeshStandardMaterial).emissive.set(l.aura)
    ;(this.body.material as THREE.MeshStandardMaterial).emissiveIntensity = l.glow * 0.12
    if (this.eyeMat) { this.eyeMat.emissive.set(l.aura); this.eyeMat.emissiveIntensity = l.eyeGlow * 0.6 }

    // proportions: uniform height, plus width and shoulders on the x axis
    const s = (1.75 * l.height) / this.baseHeight
    const w = l.width * (0.94 + l.muscle * 0.1) * (0.5 + 0.5 * l.shoulders)
    this.model.scale.set(s * w, s, s * (0.96 + l.muscle * 0.06))
    this.model.position.y = -this.footY * s

    // hair, brows, beard pinned to the head bone
    const head = this.bones.Head
    const pin = (src: THREE.Object3D | undefined, color: string) => {
      if (!src) return
      const o = src.clone(true)
      const mc = new THREE.Color(color)
      o.traverse((m) => {
        const mesh = m as THREE.Mesh
        if (mesh.isMesh) { const mt = (mesh.material as THREE.MeshStandardMaterial).clone(); mt.color.copy(mc); mesh.material = mt; this.disposables.push(mt) }
      })
      this.model.add(o)
      this.model.updateMatrixWorld(true)
      head.attach(o)
      this.dyn.push(o)
    }
    pin(this.tpl.hair.brows, new THREE.Color(l.hair).multiplyScalar(0.55).getStyle())
    if (l.head !== 'helmet' && l.head !== 'hood') {
      if (l.hairStyle === 'long' || l.hairStyle === 'bun') pin(this.tpl.hair.buzz, l.hair)
      pin(l.hairStyle ? this.tpl.hair[l.hairStyle] : undefined, l.hair)
    }
    if (l.beard) pin(this.tpl.hair.beard, l.beardColor)

    this.buildClothes(l)
    this.buildHead(l)
    this.buildWeapon(l)
  }

  private buildClothes(l: HeroLook) {
    const fab = (c: string) => this.mat(c, { rough: 0.85 })
    const metalMat = (c: string) => this.mat(c, { metal: 0.85, rough: 0.32 })
    const isTorsoBone = (b: string) => /^(spine_0[123]|clavicle_[lr])$/.test(b)
    const sleeve = (b: string) => /^upperarm_[lr]$/.test(b)
    const fore = (b: string) => /^lowerarm_[lr]$/.test(b)
    if (l.torso !== 'bare') {
      const metal = l.torso === 'armor'
      const mat = metal ? metalMat(l.torsoColor) : fab(l.torsoColor)
      const infl = metal ? 0.014 : l.torso === 'tank' ? 0.005 : 0.009
      const long = l.torso === 'hoodie' || l.torso === 'jacket'
      const shortSl = l.torso === 'shirt' || metal || l.torso === 'cloak'
      this.garment((b, h) => ((isTorsoBone(b) || b === 'pelvis') && h > 0.575 && h < 0.82) || (l.torso !== 'tank' && (sleeve(b) && (shortSl || long))) || (long && fore(b)), mat, infl)
      if (metal) {
        for (const side of ['l', 'r'] as const) {
          const up = this.bones[`upperarm_${side}` as BoneName]
          const pad = new THREE.Mesh(new THREE.SphereGeometry(0.105, 18, 12, 0, Math.PI * 2, 0, Math.PI * 0.62), this.mat(l.torsoColor, { metal: 0.85, rough: 0.3 }))
          pad.scale.set(1.05, 0.8, 1.05)
          pad.position.set(0, 0.0, 0)
          this.attachLocal(up, pad, new THREE.Vector3(0, 0.1, 0))
        }
        const gem = new THREE.Mesh(new THREE.OctahedronGeometry(0.04), this.mat(l.accent, { emissive: l.accent, glow: 0.9 }))
        gem.position.set(0, 1.28, 0.16)
        this.attachWorld(this.bones.spine_03, gem, new THREE.Vector3(0, 1.28, 0.2))
      }
      if (l.torso === 'cloak') {
        const cape = new THREE.Mesh(new THREE.CylinderGeometry(0.2, 0.34, 1.05, 14, 1, true, Math.PI * 0.32, Math.PI * 1.36), this.mat(l.torsoColor, { rough: 0.9 }))
        this.attachWorld(this.bones.spine_03, cape, new THREE.Vector3(0, 1.0, -0.06))
      }
    }
    if (l.legs !== 'none') {
      const metal = l.legs === 'greaves'
      const mat = metal ? metalMat(l.legsColor) : fab(l.legsColor)
      const infl = metal ? 0.013 : 0.008
      this.garment((b, h) => (b === 'pelvis' && h < 0.595) || (/^thigh_[lr]$/.test(b) && (l.legs !== 'shorts' || h > 0.31)) || (l.legs !== 'shorts' && /^calf_[lr]$/.test(b)), mat, infl)
    }
    if (l.feet !== 'none') {
      const mat = fab(l.feetColor)
      const boots = l.feet === 'boots'
      this.garment((b, h) => /^(foot|ball)_[lr]$/.test(b) || (boots && /^calf_[lr]$/.test(b) && h < 0.2), boots ? this.mat(l.feetColor, { rough: 0.55, metal: 0.2 }) : mat, 0.009)
      this.footwear(boots, l.feetColor)
    }
    if (l.hands !== 'none') {
      const gaunt = l.hands === 'gauntlets'
      const mat = gaunt ? metalMat(l.handsColor) : fab(l.handsColor)
      this.garment((b) => /^(hand|thumb|index|middle|ring|pinky)_/.test(b) || (b.startsWith('hand_')) || (gaunt && fore(b)) || (l.hands === 'wraps' && fore(b)), mat, gaunt ? 0.012 : 0.006)
      this.handwear(l.hands, l.handsColor)
    }
  }

  private restPos(bone: THREE.Object3D) {
    this.model.updateMatrixWorld(true)
    return this.model.worldToLocal(bone.getWorldPosition(new THREE.Vector3()))
  }

  /** Sole, toe cap, heel and (for boots) a flared cuff, so shoes read as shoes and not as tinted feet. */
  private footwear(boots: boolean, color: string) {
    const sole = this.mat('#14171c', { rough: 0.9 })
    const upper = this.mat(color, { rough: boots ? 0.5 : 0.7, metal: boots ? 0.2 : 0 })
    for (const side of ['l', 'r'] as const) {
      const foot = this.bones[`foot_${side}` as BoneName], ball = this.bones[`ball_${side}` as BoneName]
      const pf = this.restPos(foot), pb = this.restPos(ball)
      const dir = new THREE.Vector3(pb.x - pf.x, 0, pb.z - pf.z)
      const flat = dir.length() || 0.12
      dir.normalize()
      const yaw = Math.atan2(dir.x, dir.z)
      const base = pb.y - 0.03
      const len = flat + 0.17
      const mid = new THREE.Vector3(pf.x + dir.x * (flat * 0.5 + 0.03), base + 0.012, pf.z + dir.z * (flat * 0.5 + 0.03))
      const mk = (geo: THREE.BufferGeometry, m: THREE.Material, pos: THREE.Vector3, tilt = 0) => {
        const o = new THREE.Mesh(geo, m)
        o.position.copy(pos)
        o.rotation.set(tilt, yaw, 0, 'YXZ')
        this.attachWorld(foot, o, pos)
        return o
      }
      mk(new THREE.BoxGeometry(0.105, 0.026, len), sole, mid)
      const heel = mid.clone().addScaledVector(dir, -len * 0.5 + 0.045); heel.y += 0.02
      mk(new THREE.BoxGeometry(0.09, 0.03, 0.08), sole, heel)
      const cap = mid.clone().addScaledVector(dir, len * 0.5 - 0.055); cap.y += 0.03
      const toe = mk(new THREE.SphereGeometry(0.055, 14, 10), upper, cap)
      toe.scale.set(1.05, 0.62, 1.35)
      if (boots) {
        const cuff = new THREE.Vector3(pf.x, pf.y + 0.15, pf.z)
        mk(new THREE.CylinderGeometry(0.068, 0.058, 0.07, 16), upper, cuff)
        const top = cuff.clone(); top.y += 0.036
        mk(new THREE.TorusGeometry(0.066, 0.01, 8, 18), this.mat('#0c0e12', { rough: 0.8 }), top).rotation.set(Math.PI / 2, 0, 0)
      } else {
        const lace = mid.clone().addScaledVector(dir, 0.0); lace.y += 0.05
        const bar = mk(new THREE.BoxGeometry(0.05, 0.008, 0.07), this.mat('#e5e7eb', { rough: 0.6 }), lace)
        bar.scale.set(1, 1, 1)
      }
    }
  }

  /** Cuffs, knuckle plates and wraps over the hands. */
  private handwear(kind: HandsKind, color: string) {
    const gaunt = kind === 'gauntlets'
    const m = gaunt ? this.mat(color, { metal: 0.85, rough: 0.3 }) : this.mat(color, { rough: 0.8 })
    for (const side of ['l', 'r'] as const) {
      const hand = this.bones[`hand_${side}` as BoneName], low = this.bones[`lowerarm_${side}` as BoneName]
      const ph = this.restPos(hand), pl = this.restPos(low)
      const axis = pl.clone().sub(ph).normalize()
      const q = new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 1, 0), axis)
      const place = (geo: THREE.BufferGeometry, at: number, mat: THREE.Material) => {
        const o = new THREE.Mesh(geo, mat)
        const pos = ph.clone().addScaledVector(axis, at)
        o.quaternion.copy(q)
        this.attachWorld(hand, o, pos)
        o.quaternion.copy(q)
        return o
      }
      if (gaunt) {
        place(new THREE.CylinderGeometry(0.055, 0.047, 0.16, 16), 0.1, m)
        place(new THREE.TorusGeometry(0.057, 0.008, 8, 18), 0.18, this.mat(color, { metal: 0.9, rough: 0.25 })).rotateX(Math.PI / 2)
      } else if (kind === 'gloves') {
        place(new THREE.CylinderGeometry(0.05, 0.046, 0.06, 16), 0.04, m)
        place(new THREE.TorusGeometry(0.05, 0.007, 8, 16), 0.07, this.mat('#0c0e12', { rough: 0.8 })).rotateX(Math.PI / 2)
      } else {
        place(new THREE.CylinderGeometry(0.047, 0.045, 0.1, 14), 0.06, m)
      }
    }
  }

  /** Puts an object on a bone, positioned at a point given in the model's (unscaled, rest-pose) space. */
  private attachWorld(bone: THREE.Object3D, obj: THREE.Object3D, restPoint: THREE.Vector3) {
    obj.position.copy(restPoint)
    this.model.add(obj)
    this.model.updateMatrixWorld(true)
    bone.attach(obj)
    this.dyn.push(obj)
  }

  private attachLocal(bone: THREE.Object3D, obj: THREE.Object3D, offsetFromBone: THREE.Vector3) {
    // offset along the bone's own child direction (a fraction), in model space
    const child = bone.children.find((c) => (c as THREE.Bone).isBone) as THREE.Object3D | undefined
    this.model.updateMatrixWorld(true)
    const p = new THREE.Vector3().setFromMatrixPosition(bone.matrixWorld)
    if (child) { const c = new THREE.Vector3().setFromMatrixPosition(child.matrixWorld); p.lerp(c, 0.15) }
    this.model.worldToLocal(p)
    obj.position.copy(p).add(offsetFromBone.clone().multiplyScalar(0))
    this.model.add(obj)
    bone.attach(obj)
    this.dyn.push(obj)
  }

  private buildHead(l: HeroLook) {
    if (l.head === 'none') return
    this.model.updateMatrixWorld(true)
    const head = this.bones.Head
    const c = new THREE.Vector3().setFromMatrixPosition(head.matrixWorld)
    this.model.worldToLocal(c)
    const g = headGroup(l, (c, o) => this.mat(c, o))
    g.position.copy(c)
    this.model.add(g)
    head.attach(g)
    this.dyn.push(g)
  }

  private buildWeapon(l: HeroLook) {
    this.look_weapon = l.weapon
    if (l.weapon === 'none') return
    const g = weaponGroup(l, (c, o) => this.mat(c, o))
    this.model.updateMatrixWorld(true)
    this.bones.hand_r.add(g)
    this.weapon = g
    this.dyn.push(g)
  }

  /** Poses the skeleton from the character's pose table, with idle motion. */
  update(time: number, dt: number, p: PoseAngles, mood: 'Idle' | 'Tired' | 'Celebrate', still: boolean) {
    const b = this.bones
    for (const [bone, q] of this.rest) bone.quaternion.copy(q)
    this.model.updateMatrixWorld(true)
    const breath = still ? 0 : Math.sin(time * (mood === 'Tired' ? 1.2 : 1.8)) * (mood === 'Tired' ? 0.03 : 0.015)
    const wave = !still && mood === 'Celebrate' ? Math.sin(time * 10) * 0.25 : 0
    const sway = still ? 0 : Math.sin(time * 0.7) * 0.03
    const bounce = !still && mood === 'Celebrate' ? Math.abs(Math.sin(time * 5)) * 0.08 : 0
    this.root.position.y = -p.drop + bounce
    this.root.rotation.y = sway

    const lean = p.spine + breath * 0.5
    if (lean) for (const n of ['spine_01', 'spine_02', 'spine_03'] as const) { b[n].rotateX(lean / 3) }
    this.model.updateMatrixWorld(true)

    const arm = (side: 'l' | 'r', sh: [number, number], el: [number, number]) => {
      const sgn = side === 'l' ? 1 : -1
      const up = b[`upperarm_${side}` as BoneName], low = b[`lowerarm_${side}` as BoneName], hand = b[`hand_${side}` as BoneName]
      const d = limbDir(sh[0], sh[1] + (side === 'l' ? wave : wave), sgn)
      aim(up, low, d)
      const fd = d.clone().applyAxisAngle(new THREE.Vector3(1, 0, 0), -el[0]).applyAxisAngle(new THREE.Vector3(0, 0, 1), sgn * el[1])
      aim(low, hand, fd)
    }
    arm('l', p.shoulderL, p.elbowL)
    arm('r', p.shoulderR, p.elbowR)
    const leg = (side: 'l' | 'r', hip: number, spread: number, knee: number) => {
      const sgn = side === 'l' ? 1 : -1
      const th = b[`thigh_${side}` as BoneName], ca = b[`calf_${side}` as BoneName], ft = b[`foot_${side}` as BoneName]
      const d = limbDir(hip, spread, sgn)
      aim(th, ca, d)
      aim(ca, ft, d.clone().applyAxisAngle(new THREE.Vector3(1, 0, 0), knee))
    }
    leg('l', p.hipL, p.spreadL, p.kneeL)
    leg('r', p.hipR, p.spreadR, p.kneeR)
    const head = b.Head
    const mHead = mood === 'Tired' ? 0.35 : mood === 'Celebrate' ? -0.2 : -breath
    head.rotateX(mHead)
    if (!still) head.rotateY(Math.sin(time * 0.5) * 0.08)

    if (this.weapon) {
      // the blade points up and forward from the closed hand
      this.weapon.position.set(0, 0, 0)
      b.hand_r.updateWorldMatrix(true, false)
      const dirWorld = (this.look_weapon === 'staff' ? new THREE.Vector3(0, 1, 0.12) : new THREE.Vector3(-0.1, 0.55, 0.83)).normalize()
      qA.setFromUnitVectors(new THREE.Vector3(0, 1, 0), dirWorld)
      b.hand_r.getWorldQuaternion(qB)
      this.weapon.quaternion.copy(qB.invert().multiply(qA))
      const wp = new THREE.Vector3().setFromMatrixPosition(b.hand_r.matrixWorld)
      this.weapon.position.copy(this.weapon.parent!.worldToLocal(wp))
    }
    void dt
  }

  dispose() {
    this.clearDyn()
  }
}
