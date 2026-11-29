# Native Android IME bridge for v0.0.2

The v0.0.2 M2 roadmap explicitly replaces the custom QWERTY surface with the user's existing Android input method. This supersedes the original MVP custom-keyboard/no-IME-integration UX requirement, without changing authentication, transport or native Windows injection.

Use a focusable Android editor hosted in Compose, with a bounded composition-only `BaseInputConnection`. Provisional composing text remains local. `commitText` or an explicit `finishComposingText` commits once through the existing Unicode/key message path, then clears the local buffer. The editor never reads or mirrors desktop text. Input connections carry a local revision and are invalidated before clearing on teardown, focus-generation changes, pause or lock. No committed history is retained, saved to activity state or used for autofill.

Keep the user's selected IME and its language/composition UI. Explicit toolbar shortcut/modifier actions finish valid composition before executing the Windows action; ordinary Backspace/Delete first edits local composition. Lifecycle teardown discards composition instead of committing it. Request `IME_FLAG_NO_PERSONALIZED_LEARNING`; this is advisory, and the chosen keyboard's own privacy/cloud settings still apply. KeyFlow does not add learning, clipboard access, telemetry or network endpoints. No `InputMethodService`, accessibility service or keyboard replacement is installed.

The accessory toolbar uses the existing canonical-key and modifier state: Ctrl/Alt/Shift/Win, Esc/Tab/Enter/Delete/Backspace, arrows/navigation and a function-key layer. Fn changes the toolbar, not the Windows key protocol. Repeat gestures are canceled when focus or enabled state changes. Existing service-side target, lock and authorization checks remain authoritative.

Use standard IME show requests only after editor/window focus; API 29 uses InputMethodManager and API 30+ uses window insets. Respect secure keyguard. Existing authenticated activation/notification fallback remains in place, and the editor offers a manual tap when an automatic show request is not honored.

Limits: this is a remote input bridge, not a mirrored text document. IME context after each commit is empty, so sentence-level autocorrection, undo/reconversion and cursor/selection synchronization cannot be universal. Local composition and bounded deletion are supported; navigation/deletion of committed content uses Windows keys and the target application's editing behavior. Oversized, invalid or unsupported shortcut commits are rejected, not partially replayed on a later target. Do not claim every IME or secure-lock-screen behavior has been validated.

References: [InputConnection](https://developer.android.com/reference/android/view/inputmethod/InputConnection), [InputMethodManager](https://developer.android.com/reference/android/view/inputmethod/InputMethodManager).
