# Skeyrrel testing strategy

What is tested, and how.

**Where tests run:** `Unit` runs anywhere, `CI` needs Windows CI, `Manual` needs a person
at a Windows desktop. Desktop tests need a signed-in session with focus, so CI cannot
replace them.

A test counts as passed only when it was run, with the date and Windows version noted.

## 1. Layout matrix

"Audit" is what the original code returned. "Now" is the result on real Windows layouts in CI,
2026-12-28.

| Direction | Typed | Expected | Audit | Now |
| --- | --- | --- | --- | --- |
| English to Persian | `sghl` | `سلام` | Pass | Pass |
| English to Persian, Caps Lock | `SGHL` | `سلام` | Fail | Pass |
| Persian to English | `اخص شقث غخع؟` | `how are you?` | Not run | Pass |
| English to German | `yeit` | `zeit` | Fail | Pass |
| English to German | `Y[rich` | `Zürich` | Fail | Pass |
| English to German | `sch;n` | `schön` | Fail | Pass |
| English to German | `gro-` | `groß` | Fail | Pass |
| English to German, accent | `caf=e` | `café` | Not run | Pass |
| German to English | `zou` | `you` | Fail | Pass |
| German to English | `layz` | `lazy` | Fail | Pass |
| Persian to German | `غثهف` | `zeit` | Fail | Pass |
| Persian to German | `سزاکد` | `schön` | Fail | Pass |
| German to Persian | `zeit` | `غثهف` | Not run | Pass |

Repeat each direction with these layouts enabled:

| Enabled | Must hold |
| --- | --- |
| The two layouts only | Correct result, or a clear question when ambiguous |
| English, German, Persian | `sghl` typed in English still gives `سلام` (passes since Phase 1) |
| US English, UK English, Persian | Same (not yet run) |
| Persian and Persian (Standard) | A tie never changes text silently |

**Layouts:** US, UK, German, German (IBM), Swiss German, Persian, Persian (Standard).
French AZERTY and Russian act as checks that nothing is specific to three languages.

## 2. Conversion edge cases

