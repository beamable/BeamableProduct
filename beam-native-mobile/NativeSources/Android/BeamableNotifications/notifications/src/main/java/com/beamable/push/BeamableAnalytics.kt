package com.beamable.push

import android.content.Context
import android.content.SharedPreferences
import android.util.Log
import org.json.JSONArray
import org.json.JSONObject
import java.io.OutputStream
import java.net.HttpURLConnection
import java.net.URL
import java.util.concurrent.Executors

/**
 * Native funnel-analytics POSTer.
 *
 * Fires Beamable CoreEvent funnel events directly from native code so they work even when the
 * JS/C# VM is dead (closed-app FCM path). Events are POSTed fire-and-forget with a short timeout
 * to `/api/analytics/events`, falling back to `/report/custom_batch/{cid}/{pid}/{gamerTag}`.
 *
 * Auth (Decision Q5): the SDK persists the player's access + refresh token into shared prefs
 * (readable here because the FCM handler runs in the app process). Native attaches
 * `Authorization: Bearer {accessToken}` + `X-BEAM-SCOPE: {cid}.{pid}`. If the access token is
 * stale it refreshes first using the refresh token (refresh needs no bearer) then POSTs.
 *
 * NO realm secret is embedded in the library; everything comes from the persisted creds.
 */
object BeamableAnalytics {

    private const val TAG = "BeamableAnalytics"

    /** Shared-prefs namespace the SDK writes player auth into. */
    const val PREFS_NAME = "beamable_notifications_auth"
    const val KEY_ACCESS_TOKEN = "access_token"
    const val KEY_REFRESH_TOKEN = "refresh_token"
    const val KEY_ACCESS_TOKEN_EXPIRES_AT = "access_token_expires_at" // epoch millis
    const val KEY_CID = "cid"
    const val KEY_PID = "pid"
    const val KEY_HOST = "host" // e.g. https://api.beamable.com

    /** CoreEvent constants. */
    private const val CORE_OP = "g.core"

    /** The push rail's federation namespace; the fallback for pushes sent before the rail stamped it. */
    private const val PUSH_FEDERATION_ID = "push"

    /** Short fire-and-forget timeouts (ms) — must stay well within the FCM ~10s budget. */
    private const val CONNECT_TIMEOUT_MS = 4_000
    private const val READ_TIMEOUT_MS = 4_000

    /** Refresh if the token expires within this skew window. */
    private const val EXPIRY_SKEW_MS = 60_000L

    /** SharedPreferences key holding the JSON array of persisted-for-replay funnel events. */
    const val KEY_PENDING_FUNNEL = "pending_funnel"

    /** Cap on persisted-for-replay funnel events so a long offline streak can't grow unbounded. */
    private const val MAX_PENDING_FUNNEL = 200

    private val executor = Executors.newSingleThreadExecutor { r ->
        Thread(r, "beamable-analytics").apply { isDaemon = true }
    }

    /**
     * A funnel stage. [wire] is the CoreEvent name (`e`) the platform watches — every platform-
     * emitted name lives in the reserved `beam_` namespace, and an event under any other spelling is
     * simply never matched (the request still returns 202). [label] is the human-readable stage
     * name reported to listeners; it keeps the pre-`beam_` spellings (delivery is still "Received").
     *
     * No Converted: the platform concludes a conversion when the player meets a journey
     * objective, and ignores any a device reports.
     */
    enum class FunnelType(val wire: String, val label: String) {
        Sent("beam_sent", "Sent"),
        Delivered("beam_delivered", "Received"),
        Opened("beam_opened", "Opened"),
        Clicked("beam_clicked", "Clicked");

        companion object {
            /**
             * Resolves a persisted or bridged stage name. Accepts the member name, the wire name and
             * the label, so events queued for replay by an older build (which stored "Received")
             * still resolve.
             */
            fun fromName(value: String?): FunnelType? =
                if (value.isNullOrEmpty()) null
                else values().firstOrNull { it.name == value || it.wire == value || it.label == value }
        }
    }

