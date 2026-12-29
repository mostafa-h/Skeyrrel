# Security policy

Skeyrrel is currently a preview. Use the newest preview build and check its release notes. The project has not had an independent penetration test or third-party security certification.

## Report a security issue

Use GitHub's **Security → Report a vulnerability** when private vulnerability reporting is available. If it is unavailable, open a minimal issue asking for a private contact route. Do not publish exploit payloads, credentials or private clipboard content in a public issue.

## Security boundaries

- Runs as the current user; no administrator elevation, service, keyboard hook or in-app network client.
- Reads the selection only during an explicit correction, through UI Automation where suitable and otherwise the clipboard. Clipboard contents are preserved as bounded raw bytes and never deserialized.
- Confirms the focused control and re-reads the selection immediately before replacing it. Restores the clipboard only while Skeyrrel or its own copy still owns it.
- Offers pasted text on demand and restores the clipboard after the target has read it, so a slow program does not receive the previous contents. Its own clipboard writes are marked to stay out of history and cloud sync.
- Rejects password and read-only fields that Windows or UI Automation identifies, console and Windows Terminal windows, and programs on an editable list. Browsers and Electron apps are not asked through UI Automation, because that can switch them to a slower mode; Skeyrrel relies on them refusing to copy passwords.
- Keeps the last correction in memory for the repeat time, or one minute when an undo shortcut is set, and clears it on pause. Settings contain preferences, never corrected text. The diagnostic log is off by default, limited in size, and records only times, event names, durations and error types.
- Startup is opt-in and per-user. Uninstallation removes the startup entry only if it points to that installation.

## Residual risks

Clipboard-based input has unavoidable timing and focus races across independent applications. Foreground checks and sequence checks reduce this risk but are not an atomic transaction with another process. A clipboard manager that reads the text first hides the moment the target reads it, so Skeyrrel then waits a second and until the target responds. Applications that cannot be verified should remain outside the supported matrix.

Windows clipboard history, cloud sync and clipboard managers may retain temporary copied values. Skeyrrel cannot mark the copy a target program makes, and other tools may ignore the markers. Builds are unsigned; SHA256 checksums provide integrity comparison, not publisher authentication. Keep Windows and the bundled .NET runtime updated.

See the [manual tests](docs/manual-test-checklist.md) for the evidence and current limits.
