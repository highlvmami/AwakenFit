import { registerPlugin } from '@capacitor/core'
import { useEffect } from 'react'
import { useTranslation } from 'react-i18next'
import { isNative, platform } from '../../app/config'
import { useProgress } from '../progress/hooks'
import { useToday } from '../quests/QuestsPages'

/** What the Android home screen widget (M4) shows. Labels come from the app's i18n so the widget speaks the user's language. */
export interface WidgetData {
  streak: number
  level: number
  questsDone: number
  questsTotal: number
  trainedToday: boolean
  streakLabel: string
  levelLabel: string
  questsLabel: string
  statusLabel: string
}

interface AwakenWidgetPlugin {
  update(data: WidgetData): Promise<{ widgets: number }>
}

const AwakenWidget = registerPlugin<AwakenWidgetPlugin>('AwakenWidget')

let last = ''

/** Sends the numbers to the native widget only when they changed (no-op on the web). */
export async function pushWidget(data: WidgetData): Promise<void> {
  if (!isNative() || platform() !== 'android') return
  const key = JSON.stringify(data)
  if (key === last) return
  last = key
  try {
    await AwakenWidget.update(data)
  } catch {
    last = '' // an older APK without the widget plugin; try again on the next change
  }
}

/** M4 — keeps the home screen widget in step with streak, level and today's quests while the app runs. */
export function useWidgetSync() {
  const { t } = useTranslation()
  const progress = useProgress()
  const today = useToday()
  const level = progress.data?.level
  const day = today.data
  useEffect(() => {
    if (level == null || !day) return
    const done = day.daily.filter((q) => q.status === 'Completed').length
    void pushWidget({
      streak: day.streak.current,
      level,
      questsDone: done,
      questsTotal: day.daily.length,
      trainedToday: day.streak.trainedToday,
      streakLabel: t('widget.streak'),
      levelLabel: t('widget.level'),
      questsLabel: t('widget.quests'),
      statusLabel: day.streak.trainedToday ? t('widget.trained') : t('widget.notYet'),
    })
  }, [level, day, t])
}
