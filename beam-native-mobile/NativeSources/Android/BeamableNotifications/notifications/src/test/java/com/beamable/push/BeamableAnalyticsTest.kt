package com.beamable.push

import android.content.Context
import androidx.test.core.app.ApplicationProvider
import org.json.JSONArray
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import java.net.InetAddress
import java.net.ServerSocket
import java.net.Socket
import java.util.concurrent.CountDownLatch
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicInteger
import kotlin.concurrent.thread

/**
 * Covers the CoreEvent JSON builder: op/category/eventName shape, params, and the
 * single-column `offerData` JSON-array + `journeyData` emission rules.
 */
@RunWith(RobolectricTestRunner::class)
class BeamableAnalyticsTest {

    private fun trackedIntent(
        offersJson: String? = null,
        journeyDataJson: String? = null
    ) = NotificationIntentData(
        journeyId = "camp-1",
        nodeId = "node-7",
        gamerTag = "12345",
        accountId = "acc-9",
        cidPid = "CID.PID",
        offersJson = offersJson,
        journeyDataJson = journeyDataJson,
        deeplink = "game://x"
    )

    @Test
    fun buildCoreEvent_hasCoreShape() {
        val event = BeamableAnalytics.buildCoreEvent(
            trackedIntent(), BeamableAnalytics.FunnelType.Delivered
        )

        assertEquals("g.core", event.getString("op"))
        // The event name is the reserved wire name the platform watches; no category is sent.
        assertEquals("beam_delivered", event.getString("e"))
        assertFalse(event.has("c"))

        val p = event.getJSONObject("p")
        assertEquals("camp-1", p.getString("journeyId"))
        assertEquals("node-7", p.getString("nodeId"))
        // The beam_* stage schemas type gamerTag as an integer.
        assertEquals(12345L, p.get("gamerTag"))
        assertEquals("acc-9", p.getString("accountId"))
        assertEquals("CID.PID", p.getString("cidPid"))
        assertEquals("game://x", p.getString("deeplink"))
        // No funnelType: the stage is the event name, the same funnel for every rail.
        assertFalse(p.has("funnelType"))
        // A push sent before the rail stamped federationId falls back to the push rail.
        assertEquals("push", p.getString("federationId"))
        // No offers/journeyData on the intent → both omitted.
        assertFalse(p.has("offerData"))
        assertFalse(p.has("journeyData"))
    }

    @Test
    fun buildCoreEvent_emitsOfferDataArrayAndJourneyData() {
        val offers = """[{"itemId":"sword","value":"1"},{"itemId":"shield","value":2}]"""
        val journeyData = """{"season":"summer"}"""
        val event = BeamableAnalytics.buildCoreEvent(
            trackedIntent(offersJson = offers, journeyDataJson = journeyData),
            BeamableAnalytics.FunnelType.Delivered
        )
        val p = event.getJSONObject("p")
        // offerData is the verbatim wire array string — a single flat column.
        assertEquals(offers, p.getString("offerData"))
        val arr = JSONArray(p.getString("offerData"))
        assertEquals(2, arr.length())
        assertEquals("sword", arr.getJSONObject(0).getString("itemId"))
        assertEquals(journeyData, p.getString("journeyData"))
    }

    @Test
    fun analyticsUrl_isTheGatewayRoute() {
        // The PRIMARY route must stay `/api/analytics/events`. That endpoint publishes onto the
        // `analytics.events` bus the journey event consumer subscribes to; `/report/custom_batch`
        // publishes to `platform_metric_reports.general`, which only feeds the warehouse loader and
        // is never republished. Posting to the wrong one still returns 2xx, so nothing else in the
        // stack notices — a shipped build that did exactly that is what this test exists to catch.
        // The bare `/analytics/events` (no `/api`) 404s on the gateway and lands in that fallback.
        assertEquals("https://api.example.com/api/analytics/events",
            BeamableAnalytics.analyticsUrl("https://api.example.com"))
    }

