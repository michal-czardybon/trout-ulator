Trout-ulator for macOS (arm64: Apple silicon; x64: Intel)

Install: unpack the archive (double click) and move Trout-ulator.app to Applications.

The program is not signed with an Apple Developer ID, so macOS blocks it the first time. Either open it once, then
allow it in System Settings > Privacy & Security ("Open Anyway"), or run in Terminal:
    xattr -dr com.apple.quarantine /Applications/Trout-ulator.app

The program is self-contained: no .NET runtime is needed. Settings are in ~/Library/Application Support/Trout-ulator.
