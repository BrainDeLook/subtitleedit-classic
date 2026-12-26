# Classic 5.5 beta10 local completion record

19 November 2026. Local version **4.0.29.8**, preserving Windows Forms Classic, existing commands and grouped menus. **Source integration, build, automated verification, native review, packaging and local installation are complete.** This is an unpublished local beta update. No stable tag, GitHub release or update-channel promotion is authorized.

## Fixed scope

The delta starts at beta9 `295bbace0db39af5b2b8ac51541e74422e5a4284`, including local fixes through 4.0.29.7, and targets [v5.5.0-beta10](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-beta10), commit `842f40b999bf359ad6816a12f9a426f0b661eadb`. It accounts for **39 commits, 61 changed paths and all 14 release-note entries**. See [the fixed plan](CLASSIC_55_BETA10_PLAN.md) and [path inventory](UPSTREAM_5_5_BETA10_PLAN.json). Later main commits are outside this update.

## Implemented behavior and evidence

| Block | Classic implementation | Verification sources; execution status |
| --- | --- | --- |
| B10-00 | Pinned beta10 inventory and independent local version metadata. | All 61 paths and 14 release entries mapped; GUI, core and CLI report 4.0.29.8. |
| B10-01 | Optional mpv flip cycle and shortcut across player modes; labeled filter ownership preserves other filters and subtitle rendering. Embedded SMPTE time code fills the offset dialog through a typed metadata result and the relevant video frame rate. | 17 `Classic55Beta10MediaTests` cases: parsing, invalid inputs, generated MOV time code, native shortcut capture, preferences and filter ownership. Native playback review recorded below. |
| B10-02 | Native online-loading window remains until the current stream is playable, supports cancellation and handles replacement/timeout. | Same media suite: delayed readiness, cancellation, stale stream and timeout. Native loading window opens and cancels. |
| B10-03 | YTT names round-trip through header/file output, display in native lists/menus, distinguish named pens, clear on inline-derived looks and receive localized numbered duplicate names. Added the complete missing letterbox Move captions dialog/actions, baseline and relative-position alignment, custom ratio/bar settings, count feedback and remembered alignment. | 22 `Classic55Beta10YttBinaryTests` cases: names, native Duplicate, upstream movement geometry, lazy baseline cache and actual selected BDN action with existing Undo. Native normal/compact dialogs reviewed. |
| B10-04 | Updated factory glyph data and final ł/ogonek/composed-letter recognition. Custom-first loading and personal database bytes are retained. | 24 `Classic55Beta10OcrTests` cases and retained OCR tests pass. Factory database: 2371 records, 24 additions, no removed/modified records; exact pinned SHA256 `ECFD38393C8A08CE85AB148E10607C0FF517D0DB49876EE6DC2F94C43EC666B2`. |
| B10-05 | PLaMo 3 Translate 8B/2B catalog and completion protocol; request-scoped local prompt/sampling; advanced JSON retry temperatures, bounded unique history and rejected-field handling; external-server AI context generation with current draft JSON. GUI, joint selection, Batch and CLI use the same routing boundaries. | 43 `Classic55Beta10TranslationTests` cases and retained translation/CLI checks pass, using controlled HTTP and isolated settings. |
| B10-06 | Pinned Italian/Japanese/Korean updates and new labels through the embedded Classic localization adapter; existing XML/user translations retain precedence. | Regenerated: 36 locales, 1576 call sites, 695 matches. Native Russian labels reviewed. |

YTT menu escaping deliberately follows WinForms: underscores remain literal, while ampersands are doubled for display. Copy naming follows the selected interface language. YouTube ignores the editor-only name and can drop it on upload.

Binary Move captions computes only vertical placement. Upper and lower caption groups move independently; relative mode applies one common offset per edge, while baseline mode compensates each bottom caption's last-line descent. Captions without usable images remain unchanged. The selected-only action uses the existing bitmap document and save/reset path; it does not overwrite the source file immediately.

## Final validation and delivery

| Check | Status |
| --- | --- |
| GUI/core/CLI Release net48 build | **Passed** — 312 warnings, zero errors; `build-beta10-final-accepted.log`. |
| Focused beta10 regressions | **Passed** — 106 beta10 cases within the consolidated run; final media/YTT/binary recheck: **39 passed, zero failed**, `tests-beta10-final-focused.log`. |
| Consolidated retained integration suite | **Passed** — **1331 passed, zero failed**, `tests-beta10-accepted.log`. |
| Native window/player review | **Passed** — offset, preferences, YTT and binary Move captions at normal/compact sizes; loading cancellation; real mpv docked four-state cycle, standalone/fullscreen shortcut, fullscreen button and short playback with upright ASS text. See `native-review.json`. |
| Local archive/payload/hash verification | **Passed** — `Classic-4.0.29.8-local.zip`: 52 archive checksums and 10 payload hashes verified; actual ZIP installer passed in a copied runtime. Settings and OCR/model/plugin sentinels stayed byte-identical; installed CLI help and SRT-to-ASS conversion passed. See `package-smoke-298.log`. |
| Local installation and retained settings | **Passed** — installed into `C:\Program Files\Subtitle Edit Classic`; all 10 installed hashes match the package, GUI/core/CLI report 4.0.29.8, settings are unchanged and the backup exists. See `installed-298-verified.json` and the successful installer result. |
| Stable/GitHub publication | **Not performed; on hold while upstream is beta.** |

Build/test/package/install artifacts belong in the local `work/upstream55-beta10-20261119` directory beside the checkout. Package and installation evidence is added after those actions finish.

Archive SHA256: `7407CF36F2F5CE1D68825FA5334B99C9D7DBD40F9E7B7968A211D59D466F242A`. Documents embedded in that archive describe the preparation stage; this checkout record additionally contains the later archive and installation results.

Native review used an isolated production-window host and a short generated video with burned-in corner time code plus a separate ASS subtitle. The offset metadata action populated `10:00:00,480`; Cancel did not apply it. YTT names and localized duplicates worked at 830×600 and 660×430. Move captions controls remained accessible at 690×490 and 620×460; editor preferences were reviewed at 900×640 and 760×520. Review corrected wrapped offset text, the YTT splitter, an oversized optional player panel and shortcut modifier/dispatch conflicts. The host's version 0.0.0 is test-host metadata; all shipped executable/library versions are 4.0.29.8.

## Explicit verification limits

No paid API, newly downloaded large-model inference, physical DVD, public-site/cookie workflow or universal GPU/high-DPI certification is part of this update. PLaMo catalog/protocol coverage does not certify model quality or download its weights. Controlled HTTP responses verify request behavior without spending API credits. Actual local installation is separate from building or packaging.

The short [Russian combined check guide](CLASSIC_55_BETA10_CHECK.ru.md) covers the changed user-facing workflows without requiring paid services or new models.
