import { useFrame, useThree } from '@react-three/fiber'
import { useEffect, useMemo, useState } from 'react'
import type { CharacterAppearance, Part, VisualState } from '../features/character/types'
import { poseFor, resolveParts, slotColor } from '../features/character/logic'
import { CostumeHero, Hero, loadCostume, loadHeroTemplate, type Gender, type HeroLook, type HairStyle } from './heroRig'
import { CharacterModel, type CharacterModelProps } from './CharacterModel'

const TYPE_WIDTH = { slim: 0.9, athletic: 1, heavy: 1.18 } as const
const HAIR: Record<string, HairStyle | null> = { short: 'parted', buzz: 'buzz', spiky: 'buzz', slick: 'parted', long: 'long', ponytail: 'long', bun: 'bun', mohawk: 'buzz', bald: null }
const TORSO: Record<string, HeroLook['torso']> = { tshirt: 'shirt', tank: 'tank', bare: 'bare', hoodie: 'hoodie', jacket: 'jacket', armor: 'armor', cloak: 'cloak' }
const LEGS: Record<string, HeroLook['legs']> = { joggers: 'pants', cargo: 'pants', shorts: 'shorts', greaves: 'greaves' }
const FEET: Record<string, HeroLook['feet']> = { sneakers: 'shoes', boots: 'boots' }
const HEAD: Record<string, HeroLook['head']> = { headband: 'band', cap: 'band', hood: 'hood', helmet: 'helmet' }

/** Turns the saved appearance, worn parts and visual state into what the realistic rig needs. */
export function heroLook(a: CharacterAppearance, parts: Part[], visual: VisualState): HeroLook {
  const { single } = resolveParts(a, parts)
  const sh = (slot: string) => single[slot]?.shape
  const b = a.body
  const weaponPart = single.weapon
  return {
    skin: a.skinColor, hair: a.hairColor, beardColor: a.beardColor, hairStyle: HAIR[sh('hair') ?? 'short'] ?? null, beard: !!single.beard && a.gender !== 'female',
    height: b.height, width: b.width * (TYPE_WIDTH[b.type] ?? 1), shoulders: b.shoulders, muscle: visual.muscle,
    torso: TORSO[sh('torso') ?? 'tank'] ?? 'tank', torsoColor: slotColor(a, 'torso', single.torso), accent: single.torso?.color2 ?? '#38bdf8',
    legs: single.legs ? LEGS[sh('legs') ?? 'shorts'] ?? 'pants' : 'shorts', legsColor: slotColor(a, 'legs', single.legs),
    feet: single.feet ? FEET[sh('feet') ?? 'sneakers'] ?? 'shoes' : 'shoes', feetColor: slotColor(a, 'feet', single.feet),
    hands: single.hands ? (sh('hands') as HeroLook['hands']) ?? 'none' : 'none', handsColor: slotColor(a, 'hands', single.hands),
    head: single.head ? HEAD[sh('head') ?? ''] ?? 'none' : 'none', headColor: slotColor(a, 'head', single.head), headAccent: single.head?.color2 ?? '#38bdf8',
    weapon: weaponPart ? (weaponPart.shape as HeroLook['weapon']) : 'none',
    weaponColor: (a.colors as Record<string, string | undefined>).weapon ?? weaponPart?.color ?? '#cbd5e1',
    weaponAccent: weaponPart?.color2 ?? '#475569',
    weaponGlow: weaponPart?.color2 && ['#a855f7', '#ef4444', '#38bdf8'].includes(weaponPart.color2) ? 0.9 : 0.15,
    glow: visual.glow, aura: visual.auraColor, eyeGlow: visual.eyeGlow,
  }
}

/**
 * The realistic character. Shows the simple primitive model while the model files load (or if they cannot load).
 * A worn costume replaces the body with a ready-made animated model.
 */
export function RealisticCharacter(props: CharacterModelProps) {
  const costume = resolveParts(props.appearance, props.parts).single.costume?.shape
  const gender: Gender = props.appearance.gender === 'female' ? 'female' : 'male'
  return costume ? <CostumeBody {...props} costume={costume} /> : <HeroBody {...props} gender={gender} />
}

function CostumeBody(props: CharacterModelProps & { costume: string }) {
  const [state, setState] = useState<'loading' | 'ready' | 'failed'>('loading')
  const [hero, setHero] = useState<CostumeHero | null>(null)
  const { appearance: a } = props
  const look = useMemo(() => heroLook(props.appearance, props.parts, props.visual), [props.appearance, props.parts, props.visual])
  useEffect(() => {
    let alive = true
    setState('loading')
    loadCostume(props.costume).then((asset) => { if (alive) { const h = new CostumeHero(asset, { height: a.body.height, skin: a.skinColor, hair: a.hairColor }); h.setGear(look); setHero(h); setState('ready') } })
      .catch(() => alive && setState('failed'))
    return () => { alive = false }
  }, [props.costume, a.body.height, a.skinColor, a.hairColor, look])
  useEffect(() => () => hero?.dispose(), [hero])
  const invalidate = useThree((st) => st.invalidate)
  const shapePose = resolveParts(a, props.parts).single.pose?.shape
  const pose = props.pose ?? shapePose
  const mood = (pose ?? 'stand') === 'stand' ? props.visual.mood : 'Idle'
  useFrame((_, dt) => { hero?.update(props.still ? 0 : dt, mood, pose); if (props.still) invalidate() })
  if (state === 'ready' && hero) return <primitive object={hero.root} />
  return <HeroBody {...props} gender={a.gender === 'female' ? 'female' : 'male'} />
}

function HeroBody(props: CharacterModelProps & { gender: Gender }) {
  const [state, setState] = useState<'loading' | 'ready' | 'failed'>('loading')
  const [hero, setHero] = useState<Hero | null>(null)
  useEffect(() => {
    let alive = true
    setState('loading')
    loadHeroTemplate(props.gender).then((t) => { if (alive) { setHero(new Hero(t)); setState('ready') } }).catch(() => alive && setState('failed'))
    return () => { alive = false }
  }, [props.gender])
  useEffect(() => () => hero?.dispose(), [hero])
  const look = useMemo(() => heroLook(props.appearance, props.parts, props.visual), [props.appearance, props.parts, props.visual])
  const invalidate = useThree((st) => st.invalidate)
  useEffect(() => { if (hero) { hero.setLook(look); invalidate() } }, [hero, look, invalidate])

  const shapePose = resolveParts(props.appearance, props.parts).single.pose?.shape
  const pose = poseFor(props.pose ?? shapePose, props.visual.mood)
  const mood = (props.pose ?? shapePose ?? 'stand') === 'stand' ? props.visual.mood : 'Idle'
  useFrame((s, dt) => { hero?.update(s.clock.elapsedTime, dt, pose, mood, !!props.still) })
  useEffect(() => { invalidate() }, [pose, mood, invalidate])

  if (state !== 'ready' || !hero) return <CharacterModel {...props} />
  return <primitive object={hero.root} />
}