    @Test
    fun analyticsUrl_toleratesTrailingSlashHost() {
        assertEquals("https://api.example.com/api/analytics/events",
            BeamableAnalytics.analyticsUrl("https://api.example.com/"))
    }

    @Test
    fun reportUrl_isTheRealmScopedFallback() {
        // Fallback only, for an older backend with no `/analytics/events`. Realm-scoped in the path
        // (the gateway route derives the player from the token claim instead).
        assertEquals("https://api.example.com/report/custom_batch/CID/PID/12345",
            BeamableAnalytics.reportUrl("https://api.example.com", "CID", "PID", "12345"))
    }

    @Test
    fun routes_areDistinct() {
        // Guards the copy-paste failure the two builders are here to make impossible: a fallback
        // that silently equals the primary would make the "gateway unavailable" retry a no-op.
        val host = "https://api.example.com"
        assertNotEquals(
            BeamableAnalytics.analyticsUrl(host),
            BeamableAnalytics.reportUrl(host, "CID", "PID", "12345")
        )
    }

    @Test
    fun buildCoreEvent_echoesTheAttributionStamp() {
        // The platform matches a stage on outreachId under exactly this param name; if it is missing
        // or renamed the stage is silently not counted in the journey funnel. trackId is no longer
        // read by that path, but it is still pinned here — it is what BI joins on.
        val p = BeamableAnalytics.buildCoreEvent(
            trackedIntent().copy(outreachId = "outreach-1", trackId = "journey:camp-1:1:node-7"),
            BeamableAnalytics.FunnelType.Clicked
        ).getJSONObject("p")

        assertEquals("outreach-1", p.getString("outreachId"))
        assertEquals("journey:camp-1:1:node-7", p.getString("trackId"))
    }

    @Test
    fun buildCoreEvent_fallsBackTrackIdToOutreachIdAndEchoesFederationId() {
        val p = BeamableAnalytics.buildCoreEvent(
            trackedIntent().copy(outreachId = "outreach-1", trackId = null, federationId = "custom"),
            BeamableAnalytics.FunnelType.Opened
        ).getJSONObject("p")

        assertEquals("outreach-1", p.getString("trackId"))
        assertEquals("custom", p.getString("federationId"))
    }

    @Test
    fun buildCoreEvent_omitsTheStampWhenThePushCarriedNone() {
        // A hand-built funnel (no originating push) must not emit empty attribution keys.
        val p = BeamableAnalytics.buildCoreEvent(
            trackedIntent().copy(outreachId = "", trackId = null),
            BeamableAnalytics.FunnelType.Clicked
        ).getJSONObject("p")

        assertFalse(p.has("outreachId"))
        assertFalse(p.has("trackId"))
    }

    @Test
    fun buildParams_emitsKeysAlphabetically() {
        // All platforms emit the funnel params in alphabetical key order (iOS via .sortedKeys,
        // microservice via SortedDictionary) so the funnel JSON matches across the board.
        val p = BeamableAnalytics.buildCoreEvent(
            trackedIntent(offersJson = """[{"itemId":"x"}]""", journeyDataJson = """{"k":"v"}"""),
            BeamableAnalytics.FunnelType.Delivered
        ).getJSONObject("p")
        val keys = p.keys().asSequence().toList()
        assertEquals(keys.sorted(), keys)
        // Sanity: the expected sorted set is present.
        assertEquals(
            listOf("accountId", "cidPid", "deeplink", "federationId", "gamerTag", "journeyData", "journeyId", "nodeId", "offerData"),
            keys,
        )
    }