    // ---- Public entry points -------------------------------------------------

    /**
     * Fires a funnel event for [intent] of [type], fire-and-forget. No-op unless the intent is a
     * tracked journey (journeyId + nodeId) AND carries a gamerTag. The realm scope comes
     * from the intent's cidPid or, failing that, the stored auth cid/pid (mirroring iOS, which
     * fills cidPid from persisted auth); if neither is known yet the event is persisted for replay
     * once the SDK calls configureAuth. [offer] is the single offer this event concerns
     * (Clicked), omitted otherwise.
     */
    fun trackFunnel(
        context: Context,
        intent: NotificationIntentData,
        type: FunnelType,
        offer: NotificationOffer? = null
    ) {
        // gamerTag is intent-only (no stored fallback); cidPid is resolved later from the intent
        // OR stored auth (see resolveScope), so don't hard-require it here — that would drop
        // events that iOS sends via its auth-config scope fallback.
        if (!intent.isTrackedJourney() || intent.gamerTag.isNullOrEmpty()) {
            Log.i(
                TAG,
                "funnel ${type.name} skipped: not a tracked journey or missing gamerTag " +
                    "(journeyId=${intent.journeyId}, nodeId=${intent.nodeId}, gamerTag=${intent.gamerTag})"
            )
            PushManager.dispatchFunnelResult(
                type.name, false, 0, "skipped: not a tracked journey or missing gamerTag"
            )
            return
        }
        Log.i(TAG, "funnel ${type.name}: queuing POST (journey=${intent.journeyId}/${intent.nodeId})")
        val appContext = context.applicationContext
        val event = PendingFunnel.from(intent, type, offer)
        executor.execute {
            try {
                if (postFunnel(appContext, event, persistOnFailure = true) == -1) {
                    FunnelReplayJob.schedule(appContext)
                }
            } catch (t: Throwable) {
                Log.w(TAG, "funnel post failed: ${t.message}")
                PushManager.dispatchError("analytics_funnel", t.message ?: t.toString())
                appendPendingFunnel(appContext, event)
            }
        }
    }

    /**
     * Drains all persisted funnel events and re-POSTs each on the background executor. The
     * "connected to Beamable" trigger (configureAuth) does NOT re-persist failures, to avoid an
     * unbounded retry loop; the network-back job ([FunnelReplayJob]) does, and [onDone] tells it
     * whether any POST failed on transport so JobScheduler retries with backoff. Best-effort.
     */
    fun flushPendingFunnel(
        context: Context,
        persistOnFailure: Boolean = false,
        onDone: ((transportFailed: Boolean) -> Unit)? = null
    ) {
        val appContext = context.applicationContext
        executor.execute {
            var transportFailed = false
            val pending = drainPendingFunnel(appContext)
            for (event in pending) {
                try {
                    if (postFunnel(appContext, event, persistOnFailure) == -1) transportFailed = true
                } catch (t: Throwable) {
                    Log.w(TAG, "funnel replay failed: ${t.message}")
                }
            }
            onDone?.invoke(transportFailed)
        }
    }

    // ---- Core POST -----------------------------------------------------------

    /** Returns the final HTTP status, -1 on transport failure, or 0 when no POST was attempted. */
    private fun postFunnel(
        context: Context,
        event: PendingFunnel,
        persistOnFailure: Boolean
    ): Int {
        val intent = event.toIntentData()
        Log.i(TAG, "postFunnel ${event.funnelType.name}: start (gamerTag=${intent.gamerTag}, cidPid=${intent.cidPid})")
        val prefs = context.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)

