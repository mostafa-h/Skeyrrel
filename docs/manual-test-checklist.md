# Desktop release checklist

Record app version, Windows version, layout IDs, scope and result. Empty boxes mean **not tested**, not passed. CI covers many of these already (see the [test plan](audit/TESTING.md)); this list is for a real PC.

## Each editor

Test Notepad, Word, Chrome textarea, Chrome address bar, Telegram Desktop, VS Code and Windows Terminal separately. Terminal shortcuts may be incompatible; document that result.

- [ ] Selected `sghl` becomes `سلام` using the real EN/FA layout pair.
- [ ] In Word, type `sghl ` at the start of a line so it becomes `Sghl`: the result is `سلام`.
- [ ] In Word, a corrected word has one font throughout, also after repeating and undoing.
- [ ] In Word, type `hdk ` the same way (`Hdk`): the picker offers `این` and `آین`.
- [ ] Selected `اثممخ` becomes `hello`.
- [ ] Line mode changes only the text before the caret; next text and previous lines survive.
- [ ] Word mode changes only the preceding word.
- [ ] Emoji, CRLF, multiline selection and RTL selection survive.
- [ ] Repeat cycles and restores original, or declines without changing anything.
- [ ] Editing text, moving the caret, changing focused control/window, and timeout invalidate a cycle.
- [ ] Copying during correction preserves the newer clipboard.
- [ ] Text, HTML/RTF, images and file-list clipboards restore; contents that cannot be kept stop the correction first.
- [ ] Slow copying and clipboard contention stop safely without stale paste.
- [ ] Read-only views, password boxes and elevated targets do not unexpectedly modify other fields.

## App and installer

- [ ] Change shortcut and verify conflict leaves the old shortcut working.
- [ ] Unsafe shortcuts are refused with a reason; Reset and Clear work.
- [ ] The undo shortcut restores the last correction, or changes nothing.
- [ ] Turn off in a program from the tray menu; edit the list in Settings.
- [ ] The picker appears for unclear text; choosing, Escape and clicking elsewhere all work.
- [ ] A keyboard layout added while running is used for the next correction.
- [ ] Turn layouts on and off, reorder them, exit, start again and confirm the settings were kept.
- [ ] Pause, exit and start again: still paused.
- [ ] Settings with Narrator: every control says what it is, and refused shortcuts are read out.
- [ ] Clicking, opening Settings and Alt+Tab show no border around controls; Tab does.
- [ ] Persian interface reads naturally and runs right to left, including the tray menu.
- [ ] Preview detects source, converts, cycles and displays Persian correctly.
- [ ] Pause, resume, double-click settings and Exit work; shortcut unregisters after exit.
- [ ] Starting the app again opens Settings and creates no second tray icon.
- [ ] 100%, 150% and 200% scaling; keyboard-only navigation and high contrast.
- [ ] Install to the default per-user directory and a path containing spaces/non-ASCII text.
- [ ] Enable startup, verify the exact quoted executable path, then disable it.
- [ ] Uninstall removes application files and its startup entry; personal settings remain for reinstall.
- [ ] Portable build starts on a clean Windows x64 machine without .NET preinstalled.
- [ ] Small build without .NET 10: Windows explains what to install, and it starts afterwards.
- [ ] Published checksums match the downloaded installer and archive.

Do not promote a prerelease to stable until the supported-app matrix is populated.
