package io.keyflow.remotekeyboard.keyboard

import android.view.HapticFeedbackConstants
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.gestures.waitForUpOrCancellation
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.compose.ui.graphics.toArgb
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

/** Native IME editor plus a compact, horizontally scrollable Windows accessory row. */
@Composable
internal fun KeyboardSurface(
    target: FocusToken, enabled: Boolean, haptics: Boolean,
    send: (List<KeyboardInput>) -> Boolean, release: () -> Unit, dismiss: () -> Unit
) {
    val state = remember(target) { KeyboardState() }
    var functions by remember(target) { mutableStateOf(false) }
    var revision by remember(target) { mutableIntStateOf(0) }
    var rejected by remember(target) { mutableStateOf(false) }
    var editor by remember(target) { mutableStateOf<NativeEditor?>(null) }
    val currentEnabled by rememberUpdatedState(enabled)
    val currentSend by rememberUpdatedState(send)
    val view = LocalView.current
    val editorColor = MaterialTheme.colorScheme.onSurface.toArgb()
    fun submit(batch: List<KeyboardInput>): Boolean {
        val accepted = currentEnabled && batch.isNotEmpty() && currentSend(batch)
        if (accepted && haptics) view.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
        return accepted
    }
    DisposableEffect(target, enabled) {
        onDispose {
            editor?.discard()
            state.clear()
            revision++
            release()
        }
    }
    LaunchedEffect(target, enabled, editor) { if (enabled) editor?.showKeyboard() }
    key(target, enabled) {
        BoxWithConstraints(Modifier.fillMaxSize().imePadding()) {
            Column(Modifier.fillMaxWidth().verticalScroll(rememberScrollState()).heightIn(min = maxHeight)
                .padding(horizontal = 12.dp, vertical = 6.dp),
                verticalArrangement = Arrangement.spacedBy(6.dp, Alignment.Bottom)) {
                Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                    Text("KeyFlow", Modifier.weight(1f), style = MaterialTheme.typography.titleMedium)
                    TextButton(onClick = dismiss) { Text("Dismiss") }
                }
                Text(if (enabled) "Type with your phone’s keyboard" else "Unlock the phone to type",
                    style = MaterialTheme.typography.bodySmall)
                if (rejected) Text("Input could not be sent. Shortcuts use one letter or digit; large commits are limited.",
                    style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                Row(Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
                    horizontalArrangement = Arrangement.spacedBy(5.dp)) {
                    for (key in KeyboardState.MODIFIERS) {
                        val mode = remember(revision) { state.mode(key) }
                        val label = if (key == RemoteKey.Control) "Ctrl" else key.name
                        KeyTile(if (mode == ModifierMode.LOCKED) "$label •" else label,
                            "$label ${mode.name.lowercase()}", enabled, mode != ModifierMode.OFF, Modifier.widthIn(min = 48.dp),
                            press = { if (editor?.finishComposition() != false) state.beginModifier(key) },
                            end = { completed -> state.endModifier(key, completed); revision++ })
                    }
                    FilterChip(selected = functions, onClick = {
                        if (editor?.finishComposition() != false) functions = !functions
                    }, label = { Text("Fn") })
                }
                Row(Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
                    horizontalArrangement = Arrangement.spacedBy(5.dp)) {
                    val keys = if (functions) (1..12).map { RemoteKey.valueOf("F$it") } else
                        listOf(RemoteKey.Escape, RemoteKey.Tab, RemoteKey.Enter, RemoteKey.Backspace, RemoteKey.Delete,
                            RemoteKey.Left, RemoteKey.Up, RemoteKey.Down, RemoteKey.Right, RemoteKey.Home, RemoteKey.End,
                            RemoteKey.PageUp, RemoteKey.PageDown)
                    for (key in keys) {
                        val label = when (key) {
                            RemoteKey.Escape -> "Esc"
                            RemoteKey.Backspace -> "⌫"
                            RemoteKey.Delete -> "Del"
                            RemoteKey.Left -> "←"
                            RemoteKey.Right -> "→"
                            RemoteKey.Up -> "↑"
                            RemoteKey.Down -> "↓"
                            else -> key.name
                        }
                        androidx.compose.runtime.key(key) {
                            fun emit() {
                                if (!state.hasModifiers() && key in setOf(RemoteKey.Backspace, RemoteKey.Delete)) {
                                    val local = editor?.deleteComposition(key == RemoteKey.Backspace)
                                    if (local != null) { rejected = !local; return }
                                }
                                if (editor?.finishComposition() != false) { submit(state.press(key)); revision++ }
                            }
                            KeyTile(label, key.name, enabled, false, Modifier.widthIn(min = 48.dp),
                                press = ::emit,
                                repeat = if (key in setOf(RemoteKey.Backspace, RemoteKey.Delete, RemoteKey.Left,
                                        RemoteKey.Right, RemoteKey.Up, RemoteKey.Down)) ::emit else null)
                        }
                    }
                }
                key(target) {
                    AndroidView(factory = { context -> NativeEditor(context).also { editor = it } },
                        modifier = Modifier.fillMaxWidth().height(40.dp),
                        update = { native ->
                            native.available = { currentEnabled }
                            native.commit = { value ->
                                val batch = state.text(value)
                                val accepted = batch != null && (batch.isEmpty() || submit(batch))
                                rejected = !accepted
                                revision++
                                accepted
                            }
                            native.key = { remote -> submit(state.press(remote)).also { revision++ } }
                            native.isEnabled = enabled
                            native.setTextColor(editorColor)
                            if (!enabled) native.discard()
                        }, onRelease = { it.discard() })
                }
            }
        }
    }
}
@Composable
private fun KeyTile(
    label: String, description: String, enabled: Boolean, selected: Boolean, modifier: Modifier,
    press: () -> Unit, repeat: (() -> Unit)? = null, end: (Boolean) -> Unit = {}
) {
    val onPress by rememberUpdatedState(press)
    val onRepeat by rememberUpdatedState(repeat)
    val onEnd by rememberUpdatedState(end)
    var pressed by remember { mutableStateOf(false) }
    val colors = MaterialTheme.colorScheme
    val background = when {
        !enabled -> colors.surfaceVariant.copy(alpha = 0.45f)
        pressed || selected -> colors.primaryContainer
        else -> colors.surfaceVariant.copy(alpha = 0.84f)
    }
    val shape = RoundedCornerShape(10.dp)
    Box(modifier.heightIn(min = 42.dp).clip(shape).background(background)
        .border(1.dp, colors.outlineVariant.copy(alpha = 0.7f), shape)
        .semantics {
            role = Role.Button
            contentDescription = description
            if (!enabled) disabled() else onClick { onPress(); onEnd(true); true }
        }.pointerInput(enabled, label) {
            if (!enabled) return@pointerInput
            coroutineScope {
                awaitEachGesture {
                    awaitFirstDown().consume()
                    pressed = true
                    onPress()
                    val repeating = if (onRepeat != null) launch {
                        delay(420)
                        while (true) {
                            onRepeat?.invoke()
                            delay(90)
                        }
                    } else null
                    var completed = false
                    try {
                        waitForUpOrCancellation()?.let { up ->
                            up.consume()
                            completed = true
                        }
                    } finally {
                        repeating?.cancel()
                        pressed = false
                        onEnd(completed)
                    }
                }
            }
        }, contentAlignment = Alignment.Center) {
        Text(label, Modifier.padding(horizontal = 2.dp, vertical = 7.dp),
            color = if (selected || pressed) colors.onPrimaryContainer else colors.onSurfaceVariant,
            style = MaterialTheme.typography.labelMedium, maxLines = 1, overflow = TextOverflow.Clip)
    }
}
