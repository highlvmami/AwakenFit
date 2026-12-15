import { Glyph } from '../../system-ui/Glyph'
import { DungeonArt } from '../../design/DungeonArt'
import { MonsterArt } from '../../design/MonsterArt'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useSearchParams } from 'react-router-dom'
import { playSound } from '../../system-ui/sound'
import { notify } from '../../system-ui/notificationStore'
import { SkeletonGrid } from '../../system-ui/states'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { loc } from '../training/types'
import { combatApi } from './combatApi'
import { RankPerksCard } from './RankPerks'
import { Bar, BattlePlayer, Chance, RankBadge, RequirementLine, RewardLine, UnitChip } from './components'
import { useBattles, useClasses, useCodex, useCombatMutation, useCombatOverview, useSkills, useTitles } from './hooks'
import { DUNGEON_RANKS, moveSkill, rankColor, skillTiers } from './logic'
import type { Battle, Boss, ClassInfo, CombatOverview, Exam, Gate, Skill } from './types'

const TABS = ['battle', 'class', 'skills', 'titles', 'codex', 'history'] as const
type Tab = (typeof TABS)[number]

/** Stage 8 — spec §7 and the Solo Leveling systems in one place. */
export function CombatPage() {
  const { t } = useTranslation()
  const [params, setParams] = useSearchParams()
  const tab = (TABS as readonly string[]).includes(params.get('tab') ?? '') ? (params.get('tab') as Tab) : 'battle'
  const overview = useCombatOverview()
  const [battle, setBattle] = useState<Battle | null>(null)

  return (
    <div className="mx-auto max-w-5xl space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-xl font-bold tracking-widest text-sky-200 uppercase">{t('combat.title')}</h1>
        {overview.data && <HunterStrip o={overview.data} />}
      </div>
      <nav className="flex flex-wrap gap-1" aria-label={t('combat.title')}>
        {TABS.map((k) => (
          <button key={k} type="button" aria-current={tab === k ? 'page' : undefined}
            className={`px-3 py-1 text-sm ${tab === k ? 'system-button' : 'system-button-ghost'}`}
            onClick={() => setParams(k === 'battle' ? {} : { tab: k })}>
            {t(`combat.tabs.${k}`)}
            {k === 'skills' && (overview.data?.skillPoints ?? 0) > 0 && <span className="ml-1 rounded bg-amber-400 px-1 text-[10px] font-bold text-slate-950">{overview.data?.skillPoints}</span>}
            {k === 'class' && overview.data?.canAwaken && <span className="ml-1 text-amber-300">!</span>}
          </button>
        ))}
      </nav>
      {tab === 'battle' && (overview.data ? <BattleTab o={overview.data} onBattle={setBattle} /> : <SkeletonGrid cells={6} />)}
      {tab === 'class' && <ClassTab />}
      {tab === 'skills' && <SkillsTab />}
      {tab === 'titles' && <TitlesTab />}
      {tab === 'codex' && <CodexTab />}
      {tab === 'history' && <HistoryTab onBattle={setBattle} />}
      {battle && <BattlePlayer battle={battle} onClose={() => setBattle(null)} />}
    </div>
  )
}

function HunterStrip({ o }: { o: CombatOverview }) {
  const { t, i18n } = useTranslation()
  return (
    <div className="flex flex-wrap items-center gap-3 text-sm">
      <RankBadge rank={o.rank} />
      <span className="text-slate-300">{t('combat.rankLabel', { rank: o.rank })}</span>
      {o.className && <span style={{ color: o.classColor ?? undefined }}>{o.classIcon} {loc(o.className, i18n.language)}</span>}
      {o.titleName && <span className="text-amber-200">{o.titleIcon} «{loc(o.titleName, i18n.language)}»</span>}
    </div>
  )
}

// ================================================================================================ battle tab

