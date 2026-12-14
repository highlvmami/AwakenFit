import { Component, lazy, Suspense, type ReactNode } from 'react'
import { Skeleton } from '../../system-ui/states'
import { useCharacter, useQuality } from '../character/hooks'
import { useInventory } from '../economy/hooks'
import type { CombatEvent, Unit } from './types'

const BattleStage = lazy(() => import('../../three/BattleStage'))

class Boundary extends Component<{ children: ReactNode }, { failed: boolean }> {
  state = { failed: false }
  static getDerivedStateFromError() { return { failed: true } }
  render() { return this.state.failed ? null : this.props.children }
}

/** The 3D arena above the replay. Renders nothing when WebGL or the character is unavailable, so the log still works. */
export function BattleArena({ units, defeated, enraged, event, tick }: { units: Unit[]; defeated: string[]; enraged: string[]; event: CombatEvent | null; tick: number }) {
  const character = useCharacter().data
  const inv = useInventory().data
  const quality = useQuality()
  if (!character) return null
  return (
    <Boundary>
      <Suspense fallback={<Skeleton className="h-52 w-full" />}>
        <BattleStage className="h-52 w-full overflow-hidden rounded border border-slate-800" appearance={character.appearance} parts={character.parts} visual={character.visual}
          quality={quality} gear={inv?.loadout.showGear ? inv.looks : null} units={units} defeated={defeated} enraged={enraged} event={event} tick={tick} />
      </Suspense>
    </Boundary>
  )
}
