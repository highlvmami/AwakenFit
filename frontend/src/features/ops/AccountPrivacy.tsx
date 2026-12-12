import { Glyph } from '../../system-ui/Glyph'
import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { notify } from '../../system-ui/notificationStore'
import { ErrorText } from '../admin/shared'
import { useAuthStore } from '../auth/authStore'
import { useFeature } from '../flags/useFeatures'
import { GoogleButton } from './google'
import { opsApi } from './opsApi'

const sectionTitle = 'mb-2 text-sm font-semibold tracking-widest text-sky-300 uppercase'

/** Stage 14 — account settings: Google link (G7), first password, data export and account deletion (G8). */
export function AccountPrivacySections() {
  const user = useAuthStore((s) => s.user)
  if (user?.isDemo) return <DemoNotice />
  return (
    <>
      <GoogleSection />
      {user && user.hasPassword === false && <SetPasswordSection />}
      <ExportSection />
      <DeletionSection />
    </>
  )
}

function DemoNotice() {
  const { t } = useTranslation()
  return <section className="system-card text-sm text-amber-200">{t('ops.demo.locked')}</section>
}

function GoogleSection() {
  const { t } = useTranslation()
  const user = useAuthStore((s) => s.user)
  const enabled = useFeature('auth.google')
  const link = useMutation({ mutationFn: opsApi.linkGoogle, onSuccess: (u) => useAuthStore.getState().setUser(u) })
  const unlink = useMutation({ mutationFn: opsApi.unlinkGoogle, onSuccess: (u) => useAuthStore.getState().setUser(u) })
  if (!enabled && !user?.googleLinked) return null
  return (
    <section className="system-card text-sm">
      <h2 className={sectionTitle}>{t('ops.google.title')}</h2>
      {user?.googleLinked ? (
        <div className="flex flex-wrap items-center gap-3">
          <span className="text-emerald-300"><Glyph e="✓" /> {t('ops.google.linked')}</span>
          <button type="button" className="system-button-ghost px-2 py-1" disabled={unlink.isPending} onClick={() => unlink.mutate()}>{t('ops.google.unlink')}</button>
        </div>
      ) : (
        <div className="flex flex-col gap-2">
          <p className="text-slate-300">{t('ops.google.linkHelp')}</p>
          <GoogleButton text="continue_with" onToken={(token) => link.mutate(token)} />
        </div>
      )}
      <ErrorText error={link.error ?? unlink.error} />
    </section>
  )
}

function SetPasswordSection() {
  const { t } = useTranslation()
  const [password, setPassword] = useState('')
  const save = useMutation({
    mutationFn: () => opsApi.setPassword(password),
    onSuccess: (u) => { useAuthStore.getState().setUser(u); notify({ variant: 'success', title: t('ops.password.saved') }) },
  })
  return (
    <section className="system-card text-sm">
      <h2 className={sectionTitle}>{t('ops.password.title')}</h2>
      <p className="mb-2 text-slate-300">{t('ops.password.help')}</p>
      <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); save.mutate() }}>
        <input type="password" autoComplete="new-password" className="system-input flex-1" required minLength={8} value={password}
          aria-label={t('account.password.new')} onChange={(e) => setPassword(e.target.value)} />
        <button type="submit" className="system-button px-3" disabled={save.isPending}>{t('common.save')}</button>
      </form>
      <ErrorText error={save.error} />
    </section>
  )
}

function ExportSection() {
  const { t } = useTranslation()
  const download = useMutation({
    mutationFn: opsApi.exportData,
    onSuccess: (blob) => {
      const url = URL.createObjectURL(blob)
      const a = document.createElement('a')
      a.href = url
      a.download = `awakenfit-export-${new Date().toISOString().slice(0, 10)}.json`
      a.click()
      setTimeout(() => URL.revokeObjectURL(url), 10_000)
    },
  })
  return (
    <section className="system-card text-sm">
      <h2 className={sectionTitle}>{t('ops.export.title')}</h2>
      <p className="mb-2 text-slate-300">{t('ops.export.help')}</p>
      <button type="button" className="system-button" disabled={download.isPending} onClick={() => download.mutate()}>
        {download.isPending ? t('ops.export.working') : t('ops.export.button')}
      </button>
      <ErrorText error={download.error} />
    </section>
  )
}

function DeletionSection() {
  const { t } = useTranslation()
  const user = useAuthStore((s) => s.user)
  const [asking, setAsking] = useState(false)
  const [secret, setSecret] = useState('')
  const [reason, setReason] = useState('')
  const request = useMutation({
    mutationFn: () => opsApi.requestDeletion(user?.hasPassword === false
      ? { confirmUserName: secret, reason: reason || undefined }
      : { password: secret, reason: reason || undefined }),
    onSuccess: (s) => {
      if (user) useAuthStore.getState().setUser({ ...user, deletionScheduledFor: s.scheduledFor })
      setAsking(false)
      setSecret('')
    },
  })
  if (user?.deletionScheduledFor) return null // the banner above every page handles cancelling
  return (
    <section className="system-card border-red-500/40 text-sm">
      <h2 className="mb-2 text-sm font-semibold tracking-widest text-red-300 uppercase">{t('ops.deletion.title')}</h2>
      <p className="mb-2 text-slate-300">{t('ops.deletion.help')}</p>
      {!asking ? (
        <button type="button" className="system-button-ghost border-red-500/60 text-red-200" onClick={() => setAsking(true)}>{t('ops.deletion.start')}</button>
      ) : (
        <form className="flex flex-col gap-2" onSubmit={(e) => { e.preventDefault(); request.mutate() }}>
          <label className="flex flex-col gap-1">
            {user?.hasPassword === false ? t('ops.deletion.typeName', { name: user.userName }) : t('ops.deletion.password')}
            <input className="system-input" required type={user?.hasPassword === false ? 'text' : 'password'}
              autoComplete={user?.hasPassword === false ? 'off' : 'current-password'} value={secret} onChange={(e) => setSecret(e.target.value)} />
          </label>
          <label className="flex flex-col gap-1">{t('ops.deletion.reason')}
            <textarea className="system-input min-h-16" maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
          </label>
          <ErrorText error={request.error} />
          <div className="flex gap-2">
            <button type="submit" className="system-button bg-red-600/80" disabled={request.isPending}>{t('ops.deletion.confirm')}</button>
            <button type="button" className="system-button-ghost" onClick={() => setAsking(false)}>{t('common.cancel')}</button>
          </div>
        </form>
      )}
    </section>
  )
}