function BattleTab({ o, onBattle }: { o: CombatOverview; onBattle: (b: Battle) => void }) {
  const { t, i18n } = useTranslation()
  const h = o.hero
  const fight = useCombatMutation((run: () => Promise<Battle>) => run(), (b) => { playSound('open'); onBattle(b) })
  return (
    <div className="space-y-4">
      {o.canAwaken && (
        <Link to="/combat?tab=class" className="system-card block border-amber-400/60 text-amber-100 event-pulse"><Glyph e="⚡" /> {t('combat.awakenReady', { level: o.awakeningLevel })}</Link>
      )}
      <section className="system-card grid gap-3 sm:grid-cols-[1fr_1fr]" aria-label={t('combat.hero')}>
        <div className="space-y-2">
          <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('combat.hero')}</h2>
          <Bar value={h.unit.maxHp} max={h.unit.maxHp} color="bg-emerald-500" label={t('combat.hp')} />
          <Bar value={h.unit.maxMp} max={h.unit.maxMp} color="bg-sky-500" label={t('combat.mp')} thin />
          <dl className="grid grid-cols-3 gap-1 text-xs">
            {([['damage', h.unit.damage], ['defense', h.unit.defense], ['hitRate', `${h.unit.hitRate}%`], ['dodgeRate', `${h.unit.dodgeRate}%`], ['critChance', `${h.unit.critChance}%`], ['attackSpeed', `×${h.unit.attackSpeed}`]] as const).map(([k, v]) => (
              <div key={k} className="rounded bg-slate-900/60 p-1"><dt className="text-slate-400">{t(`combat.stat.${k}`)}</dt><dd className="font-semibold text-slate-100">{v}</dd></div>
            ))}
          </dl>
        </div>
        <div className="space-y-2 text-sm">
          <h3 className="text-xs tracking-widest text-sky-300 uppercase">{t('combat.equippedSkills')}</h3>
          {h.skills.length === 0 ? <p className="text-xs text-slate-400">{t('combat.noSkills')} <Link className="text-sky-300 underline" to="/combat?tab=skills">{t('combat.tabs.skills')}</Link></p> : (
            <ul className="space-y-1">
              {h.skills.map((s) => <li key={s.key} className="flex justify-between text-xs"><span><Glyph e={s.icon} /> {loc(s.name, i18n.language)} <span className="text-slate-400">Lv{s.level}</span></span><span className="text-slate-300">{s.effect === 'Heal' ? '+' : ''}{Math.round(s.amount)} · {s.mpCost} MP</span></li>)}
            </ul>
          )}
          <h3 className="pt-1 text-xs tracking-widest text-sky-300 uppercase">{t('combat.potions')}</h3>
          <p className="text-xs text-slate-300"><Glyph e="❤" /> {h.hpPotions} × {Math.round(h.hpPotionAmount)}  · <Glyph e="🔷" /> {h.mpPotions} × {Math.round(h.mpPotionAmount)} <span className="text-slate-500">({t('combat.potionLimit', { n: h.maxPotions })})</span></p>
          {h.hpPotions + h.mpPotions === 0 && <Link to="/market" className="text-xs text-sky-300 underline">{t('combat.buyPotions')}</Link>}
        </div>
      </section>

      {o.perks && <RankPerksCard rank={o.rank} perks={o.perks} />}

      {o.event && (o.event.status === 'active' || o.event.status === 'completed') && <EventCard e={o.event} />}

      {o.exam && <ExamCard exam={o.exam} rank={o.rank} busy={fight.isPending} onFight={() => fight.mutate(combatApi.exam)} />}
      {o.boss && <BossCard boss={o.boss} busy={fight.isPending} onFight={() => fight.mutate(combatApi.fightBoss)} />}

      <DungeonSection o={o} busy={fight.isPending} onEnter={(key) => fight.mutate(() => combatApi.enterGate(key))} />
    </div>
  )
}

