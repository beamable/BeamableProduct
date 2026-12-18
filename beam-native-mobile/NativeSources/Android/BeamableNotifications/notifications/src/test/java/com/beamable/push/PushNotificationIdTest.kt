package com.beamable.push

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Test

class PushNotificationIdTest {

    @Test
    fun repeatOfTheSameOutreach_getsTheSameId() {
        val data = mapOf("beam_outreach" to "a".repeat(64), "title" to "Hi")
        assertEquals(
            PushFirebaseService.notificationId(data, "fcm-1"),
            PushFirebaseService.notificationId(data, "fcm-2")
        )
    }

    @Test
    fun withoutAnOutreach_eachMessageGetsItsOwnId() {
        val data = mapOf("title" to "Hi")
        assertNotEquals(
            PushFirebaseService.notificationId(data, "fcm-1"),
            PushFirebaseService.notificationId(data, "fcm-2")
        )
    }
}
