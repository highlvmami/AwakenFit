import {
  Anchor, Apple, Atom, Axe, Backpack, Bed, Bell, BellOff, Bike, Bird, Bomb, Bone, BookOpen, Brain, Bug, Building2, Calendar, CalendarDays, Camera,
  Castle, Cat, ChartColumn, Check, CircleHelp, Circle, Clock, Cloud, CloudLightning, CloudRain, Coffee, Coins, Compass, Crown, Dna, Dog, Droplets,
  Dumbbell, Egg, Eye, Factory, Feather, FlaskConical, Flag, Flame, Flower2, Footprints, Gamepad2, Gem, Ghost, Gift, Glasses, Hammer,
  Hand, Heart, Hexagon, Hourglass, House, Infinity as InfinityIcon, Key, Landmark, Leaf, LifeBuoy, Link as LinkIcon, Lock, Map as MapIcon,
  Medal, Megaphone, MessageCircle, Mic, Moon, Mountain, MountainSnow, Newspaper, Orbit, Package, Palette, Pickaxe, Pin, Plane, Plus, Pill, Rabbit,
  Radiation, Rat, Repeat, Rocket, Route, Ruler, Scale, Scroll, Settings, Shield, Shirt, Skull, Smile, Snowflake, Sparkles, Sprout,
  Squirrel, Star, Store, Sun, Sunrise, Sword, Swords, Syringe, Tag, Target, Timer, Trees, TreePine, Trophy, Turtle, Users, Utensils, Waves,
  Wand, Wind, X, Zap, ArrowUp, Gauge, Award, Wrench, Venus, HardHat, PersonStanding, Activity, Hexagon as Hex, Wheat, Church, Truck,
  type LucideIcon,
} from 'lucide-react'

/**
 * One consistent line-icon set instead of emoji. Backend content still carries emoji as its "icon" string; this maps each
 * of them to a drawn icon so the interface looks the same everywhere. Unknown symbols fall back to a plain circle.
 */
