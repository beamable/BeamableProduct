package com.beamable.push

import com.beamable.deeplink.DeepLinkNormalizer
// R is generated under the module namespace (com.beamable.notifications), not this package.
import com.beamable.notifications.R
import com.google.firebase.messaging.FirebaseMessagingService
import com.google.firebase.messaging.RemoteMessage
import org.json.JSONObject

/**
 * Firebase Cloud Messaging entry point.
 *
 * Forwards token refreshes and incoming messages to [PushManager]. All callbacks
 * here run off the main thread; [PushManager] dispatches are thread-safe.
 */
class PushFirebaseService : FirebaseMessagingService() {

    /** Called when a new FCM registration token is generated. */
    override fun onNewToken(token: String) {
        PushManager.dispatchToken(token)
    }

    /** Called for every incoming FCM message (data and/or notification payload). */
    override fun onMessageReceived(remoteMessage: RemoteMessage) {
        // Complete the deep link to a full scheme URL up front, so every downstream consumer
        // (foreground dispatch, receive hook, tap intent / cold-start launch) sees the same
        // ready-to-route value rather than a schemeless fragment.
        val data = DeepLinkNormalizer.normalizeDataMap(applicationContext, remoteMessage.data)

        // Flatten the (normalized) data map plus any notification title/body into one JSON blob.
        val json = buildMessageJson(data, remoteMessage.notification)

        // Receive-time hook — fires in foreground, background, AND killed states
        // (data-only messages). Runs before any display/dispatch branching, and must never
        // throw out of here. Returns the built event (or null on failure) so we can also offer
        // it to custom-style renderers below.
        val event = invokeNotificationReceived(remoteMessage, data, json)

        if (PushManager.isForeground) {
            // App is visible: hand the raw message to the engine to decide how to
            // present it (e.g. in-game toast) rather than posting a system tray item.
            PushManager.dispatchForegroundMessage(json)
            return
        }

        // App is backgrounded. Note: FCM auto-displays messages that contain a
        // "notification" block; we explicitly display *data-only* messages here so
        // they still produce a tappable, deep-link-carrying notification.
        if (remoteMessage.notification == null) {
            // Custom-style renderers (app-provided, for styles the shared lib doesn't build) get
            // first chance to own display. If one consumes the notification, we post nothing here
            // so there's no duplicate / plain-fallback post.
            if (event != null && PushManager.dispatchStyleRender(applicationContext, event)) return
            displayDataMessage(remoteMessage, data)
        }
    }

    /**
     * Builds the receive event, fires the native delivery (`beam_delivered`) funnel event, then dispatches
     * to EVERY registered handler with each handler's failure isolated. Never throws out.
     */
    private fun invokeNotificationReceived(
        remoteMessage: RemoteMessage,
        data: Map<String, String>,
        dataJson: String,
    ): PushReceivedEvent? {
        return try {
            val intentData = NotificationIntentData.fromDataMap(data)
            // Native funnel delivery (`beam_delivered`) — works in foreground AND closed-app data path.
            BeamableAnalytics.trackFunnel(
                applicationContext, intentData, BeamableAnalytics.FunnelType.Delivered
            )
            val event = PushReceivedEvent(
                messageId = remoteMessage.messageId,
                dataJson = dataJson,
                sentTimeMillis = remoteMessage.sentTime,
                receivedTimeMillis = System.currentTimeMillis(),
                wasForeground = PushManager.isForeground,
                deepLink = data[NotificationIntentData.KEY_DEEPLINK],
                intentData = intentData
            )
            PushManager.dispatchNotificationReceived(applicationContext, event)
            event
        } catch (t: Throwable) {
            PushManager.dispatchError("notification_received", t.message ?: t.toString())
            null
        }
    }

    /** Builds a JSON object from the data map and (optional) notification fields. */
    private fun buildMessageJson(
        data: Map<String, String>,
        notification: RemoteMessage.Notification?,
    ): String {
        val obj = JSONObject()
        for ((k, v) in data) obj.put(k, v)
        notification?.let { n ->
            n.title?.let { obj.put("title", it) }
            n.body?.let { obj.put("body", it) }
        }
        return obj.toString()
    }

    /** Constructs a [NotificationTemplate] from the data payload and displays it. */
    private fun displayDataMessage(remoteMessage: RemoteMessage, data: Map<String, String>) {
        val title = data["title"] ?: remoteMessage.notification?.title ?: ""
        val body = data["body"] ?: remoteMessage.notification?.body ?: ""
        val channelId = data["channelId"]
            ?: getString(R.string.beamable_default_channel)
        val deepLink = data["deeplink"]

        // Carry every data entry forward so the engine can read it on tap. Styling fields
        //  drive the built-in presets in NotificationBuilder; badge is orthogonal.
        // Custom styles (not built into the lib) are handled earlier by a PushNotificationStyleRenderer;
        // if none consumed the message, an unknown style falls back to the default notification here.
        val template = NotificationTemplate(
            id = 0,
            title = title,
            body = body,
            smallIconResName = data["smallIcon"],
            channelId = channelId,
            dataPayload = data,
            deepLinkUrl = deepLink,
            imageUrl = data["imageUrl"],
            style = data["style"],
            badge = data["badge"]?.toIntOrNull(),
            category = data["category"],
            // Payload-authored action buttons (raw JSON array string). Rendered when the push names no
            // registered category, so a journey's own button labels work with no app-side setup.
            buttons = data[ActionButtons.KEY_BUTTONS]
        ).let {
            // A 0 id would overwrite itself repeatedly; give data pushes a stable
            // per-message id derived from the FCM message id when available.
            if (it.id == 0) it.copy(id = notificationId(data, remoteMessage.messageId)) else it
        }

        try {
            NotificationBuilder.show(applicationContext, template)
        } catch (t: Throwable) {
            PushManager.dispatchError("remote_display", t.message ?: t.toString())
        }
    }

    companion object {
        /**
         * A rail retry of a page it already delivered sends the same outreach again under a new FCM
         * message id. Keying the notification on the outreach makes the repeat replace the first one
         * instead of showing a second (F-96); pushes without one keep the per-message id.
         */
        internal fun notificationId(data: Map<String, String>, messageId: String?): Int {
            val key = NotificationIntentData.fromDataMap(data).outreachId
                ?: messageId
                ?: System.nanoTime().toString()
            return key.hashCode() and Int.MAX_VALUE
        }
    }
}
