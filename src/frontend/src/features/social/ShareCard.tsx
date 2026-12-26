import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { APP_NAME } from '../../app/config'
import { notify } from '../../system-ui/notificationStore'
import { SystemWindow } from '../../system-ui/SystemWindow'
import { useAuthStore } from '../auth/authStore'
import { useCombatOverview } from '../combat/hooks'
import { rankColor } from '../combat/logic'
import { useProgress } from '../progress/hooks'
import { loc } from '../training/types'
import { drawShareCard, shareCanvas, topStats, type ShareCardModel } from './shareCard'
import { create } from 'zustand'

export type ShareKind = 'profile' | 'level' | 'record' | 'rank' | 'achievement' | 'workout' | 'boss' | 'week'

/** One share dialog for the whole app, so it can be opened from overlays that close right after (level-up). */
export const useShareCard = create<{ open: { kind: ShareKind; detail?: string } | null; show: (kind: ShareKind, detail?: string) => void; hide: () => void }>((set) => ({
  open: null,
  show: (kind, detail) => set({ open: { kind, detail } }),
  hide: () => set({ open: null }),
}))

/** H9 — "Share" button that opens a preview of the 1080×1920 card and sends it to the share sheet (or downloads it). */
export function ShareCardButton({ kind, detail, className = 'system-button-ghost px-3 py-1 text-sm', onClick }: { kind: ShareKind; detail?: string; className?: string; onClick?: () => void }) {
  const { t } = useTranslation()
  const show = useShareCard((s) => s.show)
  return <button type="button" className={className} onClick={() => { onClick?.(); show(kind, detail) }}>{t('social.share.button')}</button>
}

export function ShareCardHost() {
  const { open, hide } = useShareCard()
  return open ? <ShareCardDialog kind={open.kind} detail={open.detail} onClose={hide} /> : null
}

function ShareCardDialog({ kind, detail, onClose }: { kind: ShareKind; detail?: string; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  const canvas = useRef<HTMLCanvasElement>(null)
  const user = useAuthStore((s) => s.user)
  const progress = useProgress().data
  const combat = useCombatOverview().data
  const [busy, setBusy] = useState(false)
  const rank = combat?.rank ?? 'E'
  const model: ShareCardModel | null = progress && user ? {
    appName: APP_NAME,
    motto: t('social.share.motto'),
    userName: user.userName,
    level: progress.level,
    rank,
    title: combat?.titleName ? loc(combat.titleName, i18n.language) : null,
    headline: t(`social.share.headline.${kind}`),
    detail: detail ?? t(`social.share.detail.${kind}`, { level: progress.level, rank }),
    stats: topStats(progress.stats),
    footer: window.location.host || APP_NAME,
    accent: kind === 'rank' ? rankColor(rank) : '#38bdf8',
  } : null
  useEffect(() => { if (model && canvas.current) drawShareCard(canvas.current, model) }, [JSON.stringify(model)]) // eslint-disable-line react-hooks/exhaustive-deps
  const share = async () => {
    if (!canvas.current) return
    setBusy(true)
    try {
      const r = await shareCanvas(canvas.current, `${APP_NAME.toLowerCase()}-${kind}.png`, t(`social.share.headline.${kind}`))
      if (r === 'downloaded') notify({ variant: 'success', title: t('social.share.downloaded') })
      onClose()
    } finally { setBusy(false) }
  }
  return (
    <SystemWindow modal title={t('social.share.title')} onClose={onClose}
      actions={<>
        <button type="button" className="system-button-ghost" onClick={onClose}>{t('common.close')}</button>
        <button type="button" className="system-button" disabled={!model || busy} onClick={() => void share()}>{t('social.share.send')}</button>
      </>}>
      <canvas ref={canvas} className="mx-auto aspect-[9/16] max-h-[60vh] w-auto rounded-sm border border-sky-400/30" aria-label={t('social.share.preview')} role="img" />
    </SystemWindow>
  )
}
