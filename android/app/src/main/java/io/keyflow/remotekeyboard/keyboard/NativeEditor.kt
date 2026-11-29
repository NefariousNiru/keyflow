package io.keyflow.remotekeyboard.keyboard

import android.content.Context
import android.os.Build
import android.text.Editable
import android.text.Selection
import android.text.SpannableStringBuilder
import android.text.InputType
import android.view.KeyEvent
import android.view.WindowInsets
import android.widget.TextView
import android.view.inputmethod.BaseInputConnection
import android.view.inputmethod.EditorInfo
import android.view.inputmethod.InputConnection
import android.view.inputmethod.InputMethodManager

/** Bounded composition-only editor. It never retains committed text or reads desktop content. */
internal class NativeEditor(context: Context) : TextView(context) {
    var available: () -> Boolean = { false }
    var commit: (String) -> Boolean = { false }
    var key: (RemoteKey) -> Boolean = { false }
    private val buffer = SpannableStringBuilder()
    private var revision = 0L
    private var connection: InputConnection? = null

    init {
        isFocusable = true
        isFocusableInTouchMode = true
        isSaveEnabled = false
        importantForAutofill = IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS
        contentDescription = "Type on your computer"
        text = "Tap to open phone keyboard"
        textSize = 15f
        gravity = android.view.Gravity.CENTER_VERTICAL
        setOnClickListener { showKeyboard() }
        Selection.setSelection(buffer, 0)
    }

    override fun onCheckIsTextEditor() = true

    fun showKeyboard() {
        if (!available()) return
        requestFocus()
        post {
            if (hasWindowFocus() && available()) {
                val manager = context.getSystemService(InputMethodManager::class.java)
                if (connection == null) manager.restartInput(this)
                if (Build.VERSION.SDK_INT >= 30) windowInsetsController?.show(WindowInsets.Type.ime())
                else manager.showSoftInput(this, 0)
            }
        }
    }

    /** Invalidate callbacks before clearing: IME teardown must never commit abandoned composition. */
    fun discard() {
        revision++
        buffer.clear()
        buffer.clearSpans()
        Selection.setSelection(buffer, 0)
        connection = null
    }

    fun finishComposition(): Boolean = connection?.finishComposingText() ?: true

    /** Null means there is no local composition; the toolbar may then send a Windows delete key. */
    fun deleteComposition(backwards: Boolean): Boolean? = if (buffer.isEmpty()) null else
        connection?.deleteSurroundingTextInCodePoints(if (backwards) 1 else 0, if (backwards) 0 else 1) ?: false

