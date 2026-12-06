import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { CharacterView } from './CharacterView'
import { backgroundCss, resolveParts, type Quality } from './logic'
import type { CharacterAppearance, GearLooks, Part, VisualState } from './types'

/**
 * C6 — the character on a stage with the user's K7 profile background and frame. Used on the profile tab and on
 * another hunter's showcase page.
 */
export function CharacterShowcase({ appearance, parts, visual, quality, actions, caption, gear, companion }: {
  appearance: CharacterAppearance; parts: Part[]; visual: VisualState; quality: Quality; actions?: ReactNode; caption?: ReactNode
} & GearLooks) {
  const { t } = useTranslation()
  const { single } = resolveParts(appearance, parts)
  const frame = single.frame
  const style = {
    background: backgroundCss(single.background),
    '--frame-a': frame?.shape === 'rank' ? visual.auraColor : frame?.color ?? '#334155',
    '--frame-b': frame?.color2 ?? frame?.color ?? '#334155',
  } as React.CSSProperties
  return (
    <section className={`profile-frame frame-${frame?.shape ?? 'none'} relative flex h-full min-h-80 flex-col overflow-hidden rounded-sm`} style={style}
      aria-label={t('character.showcase')}>
      <CharacterView className="h-80 w-full flex-1 lg:h-[26rem]" appearance={appearance} parts={parts} visual={visual} quality={quality} gear={gear} companion={companion}
        camera="threeQuarter" autoRotate label={t('character.showcaseLabel', { rank: visual.rank })} />
      <div className="pointer-events-none absolute top-2 left-2 rounded bg-slate-950/70 px-2 py-1 text-xs tracking-widest" style={{ color: visual.auraColor }}>
        {t('character.rankAura', { rank: visual.rank })}
      </div>
      {(caption || actions) && (
        <div className="flex flex-wrap items-center justify-between gap-2 bg-slate-950/70 p-2">
          <div className="text-xs text-slate-300">{caption}</div>
          <div className="flex flex-wrap gap-2">{actions}</div>
        </div>
      )}
    </section>
  )
}
