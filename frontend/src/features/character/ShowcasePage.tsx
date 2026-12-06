import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { useParams } from 'react-router-dom'
import { ApiError } from '../../lib/apiError'
import { EmptyState, SkeletonList } from '../../system-ui/states'
import { characterApi } from './characterApi'
import { CharacterShowcase } from './CharacterShowcase'
import { useQuality } from './hooks'

/** C6 — another hunter's character showcase (/u/:userName/character). Friends arrive in stage 9. */
export function ShowcasePage() {
  const { t } = useTranslation()
  const { userName = '' } = useParams()
  const quality = useQuality()
  const q = useQuery({ queryKey: ['showcase', userName], queryFn: () => characterApi.showcase(userName), retry: false })
  if (q.isLoading) return <SkeletonList rows={3} />
  if (q.error) {
    const code = q.error instanceof ApiError ? q.error.code : ''
    return <EmptyState icon="🔒" title={t(code === 'PROFILE_PRIVATE' ? 'character.privateTitle' : 'character.notFound')} body={t('character.privateBody')} />
  }
  const s = q.data!
  return (
    <div className="mx-auto max-w-3xl">
      <h1 className="mb-3 text-xl font-bold tracking-wider text-sky-100">{s.userName}</h1>
      <CharacterShowcase appearance={s.appearance} parts={s.parts} visual={s.visual} quality={quality} gear={s.gear} companion={s.companion}
        caption={<>{t('progress.level')} {s.level} · {t('progress.rank')} {s.visual.rank}</>} />
    </div>
  )
}
