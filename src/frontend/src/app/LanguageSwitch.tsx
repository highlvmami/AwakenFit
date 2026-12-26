import { useTranslation } from 'react-i18next'
import { SUPPORTED_LANGUAGES, setLanguage, type Language } from '../i18n'

export function LanguageSwitch() {
  const { t, i18n } = useTranslation()
  return (
    <label className="flex items-center gap-2 text-xs text-slate-400">
      <span className="sr-only">{t('common.language')}</span>
      <select
        aria-label={t('common.language')}
        className="rounded-sm border border-slate-600/60 bg-slate-950/70 px-2 py-1 text-slate-200"
        value={i18n.language}
        onChange={(e) => setLanguage(e.target.value as Language)}
      >
        {SUPPORTED_LANGUAGES.map((l) => (
          <option key={l} value={l}>{l.toUpperCase()}</option>
        ))}
      </select>
    </label>
  )
}