/** Dungeons: pick a class (F to S), then the dungeons of that class are listed below. */
function DungeonSection({ o, busy, onEnter }: { o: CombatOverview; busy: boolean; onEnter: (key: string) => void }) {
  const { t } = useTranslation()
  const [rank, setRank] = useState<string>(o.rank)
  const list = o.gates.filter((g) => g.rank === rank)
  const info = o.gates.find((g) => g.rank === rank)
  return (
    <section className="space-y-3" aria-label={t('combat.dungeons')}>
      <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('combat.dungeons')}</h2>
      <p className="text-xs text-slate-400">{t('combat.dungeonsHelp')}</p>
      <div className="flex flex-wrap gap-1.5" role="tablist" aria-label={t('combat.dungeons')}>
        {DUNGEON_RANKS.map((r) => {
          const n = o.gates.filter((g) => g.rank === r).length
          const on = rank === r
          return (
            <button key={r} type="button" role="tab" aria-selected={on} onClick={() => setRank(r)}
              className={`flex h-12 w-12 flex-col items-center justify-center rounded border-2 text-lg font-black leading-none transition ${on ? 'bg-slate-800' : 'opacity-70 hover:opacity-100'}`}
              style={{ borderColor: rankColor(r), color: rankColor(r), boxShadow: on ? `0 0 14px ${rankColor(r)}88` : undefined }}>
              {r}<span className="mt-0.5 text-[9px] font-normal text-slate-400">{n}</span>
            </button>
          )
        })}
      </div>
      {info && <p className="text-xs text-slate-300">{t('combat.dungeonClass', { rank })} · {t('combat.rankEntries', { n: info.rankEntriesLeft, max: info.rankEntriesMax })}</p>}
      {list.length === 0 && <p className="system-card text-sm text-slate-400">{t('combat.noDungeons')}</p>}
      <div className="grid gap-3 sm:grid-cols-2">
        {list.map((g) => <GateCard key={g.key} gate={g} busy={busy} onEnter={() => onEnter(g.key)} />)}
      </div>
    </section>
  )
}

function Blocked({ code }: { code: string | null }) {
  const { t } = useTranslation()
  if (!code) return null
  return <p className="text-xs text-amber-300"><Glyph e="🔒" /> {t(`errors.${code}`, { defaultValue: code })}</p>
}

function GateCard({ gate: g, busy, onEnter }: { gate: Gate; busy: boolean; onEnter: () => void }) {
  const { t, i18n } = useTranslation()
  const locked = g.blocked === 'GATE_LEVEL' || g.blocked === 'GATE_RANK'
  return (
    <article className={`system-card space-y-2 ${locked ? 'opacity-60' : ''}`} style={{ borderColor: `${rankColor(g.rank)}99` }}>
      <div className="-mx-1 -mt-1 overflow-hidden rounded-sm"><DungeonArt gateKey={g.key} rank={g.rank} width={640} height={150} className="h-28 w-full" /></div>
      <div className="flex items-start justify-between gap-2">
        <div>
          <h3 className="font-semibold text-slate-100"><Glyph e={g.icon} /> {loc(g.name, i18n.language)}</h3>
          <p className="text-xs text-slate-400">{loc(g.description, i18n.language)}</p>
        </div>
        <RankBadge rank={g.rank} size="sm" />
      </div>
      <p className="text-xs text-slate-300">
        {t('combat.minLevel', { level: g.minLevel })} · {t('combat.waves', { n: g.waves.length })} · <span className="inline-flex gap-0.5 align-middle">{g.waves.flat().map((u, i) => <MonsterArt key={i} monsterKey={u.key} rank={u.rank} boss={u.boss} size={26} />)}</span>
      </p>
      <RequirementLine req={g.requirement} />
      <RewardLine reward={g.reward} />
      <div className="flex items-center justify-between gap-2">
        <span className="text-xs text-slate-400">{t('combat.clears', { n: g.clearsToday, max: g.dailyClears })} · {t('combat.attempts', { n: g.attemptsToday, max: g.maxAttempts })}</span>
        {!locked && <Chance value={g.winChance} />}
      </div>
      <Blocked code={g.blocked} />
      <button type="button" className="system-button w-full" disabled={!!g.blocked || busy} onClick={onEnter}>{t('combat.enter')}</button>
    </article>
  )
}

