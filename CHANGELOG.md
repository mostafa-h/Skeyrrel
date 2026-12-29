# Changelog

## 0.2.0 (not released yet)

**This is a preview.** The files are unsigned, so Windows may warn before running them. Compare
them with `SHA256SUMS.txt`, and try Skeyrrel on unimportant text first.

### Correction

- Converts by physical key between any keyboard layouts installed in Windows, including AltGr
  and accent keys. English, German and Persian can be used together.
- Asks which result you meant when the text could be read in several ways.
- Undoes capitals and curly quotes that Word adds while you type.
- Switches the keyboard layout before writing, so a corrected word keeps one font in Word.
- Reads and types without the clipboard where possible. Otherwise it puts your clipboard back.
- Works next to clipboard managers, and when a browser is slow to paste.
- Repeat and undo change the last correction, or nothing.
- With nothing selected, it does nothing unless you choose otherwise.

### App

- The original project is named only in the license, which is in every download and on the
  About page. Its old build records (`docs/upstream`) were removed: they did not describe
  Skeyrrel builds.
- New logo: a squirrel holding a keyboard key.
- New Settings window: light, dark and high contrast, in English and Persian.
- Shortcuts can be changed, and unsafe ones are refused with a reason.
- Can be turned off in chosen programs. Terminals are turned off by default.
- No network use, no keyboard hook, and no administrator rights.

### Known limits

- Programs running as administrator, terminals and input-method editors are not supported.
- Tried by hand only in Word so far. CI also covers Notepad, Chrome, Edge, Firefox and VS Code.
- After some corrections, mostly in browsers and VS Code, your previous clipboard comes back
  about three seconds later. Until then Ctrl+V pastes the corrected text.
- Memory grows by about 5 to 10 KB per correction in programs read through Windows accessibility,
  because of a leak in a .NET library. Restarting Skeyrrel clears it.
- The Persian interface has not been reviewed by a native speaker.
