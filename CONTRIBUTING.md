# Contributing

Keep conversion logic in `Skeyrrel.Core` and Windows I/O in `Skeyrrel.App`. Preserve the no-keyboard-hook, no-network-request, no-text-log architecture.

Before a pull request, run `dotnet test -c Release` and `dotnet build -c Release`. Add a regression test that fails on the original bug. Clipboard, focus and input changes additionally need the interactive smoke harness and the relevant rows of the manual checklist. Do not substitute mocked passing tests for actual desktop verification.

For layout reports, include the layout IDs shown in Settings, editor/version, expected and actual results, and a short invented example. Never include private clipboard content. Describe unsupported behavior, such as IMEs, explicitly rather than patching it with guesses about a language.

Every text shown to the user needs English and Persian versions, in `Strings.cs` and `Strings.Persian.cs`.

## Release

1. Work through the [manual checklist](docs/manual-test-checklist.md) on a clean Windows 11 PC.
2. Set the version in `Directory.Build.props` and add its section to `CHANGELOG.md`.
3. Push a tag such as `v0.2.0`. The Release workflow builds and checks it, then prepares a draft.
4. Read the draft, try its files, and publish it.

Use deterministic source assets for icons. New libraries and release steps must have a clear purpose. Release builds are unsigned; do not claim universal app compatibility or independent security verification.