function BossCard({ boss: b, busy, onFight }: { boss: Boss; busy: boolean; onFight: () => void }) {
  const { t, i18n } = useTranslation()
  return (
    <section className="system-card space-y-2 border-amber-400/60" aria-label={t('combat.weeklyBoss')}>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-sm tracking-widest text-amber-200 uppercase"><Glyph e="🐉" /> {t('combat.weeklyBoss')} · {b.week}</h2>
        <span className="text-xs text-slate-400">{t('combat.until', { day: b.weekEnds })}</span>
      </div>
      <div className="flex flex-wrap items-center gap-3">
        <UnitChip unit={b.unit} />
        {b.minions.map((m) => <UnitChip key={m.id} unit={m} />)}
        <div className="min-w-48 flex-1 space-y-1">
          <h3 className="text-lg font-bold text-amber-100">{loc(b.name, i18n.language)} <RankBadge rank={b.rank} size="sm" /></h3>
          <p className="text-xs text-slate-300">{loc(b.description, i18n.language)}</p>
          <p className="text-xs text-slate-400">HP {b.unit.maxHp} · {t('combat.stat.damage')} {b.unit.damage}</p>
          {b.wonThisWeek ? <p className="text-xs text-emerald-300"><Glyph e="✓" /> {t('combat.bossDone')}</p> : <RewardLine reward={b.reward} />}
          {!b.wonThisWeek && <p className="text-xs text-sky-300">+1 {t('combat.skillPoint')}</p>}
        </div>
      </div>
      <div className="flex items-center justify-between gap-2">
        <span className="text-xs text-slate-400">{t('combat.attempts', { n: b.attemptsToday, max: b.attemptsPerDay })}</span>
        <Chance value={b.winChance} />
      </div>
      <Blocked code={b.blocked} />
      <button type="button" className="system-button w-full" disabled={!!b.blocked || busy} onClick={onFight}>{t('combat.fightBoss')}</button>
    </section>
  )
}

function ExamCard({ exam: e, rank, busy, onFight }: { exam: Exam; rank: string; busy: boolean; onFight: () => void }) {
  const { t } = useTranslation()
  return (
    <section className="system-card space-y-2" style={{ borderColor: `${rankColor(e.rank)}aa` }} aria-label={t('combat.exam')}>
      <div className="flex items-center gap-3">
        <RankBadge rank={rank} /><span className="text-xl text-slate-400">→</span><RankBadge rank={e.rank} />
        <div>
          <h2 className="text-sm tracking-widest text-sky-200 uppercase"><Glyph e="🎖" /> {t('combat.exam')}</h2>
          <p className="text-xs text-slate-400">{t('combat.examHelp')}</p>
        </div>
      </div>
      <p className="text-xs text-slate-300">{t('combat.minLevel', { level: e.minLevel })} · <Glyph e={e.boss.icon} /> HP {e.boss.maxHp} · {t('combat.stat.damage')} {e.boss.damage}</p>
      <RequirementLine req={e.requirement} />
      <RewardLine reward={e.reward} />
      <div className="flex items-center justify-between gap-2">
        <span className="text-xs text-slate-400">{t('combat.attempts', { n: e.attemptsToday, max: e.attemptsPerDay })}</span>
        {e.blocked !== 'EXAM_LEVEL' && <Chance value={e.winChance} />}
      </div>
      <Blocked code={e.blocked} />
      <button type="button" className="system-button w-full" disabled={!!e.blocked || busy} onClick={onFight}>{t('combat.takeExam')}</button>
    </section>
  )
}

export function EventCard({ e }: { e: NonNullable<CombatOverview['event']> }) {
  const { t, i18n } = useTranslation()
  const ends = new Date(e.endsAt).toLocaleTimeString(i18n.language, { hour: '2-digit', minute: '2-digit' })
  return (
    <section className={`system-card space-y-1 border-red-500/70 ${e.status === 'active' ? 'event-pulse' : ''}`} aria-label={t('combat.event')}>
      <p className="text-xs tracking-widest text-red-300 uppercase">{t('combat.event')} · {t(`combat.eventStatus.${e.status}`)}</p>
      <h3 className="font-semibold text-slate-100"><Glyph e={e.icon} /> {loc(e.name, i18n.language)}</h3>
      <p className="text-xs text-slate-300">{loc(e.description, i18n.language)}</p>
      <RequirementLine req={e.requirement} />
      <p className="text-xs text-slate-400">{e.xpMultiplier > 1 && <span className="text-amber-300">XP ×{e.xpMultiplier} · </span>}{t('combat.eventEnds', { time: ends })}</p>
      <RewardLine reward={e.reward} />
    </section>
  )
}

// ================================================================================================ class tab (A6)

