<p align="center"><img src="src/Skeyrrel.App/Assets/skeyrrel.svg" width="80" alt="Skeyrrel"></p>

# Skeyrrel

**Right words, wrong keyboard layout? Fix them with one shortcut.**

Skeyrrel is an offline Windows tray app. When you type with the wrong input language
selected, select the text and press the shortcut to convert it to another layout.

| You typed | You meant |
| --- | --- |
| `sghl` | `سلام` |
| `اثممخ` | `hello` |
| `sch;n` | `schön` |

## Install

Choose one from the [releases page](https://github.com/mostafa-h/Skeyrrel/releases):

| Download | Size | Needs |
| --- | --- | --- |
| Installer | About 50 MB | Nothing else |
| Portable ZIP | About 68 MB | Nothing else |
| Small portable ZIP (`needs-dotnet10`) | Under 1 MB | [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) |

All need 64-bit Windows and no administrator rights. The files are unsigned, so Windows may
show a warning. See the [changelog](CHANGELOG.md).

## Known problems

Fixes are planned.

- Not yet tried by hand in Excel or Telegram.
- Programs running as administrator cannot be corrected. Skeyrrel tells you when this happens.
- The Persian interface has not been reviewed by a native speaker.
- After correcting several lines, pressing the shortcut again may not find them. Nothing is
  changed then; use your editor's Undo.
- Input-method editors, such as those for Chinese or Japanese, are not supported.

## Use it

1. Install at least two keyboard layouts in Windows.
2. Start Skeyrrel. Its teal arrows appear in the notification area.
3. Select the wrong text and press **Ctrl+Shift+F11**.
4. Press again within five seconds to try the next layout, then restore the original.

If the text could mean different things, Skeyrrel uses the keyboard layout you are typing
with as a hint. If that does not settle it, a small window asks which result you meant.

With nothing selected, Skeyrrel does nothing. In Settings you can let it correct the line or
word before the caret instead.

### Undo

Press the shortcut again to reach the original text, or set an undo shortcut in Settings. It
works for one minute after a correction. If the corrected text is no longer right before the
caret, Skeyrrel changes nothing and tells you.

### Turn it off in some programs

After using the shortcut in a program, right-click the tray icon and choose **Turn off in**.
Common terminals are already listed under **Programs** in Settings.

### Change the shortcut

Double-click the tray icon, click the shortcut box and press the keys you want. Skeyrrel
refuses shortcuts that would break typing or editing, such as Ctrl+C, and warns about risky
ones. For example, Ctrl+Alt+Q would block `@` on a German keyboard.

### Settings

Double-click the tray icon, or start Skeyrrel again. Changes apply at once. The window
follows your Windows theme, or use light, dark or a Persian interface. Closing it leaves
Skeyrrel in the tray.

### Layouts

Skeyrrel uses the keyboard layouts installed in Windows and notices when you add or remove
one. It converts by physical key, including Shift, AltGr and accent keys. Text in all
capitals is treated as typed with Caps Lock.

Word and similar programs capitalize sentences and curl quotation marks by themselves. For
Persian and Arabic, which have no capitals, Skeyrrel reads `Sghl` as `sghl`. Where Shift would
also make sense, as in `این` and `آین`, it asks in Word, Outlook, PowerPoint, OneNote and
LibreOffice. Elsewhere it trusts Shift, and pressing the shortcut again gives the other one.

## Privacy

- No keyboard hook, telemetry or network requests. Help and update links open your browser.
- Text is processed in memory and never logged or saved. An optional diagnostic log, off by
  default, records only times, event names and error types. The last correction is kept for a
  few seconds, or for one minute if you set an undo shortcut.
- Where possible, Skeyrrel reads the selection through Windows accessibility and types the
  result, without using the clipboard.
- Browsers, VS Code, long text and text with symbols need the clipboard. Skeyrrel puts your
  previous contents back, sometimes about three seconds later; until then Ctrl+V pastes the
  corrected text. It marks its own text to stay out of clipboard history and cloud sync, but
  the copy made by the program itself may still be recorded.

## Build and test

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), then on Windows:

```powershell
dotnet test -c Release
```

```powershell
dotnet run --project src/Skeyrrel.App
```

The core tests also run on Linux and macOS:

```powershell
dotnet test tests/Skeyrrel.Core.Tests
```

Desktop checks briefly use the clipboard and keyboard, so start them yourself:

```powershell
dotnet run --project tools/Skeyrrel.Smoke -- desktop-test-results.json
```

Add `--endurance` to repeat corrections and open Settings hundreds of times, looking for leaks.
Add `--programs` to check Notepad, Chrome, Edge, Firefox and VS Code, where installed. It
starts them with empty profiles and closes them afterwards.

Tests of real layouts are skipped unless English (US), German and Persian are installed.

Build the installer and portable ZIP with [Inno Setup 6](https://jrsoftware.org/isinfo.php):

```powershell
.\packaging\build.ps1
```

See [CONTRIBUTING.md](CONTRIBUTING.md), [SECURITY.md](SECURITY.md) and the
[manual checklist](docs/manual-test-checklist.md).

## Credits and license

[MIT license](LICENSE).