const MAP: Record<string, LucideIcon> = {
  // money and rewards
  '🪙': Coins, '💎': Gem, '🔹': Gem, '🎁': Gift, '🏆': Trophy, '🏅': Medal, '🎖': Medal, '🥇': Medal, '🥈': Medal, '🥉': Medal, '⭐': Star, '🌟': Star,
  '★': Star, '✨': Sparkles, '💯': Award, '🎉': Sparkles, '📦': Package, '🧰': Package,
  // status marks
  '👑': Crown, '👏': Hand, '😎': Smile, '🍀': Sprout, '⏰': Clock, '🔍': Compass, '🗂': Scroll, '📣': Megaphone, '🔐': Lock, '🐛': Bug, '🔷': Gem, '👤': Users, '💻': Settings, '✎': Pin, '⚒': Hammer, '○': Circle, '☆': Star, '🏙': Building2, '🏫': Landmark, '⛅': Cloud, '🦴': Bone, '✓': Check, '✕': X, '✦': Sparkles, '❔': CircleHelp, '🔒': Lock, '⚑': Flag, '📌': Pin, '➕': Plus, '⬆': ArrowUp, '⚖': Scale, '🛟': LifeBuoy,
  // combat and gear
  '⚔': Swords, '🗡': Sword, '🔪': Sword, '🛡': Shield, '⛑': HardHat, '🪖': HardHat, '🧤': Hand, '🤲': Hand, '🦿': Shield, '🦵': Shield, '👟': Footprints,
  '🥾': Footprints, '👕': Shirt, '🎽': Shirt, '🧥': Shirt, '👖': Shirt, '🥷': Ghost, '🪓': Axe, '⛏': Pickaxe, '🏹': Target, '🔱': Sword, '💍': Gem,
  '📿': Gem, '🪄': Wand, '🔮': Orbit, '💥': Bomb, '🎯': Target, '☄': Flame, '🩸': Heart, '🩹': Heart, '❤': Heart, '💚': Heart, '💙': Heart, '🧪': FlaskConical,
  '⚗': FlaskConical, '🍷': FlaskConical, '🍵': Coffee, '💠': Gem, '🔥': Flame, '⚡': Zap, '❄': Snowflake, '🌧': CloudRain, '⛈': CloudLightning, '🌬': Wind,
  // monsters and animals
  '👹': Skull, '👺': Skull, '💀': Skull, '😈': Skull, '👻': Ghost, '🧌': Skull, '🐲': Flame, '🐉': Flame, '🦎': Turtle, '🕷': Bug, '🐜': Bug, '🐍': Bug,
  '🐙': Bug, '🦅': Bird, '🦉': Bird, '🪶': Feather, '🦇': Bird, '🐀': Rat, '🐂': Skull, '🦍': Skull, '🐺': Dog, '🐕': Dog, '🐈': Cat, '🐻': Squirrel,
  '🦊': Cat, '🧝': Wand, '🧚': Sparkles, '🧙': Wand, '🍄': Sprout, '🟢': Circle, '🟡': Circle, '🔴': Circle, '🔵': Circle, '🟣': Circle, '🐇': Rabbit,
  // places
  '🏰': Castle, '🏯': Castle, '🛕': Landmark, '🏛': Landmark, '🏚': House, '🏘': House, '🏠': House, '🕳': Mountain, '⚰': Skull, '🌫': Cloud, '🌲': TreePine,
  '🌳': Trees, '🌋': Mountain, '🌄': Sunrise, '🌅': Sunrise, '🌑': Moon, '🌙': Moon, '🌌': Orbit, '🌀': Orbit, '🧊': MountainSnow, '🪨': Mountain,
  '🧱': Building2, '🏗': Factory, '🚪': Landmark, '🔦': Sun, '⛪': Church,
  // training and body
  '🏋': Dumbbell, '🏃': Footprints, '🚶': Footprints, '🚴': Bike, '🏊': Waves, '🧘': PersonStanding, '🪢': Activity, '⚽': Target, '🥅': Target, '🏀': Target,
  '🏐': Target, '🎾': Target, '🏓': Target, '🥊': Swords, '💪': Dumbbell, '🧠': Brain, '😴': Bed, '🧍': PersonStanding, '👁': Eye, '👣': Footprints, '🧗': Mountain,
  // interface
  '🎒': Backpack, '🏪': Store, '📷': Camera, '📸': Camera, '📏': Ruler, '📊': ChartColumn, '📝': Pin, '📜': Scroll, '📋': Scroll, '📖': BookOpen, '📚': BookOpen,
  '📰': Newspaper, '📢': Megaphone, '🔔': Bell, '🔕': BellOff, '💬': MessageCircle, '🤝': Users, '🗺': MapIcon, '🧭': Compass, '🗓': CalendarDays, '📆': Calendar,
  '📅': Calendar, '⏱': Timer, '⏳': Hourglass, '🕰': Clock, '⚙': Settings, '🎨': Palette, '🌦': Cloud, '🛣': Route, '🛤': Route, '🔗': LinkIcon, '🔁': Repeat,
  '🔀': Repeat, '⛓': LinkIcon, '💧': Droplets, '♾': InfinityIcon, '🙏': Heart, '🚨': Bell, '🧳': Backpack, '🔑': Key, '🚀': Rocket, '🎮': Gamepad2, '☀': Sun,
  '🔧': Wrench, '🧬': Dna, '⚛': Atom, '♀': Venus, '🥚': Egg, '🌾': Wheat, '🍎': Apple, '🍴': Utensils, '🎲': Hexagon, '💊': Pill, '💉': Syringe, '🏷': Tag,
  '🦺': Shield, '⚓': Anchor, '🌿': Leaf, '🌸': Flower2, '🥛': Droplets, '🕶': Glasses, '🔨': Hammer, '🎤': Mic, '😊': Smile, '🚚': Truck, '✈': Plane,
  '⚠': Radiation, '📈': ChartColumn, '🎚': Gauge, '⛰': Mountain, '🧿': Hex,
}

const CLEAN = /[️‍]/g

/** True when the text is a single symbol that the icon set knows. */
export function hasGlyph(e: string) {
  return e.replace(CLEAN, '') in MAP
}

export function Glyph({ e: emoji, className = '', size = '1em' }: { e?: string | null; className?: string; size?: number | string }) {
  const key = (emoji ?? '').replace(CLEAN, '').trim()
  if (!key) return null
  const Cmp = MAP[key]
  if (!Cmp) {
    // plain text (a letter, a number) is shown as it is; unknown symbols become a neutral dot
    return /^[\p{L}\p{N}]+$/u.test(key) ? <span className={className}>{key}</span> : <Circle aria-hidden className={`inline-block align-[-0.125em] ${className}`} width={size} height={size} strokeWidth={1.75} />
  }
  return <Cmp aria-hidden className={`inline-block align-[-0.125em] ${className}`} width={size} height={size} strokeWidth={1.75} />
}