function ClassTab() {
  const { t, i18n } = useTranslation()
  const q = useClasses()
  const [pick, setPick] = useState<ClassInfo | null>(null)
  const awaken = useCombatMutation((key: string) => combatApi.awaken(key), () => {
    playSound('levelUp')
    notify({ variant: 'success', title: t('combat.awakened') }, false)
    setPick(null)
  })
  if (!q.data) return <SkeletonGrid cells={6} />
  const c = q.data
  return (
    <div className="space-y-3">
      <div className="system-card text-sm text-slate-300">
        {c.current ? t('combat.classCurrent') : c.canChoose ? t('combat.classChoose') : t('combat.classLocked', { level: c.awakeningLevel, now: c.level })}
        {c.current && c.changeCost > 0 && <span className="text-slate-400"> {t('combat.classChange', { cost: c.changeCost })}</span>}
      </div>
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        {c.classes.map((x) => (
          <article key={x.key} className={`system-card space-y-2 ${c.current === x.key ? 'ring-2' : ''}`} style={{ borderColor: x.color, '--tw-ring-color': x.color } as React.CSSProperties}>
            <div className="flex items-center justify-between">
              <h3 className="text-lg font-bold" style={{ color: x.color }}><Glyph e={x.icon} /> {loc(x.name, i18n.language)}</h3>
              {x.recommended && <span className="rounded bg-amber-400/90 px-1 text-[10px] font-bold text-slate-950">{t('combat.recommended')}</span>}
            </div>
            <p className="text-xs text-slate-300">{loc(x.description, i18n.language)}</p>
            <p className="text-xs text-slate-400">{t('combat.primary')}: {x.primary.join(', ')} · {t('combat.fit', { score: x.score })}</p>
            <p className="text-xs text-emerald-300">{[...Object.entries(x.stats).map(([k, v]) => `${k} +${v}`), ...Object.entries(x.bonuses).map(([k, v]) => `${t(`progress.derived.${k}`, { defaultValue: k })} +${v}`)].join(' · ')}</p>
            {c.current === x.key ? <p className="text-center text-xs text-sky-300"><Glyph e="✓" /> {t('combat.yourClass')}</p> : (
              <button type="button" className="system-button w-full" disabled={!c.canChoose} onClick={() => setPick(x)}>{c.current ? t('combat.switchClass') : t('combat.awaken')}</button>
            )}
          </article>
        ))}
      </div>
      {pick && (
        <SystemWindow modal title={`${loc(pick.name, i18n.language)}`} onClose={() => setPick(null)}
          actions={<><button type="button" className="system-button-ghost" onClick={() => setPick(null)}>{t('common.cancel')}</button><button type="button" className="system-button" disabled={awaken.isPending} onClick={() => awaken.mutate(pick.key)}>{t('combat.confirmAwaken')}</button></>}>
          <p className="text-sm text-slate-200">{c.current ? t('combat.switchWarn', { cost: c.changeCost, have: c.diamonds }) : t('combat.awakenWarn')}</p>
        </SystemWindow>
      )}
    </div>
  )
}

// ================================================================================================ skills tab (A7)

