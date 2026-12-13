import { useId, type ReactNode } from 'react'
import { rankColor } from '../features/combat/logic'

/**
 * Monster and boss portraits (dark fantasy, same family as the item art). A monster key picks one of a dozen
 * silhouettes; its rank sets the colour, and bosses get a crown, a bigger aura and glowing eyes.
 */
export type MonsterKind =
  | 'slime' | 'rat' | 'bat' | 'wolf' | 'humanoid' | 'undead' | 'reptile' | 'spider' | 'fey' | 'golem' | 'minotaur' | 'giant' | 'demon' | 'dragon' | 'mushroom' | 'imp'

const RULES: Array<[RegExp, MonsterKind]> = [
  [/slime|mold/, 'slime'], [/mushroom/, 'mushroom'], [/rat/, 'rat'], [/bat|harpy|aerie/, 'bat'], [/wolf/, 'wolf'], [/spider|ant|hive/, 'spider'],
  [/skeleton|bone|wraith|crypt|ruin/, 'undead'], [/lizard|naga|serpent|leviathan/, 'reptile'], [/fairy|elf|witch|queen-fairy/, 'fey'],
  [/golem|titan|forge/, 'golem'], [/minotaur|labyrinth/, 'minotaur'], [/giant|troll|frost-giant/, 'giant'],
  [/demon|abyss|void|shadow-monarch|reaver|sovereign|monarch/, 'demon'], [/drake|dragon|wyrm|storm/, 'dragon'], [/imp/, 'imp'],
  [/goblin|orc|dwarf|brute|warden|overseer|chief|warlord|king|lord|guard|stone/, 'humanoid'],
]

export function monsterKind(key: string): MonsterKind {
  const k = key.replace(/^boss-/, '')
  for (const [re, kind] of RULES) if (re.test(k)) return kind
  return 'humanoid'
}

export function MonsterArt({ monsterKey, rank, boss, size = 64, className }: { monsterKey: string; rank?: string | null; boss?: boolean; size?: number; className?: string }) {
  const uid = useId().replace(/:/g, '')
  const kind = monsterKind(monsterKey)
  const c = rankColor(rank ?? (boss ? 'A' : 'E'))
  const body = '#1b2437', dark = '#070b14', mid = '#2b3957'
  const g = (n: string) => `${n}${uid}`
  return (
    <svg viewBox="0 0 100 100" width={size} height={size} className={className} role="img" aria-hidden>
      <defs>
        <radialGradient id={g('a')} cx="50%" cy="55%" r="55%"><stop offset="0" stopColor={c} stopOpacity={boss ? 0.6 : 0.34} /><stop offset="1" stopColor={c} stopOpacity="0" /></radialGradient>
        <linearGradient id={g('b')} x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor={mid} /><stop offset="1" stopColor={body} /></linearGradient>
        <linearGradient id={g('t')} x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor={c} /><stop offset="1" stopColor={c} stopOpacity="0.45" /></linearGradient>
        <filter id={g('g')} x="-40%" y="-40%" width="180%" height="180%"><feGaussianBlur stdDeviation="2.4" /></filter>
      </defs>
      <circle cx="50" cy="54" r="46" fill={`url(#${g('a')})`} />
      <ellipse cx="50" cy="92" rx="28" ry="3.4" fill="#000" opacity="0.5" />
      <g strokeLinejoin="round" strokeLinecap="round" stroke={dark} strokeWidth="2">
        <Body kind={kind} fill={`url(#${g('b')})`} accent={`url(#${g('t')})`} c={c} />
      </g>
      {boss && (
        <g stroke={dark} strokeWidth="1.4" strokeLinejoin="round">
          <path d="M33 14 L38 3 L45 11 L50 0 L55 11 L62 3 L67 14 L61 18 L39 18 Z" fill={`url(#${g('t')})`} />
          <circle cx="50" cy="9" r="2" fill="#fff" />
        </g>
      )}
    </svg>
  )
}