    @Test
    fun stageEvents_carryAllCarriedOffers() {
        // Delivered/Opened/Sent now carry every offer the push held (built in PendingFunnel.from),
        // not blank — fixing the funnel inconsistency with the microservice "Sent" event.
        val offers = """[{"itemId":"sword","value":"1"},{"itemId":"shield","value":"2"}]"""
        for (type in listOf(
            BeamableAnalytics.FunnelType.Delivered,
            BeamableAnalytics.FunnelType.Opened,
            BeamableAnalytics.FunnelType.Sent
        )) {
            val e = BeamableAnalytics.PendingFunnel.from(
                trackedIntent(offersJson = offers), type, null
            )
            val p = BeamableAnalytics.buildCoreEvent(e.toIntentData(), e.funnelType)
                .getJSONObject("p")
            assertEquals(2, JSONArray(p.getString("offerData")).length())
        }
    }

    @Test
    fun clickedEvent_carriesSingleConcernedOfferAsOneElementArray() {
        val offer = NotificationOffer(itemId = "gem", rawValue = "5", customDataJson = """{"k":"v"}""")
        // Clicked passes an explicit single offer; even if the journey carried others, only the
        // concerned one is attached (as a one-element array).
        val e = BeamableAnalytics.PendingFunnel.from(
            trackedIntent(offersJson = """[{"itemId":"sword","value":"1"}]"""),
            BeamableAnalytics.FunnelType.Clicked,
            offer
        )
        val p = BeamableAnalytics.buildCoreEvent(e.toIntentData(), e.funnelType).getJSONObject("p")
        val arr = JSONArray(p.getString("offerData"))
        assertEquals(1, arr.length())
        assertEquals("gem", arr.getJSONObject(0).getString("itemId"))
        // customData stays a STRINGIFIED JSON string (Athena-safe), not a nested object.
        val customDataStr = arr.getJSONObject(0).getString("customData")
        assertEquals("v", org.json.JSONObject(customDataStr).getString("k"))
    }

    @Test
    fun funnelType_wireNamesAreReservedAndLabelsUnchanged() {
        assertEquals("beam_sent", BeamableAnalytics.FunnelType.Sent.wire)
        assertEquals("beam_delivered", BeamableAnalytics.FunnelType.Delivered.wire)
        assertEquals("beam_opened", BeamableAnalytics.FunnelType.Opened.wire)
        assertEquals("beam_clicked", BeamableAnalytics.FunnelType.Clicked.wire)
        assertEquals(listOf("Sent", "Received", "Opened", "Clicked"), BeamableAnalytics.FunnelType.values().map { it.label })
    }

    @Test
    fun funnelType_fromName_acceptsMemberWireAndLegacyLabel() {
        assertEquals(BeamableAnalytics.FunnelType.Delivered, BeamableAnalytics.FunnelType.fromName("Delivered"))
        assertEquals(BeamableAnalytics.FunnelType.Delivered, BeamableAnalytics.FunnelType.fromName("beam_delivered"))
        // An event queued for replay by an older build persisted "Received".
        assertEquals(BeamableAnalytics.FunnelType.Delivered, BeamableAnalytics.FunnelType.fromName("Received"))
        assertEquals(BeamableAnalytics.FunnelType.Clicked, BeamableAnalytics.FunnelType.fromName("beam_clicked"))
        assertEquals(null, BeamableAnalytics.FunnelType.fromName("Converted"))
        assertEquals(null, BeamableAnalytics.FunnelType.fromName(""))
    }

    @Test
    fun drain_replaysLegacyReceivedAsDelivered() {
        val legacy = org.json.JSONObject()
            .put("funnelType", "Received").put("journeyId", "camp-1").put("nodeId", "node-7")
        val e = BeamableAnalytics.PendingFunnel.fromJson(legacy)
        assertEquals(BeamableAnalytics.FunnelType.Delivered, e.funnelType)
        assertEquals("beam_delivered", BeamableAnalytics.buildCoreEvent(e.toIntentData(), e.funnelType).getString("e"))
    }

    @Test
    fun buildBatch_isJsonArrayOfOne() {
        val batch = BeamableAnalytics.buildBatch(
            trackedIntent(), BeamableAnalytics.FunnelType.Opened
        )
        assertEquals(1, batch.length())
        assertEquals("beam_opened", batch.getJSONObject(0).getString("e"))
    }

