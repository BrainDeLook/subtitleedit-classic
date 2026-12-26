# Classic 5.5 beta9 local completion record

18 November 2026. Local version **4.0.29.5**, retaining the Windows Forms Classic interface, existing commands and grouped menus. This is an unpublished local update; no stable tag, GitHub release or update-channel promotion is authorized.

## Fixed scope and implementation

This delta is pinned to upstream [v5.5.0-beta9](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-beta9), commit `295bbace0db39af5b2b8ac51541e74422e5a4284`, starting from beta8 `21becdbcbe401816dd8c4958e01e7444854dbd99`. The seven blocks account for all **18 release entries, 11 related source topics and 116 changed paths**. Intermediate commits and reverted experiments are not counted as separate features. The previous 159 beta1–beta8 records remain in their historical audit; this delta does not silently add later main commits.

| Block | Completed Classic behavior | Executable evidence |
| --- | --- | --- |
| B9-01 | Cached typed media origin/end; elapsed versus player time across both players, waveform/spectrum caches, ASR/alignment, clips/references, shots, screenshots, cutting, OCR and removal. Preserve selected-clip origins and independent track delay. | `Classic55Beta9MediaTests`, `Classic55Beta9OcrTimelineTests`, retained ASR/timing tests. Real positive-start MPEG-PS, MKV/MP4/TS, frame seeking/stepping, waveform padding, shot detection, cut and reference audio. |
| B9-02 | Copy audio resolves selected sources against the output container; controls and size estimates use the actual encoder. Copy-on-write temporary ASS preserves tiny positive cues and converts cut/SMPTE times once. TTML color, ASS/SSA Effect and short Arabic-script encoding fixes. Standalone SUP restores its first-packet timestamp before full/cut overlay. | `Classic55Beta9BurnInTests`, `Classic55Beta9CoreTests`. Actual selected Opus to stereo AAC export; full/cut SUP frames before, during and after the cue. |
| B9-03 | OpenAI-compatible advanced engine in ordinary/joint/Batch/CLI translation; optional model/key, plain protocol, bounded reasoning-aware retries, current form values in generation/discovery, intentional model/key clearing. | `Classic55Beta9TranslationTests`, `Classic55TranslationTests`: strict local HTTP requests, response validation, settings, cancellation and CLI. |
| B9-04 | Final steep-italic, composed-mark, touching-pair and punctuation changes; ï/œ training, numeric Ø repair and native-accent preservation. | `Classic55Beta9OcrTests`, `Classic55Beta9CoreTests`, `OcrDelivery54Tests`: generated glyphs and real factory recognition, personal glyph order and unchanged database bytes. |
| B9-05 | Ultra q4_k is the initial Parakeet model and speech-check fallback; saved selections remain effective. | `Classic55Beta9UiTests`, catalog and persistence fixtures. |
| B9-06 | Native stream/download choice, configured FFmpeg merging, subtitle sidecars/selection, cancellation and transactional rollback. | `Classic55Beta9UiTests`: process fixtures, subtitle-only mode, output conflicts and failed replacement rollback. |
| B9-07 | Native filtered-empty messages, list focus/Enter/Delete/drop guards and searchable font buttons; updated DE/JA embedded fallbacks respecting user translations. | `Classic55Beta9UiTests`, retained native form/layout tests and regenerated localization coverage. |

The factory database is embedded and combined through the existing custom-first overlay in `NOcrDb.LoadOcrCharacters`. Updating the factory does not rewrite a personal database. The original plan's proposed database migration was unnecessary; tests verify the actual installed loading boundary. Latin factory size is now 2,347 glyphs, and the retained delivery fixture was updated from its older exact count.

## Validation and local package

- GUI/core/CLI Release net48 build: zero errors, 312 compiler warnings (existing duplicate imported/local types and other warnings remain).
- Consolidated 5.5 suite: **1,209 passed, zero failed**.
- Retained integration baseline on final assemblies: **1,215 passed, zero failed**.
- Actual ZIP hashes, isolated upgrade/backup/rollback/path rejection and retained settings/OCR/model/plugin sentinels: **Three installer scenarios passed**: upgrade/backup, forced rollback and path-traversal rejection. The actual ZIP checksum/upgrade and user-data sentinel results are recorded separately in `zip-check-295.log` beside the package.
- Local installation: Machine-specific installation status, ten payload hashes and the settings-preservation result are recorded outside the archive in `installed-295-verified.json` beside the package, after applying the local update.

Evidence is saved beside the checkout in `work/upstream55-beta9-20261118`: `build-beta9-accepted.log`, `tests-beta9-complete.log`, `tests-baseline-accepted.log`, `package-295.log`, `package-check-295.log`, `zip-check-295.log` and `installed-295-verified.json`. The machine-readable mapping is [UPSTREAM_5_5_BETA9_PLAN.json](UPSTREAM_5_5_BETA9_PLAN.json).

Early test attempts found missing baseline media/plugin fixtures, an outdated factory count, absent native handles in a hidden list fixture and sandbox restrictions on localhost/clipboard. Final runs use the complete fixtures and the actual Windows event path. They also exposed the SUP timestamp defect, which was fixed and checked against rendered frames.

## Explicit verification boundaries

Generated media and local HTTP/process fixtures verify implementation behavior, not every external dependency. Interactive mpv/driver playback and all high-DPI layouts, real ASR/TTS inference, paid APIs, public-site downloads/browser cookies, and physical DVD hardware have not been certified here. No paid calls or large-model downloads were made. FFmpeg software decoding and generated OCR/removal/export frames were exercised; existing user projects were not altered.

Use the [single combined Russian guide](CLASSIC_55_BETA9_CHECK.ru.md) for manual acceptance. When upstream becomes stable, compare this exact beta9 boundary against the final stable commit, integrate its remaining delta, repeat the necessary checks and obtain renewed publication authorization.

## Machine-specific installation outcome

The first elevated launch was cancelled at the Windows UAC boundary. At the user's request, installation was repeated successfully: installed version **4.0.29.5**, all ten payload hashes verified against the tested package, settings unchanged and a backup retained. `installed-295-verified.json` records the final outcome and installed hashes. No stable publication was performed.

## Local usability follow-up: 4.0.29.6

The earlier integration record does not imply identical usability in every window. The burned-in removal workflow and related timing/music corrections were subsequently reviewed and completed. See [the follow-up validation and check guide](CLASSIC_55_REMOVAL_REVIEW.ru.md). The pinned upstream scope remains beta9; no stable release was published.

