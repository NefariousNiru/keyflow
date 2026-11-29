package io.keyflow.remotekeyboard.protocol

import android.app.Instrumentation
import android.content.Intent
import android.view.inputmethod.EditorInfo
import io.keyflow.remotekeyboard.LanTestSurface
import io.keyflow.remotekeyboard.keyboard.*

/** Synthetic payloads only; no desktop text or user input is inspected. */
internal object NativeImeChecks {
    fun run(test: Instrumentation) {
        val activity = test.startActivitySync(Intent(test.targetContext, LanTestSurface::class.java)
            .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        try {
            test.runOnMainSync {
                val batches = mutableListOf<KeyboardInput>()
                val state = KeyboardState()
                var enabled = true
                val editor = NativeEditor(activity)
                editor.available = { enabled }
                editor.commit = { text -> state.text(text)?.let { batches.addAll(it); true } ?: false }
                editor.key = { batches.addAll(state.press(it)); true }
                activity.setContentView(editor)
                val input = editor.onCreateInputConnection(EditorInfo())
                check(input.setComposingText("e", 1))
                check(input.setComposingText("é", 1) && batches.isEmpty())
                check(input.commitText("é", 1))
                check(input.finishComposingText())
                check(batches == listOf(KeyboardInput.Text("é")))
                check(input.getTextBeforeCursor(10, 0).isNullOrEmpty())
                check(input.setComposingText("🙂", 1))
                check(input.finishComposingText() && input.finishComposingText())
                check(batches.size == 2 && batches.last() == KeyboardInput.Text("🙂"))
                check(input.deleteSurroundingText(1, 0))
                check(batches.takeLast(2) == listOf(KeyboardInput.Key(RemoteKey.Backspace, true), KeyboardInput.Key(RemoteKey.Backspace, false)))
                val count = batches.size
                check(input.setComposingText("a🙂", 1))
                check(input.deleteSurroundingTextInCodePoints(1, 0))
                check(input.getTextBeforeCursor(10, 0).toString() == "a" && batches.size == count)
                check(input.commitText("", 1) && batches.size == count)
                check(!input.deleteSurroundingText(100, 0))
                check(!input.commitText("x".repeat(1025), 1))
                check(batches.size == count)
                check(input.setComposingText("discarded", 1))
                editor.discard()
                check(!input.finishComposingText() && !input.commitText("stale", 1))
                val next = editor.onCreateInputConnection(EditorInfo())
                enabled = false
                check(!next.commitText("blocked", 1) && batches.size == count)
                enabled = true
                check(next.setComposingText("new", 1))
                check(editor.deleteComposition(true) == true)
                check(input.getTextBeforeCursor(10, 0).isNullOrEmpty())
                check(!input.setComposingRegion(0, 2))
                check(next.getTextBeforeCursor(10, 0).toString() == "ne")
                check(next.commitText("", 1))
                state.toggle(RemoteKey.Control)
                check(state.hasModifiers() && state.text("word") == null && state.hasModifiers())
                check(next.commitText("c", 1))
                check(batches.takeLast(4) == listOf(KeyboardInput.Key(RemoteKey.Control, true), KeyboardInput.Key(RemoteKey.C, true),
                    KeyboardInput.Key(RemoteKey.C, false), KeyboardInput.Key(RemoteKey.Control, false)))
                check(state.text("a\nb\t") == listOf(KeyboardInput.Text("a"), KeyboardInput.Key(RemoteKey.Enter, true),
                    KeyboardInput.Key(RemoteKey.Enter, false), KeyboardInput.Text("b"), KeyboardInput.Key(RemoteKey.Tab, true), KeyboardInput.Key(RemoteKey.Tab, false)))
                check(state.text("\uD800") == null && state.text("\u0000") == null)
                check(state.text("🙂".repeat(300)) == null)
                check(state.text("\n".repeat(6)) == null)
                state.toggle(RemoteKey.Control)
                check(state.text("+") == listOf(KeyboardInput.Key(RemoteKey.Control, true), KeyboardInput.Key(RemoteKey.Shift, true),
                    KeyboardInput.Key(RemoteKey.Equal, true), KeyboardInput.Key(RemoteKey.Equal, false),
                    KeyboardInput.Key(RemoteKey.Shift, false), KeyboardInput.Key(RemoteKey.Control, false)))
                editor.discard()
            }
        } finally { test.runOnMainSync { activity.finish() } }
    }
}
