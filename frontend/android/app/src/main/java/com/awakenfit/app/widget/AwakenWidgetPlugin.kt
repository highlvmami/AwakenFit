package com.awakenfit.app.widget

import android.content.Context
import com.getcapacitor.JSObject
import com.getcapacitor.Plugin
import com.getcapacitor.PluginCall
import com.getcapacitor.PluginMethod
import com.getcapacitor.annotation.CapacitorPlugin

/** M4 — the bridge the web app uses to hand the widget its numbers (`AwakenWidget.update({...})`). */
@CapacitorPlugin(name = "AwakenWidget")
class AwakenWidgetPlugin : Plugin() {

    @PluginMethod
    fun update(call: PluginCall) {
        val ctx = context
        ctx.getSharedPreferences(AwakenWidgetProvider.PREFS, Context.MODE_PRIVATE).edit()
            .putInt("streak", call.getInt("streak", 0) ?: 0)
            .putInt("level", call.getInt("level", 1) ?: 1)
            .putInt("questsDone", call.getInt("questsDone", 0) ?: 0)
            .putInt("questsTotal", call.getInt("questsTotal", 0) ?: 0)
            .putBoolean("trainedToday", call.getBoolean("trainedToday", false) ?: false)
            .putString("streakLabel", call.getString("streakLabel"))
            .putString("levelLabel", call.getString("levelLabel"))
            .putString("questsLabel", call.getString("questsLabel"))
            .putString("statusLabel", call.getString("statusLabel"))
            .apply()
        val placed = AwakenWidgetProvider.refreshAll(ctx)
        call.resolve(JSObject().put("widgets", placed))
    }
}
