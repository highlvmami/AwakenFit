package com.awakenfit.app.widget

import android.app.PendingIntent
import android.appwidget.AppWidgetManager
import android.appwidget.AppWidgetProvider
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.widget.RemoteViews
import com.awakenfit.app.MainActivity
import com.awakenfit.app.R

/**
 * M4 — home screen widget: streak, level and today's quest progress.
 *
 * The widget cannot run the web app, so the app pushes the numbers (and the labels, in the user's language) through
 * [AwakenWidgetPlugin] whenever they change; the widget only draws what was last saved. Tapping it opens the app.
 */
class AwakenWidgetProvider : AppWidgetProvider() {

    override fun onUpdate(context: Context, manager: AppWidgetManager, ids: IntArray) {
        for (id in ids) manager.updateAppWidget(id, render(context))
    }

    companion object {
        const val PREFS = "awaken_widget"

        /** Redraws every placed widget with the saved values. Returns how many widgets are on the home screen. */
        fun refreshAll(context: Context): Int {
            val manager = AppWidgetManager.getInstance(context)
            val ids = manager.getAppWidgetIds(ComponentName(context, AwakenWidgetProvider::class.java))
            if (ids.isNotEmpty()) {
                val views = render(context)
                for (id in ids) manager.updateAppWidget(id, views)
            }
            return ids.size
        }

        private fun render(context: Context): RemoteViews {
            val p = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
            val views = RemoteViews(context.packageName, R.layout.widget_awaken)
            val streak = p.getInt("streak", 0)
            val level = p.getInt("level", 1)
            val done = p.getInt("questsDone", 0)
            val total = p.getInt("questsTotal", 0)
            views.setTextViewText(R.id.widget_streak, "🔥 $streak")
            views.setTextViewText(R.id.widget_streak_label, p.getString("streakLabel", context.getString(R.string.widget_streak)))
            views.setTextViewText(R.id.widget_level, "Lv $level")
            views.setTextViewText(R.id.widget_level_label, p.getString("levelLabel", context.getString(R.string.widget_level)))
            views.setTextViewText(R.id.widget_quests, "$done/$total")
            views.setTextViewText(R.id.widget_quests_label, p.getString("questsLabel", context.getString(R.string.widget_quests)))
            views.setProgressBar(R.id.widget_progress, if (total > 0) total else 1, done.coerceAtMost(if (total > 0) total else 1), false)
            views.setTextViewText(R.id.widget_status, p.getString("statusLabel", context.getString(R.string.widget_open_app)))

            val open = Intent(context, MainActivity::class.java).apply { flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP }
            val pending = PendingIntent.getActivity(context, 0, open, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE)
            views.setOnClickPendingIntent(R.id.widget_root, pending)
            return views
        }
    }
}