        // Scope comes from the intent's cidPid ("<cid>.<pid>"); fall back to stored cid/pid.
        val (cid, pid) = resolveScope(intent, prefs) ?: run {
            // Scope not known yet (no cidPid on the intent and no stored cid/pid). It may become
            // resolvable once the SDK calls configureAuth, so persist for replay rather than drop.
            Log.i(TAG, "no cid/pid scope yet; persisting funnel for replay")
            if (persistOnFailure) appendPendingFunnel(context, event)
            PushManager.dispatchFunnelResult(event.funnelType.label, false, 0, "no scope; queued for replay")
            return 0
        }
        val gamerTag = intent.gamerTag ?: return 0
        val host = prefs.getString(KEY_HOST, null)?.trimEnd('/') ?: run {
            // Unrecoverable for now (not connected to Beamable yet): persist for replay.
            Log.i(TAG, "no host in prefs; persisting funnel for replay")
            if (persistOnFailure) appendPendingFunnel(context, event)
            PushManager.dispatchFunnelResult(event.funnelType.label, false, 0, "no host; queued for replay")
            return 0
        }

        // Mirrors iOS's single-retry semantics: AT MOST ONE refresh round-trip per send. If
        // currentAccessToken already refreshed proactively (token was clock-stale), the 401/403
        // path below must NOT refresh again — a second round-trip is redundant and risks blowing
        // the ~10s FCM budget.
        val auth = currentAccessToken(prefs, host, cid, pid) ?: run {
            // No usable token (and refresh failed/absent): persist for replay once connected.
            Log.i(TAG, "no access token; persisting funnel for replay")
            if (persistOnFailure) appendPendingFunnel(context, event)
            PushManager.dispatchFunnelResult(event.funnelType.label, false, 0, "no token; queued for replay")
            return 0
        }
        var accessToken = auth.token
        val alreadyRefreshed = auth.refreshed

        val scope = "$cid.$pid"
        // The schema requires cidPid, so send the resolved scope even when the push carried none.
        val body = buildBatch(intent.copy(cidPid = scope), event.funnelType).toString()

        // PRIMARY: the gateway's analytics endpoint, which publishes to the `analytics.events` bus
        // the journey event consumer subscribes to. This is the ONLY device path that can reach a
        // journey: `/report/custom_batch` publishes to `platform_metric_reports.general`, which
        // feeds the warehouse loader and is never republished onto `analytics.events`.
        //
        // The bodies are identical — the gateway's `ClientAnalyticsEvent` has the same
        // {op,e,c,p,time} shape as the CoreEvent built by [buildBatch] — so this is a URL swap.
        // FALLBACK: the canonical report route (shared with Unity/CLI/iOS), used when the gateway
        // endpoint is unavailable, so an older backend still records the event for the warehouse.
        val primaryUrl = analyticsUrl(host)
        val fallbackUrl = reportUrl(host, cid, pid, gamerTag)

        var code = doPost(primaryUrl, body, accessToken, scope)
        if (code == HttpURLConnection.HTTP_UNAUTHORIZED || code == HttpURLConnection.HTTP_FORBIDDEN) {
            if (alreadyRefreshed) {
                // A proactive refresh already happened this send; a freshly-refreshed token still
                // got rejected, so refreshing again would not help. Persist for replay.
                Log.w(TAG, "funnel POST rejected after proactive refresh; persisting for replay")
                if (persistOnFailure) appendPendingFunnel(context, event)
                PushManager.dispatchFunnelResult(event.funnelType.label, false, code, "auth rejected; queued for replay")
                return code
            }
            // Token looked valid but the server rejected it; refresh ONCE and retry the POST ONCE.
            val refreshed = refreshAccessToken(prefs, host, cid, pid) ?: run {
                if (persistOnFailure) appendPendingFunnel(context, event)
                PushManager.dispatchFunnelResult(event.funnelType.label, false, code, "token refresh failed; queued for replay")
                return code
            }
            accessToken = refreshed
            code = doPost(primaryUrl, body, accessToken, scope)
        }