function SkillsTab() {
  const { t, i18n } = useTranslation()
  const q = useSkills()
  const learn = useCombatMutation((key: string) => combatApi.learn(key), () => playSound('success'))
  const equip = useCombatMutation((keys: string[]) => combatApi.equip(keys))
  if (!q.data) return <SkeletonGrid cells={6} />
  const tree = q.data
  const tiers = skillTiers(tree.skills)
  const toggle = (s: Skill) => {
    const next = s.equipped ? tree.equipped.filter((k) => k !== s.key) : [...tree.equipped, s.key]
    equip.mutate(next)
  }
  const card = (s: Skill) => <SkillCard key={s.key} s={s} busy={learn.isPending || equip.isPending} canEquip={tree.equipped.length < tree.maxEquipped} onLearn={() => learn.mutate(s.key)} onToggle={() => toggle(s)} />
  return (
    <div className="space-y-4">
      <div className="system-card flex flex-wrap items-center justify-between gap-2 text-sm">
        <span className="text-amber-200"><Glyph e="✦" /> {t('combat.freePoints', { n: tree.free })}</span>
        <span className="text-xs text-slate-400">{t('combat.pointSources', { level: tree.sources.level, rank: tree.sources.rank, boss: tree.sources.boss })}</span>
      </div>
      <section className="system-card space-y-2" aria-label={t('combat.battleOrder')}>
        <h2 className="text-xs tracking-widest text-sky-300 uppercase">{t('combat.battleOrder')} ({tree.equipped.length}/{tree.maxEquipped})</h2>
        {tree.equipped.length === 0 ? <p className="text-xs text-slate-400">{t('combat.noSkills')}</p> : (
          <ol className="flex flex-wrap gap-2">
            {tree.equipped.map((k, i) => {
              const s = tree.skills.find((x) => x.key === k)
              return (
                <li key={k} className="flex items-center gap-1 rounded border border-slate-700 px-2 py-1 text-xs">
                  <span>{i + 1}. <Glyph e={s?.icon} /> {s ? loc(s.name, i18n.language) : k}</span>
                  <button type="button" className="px-1 text-slate-400" aria-label={t('combat.moveUp')} disabled={i === 0} onClick={() => equip.mutate(moveSkill(tree.equipped, k, -1))}>↑</button>
                  <button type="button" className="px-1 text-slate-400" aria-label={t('combat.moveDown')} disabled={i === tree.equipped.length - 1} onClick={() => equip.mutate(moveSkill(tree.equipped, k, 1))}>↓</button>
                </li>
              )
            })}
          </ol>
        )}
      </section>
      <section className="space-y-2" aria-label={t('combat.commonSkills')}>
        <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('combat.commonSkills')}</h2>
        {tiers.common.map((list, i) => <div key={i} className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">{list.map(card)}</div>)}
      </section>
      <section className="space-y-2" aria-label={t('combat.classSkills')}>
        <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t('combat.classSkills')}</h2>
        {tree.classKey ? tiers.cls.map((list, i) => <div key={i} className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">{list.map(card)}</div>)
          : <p className="text-xs text-slate-400">{t('combat.classSkillsLocked')} <Link className="text-sky-300 underline" to="/combat?tab=class">{t('combat.tabs.class')}</Link></p>}
      </section>
    </div>
  )
}

function SkillCard({ s, busy, canEquip, onLearn, onToggle }: { s: Skill; busy: boolean; canEquip: boolean; onLearn: () => void; onToggle: () => void }) {
  const { t, i18n } = useTranslation()
  const active = s.kind === 'Active'
  const effects = [...Object.entries(s.stats).map(([k, v]) => `${k} +${v}`), ...Object.entries(s.bonuses).map(([k, v]) => `${t(`progress.derived.${k}`, { defaultValue: k })} +${v}`)]
  return (
    <article className={`system-card space-y-1 ${s.level > 0 ? 'border-sky-400/60' : 'opacity-90'}`}>
      <div className="flex items-start justify-between gap-2">
        <h3 className="text-sm font-semibold text-slate-100"><Glyph e={s.icon} /> {loc(s.name, i18n.language)}</h3>
        <span className="text-xs text-slate-400 tabular-nums">{s.level}/{s.maxLevel}</span>
      </div>
      <p className="text-[11px] text-slate-400">{t(`combat.skillKind.${s.kind}`)}{active && ` · ${t(`combat.effect.${s.effect}`)} · ${s.mpCost} MP · ${t('combat.cooldown', { n: s.cooldown })}`} · T{s.tier}</p>
      <p className="text-xs text-slate-300">{loc(s.description, i18n.language)}</p>
      {active && <p className="text-xs text-emerald-300">{s.level > 0 ? `${Math.round(s.amount)} → ` : ''}{Math.round(s.nextAmount)}</p>}
      {!active && effects.length > 0 && <p className="text-xs text-emerald-300">{effects.join(' · ')} / Lv</p>}
      {s.blocked && s.blocked !== 'SKILL_POINTS' && s.blocked !== 'SKILL_MAX' && <p className="text-[11px] text-amber-300"><Glyph e="🔒" /> {t(`errors.${s.blocked}`, { level: s.minLevel })}</p>}
      <div className="flex gap-2 pt-1">
        <button type="button" className="system-button flex-1 px-2 py-1 text-xs" disabled={!!s.blocked || busy} onClick={onLearn}>{s.level === 0 ? t('combat.learn') : t('combat.upgrade')}</button>
        {active && s.level > 0 && (
          <button type="button" className="system-button-ghost px-2 py-1 text-xs" disabled={busy || (!s.equipped && !canEquip)} onClick={onToggle}>{s.equipped ? t('combat.unequip') : t('combat.equip')}</button>
        )}
      </div>
    </article>
  )
}

// ================================================================================================ titles tab (A9)

function TitlesTab() {
  const { t, i18n } = useTranslation()
  const q = useTitles()
  const set = useCombatMutation((key: string | null) => combatApi.setTitle(key), () => playSound('success'))
  if (!q.data) return <SkeletonGrid cells={6} />
  return (
    <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
      {q.data.titles.map((x) => (
        <article key={x.key} className={`system-card space-y-1 ${x.unlocked ? '' : 'opacity-50'} ${x.active ? 'border-amber-300' : ''}`}>
          <h3 className="font-semibold text-amber-100"><Glyph e={x.icon} /> «{loc(x.name, i18n.language)}»</h3>
          <p className="text-xs text-slate-300">{loc(x.description, i18n.language)}</p>
          <p className="text-xs text-emerald-300">{[...Object.entries(x.stats).map(([k, v]) => `${k} +${v}`), ...Object.entries(x.bonuses).map(([k, v]) => `${t(`progress.derived.${k}`, { defaultValue: k })} +${v}`)].join(' · ')}</p>
          {x.unlocked ? (
            <button type="button" className={x.active ? 'system-button-ghost w-full text-xs' : 'system-button w-full text-xs'} disabled={set.isPending}
              onClick={() => set.mutate(x.active ? null : x.key)}>{x.active ? t('combat.removeTitle') : t('combat.wearTitle')}</button>
          ) : <p className="text-xs text-slate-500"><Glyph e="🔒" /> {t(`combat.unlock.${x.unlock}`, { value: x.value })}</p>}
        </article>
      ))}
    </div>
  )
}

// ================================================================================================ codex tab (J6)

function CodexTab() {
  const { t, i18n } = useTranslation()
  const q = useCodex()
  if (!q.data) return <SkeletonGrid cells={8} />
  return (
    <div className="space-y-4">
      <p className="text-xs text-slate-400">{t('combat.codexHelp', { values: q.data.categories[0]?.milestones.join('/') ?? '' })} <RewardLine reward={q.data.milestoneReward} /></p>
      {q.data.categories.map((c) => (
        <section key={c.kind} className="system-card space-y-2" aria-label={t(`combat.codex.${c.kind}`)}>
          <div className="flex items-center justify-between gap-2">
            <h2 className="text-sm tracking-widest text-sky-300 uppercase">{t(`combat.codex.${c.kind}`)}</h2>
            <span className="text-xs text-slate-300">{c.found}/{c.total} · %{c.percent}</span>
          </div>
          <Bar value={c.percent} max={100} color="bg-sky-500" thin />
          <ul className="grid grid-cols-4 gap-1 sm:grid-cols-8">
            {c.entries.map((e) => (
              <li key={e.key} title={e.found ? loc(e.name, i18n.language) : '???'}
                className={`flex flex-col items-center rounded border p-1 text-center ${e.found ? 'border-slate-600' : 'border-slate-800 opacity-40'}`}>
                <span className={`text-2xl ${e.found ? '' : 'brightness-0'}`} aria-hidden><Glyph e={e.icon} /></span>
                <span className="text-[10px] leading-tight text-slate-300">{e.found ? loc(e.name, i18n.language) : '???'}</span>
              </li>
            ))}
          </ul>
        </section>
      ))}
    </div>
  )
}

// ================================================================================================ history

function HistoryTab({ onBattle }: { onBattle: (b: Battle) => void }) {
  const { t, i18n } = useTranslation()
  const q = useBattles()
  const open = useCombatMutation((id: string) => combatApi.battle(id), onBattle)
  if (!q.data) return <SkeletonGrid cells={4} />
  if (q.data.length === 0) return <p className="system-card text-sm text-slate-400">{t('combat.noBattles')}</p>
  return (
    <ul className="space-y-2">
      {q.data.map((b) => (
        <li key={b.id} className="system-card flex flex-wrap items-center justify-between gap-2 text-sm">
          <span><Glyph e={b.icon} /> {loc(b.name, i18n.language)} <span className="text-xs text-slate-400">· {new Date(b.createdAt).toLocaleString(i18n.language)}</span></span>
          <span className="flex items-center gap-2">
            <span className={b.won ? 'text-emerald-300' : 'text-red-300'}>{b.won ? t('combat.victory') : t('combat.defeat')}</span>
            <button type="button" className="system-button-ghost px-2 py-0.5 text-xs" onClick={() => open.mutate(b.id)}>▶ {t('combat.replay')}</button>
          </span>
        </li>
      ))}
    </ul>
  )
}