| Case | Type |
| --- | --- |
| Every key with none, Shift, AltGr and Shift+AltGr, for each layout | CI |
| German `@ € { } [ ] \ ~ \|`, `ß`, umlauts and the extra `< >` key | Unit, CI |
| Dead keys: `^`, `´`, `` ` `` alone and combined, such as `é` | Unit, CI |
| Caps Lock on: `SGHL`, and capital umlauts | Unit |
| Persian zero-width non-joiner, in text and from Shift+Space | Unit, CI |
| `ی` and `ي`, `ک` and `ك`: preserved when the layout cannot produce them | Unit |
| Persian, Arabic and Latin digits, and `؟ ، ؛` | Unit |
| Mixed Persian and English, numbers inside right-to-left text | Unit |
| Emoji, combining marks, CRLF, LF, tabs, empty and very long text | Unit |
| Characters no layout produces: unchanged | Unit |
| Round trip returns the original wherever the mapping is one-to-one | Unit |
| Keys that produce more than one character, as on some Arabic layouts | Unit, CI |

## 3. Shortcut

| Case | Expected | Type |
| --- | --- | --- |
| Change it in Settings | Works at once, survives a restart; the old one is released | CI, Manual |
| Ctrl+C, Ctrl+V, Ctrl+Z, Shift+A, Alt+F4 | Blocked, with a reason | Unit |
| Ctrl+Alt+Q with German installed | Warning about `@` | Unit |
| Shortcut owned by another app | Clear message; the previous one still works | CI |
| Ctrl+1 | Shown as Ctrl+1, not Ctrl+D1 | Unit |
| Reset, Clear, cancel recording | As labelled | CI |
| Held down, or pressed quickly several times | One correction at a time | Manual |
| Invalid shortcut in the settings file | Default used, user told | Unit |

## 4. Replacing text and the clipboard

| Case | Expected | Type |
| --- | --- | --- |
| Editor reads the paste after 1 s | Never receives the old clipboard (F-03) | CI, passes |
| Editor answers copy after the timeout | Original clipboard survives (F-08) | CI, passes |
| Another app copies during a correction | The newer content wins | CI, passes |
| Clipboard locked by another app | Stops, changes nothing, tells the user | CI, passes |
| Previous contents: text, HTML, RTF, image, files, Word, Excel | Restored, or a clear warning | Manual |
| Focus moves, a key is typed or a selection changes midway | Nothing wrong is replaced | CI for focus and selection, Manual |
| Undo when the caret cannot be read | Text unchanged, message shown (F-04) | CI, passes |
| No selection, in an editor that copies whole lines | Nothing duplicated (F-11) | CI, passes, including VS Code |

**Apps for manual checks:** Notepad, Word, Excel, Chrome (page and address bar), Edge,
Firefox, VS Code (editor and terminal), Telegram, Windows Terminal, PuTTY, Git Bash, an
app running as administrator, a remote desktop and a full-screen game.

## 5. Security and privacy regression tests

| Case | Type |
| --- | --- |
| Compiled app imports no hook, raw input or network functions | CI |
| Marker text never appears in settings, logs or temporary files | CI |
| Corrected text does not appear in Win+V history | Manual |
| Password fields: native, Chrome, Edge, WPF, WinUI | Manual |
| Damaged, huge and hostile settings files | Unit |
| No network traffic during a full session | Manual |
| Dependency advisories and licenses | CI |
| No administrator prompt when installing or running | Manual |

## 6. Performance and endurance

| Measure | Target | Method |
| --- | --- | --- |
| Idle CPU | About 0% over 10 minutes | Manual, Windows Performance Recorder |
| Idle private memory | Under 100 MB | Manual, after 10 minutes in the tray |
| App overhead per correction | Under 300 ms | CI, controlled test window |
| 100,000 characters | Under 100 ms | Unit |
| 2,500 corrections | No growth in GDI, USER or other handles; at most 15 KB of memory each | CI |
| Settings opened and closed 200 times | Same | CI |
| 24 hours, with sleep, lock and layout changes | Shortcut still works | Manual |

## 7. Checks to run on a Windows PC

CI already runs the automated tests and the desktop checks in a test window, Notepad, Chrome,
Edge, Firefox and VS Code. These steps need a person. Install the English (US), German and Persian keyboards in Windows, use
invented text only, and start the app from the latest CI build or with:

```powershell
dotnet run --project src/Skeyrrel.App
```

1. **Everyday use:** in Notepad, type with the wrong layout active and correct it. Try
   `سلام`, `hello`, `schön` and `Zürich`.
2. **Picker:** type `yeit` in English, switch to Persian, select it and press the shortcut.
   Does a small window appear next to the pointer? Does your choice replace the text?
3. **Shortcut:** in Settings, try Ctrl+C (refused), Ctrl+Alt+Q (warning about `@`), then one
   you like. Save it, use it, and restart the app to check that it was kept.
4. **New layout:** add another keyboard in Windows while Skeyrrel is running. Is it used for
   the next correction?
5. **Word and Telegram:** type `hello sghl`, select `sghl` and press the shortcut twice. Does
   the word change, then change back?
6. **Clipboard:** copy a sentence in Word, correct a word in Chrome, then paste. Is it still
   your sentence, with its formatting? Does Win+V show the corrected word?
7. **Undo shortcut:** set one in Settings. Correct a word, wait ten seconds and use it.
8. **Turn off in a program:** after a correction, right-click the tray icon and choose
   **Turn off in**. Does the shortcut then leave that program alone?
9. **Settings window:** open each page with Tab, arrows and Space only. Switch theme and
   language. Turn on a Windows contrast theme: is everything still readable?
10. **Narrator:** press Ctrl+Win+Enter and move through General and Layouts. Is every control
    named, and is a refused shortcut read out?
11. **Administrator programs:** start Notepad as administrator and try a correction. Does
    Skeyrrel say why it cannot help?
