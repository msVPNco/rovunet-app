package app.slipnet.presentation.common.components

import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.requiredWidth
import androidx.compose.foundation.layout.width
import androidx.compose.material3.LocalTextStyle
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.boundsInWindow
import androidx.compose.ui.layout.onGloballyPositioned
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.rememberTextMeasurer
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import kotlin.math.roundToInt

/**
 * True while a list is being flung. Marquee rows then render as plain clipped text:
 * an infinite animation on every visible row is what made fast scrolling stutter.
 */
val LocalMarqueePaused = staticCompositionLocalOf { false }

/**
 * Scrolls text that does not fit, and only that. The overflow is measured here rather
 * than inferred by the layout, so a label inside a card header behaves exactly like a
 * label inside a profile row. Cost is bounded four ways: the text is measured once per
 * size change, an off-screen row never animates, a backgrounded app never animates, and
 * a flinging list pauses every marquee.
 */
@Composable
fun MarqueeText(text: String, modifier: Modifier = Modifier, color: Color = Color.Unspecified,
                style: TextStyle = LocalTextStyle.current, fontWeight: FontWeight? = null) {
    val lifecycle = LocalLifecycleOwner.current.lifecycle
    val view = LocalView.current
    val paused = LocalMarqueePaused.current
    val direction = LocalLayoutDirection.current
    val density = LocalDensity.current
    val measurer = rememberTextMeasurer()
    var resumed by remember(lifecycle) {
        mutableStateOf(lifecycle.currentState.isAtLeast(Lifecycle.State.RESUMED))
    }
    var visible by remember { mutableStateOf(false) }
    DisposableEffect(lifecycle) {
        val observer = LifecycleEventObserver { _, _ ->
            resumed = lifecycle.currentState.isAtLeast(Lifecycle.State.RESUMED)
        }
        lifecycle.addObserver(observer)
        onDispose { lifecycle.removeObserver(observer) }
    }
    val merged = if (fontWeight == null) style else style.copy(fontWeight = fontWeight)
    BoxWithConstraints(modifier.clipToBounds().onGloballyPositioned {
        val rect = it.boundsInWindow()
        visible = rect.width > 0 && rect.height > 0 && rect.bottom > 0 && rect.right > 0 &&
            rect.top < view.height && rect.left < view.width
    }) {
        val width = constraints.maxWidth
        val measured = remember(text, merged, width, density, direction) {
            if (width <= 0 || width == Constraints.Infinity) null else measurer.measure(
                AnnotatedString(text), style = merged, overflow = TextOverflow.Clip,
                softWrap = false, maxLines = 1, layoutDirection = direction, density = density)
        }
        val distance = if (measured == null) 0f else (measured.size.width - width).toFloat()
        if (distance <= 0f || paused || !resumed || !visible) {
            Text(text, color = color, style = merged, maxLines = 1, softWrap = false, overflow = TextOverflow.Clip)
        } else {
            // A seam-free loop: the label is drawn twice, side by side, and the pair
            // slides by exactly one label plus the gap. When the first copy has left
            // the box the second one stands exactly where it started, so the text
            // keeps entering from the far side instead of jumping back to the head.
            val textWidth = distance + width
            val gap = with(density) { 40.dp.toPx() }
            val stride = textWidth + gap
            // Slow enough to read, constant regardless of how long the label is.
            val velocity = with(density) { 16.dp.toPx() }
            val duration = (stride / velocity * 1000f).roundToInt().coerceAtLeast(1_200)
            val rtl = direction == LayoutDirection.Rtl
            val transition = rememberInfiniteTransition(label = "marquee")
            val slide = transition.animateFloat(
                initialValue = 0f, targetValue = stride,
                animationSpec = infiniteRepeatable(
                    animation = tween(durationMillis = duration, easing = LinearEasing),
                    repeatMode = RepeatMode.Restart),
                label = "marqueeSlide")
            Row(
                modifier = Modifier
                    // The pair is wider than the box by design; requiredWidth keeps the
                    // second copy from being squeezed to nothing by the box constraints.
                    .requiredWidth(with(density) { (textWidth * 2 + gap).toDp() })
                    .offset {
                        val travelled = slide.value
                        IntOffset((if (rtl) travelled else -travelled).roundToInt(), 0)
                    }
            ) {
                Text(text, color = color, style = merged, maxLines = 1, softWrap = false, overflow = TextOverflow.Visible)
                Spacer(Modifier.width(40.dp))
                Text(text, color = color, style = merged, maxLines = 1, softWrap = false, overflow = TextOverflow.Visible)
            }
        }
    }
}