function Eyes({ c, x = 50, y = 40, gap = 9, r = 3 }: { c: string; x?: number; y?: number; gap?: number; r?: number }) {
  return (
    <g>
      {[-1, 1].map((s) => <circle key={s} cx={x + s * gap} cy={y} r={r * 2.2} fill={c} opacity="0.35" />)}
      {[-1, 1].map((s) => <ellipse key={`e${s}`} cx={x + s * gap} cy={y} rx={r * 1.1} ry={r * 0.8} fill={c} stroke="none" transform={`rotate(${s * 14} ${x + s * gap} ${y})`} />)}
    </g>
  )
}

function Body({ kind, fill, accent, c }: { kind: MonsterKind; fill: string; accent: string; c: string }): ReactNode {
  const dark = '#070b14', mid = '#2b3957'
  switch (kind) {
    case 'slime':
      return (
        <g>
          <path d="M14 82 Q10 52 34 42 Q50 30 66 42 Q90 52 86 82 Q50 94 14 82 Z" fill={c} opacity="0.85" />
          <path d="M24 56 Q32 44 46 42" stroke="#fff" strokeWidth="3" fill="none" opacity="0.5" />
          <Eyes c="#020617" x={50} y={62} gap={11} r={3.2} />
          <path d="M42 74 Q50 80 58 74" fill="none" stroke="#020617" />
          <circle cx="72" cy="52" r="3" fill="#fff" opacity="0.4" stroke="none" />
        </g>
      )
    case 'mushroom':
      return (
        <g>
          <path d="M38 56 L36 86 Q50 92 64 86 L62 56 Z" fill="#cbb994" />
          <path d="M8 56 Q10 20 50 16 Q90 20 92 56 Q50 64 8 56 Z" fill={c} />
          {[[28, 40, 5], [52, 30, 6], [72, 44, 4.5], [40, 50, 3]].map(([x, y, r]) => <circle key={`${x}`} cx={x} cy={y} r={r} fill="#f8fafc" opacity="0.85" stroke="none" />)}
          <Eyes c="#020617" x={50} y={68} gap={7} r={2.4} />
          <path d="M45 77 Q50 80 55 77" fill="none" stroke="#020617" />
        </g>
      )
    case 'rat':
      return (
        <g>
          <path d="M70 70 Q96 76 92 52 Q90 66 72 62" fill="none" stroke="#c9a0a0" strokeWidth="3" />
          <path d="M18 78 Q14 54 36 46 Q58 40 72 52 Q84 64 78 80 Z" fill={fill} />
          <path d="M26 52 L20 30 L38 42 Z M44 44 L42 24 L56 42 Z" fill={fill} />
          <path d="M14 66 L4 70 L14 74 Z" fill="#c9a0a0" />
          <Eyes c={c} x={34} y={56} gap={6} r={2.2} />
          <path d="M10 62 L0 58 M10 68 L0 68" stroke="#cbd5e1" strokeWidth="1" />
          <path d="M18 78 L18 90 M34 80 L34 90 M60 82 L60 90 M74 80 L76 90" strokeWidth="3" />
        </g>
      )
    case 'bat':
      return (
        <g>
          <path d="M50 52 L4 28 Q10 52 22 60 Q30 54 36 62 Q42 56 50 66 Z" fill={fill} />
          <path d="M50 52 L96 28 Q90 52 78 60 Q70 54 64 62 Q58 56 50 66 Z" fill={fill} />
          <ellipse cx="50" cy="58" rx="12" ry="16" fill={fill} />
          <path d="M42 44 L38 28 L48 40 Z M58 44 L62 28 L52 40 Z" fill={fill} />
          <Eyes c={c} x={50} y={52} gap={5} r={2} />
          <path d="M47 62 L48 67 L50 63 L52 67 L53 62" fill="#f8fafc" stroke="none" />
        </g>
      )
    case 'wolf':
      return (
        <g>
          <path d="M70 66 Q94 60 92 40 Q86 56 72 56 Z" fill={fill} />
          <path d="M22 88 Q16 60 34 50 L30 26 L44 40 Q58 36 68 44 Q84 54 80 88 Z" fill={fill} />
          <path d="M16 54 L8 62 L22 66 Z" fill={fill} />
          <path d="M16 54 L34 44 L38 58 L22 66 Z" fill={fill} />
          <path d="M42 40 L50 24 L56 42 Z" fill={fill} />
          <Eyes c={c} x={30} y={53} gap={5} r={2} />
          <path d="M14 62 L18 68 L21 63" fill="#f8fafc" stroke="none" />
          <path d="M34 88 L34 94 M48 88 L48 94 M64 88 L64 94" strokeWidth="3" />
        </g>
      )
    case 'undead':
      return (
        <g>
          <path d="M26 76 Q22 56 28 40 Q34 14 50 14 Q66 14 72 40 Q78 56 74 76 L64 76 L64 66 L36 66 L36 76 Z" fill="#d9d4c2" />
          <ellipse cx="38" cy="42" rx="8.5" ry="10" fill="#050810" /><ellipse cx="62" cy="42" rx="8.5" ry="10" fill="#050810" />
          <circle cx="38" cy="43" r="3" fill={c} stroke="none" /><circle cx="62" cy="43" r="3" fill={c} stroke="none" />
          <path d="M46 54 L50 62 L54 54 Z" fill="#050810" />
          <path d="M38 66 L38 76 M46 66 L46 76 M54 66 L54 76 M62 66 L62 76" stroke="#050810" strokeWidth="1.6" />
          <path d="M28 82 Q50 96 72 82 L66 90 L34 90 Z" fill="#d9d4c2" />
          <path d="M20 30 L28 40 M80 30 L72 40" stroke={c} strokeWidth="2" opacity="0.7" />
        </g>
      )
    case 'reptile':
      return (
        <g>
          <path d="M8 84 Q4 58 28 48 Q36 30 54 32 Q72 34 78 48 Q94 52 92 66 Q84 62 74 66 Q70 84 50 88 Q24 90 8 84 Z" fill={fill} />
          <path d="M54 32 L60 18 L66 34 Z M70 40 L82 30 L78 46 Z" fill={accent} />
          <path d="M30 60 L40 70 L50 60 L60 70 L70 62" fill="none" stroke={c} strokeWidth="2.4" />
          <Eyes c="#fde047" x={62} y={44} gap={0} r={2.6} />
          <path d="M80 54 L96 56 L82 60 Z" fill="#f8fafc" stroke="none" />
        </g>
      )
    case 'spider':
      return (
        <g>
          {[-1, 1].flatMap((s) => [[-8, 0], [-18, 8], [-26, 18], [-30, 30]].map(([, dy], i) => (
            <path key={`${s}${i}`} d={`M${50 + s * 8} ${56 - i * 2} Q${50 + s * (30 + i * 4)} ${34 - i * 4 + dy} ${50 + s * (36 + i * 4)} ${76 + dy / 2}`} fill="none" strokeWidth="3.4" stroke={mid} />
          )))}
          <ellipse cx="50" cy="64" rx="19" ry="17" fill={fill} />
          <ellipse cx="50" cy="40" rx="12" ry="11" fill={fill} />
          {[[-4, 0], [4, 0], [-8, 4], [8, 4]].map(([dx, dy], i) => <circle key={i} cx={50 + dx} cy={38 + dy} r="2.4" fill={c} stroke="none" />)}
          <path d="M44 50 L40 58 M56 50 L60 58" stroke="#e2e8f0" strokeWidth="2" />
          <path d="M44 62 L50 78 L56 62" fill="none" stroke={c} strokeWidth="2" opacity="0.8" />
        </g>
      )
    case 'fey':
      return (
        <g>
          <path d="M50 54 L8 24 Q6 56 26 70 Q40 66 50 60 Z" fill={c} opacity="0.55" />
          <path d="M50 54 L92 24 Q94 56 74 70 Q60 66 50 60 Z" fill={c} opacity="0.55" />
          <path d="M42 54 Q50 48 58 54 L62 84 L38 84 Z" fill={fill} />
          <circle cx="50" cy="38" r="11" fill="#d8c1a8" />
          <path d="M38 36 Q50 20 62 36 Q56 30 50 30 Q44 30 38 36" fill={c} />
          <path d="M39 38 L32 34 M61 38 L68 34" stroke="#d8c1a8" strokeWidth="2.4" />
          <Eyes c={c} x={50} y={40} gap={4} r={1.5} />
          <circle cx="50" cy="94" r="0" />
          {[[16, 80, 2.4], [84, 76, 2], [24, 14, 1.8], [78, 12, 2.2]].map(([x, y, r]) => <circle key={`${x}`} cx={x} cy={y} r={r} fill={c} stroke="none" />)}
        </g>
      )
    case 'golem':
      return (
        <g>
          <path d="M26 88 L22 56 L34 46 L66 46 L78 56 L74 88 Z" fill={fill} />
          <path d="M10 60 Q6 44 20 42 L28 56 L22 78 L12 76 Z M90 60 Q94 44 80 42 L72 56 L78 78 L88 76 Z" fill={fill} />
          <path d="M34 46 L36 24 L64 24 L66 46 Z" fill={fill} />
          <path d="M38 34 L62 34" stroke={c} strokeWidth="4" /><circle cx="50" cy="34" r="2.4" fill="#fff" stroke="none" />
          <path d="M34 62 L44 66 L40 80 M66 62 L58 70 L62 82" fill="none" stroke={c} strokeWidth="2" opacity="0.8" />
          <path d="M44 56 L56 56 L50 68 Z" fill={accent} />
        </g>
      )
    case 'minotaur':
      return (
        <g>
          <path d="M30 88 L26 56 Q26 44 36 42 L64 42 Q74 44 74 56 L70 88 Z" fill={fill} />
          <path d="M34 42 Q28 24 38 20 L62 20 Q72 24 66 42 Q50 50 34 42 Z" fill={fill} />
          <path d="M34 24 Q14 24 10 6 Q22 12 34 18 Z M66 24 Q86 24 90 6 Q78 12 66 18 Z" fill="#e5e7eb" />
          <Eyes c={c} x={50} y={32} gap={8} r={2.4} />
          <ellipse cx="50" cy="44" rx="8" ry="5" fill="#2d1b14" /><circle cx="46" cy="44" r="1.2" fill="#000" stroke="none" /><circle cx="54" cy="44" r="1.2" fill="#000" stroke="none" />
          <path d="M20 58 Q8 60 10 74 L20 70 Z M80 58 Q92 60 90 74 L80 70 Z" fill={fill} />
          <path d="M30 70 L70 70" stroke={c} strokeWidth="3" />
        </g>
      )
    case 'giant':
      return (
        <g>
          <path d="M24 92 L18 52 Q18 38 34 36 L66 36 Q82 38 82 52 L76 92 Z" fill={fill} />
          <path d="M36 36 Q32 14 50 12 Q68 14 64 36 Z" fill={fill} />
          <path d="M10 56 Q0 70 8 84 L22 80 L26 54 Z M90 56 Q100 70 92 84 L78 80 L74 54 Z" fill={fill} />
          <Eyes c={c} x={50} y={26} gap={6} r={2.2} />
          <path d="M42 36 L44 42 L48 38 L52 42 L56 38 L58 36" fill="#f8fafc" stroke={dark} strokeWidth="1" />
          <path d="M32 56 L68 56 M30 70 L70 70" stroke={c} strokeWidth="2" opacity="0.6" />
        </g>
      )
    case 'demon':
      return (
        <g>
          <path d="M50 50 L2 20 Q8 52 24 64 Q40 62 50 62 Z" fill={fill} />
          <path d="M50 50 L98 20 Q92 52 76 64 Q60 62 50 62 Z" fill={fill} />
          <path d="M34 92 L30 56 Q30 44 40 42 L60 42 Q70 44 70 56 L66 92 Z" fill={fill} />
          <path d="M36 42 Q34 22 50 20 Q66 22 64 42 Z" fill={fill} />
          <path d="M36 28 Q22 22 20 4 Q32 12 40 22 Z M64 28 Q78 22 80 4 Q68 12 60 22 Z" fill={accent} />
          <Eyes c={c} x={50} y={32} gap={7} r={2.4} />
          <path d="M42 40 Q50 46 58 40" fill="none" stroke={c} strokeWidth="1.6" />
          <path d="M50 52 L56 62 L50 74 L44 62 Z" fill={c} opacity="0.85" />
        </g>
      )
    case 'dragon':
      return (
        <g>
          <path d="M44 56 L2 22 Q4 54 22 68 Q34 66 44 62 Z" fill={fill} />
          <path d="M56 56 L98 22 Q96 54 78 68 Q66 66 56 62 Z" fill={fill} />
          <path d="M10 28 L30 56 M22 38 L36 58 M90 28 L70 56 M78 38 L64 58" stroke={c} strokeWidth="1.4" opacity="0.8" />
          <path d="M38 90 Q32 60 40 48 Q44 34 50 34 Q56 34 60 48 Q68 60 62 90 Z" fill={fill} />
          <path d="M40 48 Q36 30 50 22 Q64 30 60 48 Q50 56 40 48 Z" fill={fill} />
          <path d="M42 28 L36 12 L48 22 Z M58 28 L64 12 L52 22 Z" fill={accent} />
          <Eyes c={c} x={50} y={36} gap={6} r={2.2} />
          <path d="M44 48 L46 52 L50 49 L54 52 L56 48" fill="#f8fafc" stroke="none" />
          <path d="M44 66 L56 66 M44 74 L56 74" stroke={c} strokeWidth="2" opacity="0.7" />
        </g>
      )
    case 'imp':
      return (
        <g>
          <path d="M70 72 Q94 70 90 48 Q86 64 70 62 Z" fill={c} />
          <path d="M34 92 L32 62 Q32 52 42 50 L58 50 Q68 52 68 62 L66 92 Z" fill={c} opacity="0.9" />
          <path d="M34 50 Q30 28 50 26 Q70 28 66 50 Z" fill={c} />
          <path d="M36 32 L28 14 L44 26 Z M64 32 L72 14 L56 26 Z" fill={fill} />
          <Eyes c="#fde047" x={50} y={40} gap={7} r={2.4} />
          <path d="M42 50 Q50 58 58 50" fill="none" stroke="#020617" strokeWidth="1.8" />
          <path d="M44 20 Q50 6 56 20" fill="#f97316" stroke="none" opacity="0.9" />
        </g>
      )
    default:
      return (
        <g>
          <path d="M28 92 L24 58 Q24 46 36 44 L64 44 Q76 46 76 58 L72 92 Z" fill={fill} />
          <path d="M14 58 Q8 70 16 82 L26 78 L28 56 Z M86 58 Q92 70 84 82 L74 78 L72 56 Z" fill={fill} />
          <ellipse cx="50" cy="30" rx="15" ry="16" fill="#4c6a3a" />
          <path d="M35 24 Q50 10 65 24 L66 30 L34 30 Z" fill={fill} />
          <path d="M35 28 L24 22 L34 38 Z M65 28 L76 22 L66 38 Z" fill="#4c6a3a" />
          <Eyes c={c} x={50} y={32} gap={6} r={2.2} />
          <path d="M43 42 L46 38 L50 42 L54 38 L57 42" fill="#f8fafc" stroke={dark} strokeWidth="1" />
          <path d="M32 66 L68 66 M34 76 L66 76" stroke={c} strokeWidth="2" opacity="0.6" />
          <path d="M80 34 L88 70" stroke="#94a3b8" strokeWidth="3.4" />
        </g>
      )
  }
}
