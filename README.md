# WindowAnchor

Windows 11 window-position locking utility (experimental).

## Current baseline

Source corresponds to the user-tested **v0.2 Phase 2.4.1** release. It includes a title-bar padlock overlay, lock/unlock controls, saved placements, event-driven correction, and a one-time startup visibility check.

**Limitations:** Not a true hard lock. Application-specific title bars, display scaling, monitor changes, and matching of duplicate windows remain areas for improvement. The program may move windows unexpectedly; test with noncritical applications.

## Build

On Windows 11 with .NET 8 SDK:

```powershell
dotnet publish WindowAnchor/WindowAnchor.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Development

Phase 3.1A introduces read-only monitor identification. Do not modify existing padlock placement or lock enforcement as part of WA-301.

## License

MIT.
