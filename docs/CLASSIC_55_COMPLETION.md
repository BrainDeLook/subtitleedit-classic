# Classic 4.0.29.4 local completion record

18 November 2026. Local-only update; no GitHub publication or stable-release change.

## Scope and implementation

The fixed source boundary is upstream 5.5.0 beta8, `21becdbcbe401816dd8c4958e01e7444854dbd99`, extending the explicitly agreed beta1–beta7 inventory. Later upstream main is outside this record.

The [audit](UPSTREAM_5_5_AUDIT_ITEMS.json) resolves 148 original changelog records and eleven beta8 entries. For the original records, the dispositions are 101 integrations, 32 native equivalents, nine existing equivalents, three intentional Classic differences and three Windows-inapplicable changes. No implementation/mapping action remains pending within that boundary. These records are not independent feature counts or a claim of identical internal architecture.

Windows Forms, existing Classic commands and grouped menus are retained. See [implemented behavior and explicit differences](CLASSIC_55_PROGRESS.md), the [beta8 addendum](CLASSIC_55_BETA8_SCOPE.md), and the [combined Russian check guide](CLASSIC_55_CHECK.ru.md).

## Final validation

| Check | Final result |
| --- | --- |
| Release/net48 GUI, core and CLI build | 4.0.29.4; zero errors, 300 existing warnings |
| Consolidated 5.5 regression suite | 1,043 passed, zero failed |
| Retained integration baseline on final assemblies | 1,215 passed, zero failed |
| Native 583-cue playback/cursor/drag checks | Eight passed |
| Isolated installer scenarios | Install/backup, rollback and traversal rejection passed |
| Actual ZIP smoke test | 51 file checksums; ten-file update, unchanged fixture settings, CLI help and SRT-to-ASS conversion passed |
| Native layout checks | Twelve layouts through repeated resizing; moved-original pairing, selection repaint, read-only and Undo passed |
| Render inspection | Main workspace body, quality panel and burned-in removal review inspected |

The two regression suites overlap. They are not added together as independent features. Real FFmpeg fixtures exercise non-AI removal, stream preservation, cancellation, image export and PCM mixing; local HTTP/process fixtures exercise translation and AI protocols without paid services or new models.

## Package and installation

Artifact: `work/upstream55-20261116/Classic-4.0.29.4-local.zip` beside the checkout.

- ZIP SHA256: `688F636FE2A2D19B7B8011239F9B611BE82BF1089277D96018282492FB1C3721`.
- GUI SHA256: `705FE7584F4372FF36862817485CCF5E9A37CFDFBC02A8ECD378EA64D5FFF08D`.
- Installed version verified at `%ProgramFiles%/Subtitle Edit Classic`: **4.0.29.4**.
- All ten installed payload hashes match the manifest; installer exit code zero and `settingsUnchanged: true`.
- Previous application files are backed up under the local package's `backup-20261118-023617-246a5b1c630c4a25bac4a9ffcc35bdd0` folder.
- Retained runtime dependencies match the build by hash. Settings, dictionaries, downloaded models and plugin files are retained.

Local logs, manifests, rendered fixtures and `installed-294-verified.json` are under `work/upstream55-20261116`. Build/package evidence and the installation receipt are separate from user acceptance.

## Acceptance boundaries

Paid APIs, newly downloaded model inference, physical DVD hardware and vendor GPU execution were not exercised. Actual media playback smoothness, model output quality and appearance at every DPI/theme still require the relevant user environment. Classic uses native panels and bounded translation requests rather than importing Avalonia layouts or upstream's streaming transport; those differences are documented rather than presented as exact parity.
