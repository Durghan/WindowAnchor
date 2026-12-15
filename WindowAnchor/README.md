# WindowAnchor v0.2 Phase 2.4 - One-time startup check

Changes from Phase 2.3:
- Visibility check runs **once**, 300 ms after WindowAnchor starts, rather than every 150 ms.
- Padlocks moved **15 pixels right**, from `Right - 195` to `Right - 180`.
- Regular 2-second discovery still validates window existence and can show newly exposed padlocks; it does not repeatedly hide visible overlays to hit-test them.
- All existing lock and right-click functions remain.

Build on Windows 11: `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true`
Exit the prior version first. Back up `%LOCALAPPDATA%\WindowAnchor\settings.json`.

This source package was not compiled on Windows in this environment. Test startup, Alt+Tab, overlap, minimize/restore, and title-bar placement. The initial visibility test may still briefly hide an overlay once, and custom-title-bar placement remains approximate.

## Phase 2.4.1 startup crash fix
Initialize `startupVisibilityTimer` before calling `Scan()`. Phase 2.4 dereferenced the uninitialized timer during initial discovery, causing an unhandled `NullReferenceException` and immediate process exit.