    // ---- C1: persist-and-replay -------------------------------------------------

    private val context: Context get() = ApplicationProvider.getApplicationContext()

    @After
    fun clearPending() {
        BeamableAnalytics.drainPendingFunnel(context)
    }

    private fun pending(
        type: BeamableAnalytics.FunnelType = BeamableAnalytics.FunnelType.Delivered,
        offer: NotificationOffer? = null,
        offersJson: String? = null,
        journeyDataJson: String? = null
    ) = BeamableAnalytics.PendingFunnel.from(
        trackedIntent(offersJson = offersJson, journeyDataJson = journeyDataJson), type, offer
    )

    @Test
    fun appendThenDrain_roundTripsFields() {
        val offers = """[{"itemId":"sword","value":"1"}]"""
        val journeyData = """{"season":"summer"}"""
        BeamableAnalytics.appendPendingFunnel(
            context, pending(offersJson = offers, journeyDataJson = journeyData)
        )
        val drained = BeamableAnalytics.drainPendingFunnel(context)

        assertEquals(1, drained.size)
        val e = drained.first()
        assertEquals(BeamableAnalytics.FunnelType.Delivered, e.funnelType)
        assertEquals("camp-1", e.journeyId)
        assertEquals("node-7", e.nodeId)
        assertEquals("12345", e.gamerTag)
        assertEquals("acc-9", e.accountId)
        assertEquals("CID.PID", e.cidPid)
        assertEquals("game://x", e.deeplink)
        // offers + journeyData survive the persist→replay round-trip (offers re-serialized
        // through toAnalyticsArray, so compare structurally rather than by exact string).
        assertEquals("sword", JSONArray(e.offersJson).getJSONObject(0).getString("itemId"))
        assertEquals(journeyData, e.journeyDataJson)
        // The persisted event rebuilds a usable CoreEvent body that carries both.
        val core = BeamableAnalytics.buildCoreEvent(e.toIntentData(), e.funnelType)
        assertEquals("beam_delivered", core.getString("e"))
        val p = core.getJSONObject("p")
        assertEquals("camp-1", p.getString("journeyId"))
        assertEquals("sword", JSONArray(p.getString("offerData")).getJSONObject(0).getString("itemId"))
        assertEquals(journeyData, p.getString("journeyData"))
    }

    @Test
    fun appendThenDrain_roundTripsTheAttributionStamp() {
        // The killed-app path persists the event and replays it on next open; dropping the stamp
        // there would make every replayed Clicked invisible to the journey funnel.
        BeamableAnalytics.appendPendingFunnel(
            context,
            BeamableAnalytics.PendingFunnel.from(
                trackedIntent().copy(
                    outreachId = "outreach-1", trackId = "journey:camp-1:1:node-7", federationId = "push"
                ),
                BeamableAnalytics.FunnelType.Clicked,
                null
            )
        )
        val e = BeamableAnalytics.drainPendingFunnel(context).single()

        assertEquals("outreach-1", e.outreachId)
        assertEquals("journey:camp-1:1:node-7", e.trackId)
        assertEquals("push", e.federationId)
        // And the rebuilt CoreEvent still carries it, which is what actually reaches the backend.
        val p = BeamableAnalytics.buildCoreEvent(e.toIntentData(), e.funnelType).getJSONObject("p")
        assertEquals("outreach-1", p.getString("outreachId"))
        assertEquals("journey:camp-1:1:node-7", p.getString("trackId"))
    }

    @Test
    fun drain_clearsStore() {
        BeamableAnalytics.appendPendingFunnel(context, pending())
        assertEquals(1, BeamableAnalytics.drainPendingFunnel(context).size)
        // Second drain sees nothing — the store was cleared.
        assertTrue(BeamableAnalytics.drainPendingFunnel(context).isEmpty())
    }

