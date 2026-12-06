import { Component, lazy, Suspense, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Skeleton } from '../../system-ui/states'
import type { CharacterSceneProps } from '../../three/CharacterScene'

const CharacterScene = lazy(() => import('../../three/CharacterScene'))

/** Shows a message instead of a blank box when WebGL is missing or the scene crashes. */
class SceneBoundary extends Component<{ fallback: ReactNode; children: ReactNode }, { failed: boolean }> {
  state = { failed: false }
  static getDerivedStateFromError() { return { failed: true } }
  render() { return this.state.failed ? this.props.fallback : this.props.children }
}

function NoWebGl() {
  const { t } = useTranslation()
  return <div className="flex h-full items-center justify-center p-4 text-center text-sm text-slate-400">{t('character.noWebgl')}</div>
}

/** Lazy 3D character: three.js downloads only when a character is on screen. */
export function CharacterView(props: CharacterSceneProps) {
  return (
    <SceneBoundary fallback={<NoWebGl />}>
      <Suspense fallback={<Skeleton className={props.className ?? 'h-full w-full'} />}>
        <CharacterScene {...props} />
      </Suspense>
    </SceneBoundary>
  )
}
