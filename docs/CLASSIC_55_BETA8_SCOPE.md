# Beta 8 scope addendum

Added on 17 November 2026 at the user's request. The existing beta1–beta7 plan remains fixed; beta8 is an explicit addition, not a moving target based on later main commits.

- Previous source boundary: `031e57ebc7ed15dd716538ec12e70cc629a15964`.
- Added release: [v5.5.0-beta8](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-beta8), published 17 November 2026, 09:33 UTC.
- Added source boundary: `21becdbcbe401816dd8c4958e01e7444854dbd99`.
- [Source comparison](https://github.com/SubtitleEdit/subtitleedit/compare/031e57ebc7ed15dd716538ec12e70cc629a15964...21becdbcbe401816dd8c4958e01e7444854dbd99): 32 commits including merges, documentation and dependency maintenance. The release has eleven changelog entries; these are not eleven new independent features.

## Release entry disposition

| Upstream change | Classic disposition |
| --- | --- |
| UI wording, focus, filter clearing and delete confirmation | Native TTS focus and preference-aware voice deletion; clear actions in actor/style, bookmark and effect filters; preference-aware bookmark and WebVTT deletion. Clearing all bookmarks still confirms removal of hidden entries; empty lists are a no-op. Classic menus, native double-click navigation and layout remain. |
| Optional credentials for local translation engines | Shared GUI, Batch and CLI settings and request headers; cover regular and advanced engines. Managed llama and an external server remain separate choices. |
| OpenAI-compatible requests without credentials | Existing compatible route retained; regression cases cover requests with and without a key. Other providers keep their own requirements. |
| Shot-change alignment of only the adjusted boundary | The retimer leaves an unselected start/end unchanged, including an isolated gap or overlap. |
| Timing review shortcut hint | The native review hint names Shift+F7 and Shift+F8. |
| Installer shortcut filenames | Existing Classic installer uses a fixed `Help and Support/Changelog` shortcut path; translations are comments, not filenames. The invalid localized filename path is absent. |
| Tesseract for Windows 5.5.4 | Pin the official archive and SHA256; validate before extraction, keep installed traineddata, stamp the runtime version, and offer an update for an older installation. The existing data-directory name is retained. |
| CrispASR 0.8.54 | Pin Windows CPU, Vulkan and CUDA archives with release digests. |
| CrispEmbed 0.17.19 | Update both bitmap and video OCR adapters, including archive digests. |
| German translation | Adapt pinned beta8 labels into the embedded native lookup catalog while retaining Classic XML and user overrides. Avalonia screen-string parity is not claimed; unmatched fork-only text retains its RU/EN fallback. |
| Japanese translation | Same native lookup and Classic XML compatibility boundary as German. |

NuGet changes, Avalonia build warnings and platform-specific installer changes are reviewed for applicability rather than copied mechanically into .NET Framework 4.8. No .NET 10 migration is part of this update.

## Evidence boundary

Native regression cases exercise protocol serialization, optional headers, retiming sides and safe Tesseract extraction using small local fixtures. Download metadata and digests are pinned; catalog registration does not certify model inference. Paid services, new large models and the installed user profile are not used by these checks.

See [overall progress](CLASSIC_55_PROGRESS.md), the [item-by-item audit](UPSTREAM_5_5_AUDIT_ITEMS.json) and [combined manual checks](CLASSIC_55_CHECK.ru.md). Beta8 extends the original fixed groups; it does not replace them or include later main commits.
