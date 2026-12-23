package com.usethatscreen.client.ui

import org.junit.Assert.assertEquals
import org.junit.Test

class NexusFramingTest {
    @Test
    fun fitShowsEntireFrameWithSideBorders() {
        assertEquals(1920f to 1080f, NexusFraming.FIT.size(1920, 1080, 2340, 1080))
    }

    @Test
    fun fillCoversViewportWithoutChangingAspectRatio() {
        val (width, height) = NexusFraming.FILL.size(1920, 1080, 2340, 1080)
        assertEquals(2340f, width, 0.01f)
        assertEquals(1316.25f, height, 0.01f)
    }

    @Test
    fun stretchCoversViewportAndInvalidSettingsFallBackToFit() {
        assertEquals(2340f to 1080f, NexusFraming.STRETCH.size(1920, 1080, 2340, 1080))
        assertEquals(NexusFraming.FIT, NexusFraming.fromKey("unknown"))
        assertEquals(NexusFraming.FILL, NexusFraming.fromKey("fill"))
    }
}
