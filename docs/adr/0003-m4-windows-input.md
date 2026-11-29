# Windows focus and input boundary

The ordinary interactive tray process owns the native focus adapter and input injector. One bounded MTA worker subscribes to UI Automation focus events and reads editable, read-only, enabled and password metadata. Foreground and mouse-up callbacks invalidate the target and schedule coalesced metadata inspection. The mouse hook reads no coordinates and retains no mouse history.

Each authenticated connection requests a fresh focus inspection. The session binds its wire generation to the current native target revision. Blur, pause, lock, disconnect and focus invalidation discard that binding and release session-owned keys. Before injection the adapter verifies the foreground window, UIA element identity, enabled/read-only/password policy and input desktop. UIA failures, queue overflow and timed-out work fail closed. The worker is a background thread so a stalled external UIA provider cannot prevent application exit.

Manual keyboard activation is an explicit tray action scoped to the restored foreground target for one minute. A new foreground/focus event cancels it. It permits terminals and explicitly requested password entry on the ordinary desktop. Application exclusions take precedence. KeyFlow requests no elevation and relies on SendInput's UIPI enforcement in addition to its target checks.

Canonical keys map to Windows virtual keys, then to scan codes using the foreground thread's keyboard layout. Unicode uses UTF-16 SendInput packets. Native ownership prevents releasing keys that the adapter never pressed. A key already held before a remote press causes rejection. Secure desktop input is rejected and any outstanding native releases are deferred until an ordinary input desktop is available.

The adapter uses managed Windows UI Automation on an MTA worker, following the platform threading guidance. [Microsoft UI Automation threading](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-threading)

M5 preserves the key-down scan code for key-up even if the keyboard layout changes. Failed releases retain native ownership for a later safe release attempt. The constructor initializes its timer before starting the worker. Synthetic fixtures can restrict the adapter to their own window, preventing a test from targeting another foreground application.