    override fun onCreateInputConnection(info: EditorInfo): InputConnection {
        discard()
        val stamp = revision
        info.inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_MULTI_LINE
        info.imeOptions = EditorInfo.IME_ACTION_NONE or EditorInfo.IME_FLAG_NO_EXTRACT_UI or
            EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING
        info.initialSelStart = 0
        info.initialSelEnd = 0
        return object : BaseInputConnection(this, true) {
            private fun valid() = revision == stamp && available() && isAttachedToWindow
            override fun getEditable(): Editable = if (valid()) buffer else SpannableStringBuilder().also {
                Selection.setSelection(it, 0)
            }
            private fun notifySelection() {
                context.getSystemService(InputMethodManager::class.java).updateSelection(this@NativeEditor,
                    Selection.getSelectionStart(buffer), Selection.getSelectionEnd(buffer),
                    getComposingSpanStart(buffer), getComposingSpanEnd(buffer))
            }
            private fun clearBuffer() {
                buffer.clear()
                buffer.clearSpans()
                Selection.setSelection(buffer, 0)
                context.getSystemService(InputMethodManager::class.java).updateSelection(this@NativeEditor, 0, 0, -1, -1)
            }
            override fun setComposingText(text: CharSequence?, cursor: Int): Boolean {
                if (!valid() || text == null || text.length > 1024) return false
                val result = super.setComposingText(text.toString(), cursor)
                if (buffer.length > 1024) { clearBuffer(); return false }
                notifySelection()
                return result
            }
            override fun setSelection(start: Int, end: Int): Boolean {
                if (!valid() || start !in 0..buffer.length || end !in 0..buffer.length) return false
                val result = super.setSelection(start, end)
                notifySelection()
                return result
            }
            override fun setComposingRegion(start: Int, end: Int): Boolean {
                if (!valid() || start !in 0..buffer.length || end !in 0..buffer.length) return false
                val result = super.setComposingRegion(start, end)
                notifySelection()
                return result
            }
            override fun commitText(text: CharSequence?, cursor: Int): Boolean {
                if (!valid() || text == null || text.length > 1024) return false
                val accepted = text.isEmpty() || commit(text.toString())
                clearBuffer() // Rejected commits are discarded, never queued for a later focus.
                return accepted
            }
            override fun finishComposingText(): Boolean {
                if (!valid()) return false
                val accepted = buffer.isEmpty() || commit(buffer.toString())
                clearBuffer()
                return accepted
            }
            override fun deleteSurroundingText(before: Int, after: Int): Boolean {
                if (!valid() || before !in 0..4 || after !in 0..4) return false
                if (buffer.isNotEmpty()) return deleteLocal(before, after, false)
                repeat(before) { if (!key(RemoteKey.Backspace)) return false }
                repeat(after) { if (!key(RemoteKey.Delete)) return false }
                return true
            }
            override fun deleteSurroundingTextInCodePoints(before: Int, after: Int): Boolean {
                if (!valid() || before !in 0..4 || after !in 0..4) return false
                return if (buffer.isNotEmpty()) deleteLocal(before, after, true)
                    else deleteSurroundingText(before, after)
            }
            private fun deleteLocal(before: Int, after: Int, codePoints: Boolean): Boolean {
                val first = Selection.getSelectionStart(buffer)
                val last = Selection.getSelectionEnd(buffer)
                if (first < 0 || last < 0) return false
                val start = minOf(first, last)
                val end = maxOf(first, last)
                if (before > (if (codePoints) Character.codePointCount(buffer, 0, start) else start) ||
                    after > (if (codePoints) Character.codePointCount(buffer, end, buffer.length) else buffer.length - end)) return false
                var from = if (codePoints) Character.offsetByCodePoints(buffer, start, -before) else start - before
                var to = if (codePoints) Character.offsetByCodePoints(buffer, end, after) else end + after
                if (from in 1 until buffer.length && buffer[from].isLowSurrogate() && buffer[from - 1].isHighSurrogate()) from--
                if (to in 1 until buffer.length && buffer[to].isLowSurrogate() && buffer[to - 1].isHighSurrogate()) to++
                buffer.delete(end, to)
                buffer.delete(from, start)
                Selection.setSelection(buffer, from, end - (start - from))
                notifySelection()
                return true
            }
            override fun sendKeyEvent(event: KeyEvent): Boolean {
                if (!valid()) return false
                if (event.action == KeyEvent.ACTION_UP) return true
                if (event.action != KeyEvent.ACTION_DOWN) return false
                val remote = when (event.keyCode) {
                    KeyEvent.KEYCODE_DEL -> RemoteKey.Backspace
                    KeyEvent.KEYCODE_FORWARD_DEL -> RemoteKey.Delete
                    KeyEvent.KEYCODE_ENTER -> RemoteKey.Enter
                    KeyEvent.KEYCODE_TAB -> RemoteKey.Tab
                    else -> null
                }
                if (remote == RemoteKey.Backspace && buffer.isNotEmpty()) return deleteLocal(1, 0, true)
                return if (remote != null) finishComposingText() && key(remote)
                    else if (event.unicodeChar in 1..0x10FFFF) commitText(String(Character.toChars(event.unicodeChar)), 1) else false
            }
            override fun performEditorAction(action: Int) = valid() && finishComposingText() && key(RemoteKey.Enter)
            override fun closeConnection() { if (revision == stamp) discard(); super.closeConnection() }
            override fun performContextMenuAction(id: Int) = false // No clipboard integration.
        }.also { connection = it }
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (!hasFocus) discard() else showKeyboard()
    }
    override fun onDetachedFromWindow() { discard(); super.onDetachedFromWindow() }
    override fun onKeyDown(code: Int, event: KeyEvent): Boolean =
        if (code == KeyEvent.KEYCODE_BACK) super.onKeyDown(code, event) else connection?.sendKeyEvent(event) ?: false
    override fun onKeyUp(code: Int, event: KeyEvent): Boolean =
        if (code == KeyEvent.KEYCODE_BACK) super.onKeyUp(code, event) else connection?.sendKeyEvent(event) ?: false
}