        // The gateway route is missing/unroutable (e.g. an older backend): fall back rather than
        // drop the event. Auth failures are NOT retried here — the token was already proven above —
        // and neither are transport failures (-1): the fallback is on the same host.
        if (code !in 200..299 && code != -1 && code != HttpURLConnection.HTTP_UNAUTHORIZED &&
            code != HttpURLConnection.HTTP_FORBIDDEN
        ) {
            Log.i(TAG, "analytics endpoint unavailable (HTTP $code); falling back to report route")
            code = doPost(fallbackUrl, body, accessToken, scope)
        }
        // Transport failure (-1) or any non-2xx after the single retry: persist for replay.
        if (code !in 200..299) {
            Log.w(TAG, "funnel POST unrecoverable (HTTP $code); persisting for replay")
            if (persistOnFailure) appendPendingFunnel(context, event)
            PushManager.dispatchFunnelResult(event.funnelType.label, false, code, "HTTP $code; queued for replay")
        } else {
            PushManager.dispatchFunnelResult(event.funnelType.label, true, code, "ok")
        }
        return code
    }

    /** Result of [currentAccessToken]: the usable token plus whether a refresh was performed. */
    private data class AccessTokenResult(val token: String, val refreshed: Boolean)

    /** Splits the intent cidPid, or falls back to stored cid/pid. Returns null when unknown. */
    private fun resolveScope(
        intent: NotificationIntentData,
        prefs: SharedPreferences
    ): Pair<String, String>? {
        intent.cidPid?.let { cp ->
            val parts = cp.split(".")
            if (parts.size == 2 && parts[0].isNotEmpty() && parts[1].isNotEmpty()) {
                return parts[0] to parts[1]
            }
        }
        val cid = prefs.getString(KEY_CID, null)
        val pid = prefs.getString(KEY_PID, null)
        if (!cid.isNullOrEmpty() && !pid.isNullOrEmpty()) return cid to pid
        return null
    }

    /**
     * Returns a usable access token (and whether a proactive refresh was performed), refreshing
     * first if the stored one is stale (or about to be). When a proactive refresh succeeds the
     * result is flagged [AccessTokenResult.refreshed]=true so the caller can skip the redundant
     * 401/403 refresh (single-refresh-per-send guard). A FAILED proactive refresh that falls back
     * to the existing token is NOT flagged, so the caller may still refresh-and-retry once.
     */
    private fun currentAccessToken(
        prefs: SharedPreferences,
        host: String,
        cid: String,
        pid: String
    ): AccessTokenResult? {
        val token = prefs.getString(KEY_ACCESS_TOKEN, null)
        val expiresAt = prefs.getLong(KEY_ACCESS_TOKEN_EXPIRES_AT, 0L)
        val stale = expiresAt in 1 until (System.currentTimeMillis() + EXPIRY_SKEW_MS)
        if (token.isNullOrEmpty() || stale) {
            val refreshed = refreshAccessToken(prefs, host, cid, pid)
            if (refreshed != null) return AccessTokenResult(refreshed, refreshed = true)
            // Refresh failed; fall back to the existing token (if any). Not flagged as refreshed
            // so the caller can still attempt a single 401/403 refresh-and-retry.
            return token?.let { AccessTokenResult(it, refreshed = false) }
        }
        return AccessTokenResult(token, refreshed = false)
    }

    /**
     * Refreshes the access token using the persisted refresh token (no bearer needed), persists
     * the new token + expiry back into prefs, and returns it. Best-effort: null on failure.
     */
    private fun refreshAccessToken(
        prefs: SharedPreferences,
        host: String,
        cid: String,
        pid: String
    ): String? {
        val refreshToken = prefs.getString(KEY_REFRESH_TOKEN, null) ?: return null
        return try {
            val url = URL("$host/basic/auth/token")
            val conn = (url.openConnection() as HttpURLConnection).apply {
                requestMethod = "POST"
                connectTimeout = CONNECT_TIMEOUT_MS
                readTimeout = READ_TIMEOUT_MS
                doOutput = true
                setRequestProperty("Content-Type", "application/json")
                setRequestProperty("X-BEAM-SCOPE", "$cid.$pid")
            }
            val reqBody = JSONObject()
                .put("grant_type", "refresh_token")
                .put("refresh_token", refreshToken)
                .toString()
            conn.outputStream.use { it.writeBytesUtf8(reqBody) }
            val code = conn.responseCode
            if (code in 200..299) {
                val text = conn.inputStream.bufferedReader().use { it.readText() }
                val obj = JSONObject(text)
                val newAccess = obj.optString("access_token").ifEmpty { null }
                val newRefresh = obj.optString("refresh_token").ifEmpty { null }
                val expiresInMs = obj.optLong("expires_in", 0L)
                if (newAccess != null) {
                    prefs.edit().apply {
                        putString(KEY_ACCESS_TOKEN, newAccess)
                        if (newRefresh != null) putString(KEY_REFRESH_TOKEN, newRefresh)
                        if (expiresInMs > 0) {
                            putLong(KEY_ACCESS_TOKEN_EXPIRES_AT, System.currentTimeMillis() + expiresInMs)
                        }
                    }.apply()
                }
                newAccess
            } else {
                Log.w(TAG, "token refresh failed: HTTP $code")
                null
            }
        } catch (t: Throwable) {
            Log.w(TAG, "token refresh error: ${t.message}")
            null
        }
    }

    /** Executes the POST and returns the HTTP status code (or -1 on transport failure). */
    private fun doPost(url: String, body: String, accessToken: String, scope: String): Int {
        return try {
            val conn = (URL(url).openConnection() as HttpURLConnection).apply {
                requestMethod = "POST"
                connectTimeout = CONNECT_TIMEOUT_MS
                readTimeout = READ_TIMEOUT_MS
                doOutput = true
                setRequestProperty("Content-Type", "application/json")
                setRequestProperty("Authorization", "Bearer $accessToken")
                setRequestProperty("X-BEAM-SCOPE", scope)
            }
            Log.i(TAG, "funnel POST $url scope=$scope body=$body")
            conn.outputStream.use { it.writeBytesUtf8(body) }
            val code = conn.responseCode
            // Drain so the connection can be reused/closed cleanly.
            try { conn.inputStream.use { it.readBytes() } } catch (_: Throwable) {
                try { conn.errorStream?.use { it.readBytes() } } catch (_: Throwable) {}
            }
            Log.i(TAG, "funnel POST $url -> HTTP $code")
            code
        } catch (t: Throwable) {
            Log.w(TAG, "funnel POST error: ${t.message}")
            -1
        }
    }

    // ---- Route builders ----------------------------------------------
    //
    // Pure and `internal` so the route order is unit-testable without a Context, prefs or a socket.
    // Which URL is PRIMARY is a correctness contract, not a preference: only `/api/analytics/events`
    // publishes onto the `analytics.events` bus the journey consumer reads, so a build that
    // silently posts to the report route instead records the event for the warehouse and drops it
    // from every journey funnel — with a 2xx and no error anywhere. That is exactly how a stale
    // binary shipped undetected; these two functions exist so a test can pin it.
    //
    // The `/api` prefix is required: the C# gateway's routes are served under it, and the bare
    // `/analytics/events` 404s — which falls through to the report route below and loses the event
    // for the journey the same silent way.

    /** PRIMARY: the gateway endpoint whose events can reach a journey funnel. */
    internal fun analyticsUrl(host: String): String = "${host.trimEnd('/')}/api/analytics/events"

    /** FALLBACK: the canonical report route (shared with Unity/CLI/iOS). Warehouse only. */
    internal fun reportUrl(host: String, cid: String, pid: String, gamerTag: String): String =
        "$host/report/custom_batch/$cid/$pid/$gamerTag"

    // ---- CoreEvent JSON builder --------------------------------------

    /** Builds the POST body: a JSON array of one CoreEvent (`/report/custom_batch` accepts a batch). */
    internal fun buildBatch(
        intent: NotificationIntentData,
        type: FunnelType
    ): JSONArray = JSONArray().put(buildCoreEvent(intent, type))

    /** Builds one CoreEvent: {"op":"g.core","e":<FunnelType.wire>,"p":{...}}. No category: the
     *  platform routes on the reserved `beam_` event name alone. */
    internal fun buildCoreEvent(
        intent: NotificationIntentData,
        type: FunnelType
    ): JSONObject = JSONObject()
        .put("op", CORE_OP)
        .put("e", type.wire)
        .put("p", buildParams(intent, type))

    /** Builds the funnel event params bag (the CoreEvent `p`). Keys are emitted in alphabetical
     *  (ordinal) order to match the microservice and iOS (which encodes with `.sortedKeys`), so every
     *  platform's funnel JSON has the same field order. */
    internal fun buildParams(
        intent: NotificationIntentData,
        type: FunnelType
    ): JSONObject {
        // Collect into a sorted map first; JSONObject preserves insertion order, so inserting in
        // sorted-key order yields alphabetically-ordered JSON.
        val sorted = sortedMapOf<String, Any>()
        intent.journeyId?.let { sorted["journeyId"] = it }
        intent.nodeId?.let { sorted["nodeId"] = it }
        // The schema types gamerTag as an integer; the push carries it as a string.
        intent.gamerTag?.toLongOrNull()?.let { sorted["gamerTag"] = it }
        // accountId is auto-set to the user's gamerTag (the SDK-known player id); callers need
        // not send it. Falls back to an explicitly-provided accountId if one is present.
        (intent.accountId ?: intent.gamerTag)?.let { sorted["accountId"] = it }
        intent.cidPid?.let { sorted["cidPid"] = it }
        sorted["federationId"] = intent.federationId ?: PUSH_FEDERATION_ID
        // The push's attribution stamp, echoed verbatim. outreachId is the one that decides: the
        // platform matches it against the send it parked for this recipient, and the journey and
        // node coordinates come off that row. trackId rides along for BI. Omitted when the funnel
        // wasn't triggered by a journey push; the event is still recorded, just unattributed.
        intent.outreachId?.takeIf { it.isNotEmpty() }?.let { sorted["outreachId"] = it }
        // The schema's trackId is the outreach id when the send gave none.
        (intent.trackId?.takeIf { it.isNotEmpty() } ?: intent.outreachId?.takeIf { it.isNotEmpty() })
            ?.let { sorted["trackId"] = it }
        // Offers relevant to this event as a SINGLE flat column holding a stringified JSON
        // array of offer objects (`[{customData,itemId,value}, ...]`). Athena has no nested-object
        // column type, so the whole array is carried as one string the reader JSON-parses — this
        // lets any offer shape (incl. free-form customData) survive intact. Stage events carry every
        // offer the push held; Clicked carries a one-element array (set in PendingFunnel.from).
        intent.offersJson?.let { sorted["offerData"] = it }
        // Free-form journey metadata, carried verbatim as a stringified JSON object (same flat-
        // column rule as offerData). Present on every stage when the push carried it.
        intent.journeyDataJson?.let { sorted["journeyData"] = it }
        intent.deeplink?.let { sorted["deeplink"] = it }

        val params = JSONObject()
        for ((k, v) in sorted) params.put(k, v)
        return params
    }

    private fun OutputStream.writeBytesUtf8(s: String) = write(s.toByteArray(Charsets.UTF_8))

    // ---- Persist-and-replay (mirrors iOS SharedConfig/FunnelEvent) ----

    /**
     * Serializable snapshot of a funnel event persisted for later replay (mirrors iOS's
     * `FunnelEvent`). Captures the journey coordinates, the offers it concerns (as the wire JSON
     * array string), the free-form journeyData, and a timestamp. [dedupKey] keys on
     * `funnelType|journeyId|nodeId|gamerTag|offersJson` (excludes the timestamp) so the same
     * stage is never enqueued/replayed twice, while distinct Clicked events for
     * different offers stay separate. `gamerTag` is included so an offline account-switch on a
     * shared device doesn't collapse two players' events.
     */
    internal data class PendingFunnel(
        val funnelType: FunnelType,
        val journeyId: String?,
        val nodeId: String?,
        val gamerTag: String?,
        val accountId: String?,
        val cidPid: String?,
        val deeplink: String?,
        /**
         * The push's attribution stamp. Persisted with the event so a funnel replayed on next open
         * (the killed-app path) still attributes to its send node — dropping it here would make
         * every replayed Clicked invisible to the journey funnel.
         */
        val outreachId: String?,
        val trackId: String?,
        val federationId: String?,
        /** Stringified JSON array of the offer(s) this event concerns (null when none). */
        val offersJson: String?,
        /** Stringified JSON object of the free-form journey metadata (null when absent). */
        val journeyDataJson: String?,
        val timestamp: Long
    ) {
        /**
         * Stable identity for replay dedup — journey coordinates + stage + gamerTag + offers (no
         * timestamp). `gamerTag` is included so an offline account-switch on a shared device
         * doesn't collapse two players' otherwise-identical events; `offersJson` keeps distinct
         * Clicked events for different offers from collapsing.
         */
        val dedupKey: String
            get() = listOf(
                funnelType.name, journeyId ?: "", nodeId ?: "", gamerTag ?: "", offersJson ?: ""
            ).joinToString("|")

        /** Rebuilds a [NotificationIntentData] from the persisted fields (for the POST body). */
        fun toIntentData(): NotificationIntentData = NotificationIntentData(
            journeyId = journeyId,
            nodeId = nodeId,
            gamerTag = gamerTag,
            accountId = accountId,
            cidPid = cidPid,
            outreachId = outreachId,
            trackId = trackId,
            federationId = federationId,
            offersJson = offersJson,
            journeyDataJson = journeyDataJson,
            deeplink = deeplink
        )

        fun toJson(): JSONObject {
            val obj = JSONObject()
            obj.put("funnelType", funnelType.name)
            journeyId?.let { obj.put("journeyId", it) }
            nodeId?.let { obj.put("nodeId", it) }
            gamerTag?.let { obj.put("gamerTag", it) }
            accountId?.let { obj.put("accountId", it) }
            cidPid?.let { obj.put("cidPid", it) }
            deeplink?.let { obj.put("deeplink", it) }
            outreachId?.let { obj.put("outreachId", it) }
            trackId?.let { obj.put("trackId", it) }
            federationId?.let { obj.put("federationId", it) }
            offersJson?.let { obj.put("offersJson", it) }
            journeyDataJson?.let { obj.put("journeyDataJson", it) }
            obj.put("timestamp", timestamp)
            return obj
        }

        companion object {
            fun from(
                intent: NotificationIntentData,
                type: FunnelType,
                offer: NotificationOffer?
            ): PendingFunnel = PendingFunnel(
                funnelType = type,
                journeyId = intent.journeyId,
                nodeId = intent.nodeId,
                gamerTag = intent.gamerTag,
                accountId = intent.accountId,
                cidPid = intent.cidPid,
                deeplink = intent.deeplink,
                outreachId = intent.outreachId,
                trackId = intent.trackId,
                federationId = intent.federationId,
                // Stage events (offer == null) carry every offer the push held; Clicked
                // carries just the single concerned offer. Either way the offers are re-serialized
                // through [toAnalyticsArray] so customData is guaranteed to be a stringified JSON
                // string (Athena-safe), regardless of how the sender shaped the wire payload.
                offersJson = if (offer != null) toAnalyticsArray(listOf(offer))
                             else intent.offers().takeIf { it.isNotEmpty() }?.let { toAnalyticsArray(it) },
                journeyDataJson = intent.journeyDataJson,
                timestamp = System.currentTimeMillis()
            )

            /**
             * Serializes [offers] for the analytics `offerData` column: a JSON array of
             * `{itemId, value, customData}` where customData stays a STRINGIFIED JSON string.
             * Athena has no nested-object column type, so customData must never be an embedded
             * object — `customDataJson` is already the string form (see NotificationOffer.fromJson).
             */
            private fun toAnalyticsArray(offers: List<NotificationOffer>): String {
                val arr = JSONArray()
                for (o in offers) {
                    // Insert keys in alphabetical order (customData, itemId, value) — JSONObject keeps
                    // insertion order, so this matches the microservice + iOS (.sortedKeys) per-offer shape.
                    val obj = JSONObject()
                    o.customDataJson?.let { obj.put("customData", it) }
                    o.itemId?.let { obj.put("itemId", it) }
                    o.rawValue?.let { obj.put("value", it) }
                    arr.put(obj)
                }
                return arr.toString()
            }

            fun fromJson(obj: JSONObject): PendingFunnel {
                val typeName = obj.optString("funnelType")
                val type = FunnelType.fromName(typeName) ?: FunnelType.Delivered
                return PendingFunnel(
                    funnelType = type,
                    journeyId = obj.optStringOrNull("journeyId"),
                    nodeId = obj.optStringOrNull("nodeId"),
                    gamerTag = obj.optStringOrNull("gamerTag"),
                    accountId = obj.optStringOrNull("accountId"),
                    cidPid = obj.optStringOrNull("cidPid"),
                    deeplink = obj.optStringOrNull("deeplink"),
                    outreachId = obj.optStringOrNull("outreachId"),
                    trackId = obj.optStringOrNull("trackId"),
                    federationId = obj.optStringOrNull("federationId"),
                    offersJson = obj.optStringOrNull("offersJson"),
                    journeyDataJson = obj.optStringOrNull("journeyDataJson"),
                    timestamp = obj.optLong("timestamp")
                )
            }

            private fun JSONObject.optStringOrNull(key: String): String? {
                if (!has(key) || isNull(key)) return null
                return optString(key).ifEmpty { null }
            }
        }
    }

    /**
     * Appends [event] to the persisted-funnel store for replay once connected. Deduped by
     * [PendingFunnel.dedupKey] and capped at [MAX_PENDING_FUNNEL] (oldest trimmed). Best-effort.
     */
    internal fun appendPendingFunnel(context: Context, event: PendingFunnel) {
        val prefs = context.applicationContext
            .getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)
        synchronized(this) {
            val existing = loadPendingFunnel(prefs).toMutableList()
            if (existing.any { it.dedupKey == event.dedupKey }) return
            existing.add(event)
            while (existing.size > MAX_PENDING_FUNNEL) existing.removeAt(0)
            writePendingFunnel(prefs, existing)
        }
    }

    /** Returns (without clearing) the persisted funnel events. */
    internal fun loadPendingFunnel(context: Context): List<PendingFunnel> =
        loadPendingFunnel(
            context.applicationContext.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)
        )

    /** Returns and CLEARS all persisted funnel events (for replay on launch / connect). */
    internal fun drainPendingFunnel(context: Context): List<PendingFunnel> {
        val prefs = context.applicationContext
            .getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)
        synchronized(this) {
            val events = loadPendingFunnel(prefs)
            prefs.edit().remove(KEY_PENDING_FUNNEL).apply()
            return events
        }
    }

    private fun loadPendingFunnel(prefs: SharedPreferences): List<PendingFunnel> {
        val raw = prefs.getString(KEY_PENDING_FUNNEL, null) ?: return emptyList()
        return try {
            val arr = JSONArray(raw)
            (0 until arr.length()).mapNotNull { i ->
                arr.optJSONObject(i)?.let { PendingFunnel.fromJson(it) }
            }
        } catch (_: Throwable) {
            emptyList()
        }
    }

    private fun writePendingFunnel(prefs: SharedPreferences, events: List<PendingFunnel>) {
        val arr = JSONArray()
        for (e in events) arr.put(e.toJson())
        prefs.edit().putString(KEY_PENDING_FUNNEL, arr.toString()).apply()
    }
}