    @Test
    fun append_dedupsByKey() {
        // Same funnelType|journeyId|nodeId|gamerTag|offersJson → second append is ignored.
        BeamableAnalytics.appendPendingFunnel(context, pending())
        BeamableAnalytics.appendPendingFunnel(context, pending())
        assertEquals(1, BeamableAnalytics.loadPendingFunnel(context).size)

        // Different stage (Opened) is a distinct key → both kept.
        BeamableAnalytics.appendPendingFunnel(context, pending(BeamableAnalytics.FunnelType.Opened))
        assertEquals(2, BeamableAnalytics.loadPendingFunnel(context).size)
    }

    @Test
    fun append_dedupDistinguishesGamerTag() {
        // Two players' events on a shared device (offline account-switch) differ ONLY by
        // gamerTag — they must NOT dedup away each other; both are retained.
        val playerA = pending().copy(gamerTag = "11111")
        val playerB = pending().copy(gamerTag = "22222")
        assertNotEquals(playerA.dedupKey, playerB.dedupKey)

        BeamableAnalytics.appendPendingFunnel(context, playerA)
        BeamableAnalytics.appendPendingFunnel(context, playerB)
        assertEquals(2, BeamableAnalytics.loadPendingFunnel(context).size)
    }

    @Test
    fun append_dedupExcludesTimestamp() {
        val first = pending().copy(timestamp = 1L)
        val second = pending().copy(timestamp = 999L)
        BeamableAnalytics.appendPendingFunnel(context, first)
        BeamableAnalytics.appendPendingFunnel(context, second)
        // Same dedup key despite different timestamps → only one stored.
        assertEquals(1, BeamableAnalytics.loadPendingFunnel(context).size)
    }

    @Test
    fun append_capsAt200_trimmingOldest() {
        // Distinct keys via the offer itemId (→ distinct offersJson) so none dedup away.
        for (i in 0 until 250) {
            BeamableAnalytics.appendPendingFunnel(
                context,
                pending(offer = NotificationOffer(itemId = "item-$i", rawValue = "1", customDataJson = null))
            )
        }
        val stored = BeamableAnalytics.loadPendingFunnel(context)
        assertEquals(200, stored.size)
        // Oldest (item-0 .. item-49) trimmed; item-49 gone, item-50 retained, item-249 newest.
        assertFalse(stored.any { it.offersJson?.contains("\"item-49\"") == true })
        assertTrue(stored.any { it.offersJson?.contains("\"item-50\"") == true })
        assertTrue(stored.any { it.offersJson?.contains("\"item-249\"") == true })
    }

    @Test
    fun networkReplay_transportFailure_repersistsWithoutFallbackRoute() {
        // Accepts and never answers, so every POST ends in a read timeout (HTTP -1).
        val server = ServerSocket(0, 50, InetAddress.getLoopbackAddress())
        val connections = AtomicInteger()
        val held = mutableListOf<Socket>()
        thread(isDaemon = true) {
            try {
                while (true) server.accept().also { connections.incrementAndGet(); held.add(it) }
            } catch (_: Exception) {}
        }
        context.getSharedPreferences(BeamableAnalytics.PREFS_NAME, Context.MODE_PRIVATE).edit()
            .putString(BeamableAnalytics.KEY_HOST, "http://127.0.0.1:${server.localPort}")
            .putString(BeamableAnalytics.KEY_ACCESS_TOKEN, "token")
            .commit()
        BeamableAnalytics.appendPendingFunnel(context, pending())

        val done = CountDownLatch(1)
        var retry = false
        BeamableAnalytics.flushPendingFunnel(context, persistOnFailure = true) {
            retry = it
            done.countDown()
        }
        assertTrue(done.await(30, TimeUnit.SECONDS))
        server.close()

        assertTrue(retry)
        // Only the primary route was tried: the fallback is the same unreachable host.
        assertEquals(1, connections.get())
        assertEquals(1, BeamableAnalytics.loadPendingFunnel(context).size)
    }
}
