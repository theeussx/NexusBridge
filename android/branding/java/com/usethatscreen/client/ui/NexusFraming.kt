package com.usethatscreen.client.ui

import com.usethatscreen.client.data.Settings

enum class NexusFraming(val key: String) {
    FIT("fit"), FILL("fill"), STRETCH("stretch");

    fun size(streamWidth: Int, streamHeight: Int, viewportWidth: Int, viewportHeight: Int): Pair<Float, Float> {
        val width = viewportWidth.toFloat()
        val height = viewportHeight.toFloat()
        if (this == STRETCH || streamWidth <= 0 || streamHeight <= 0) return width to height
        val horizontal = width / streamWidth
        val vertical = height / streamHeight
        val scale = if (this == FILL) maxOf(horizontal, vertical) else minOf(horizontal, vertical)
        return streamWidth * scale to streamHeight * scale
    }

    companion object {
        fun fromKey(key: String?): NexusFraming = entries.firstOrNull { it.key == key } ?: FIT
    }
}

val Settings.nexusFraming: NexusFraming
    get() = NexusFraming.fromKey(prefs.getString("nexus_framing", null))
