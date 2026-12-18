# Architecture map

PhoenixA stays a single-process WPF application targeting .NET Framework 4.8. The source is separated by responsibility while keeping the current executable, UI behavior, and on-disk formats.

## Responsibilities

| Area | Files | Owns |
| --- | --- | --- |
| Composition and shell | `App.cs`, `Shell.xaml` | Window creation, page lifecycle, shared shell state, process entry point |
| Notes | `Notes.cs` | Markdown discovery, search, ranking, and note/fragment models |
| Codex adapter | `Cloud.cs`, `Connection.cs` | Codex process invocation and user-triggered connectivity checks |
| Gallery presentation | `Gallery.cs`, `Gallery.*.cs`, `Gallery.xaml` | Gallery state and user interaction, organized by actions, navigation, search, views, and preview |
| Gallery storage | `Library.cs`, `Library.Imaging.cs` | Asset metadata, XML persistence, safe image decoding, import, thumbnails, hashes, and color extraction |
| External integrations | `AiModels.cs`, `EagleMcp.cs`, `IntegrationSettings.cs` | Model profiles and provider calls, Eagle API/MCP protocol/host, and integration settings UI |
| Shared UI infrastructure | `UiTasks.cs` | UI-dispatched background work and fault recording |
| Verification | `Tests.cs`, `Check.cs`, `verify.ps1` | Synthetic gallery regression and release-build smoke checks |

`Shell` remains a partial class because several screens share selection, status, and lifecycle state. New gallery behavior belongs in the module that owns that interaction; new persistent gallery state belongs in the library layer. External services are accessed through their adapter modules rather than directly from XAML or domain models.

## Main flows

```text
WPF shell ──> Notes ──> local Markdown files
     │        └───────> Cloud (only after user action)
     └──────> Gallery UI ──> ArtLibrary ──> local library files and XML indexes
                    ├─────> AiModels (per-call upload confirmation)
                    └─────> Eagle MCP settings
                              └──> MCP protocol ──> fixed loopback Eagle API
```

The notebook answer path stays on the existing Codex adapter. Gallery image calls use the selected model profile and retain per-call consent. Eagle MCP is opt-in, loopback-only, and has no deletion tool. These privacy and lifecycle boundaries are part of the module contracts.

## Persistence and compatibility

- The executable remains a single WPF `.exe`; source modules are compiled together by `build.ps1`, with no runtime package additions.
- Existing library indexes remain XML: `StarNotes.xml`, `SmartFolders.xml`, `Actions.xml`, and `Tags.xml`. Model and MCP settings remain under the current user's local application data and are not part of the library.
- Refactors must not change serialized fields, default locations, import de-duplication, source-image preservation, or recovery behavior unless accompanied by an explicit migration and tests.
- `verify.ps1` copies the complete compile input into a fresh isolated directory. Keep its source list in sync with `build.ps1`.
