# Subtitle Edit Classic changelog

[English README](README.md) · [Русский README](README.ru.md) · [Release downloads](https://github.com/BrainDeLook/subtitleedit-classic/releases)

This file records changes made by the Classic fork. Version numbers refer to this fork, independently of upstream Subtitle Edit 5.x. The upstream historical log remains in [Changelog.txt](Changelog.txt).

Local development entries below are historical snapshots: the 4.0.25.x increments are included in stable 4.0.27. Their original validation notes describe what was tested at that stage, rather than the current feature inventory. For current coverage, see the README and [5.3 integration report](LOCAL_53_INTEGRATION.md).

## 4.0.30 — Subtitle Edit Classic

### Русский
- В классический интерфейс перенесены возможности Subtitle Edit 5.5.0. Обновлены редактор, синхронизация, обработка видео и пакетное преобразование.
- Улучшены навигация по предложенным таймингам и отмена ручных правок. В OCR добавлены фильтр словарных правил и управление видимыми правилами.
- В отчётах о качестве распознавания и списке ошибок доступны Excel, HTML, TXT и копирование таблицы. В установщик включён консольный конвертер 5.5.0.

### English
- Adapted features from Subtitle Edit 5.5.0 to the Classic Windows interface, including editor, synchronization, video processing and batch conversion updates.
- Improved timing review and undo for manual adjustments. Added dictionary rule filtering and bulk actions for visible OCR rules.
- Export speech quality reports and error lists to Excel, HTML or text, or copy tables. The installer includes the 5.5.0 command-line converter.

Windows x64 · [Changelog](https://github.com/BrainDeLook/subtitleedit-classic/blob/4.0.30/CLASSIC_CHANGELOG.md)

## Local 4.0.29.29 — Subtitle Edit 5.5 RC5 follow-up

- Preserve subtitle labels after the language tag and keep collision counters before the target language in seconv.
- Support additional MP4-family container names in batch conversion and read text tracks in seconv.
- Configure the Vision OCR prompt and timeout from Classic and localize OCR and image export controls.
- Use Skia in all waveform styles and cache the rendered waveform when the playback cursor moves.
- Highlight ASS/SSA, JSON, MicroDVD and SCC sources in the Classic source editor.

## Local 4.0.29.27 — Subtitle Edit 5.5 RC5

- Default to Skia for the classic waveform style and preserve narrow peaks with min/max envelopes. Update the playhead more frequently during playback.
- Protect batch translation inputs and output names, preserve title and language suffixes, accept mixed-case MP4 extensions, and stabilize the format list width.
- Add optional merging for WebVTT cues with identical times, CSV import for Multiple Replace and cache cleanup for waves and spectrograms.
- Add compatible Vision to burned-in OCR, carry PaddleOCR-VL 1.8 in the local llama.cpp model catalogue, and improve Tesseract preparation for DVD subtitles.
- Update the Windows audio.cpp packages and embedded localization; fix RTL caret refresh and use read-ahead for Matroska cluster scans on network shares.

## Local 4.0.29.26 — Subtitle Edit 5.5 RC4

- Search backup snapshots and preview the subtitles before restoring.
- Add typed two-point sync and restore the waveform actions for setting the end time and selecting multiple cues.
- Protect existing files when a save fails, preserve edits made while saving, and report errors when splitting files into parts.
- Keep overlapping cue ends when joining, apply Bridge Gaps immediately on OK, and remove redundant dialogue dashes at a blank-line split.
- Keep filename language suffixes and separate VobSub tracks, including their OCR languages. Read verified Matroska indexes, with a buffered scan for network files when the index cannot be used. The command-line converter reads the requested tracks together.
- Add Japanese Haas-ja Dialogue models, retain the input language across speech engines, and open Multiple Replace rules from speech post-processing.
- Preserve spelling highlights when toggling OCR formatting. Refresh nine OCR word lists and the Simplified Chinese, German, Japanese and Korean interface translations.

## Local 4.0.29.22 — Subtitle Edit 5.5 RC3

- Add optional Multiple Replace to speech post-processing and update the Windows CrispASR packages to 0.8.59.
- Strengthen forced-alignment checks and add `seconv improve-time-codes` for SRT, ASS and SSA.
- Retry busy responses for compatible AI translation and OCR. Keep the primary AWS Transcribe words when alternative segments are present.
- Save rule profile gaps in both milliseconds and frames. Add an independent horizontal margin for mpv subtitle preview.
- Improve caption contrast, confirmation keyboard access, OCR editor font selection, and dialog placement on scaled desktops.
- Fix punctuation-aware interjections and doubled dialogue dashes. Speed up Portuguese region detection and refresh the translated controls.
- See the [RC3 check guide in Russian](docs/CLASSIC_55_RC3_CHECK.ru.md).

## Local 4.0.29.21 — Subtitle Edit 5.5 RC2 follow-up

- Use the exact subtitle-start seek in mpv from the editor's shortcuts, bookmarks and other cue navigation commands.
- Delete selected takes or copy the actor-labelled script from the dubbing workspace.
- Save, select and remove named sets of Classic common-error rules for speech recognition post-processing.
- Show per-plugin download progress and require HTTPS for package URLs.
- Remember the choice to suppress encoding-loss warnings. Restore the warning from Classic editing and appearance settings.

## Local 4.0.29.20 — Subtitle Edit 5.5 RC2

- Preview burned-in subtitles with the FFmpeg player. Improve sync-point scrolling, exact subtitle-start seeking in mpv and waveform loading when restoring an undocked player.
- Warn about unsupported characters when saving in a legacy encoding and offer UTF-8. Preserve the caret and selection when toggling dialogue dashes. Improve arrow-key movement, word selection and Ctrl+Backspace in subtitle text.
- Declare the IMSC 1.1 text and image profiles in exported TTML. Improve whole-word matching, culture-sensitive search and replacement, and category management in Multiple Replace.
- Add optional common-error post-processing, Crisp ASR single-word subtitles, and Azure phrase hints, logging and CJK spacing. Update Crisp ASR to 0.8.58 and audio.cpp to 0.9.8.
- Add an optional Brown Forest palette and animated empty-player backgrounds. Improve dark themes, italic right-to-left text and ASS color tags. Show plugin update progress and constrain plugin files to their own folders.
- See the [upstream RC2](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-rc2) and [manual checks in Russian](docs/CLASSIC_55_RC2_CHECK.ru.md).

### Changes from beta21 and RC1

- Add a dubbing workspace for actor voices, cue progress, playback, approval and re-voicing using the Classic audio review and export workflow.
- Add Azure Speech (MAI Transcribe), default new Crisp ASR profiles to Cohere Transcribe 2, and update Crisp ASR and yt-dlp for Windows.
- Add Pens and Ribbon waveform styles, Harmonic Traces and Mel Bands spectrograms, more bookmark colors and an errors and bookmarks panel toggle.
- Align original subtitles in order while accounting for timing offsets. Include the original in automatic backups and reuse waveform data in timing tools.
- Expand the context options for advanced translation, preserve speaker breaks, reject stale pasted translations and improve batch naming for regional language targets.
- Add optional toolbar icons and empty-document support for plugins, plus localized catalog descriptions. Improve ASS width checks, report common typos, and recognize the degree and masculine ordinal signs in nOCR.
- See the [upstream RC1](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-rc1) and the [beta21 and RC1 check guide in Russian](docs/CLASSIC_55_RC1_CHECK.ru.md).

## Local 4.0.29.19 — Subtitle Edit 5.5 beta20

- Add Jais for Arabic and GigaAM Multi v2 and v4 in Crisp ASR. Update the Windows Crisp ASR packages to 0.8.56. Offer MiniCPM5 as a local AI review model and update llama.cpp to b12977.
- Refresh the common-error rules and review when switching languages. Save manually edited cue timings even when no automatic rule changed the document. Show active text warnings on the inline editor and refresh the waveform when copying a reference-only cue into the working subtitle.
- Accept typographic apostrophes in spell checking. Preserve accents in image OCR and improve automatic detection of Thai and Greek ANSI subtitles.
- Edit the DVD Studio Pro STL header from file properties or Batch Convert. Reflow lines after removing line breaks when batch common-error rules are enabled.
- Keep secondary dialog actions to the left of the main buttons. Clean up in-flight text, SUP and VobSub staging files when `seconv` shuts down through .NET.
- Refresh German, Italian and Japanese UI strings. See the [upstream beta](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-beta20) and [manual checks in Russian](docs/CLASSIC_55_BETA20_CHECK.ru.md).

## Local 4.0.29.18 — Subtitle Edit 5.5 beta19

- Set the position of the selected grid row and keep both panes scrolled to the edited cue in subtitle comparison.
- Improve timing when speech matches clearly before or after a cue. Batch Convert normalizes line breaks and runs common-error rules up to three times. English idioms are expanded before machine translation.
- Add OpenAI Realtime speech synthesis and update the official OpenAI transcription model choices. Compatible server models remain configurable.
- Update Tesseract for Windows to 5.5.5, refresh Croatian OCR and Macedonian spelling support, and refresh Japanese and Korean localization.
- Preview a video offset with Apply and retry an FFmpeg download from its dialog. See the [upstream beta](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-beta19) and [manual checks in Russian](docs/CLASSIC_55_BETA19_CHECK.ru.md).

## Local 4.0.29.17 — Subtitle Edit 5.5 beta18

- Rename actors across ASS, SSA and WebVTT with a video preview. Edit the original text directly in the grid, follow the grid's column order in the editor, and undock the video and waveform independently.
- Append imported plain text to the open subtitle. Remember the last settings section and open subtitle comparison and joining file pickers in the relevant folder. Keep Find matches selected and keep the original column through grid updates. Confirm before discarding an original whose text was removed.
- Use Parakeet Ultra F16 with Crisp ASR for new settings. Manage the supported local ASR engine settings and cached models, update audio.cpp to 0.9.7, and use optional speech isolation for more precise timing.
- Fix language-specific common-error rules in Batch Convert, handle unavailable OCR fonts, preserve ñ in nOCR and use the NLLB GET endpoint. Improve long-line replacement and keep the precise waveform playhead position when opening its menu.
- Refresh the embedded translations, including German, Japanese and Korean. See the [upstream beta](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-beta18) and [manual checks in Russian](docs/CLASSIC_55_BETA18_CHECK.ru.md).

## Local 4.0.29.16 — Subtitle Edit 5.5 beta17

- Preserve embedded forced flags in image OCR. Batch Convert and `seconv` can save all cues, only forced cues, or both files from one recognition pass. The OCR window displays the forced cue count. nOCR keeps accents and dots attached to large letters.
- Add OpenCode Go. Import and export glossaries in TSV, CSV, text and TBX, and translation dictionaries in JSON, TSV and CSV. OpenAI-compatible translation asks supported servers for the final answer without thinking text.
- Default new TTS configurations to FireRedTTS3, reorder cloning engines, and update Piper to 1.8.0 with 189 voices including Urdu. Add optional Higgs reference cleanup and trim the hiss at the end of synthesis.
- Improve Netflix two-frame gap fixes, distinguish warnings from suggestions, and validate frame rates in TTML. Allow combining compatible fixes for one cue.
- Add Classic and Pastel empty-panel backgrounds, update yt-dlp to 2026.11.23, and refresh German and Japanese localization. See the [upstream beta](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-beta17) and [manual checks in Russian](docs/CLASSIC_55_BETA17_CHECK.ru.md).

## Local 4.0.29.15 — Subtitle Edit 5.5 beta16

- Place the subtitle editor above, below or inside the grid. Add optional single-click focus without seeking and honor the configured split behavior at the playhead. Keep video docked when undocking the waveform. Improve keyboard navigation and accessible control names in the native dialogs.
- Add local Japanese Irodori TTS and a session-level spoken-text override per cue. Improve timing suggestions using energy, voicing and speech evidence. Keep the selected audio stream for Purfview XXL and support center-channel-only playback in mpv. Update the Whisper Vulkan package with CPU dispatch.
- Preserve diarization labels and Unicode line separators, use natural translation batch boundaries, and reject duplicate speaker labels in right-to-left dictionary rules. Bundle 55 translation dictionaries, break dialogue at the second speaker name and preserve selection and cancellation in Fix names.
- Improve settings and command searches, carry bookmark colors in plugin requests and results, and update German, Italian, Japanese and Portuguese labels from the upstream catalog.
- Add `--remove-unicode-control-chars` and cancelable, staged Blu-ray SUP and VobSub exports in `seconv`. See the [upstream beta](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-beta16) and [manual checks in Russian](docs/CLASSIC_55_BETA16_CHECK.ru.md).

## Local 4.0.29.13 — Subtitle Edit 5.5 beta15

- Undock video or waveform independently. Keep manually resized subtitle columns across layout changes and show specific warnings when hovering tinted cells. Add timeline cue colors and font size, and preserve point-sync markers while excluding display-only reference cues.
- Keep word boundaries when joining CJK and Thai lines. Render supplementary Han characters with per-run font fallback when a matching font is installed. Improve checked toolbar icon contrast in the Classic dark theme.
- Recognize more subtitle reports, RTF, CSV, JSON and XML layouts. Preserve PAC code-page choices and recognize Spanish uppercase cues. Correct the line count in Adobe Encore export.
- Update the local Hy-MT3 catalog, Piper downloads and whisper.cpp 1.9.6. Retry audio track selection while a file opens. Probe FFmpeg Rubber Band support in the background and reuse the result. Refresh bundled translations from beta15.
- See the [upstream beta](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-beta15) and [manual checks in Russian](docs/CLASSIC_55_BETA15_CHECK.ru.md).

## Local 4.0.29.12 — Subtitle Edit 5.5 beta14

- Add 39 editable translation dictionaries and a review dialog for engine drafts, automatic replacements and suggested alternatives. Repair recoverable line-count changes in advanced translation using the target language's line-breaking rules.
- Reflow hard-wrapped clipboard text. Open the no-break-after editor from Word Lists, select waveform cues with Ctrl+click, customize original subtitle text color and copy reference-only cues from the Tracks panel. Import Classic panel geometry from Settings XML in the Layout Picker.
- Pass the original subtitle in external editor plugin requests. Detect a failed native mpv library load and use the existing player recovery dialog.
- Read text files with fewer copies and retain valid SRT, CSV, Nuendo CSV, TTML and YouTube Timed Text cues when surrounding rows contain bad timings or malformed text.
- Pin llama.cpp b12675 and CrispEmbed 0.17.21 for Windows. Refresh the Japanese labels used by the Classic controls.
- See the [upstream beta](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-beta14) and the [manual checks in Russian](docs/CLASSIC_55_BETA14_CHECK.ru.md).


## Local 4.0.29.11 — Subtitle Edit 5.5 beta13

- Apply text color to the selection, add custom canvas dimensions to image subtitle export and keep unmodified Delete and Backspace in the subtitle text editor. Show gap warnings on the time cells when the gap column is hidden and show the zero-offset button only with a loaded video.
- Align video frame grids to the first video frame. Correct end-time preservation during merges, shortening from overlaps, split output counts and overwrite confirmation, and replacement of sync points at the same time.
- Reduce repeated parsing when opening common text formats, prioritize TTML-family files and speed up Final Cut Pro XML Name import. Preserve the editor's viewport during inverse selection and undo/redo.
- Ask where to save the MKV when starting burned-in subtitle removal. Isolate temporary PaddleOCR downloads, update the Windows FFmpeg download to 9.1 and update the shared CrispEmbed runtime to 0.17.20.
- Preserve Unicode and cue IDs in ChatGPT batch requests and accept fenced JSON replies. Refresh the bundled German, Italian, Japanese, Korean and Turkish translations for ported controls.
- Local Windows build for [upstream beta13](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-beta13). See the [verification guide in Russian](docs/CLASSIC_55_BETA13_CHECK.ru.md).

## Local 4.0.29.10 — Subtitle Edit 5.5 beta11 and beta12

- Add ProPainter for supported Windows x64 systems, keep the existing removal timeline, and make dark-edge expansion optional in the inpainting mask. Share an optional output suffix across hard-sub export, embedded-subtitle editing, and video cutting.
- Add a configurable subtitle-end playback shortcut, an optional Adjust all times toolbar button, a persistent video offset control, and persistent point-sync markers. Reload the waveform when the front center channel toggle changes and clear stale text selections after replacing editor text.
- Improve timing import from embedded and binary subtitle tracks. Add Unknown 108 and Word import, improve plain-text and structured-text detection, and preserve left/right D-Cinema positioning.
- Add Batch Convert style deletion, actor/style casing filters, and faster subtitle loading. Keep cue identifiers during ChatGPT batch translation, improve merged-cue recovery, and refresh the supported translation model list.
- Show bitmap OCR source images alongside recognized subtitles. Improve Dutch OCR and PaddleOCR download cleanup. Update Crisp ASR and audio.cpp, add Rumble-2-Flash and ZONOS3-Mini, and refresh model ordering and translations.
- Local Windows build for the pinned upstream `v5.5.0-beta12`. See the [combined verification guide in Russian](docs/CLASSIC_55_BETA11_12_CHECK.ru.md).

## Local 4.0.29.9 — burned-in removal timeline navigation

- Added a visible horizontal scrollbar below the removal waveform, with a proportional thumb and synchronized zoom, resize and cue navigation. Scrolling changes the viewport without changing removal intervals or the preview frame.
- Kept navigation available for silent videos and while waveform extraction is pending. Seeking outside the visible interval now reveals the requested frame.
- The detection workflow remains Video OCR first, then removal using the detected cue intervals; existing editor subtitles are an optional manual timing source, not automatic hardcoded-text detection.

## Local 4.0.29.8 — unpublished 5.5 beta10 integration

- Integrated the pinned beta10 delta (`842f40b999bf359ad6816a12f9a426f0b661eadb`) while retaining Classic Windows Forms, existing commands and grouped menus. Source scope covers all 14 release entries and 61 changed paths.
- Added optional mpv video-flip controls and a configurable shortcut, embedded video start-time-code access in the offset dialog, and a cancellable online-loading window that waits for the current player to become ready.
- Added editor-only YTT pen names, localized numbered copies and named pen menus. Completed the missing bitmap Move captions workflow with all/selected-cue actions, letterbox ratios, baseline alignment by default and relative-position preservation.
- Updated nOCR factory glyphs and heavy/thin ł, detached ogonek and composed-letter handling while retaining personal training.
- Added PLaMo 3 Translate 8B/2B completion support, isolated managed-model prompt/sampling, advanced retry temperatures and unique bounded history, and external-server AI context generation with current Extra request JSON. Updated Italian, Japanese and Korean localization fallbacks.
- Validated the Release build with zero errors and 1331 passing integration checks, plus 39 final media/YTT/binary rechecks. Reviewed changed native dialogs, compact layouts and real mpv reflection; corrected shortcut dispatch and layout issues found there. Package and installation evidence is recorded separately in the [beta10 completion record](docs/CLASSIC_55_BETA10_COMPLETION.md). This is a local beta update; no stable publication, paid API testing or new large-model inference is claimed. See the [combined check guide](docs/CLASSIC_55_BETA10_CHECK.ru.md).

## Local 4.0.29.7 — unpublished native interface review

- Reviewed 25 production windows in an isolated native Windows session, including compact layouts, scrolling and selected nested settings. Retained Classic menus and commands.
- Keep background-music progress, status and result actions visible while settings scroll. Show the complete OCR keep-existing-cues option and translated local TTS download buttons and cast headers.
- Keep Batch format/encoding controls accessible at minimum size; prevent bitmap-export controls from clipping and video-tool actions from being pushed offscreen by long paths or toolbars.
- Stop the spelling group overlapping additional Classic settings. Localize advanced translation settings and explain unavailable ASS preview dependencies instead of leaving an unexplained black preview.
- Validated the build with 1,225 passing checks, native video playback in ASS effects and manual rechecks of corrected layouts. This does not constitute inference testing for every AI engine or paid API validation. See the [interface review record](docs/CLASSIC_55_INTERFACE_REVIEW.md).

## Local 4.0.29.6 — unpublished usability corrections

- Completed the native burned-in removal review workflow: editable waveform intervals, frame/cue navigation, automatic preview, inclusion checkboxes, editable rectangles, method-specific settings and remembered parameters. Added a visible output path and separate open-video/show-folder actions.
- Report an empty detected mask instead of producing an unchanged video. Preserve cancellation, destination rollback and silent-video editing.
- Corrected positive media-origin padding in both timing review waveforms. Closing audio synchronization during analysis now cancels and closes the window.
- Added progress, an explicit result path and result-opening actions to background music processing.
- Validated with 1,215 current integration checks and 1,215 retained compatibility checks, plus an interactive removal export and resized native windows. No paid services or new large-model inference were exercised. See the [local review record and check guide](docs/CLASSIC_55_REMOVAL_REVIEW.ru.md).

## Local 4.0.29.5 — unpublished 5.5 beta9 integration

- Integrated the pinned beta9 delta (`295bbace0db39af5b2b8ac51541e74422e5a4284`) in the existing WinForms interface, retaining Classic commands and grouped menus.
- Unified positive file-start timestamps across FFmpeg/mpv playback, frame stepping, waveform/spectrum caches, selected and whole-file speech workflows, OCR ranges/refinement, references, cutting and removal masks. Distinguish an absolute Matroska end from elapsed media duration.
- Preserve positive short cues in temporary ASS on copies, apply cut/SMPTE offsets once, and resolve Copy audio against the selected streams and output container. Reflect fallback encoding in controls and target-size estimates. Retain TTML paragraph colors and safe ASS/SSA Effect fields; improve short Arabic-script ANSI detection.
- Added a distinct OpenAI-compatible advanced translator across ordinary/joint/Batch/CLI workflows, optional model/key fields, bounded reasoning-aware retries, current-value model browsing and intentional credential/model clearing.
- Updated final beta9 nOCR recognition, composed/touching glyph handling and embedded Latin factory data while preserving personal training. Ultra q4_k is the initial Parakeet choice without replacing saved selections.
- Added native URL download-and-open with configured FFmpeg merging, subtitle selection, cancellation and rollback. Improved filtered-empty pickers, dialog keyboard/drop behavior, searchable font access and German/Japanese localization fallbacks.
- This is a local update, not a stable release. See the [validation record](docs/CLASSIC_55_BETA9_COMPLETION.md) and [combined check guide](docs/CLASSIC_55_BETA9_CHECK.ru.md). Paid API calls, new large-model inference, real public URL downloads and interactive playback acceptance are separate verification boundaries.

## Local 4.0.29.4 — unpublished 5.5 beta1–beta8 integration

- Completed the fixed integration inventory through upstream beta8 (`21becdbcbe401816dd8c4958e01e7444854dbd99`) while retaining the native Windows Forms editor, existing Classic commands and grouped menus. Platform differences and verification boundaries are recorded separately from implementation coverage.
- Added optional subtitle tracks, bounded video thumbnails, remembered real/empty waveform selection, independent original-subtitle timing with Undo and a read-only choice for mismatched files. Track layout remains stable during playback and repeated resizing.
- Added an optional quality-control panel with issue navigation, safe fixes, bookmarks and editing of individual ASS override blocks. Added multiline three-color bookmarks, searchable settings, an optional editable Actor field, theme-colored toolbar icons, formatting-preserving comparison and native offline help.
- Completed burned-in subtitle removal with editable regions and intervals, original/mask/result preview, blur, black boxes, delogo, optional MI-GAN streaming and transactional export retaining other streams. AI downloads remain explicit actions.
- Completed marked-word ASS effects, shared overlapping SUP composition, image text-layout profiles, SD pixel-aspect presets and independent ASS layout resolution in the CLI. Added Teletext row/alignment editing and baseline alignment for bitmap subtitles.
- Updated track metadata selection, dictionary handling, window placement, column captions, spelling interaction and embedded localization adapted from beta8. File-saving, translation, TTS, ASR and OCR changes from the earlier local previews are included.
- This is a local update, not a GitHub release. Paid APIs, newly downloaded large-model inference, physical DVD hardware and vendor GPU execution are outside automated acceptance. See the [coverage and validation record](docs/CLASSIC_55_PROGRESS.md) and [combined check guide](docs/CLASSIC_55_CHECK.ru.md).

## Local 4.0.29.3 — unpublished 5.5 beta8 integration preview

- Added the explicitly requested beta8 scope: CrispASR 0.8.54, CrispEmbed 0.17.19, a checksum-verified Tesseract 5.5.4 updater retaining traineddata, optional local translation keys, keyless compatible requests and start/end-specific shot retiming.
- Completed the main file-saving block: actual format retention, consistent favorite-first picker/writer ordering, extension routing and long time-code handling up to 9999 hours in supported formats. Source subtitles retain their own save format.
- Updated audio.cpp to 0.9.5 and enabled KugelAudio reference voices, preserving the chosen cloning engine and refreshed voice selections. Tightened loaded-clip playback completion and native TTS dialog focus/delete behavior.
- Updated llama.cpp/models, advanced response validation and custom request JSON. Shared translation settings and CLI aliases preserve explicit options, formatting and optional local-server credentials.
- Added bilingual Batch export with configurable original/translation ASS styles, including multiple target languages and transport-stream routes.
- Added managed WhisperX cache handling, GPU/build hints, CJK active-word handling, SMPTE-aware selected ASR cuts and a resizable completed-files report. Quick toolbar actions respect multi-row ASR/translation selections.
- Added ASS LayoutRes/YCbCr Matrix properties and resampling support without replacing unrelated headers/styles.
- Classic Windows Forms is retained. This revision does not claim complete 5.5 parity; see [progress and verification limits](docs/CLASSIC_55_PROGRESS.md), the [beta8 scope](docs/CLASSIC_55_BETA8_SCOPE.md) and [combined checks](docs/CLASSIC_55_CHECK.ru.md). No paid API or new large-model inference is part of validation.

## Local 4.0.29.2 — unpublished 5.5 integration preview

- Updated language/encoding detection, SMPTE header detection, integral-millisecond timing changes and safe shot-change proposals.
- Ported EBU STL symbol, long-caption, alignment and header fixes; corrected teletext packet bandwidth calculation, WebVTT italic copying and D-Cinema rational EditRate handling.
- Replaced repeated whole-track TTS merges with PCM region mixing, preserving overlaps and late clip tails. Improved early-paused speech playback and mpv initialization handling.
- Updated CrispASR to 0.8.53 with verified Windows runtime hashes; added Haas-ja, Granite Speech 5.0 and Qwen3 ForcedAligner Ultra catalog entries, backend-aware Auto VAD and unresolved-timing navigation.
- Added conditional OCR user-rule persistence, dictionary-aware preview/editing and legacy ANSI rule-file handling.
- Preserved Classic Windows Forms. This batch implements part of the fixed 5.5 beta1–beta7 plan; it does not claim complete parity. See [progress and verification limits](docs/CLASSIC_55_PROGRESS.md) and [manual checks](docs/CLASSIC_55_CHECK.ru.md).

## Local 4.0.29.1 — unpublished follow-up

- Fixed accessibility of the custom Classic combo box: expose its MSAA combo role and current value, notify assistive technology when the value changes, and label the Word lists language selector. Native checks include an actual Windows accessibility event.
- Replaced generic audit references for 150 v5.4.0 changelog records with owning source files, relevant test sources and explicit verification limits. Corrected the mistaken exclusion of the screen-reader language-selection fix.
- Updated integration/build/check documents to distinguish published stable 4.0.29 from historical local revisions and this unpublished follow-up. No paid service, model download or hardware certification is claimed.

## 4.0.29 — Stable

- Local 4.0.28.61: combined toolbar controls in one settings group and removed the duplicate hard-sub shortcut, preserving its previous effective visibility.

- Local 4.0.28.60: fixed the quick auto-translate button so it opens the translation dialog instead of invoking the menu heading.

- Local 4.0.28.59: restyled the quick function icons to match the classic toolbar and added individual visibility controls to the Toolbar settings page. Choices remain synchronized with the toolbar context menu and persist across sessions.

- Local 4.0.28.58: added optional main-toolbar shortcuts for burned-in OCR, speech recognition, TTS, translation, speech-based timing, ASS Draw, hard-subtitle video and batch conversion. Buttons invoke the original menu commands, follow document/format availability, use localized tooltips and native overflow, and can be hidden individually through the toolbar right-click menu. Visibility is remembered; all original toolbar controls remain. An already visible Classic hard-subtitle button suppresses its duplicate shortcut.

- Local 4.0.28.57: implemented the 33 concrete findings from the pinned v5.4.0 audit while retaining Classic Windows Forms. Updated and embedded nOCR glyph data; connected VobSub isolation and ordinary ASS image exports; completed the shared OCR viewer/zoom, 24 background styles, 18 progress bars, Draw interaction, attachment drops and paused-frame positioning.
- Added second-subtitle offset/font handling, offset-aware paste, complete frame-move scopes, text-column-only spelling, remembered spell-check placement, error selection, image colour picking, dictionary uninstall and favourite-first Save as. Corrected Unicode word-list navigation and right-click removal.
- Added music-line preservation across translation routes, exact language-variant retention, bounded reasoning-only retries, remote model refresh, browser-cookie selection for video URLs, the Ollama CLI alias, Whisper 1.9.5 help, DashScope multipart formatting and forced-aligner preflight/failure policy.
- Corrected batch target FPS without retiming twice (including TS routes), guarded non-RTL text, added the native batch divider, made rapid relative seeks accumulate without blocking the UI, and connected exact raw AAC duration to mpv. Long editor labels wrap at large UI font sizes.
- Adapted pinned new-control translations for 36 locales, preserving Classic XML/Russian/English labels. Fork-only explanations without an upstream translation retain English fallback; exact coverage and all validation boundaries are documented in the [completion record](docs/CLASSIC_54_COMPLETION.md). These historical local changes are included in stable 4.0.29.

- Local 4.0.28.56: moved the in-place selected-row translation action into the existing Classic selected-lines translation submenu. Renamed it “Translate and replace in place…” and clarified the preservation/context behavior in its tooltip and dialog title. Removed the duplicate top-level context command; retained the original Classic translation action. Native checks cover nested placement, selection/apply/cancel/Undo, availability and Russian/English labels.

- Local 4.0.28.55: added a direct “Translate selected rows together” command to the main subtitle-grid context menu. It opens the ordinary translation dialog with the selection retained and a selected-only primary action. Existing text outside the selection, cue metadata and file identity are preserved; applying supports Undo and cancelling leaves the document unchanged. Explicitly associated the source list with its translation context menu. Native offline UI checks cover normal editing, existing source/translation mode, cancellation and Undo without contacting a translation provider.

- Made the normal SDK build independent of the installed Classic executable: updated the core C# language setting, generated UI/core assembly metadata before compilation, and enabled modern WinForms resource generation. Added a reproducible build script with version checks for UI, core and CLI; included resource runtime libraries, binding redirects and redistribution notices in both packaging paths. The installed local package remains unchanged by this build-only follow-up.

The upstream v5.4.0 functional integration was first packaged locally as Classic 4.0.28.54 and is included in stable 4.0.29. See the [fixed-scope coverage and validation](docs/UPSTREAM_5_4_STATUS.md) and [consolidated Russian check guide](docs/CLASSIC_54_CHECK.ru.md). Classic retains Windows Forms; Avalonia themes and platform redesigns are outside this adaptation.

- Ported the new SubRip reader/writer, TTML/iTunes span handling and SCC coding; preserved the old YouTube format alias and prevented namespace-less TTML from taking over YTT files.
- Added YTT pens/positions/styles, subtitle-to-audio alignment and selected audio-track shifting. Negative track shifts preserve the timestamps of unselected streams.
- Added text and image SMPTE MXF exports, D-Cinema PNG export, HDR BT.2020 PQ palettes for Blu-ray SUP, MP4 SEI captions, SCC/MCC caption offsets and persistent ITT export presets/header templates.
- Added custom regex error rules, six caption effects, ASS-style-aware image rendering, video OCR time ranges and an option to keep existing lines. Embedded the pinned OCR replacement rules for 19 languages.
- Updated the local engine/model catalog and added Opper translation and Voxtral TTS entries. Added translation-response shift guards and checksum-verified Classic installer downloads with cancellation and proxy support.
- Added contextual translation of selected rows, find/replace in the translated column, Azure Bing region settings and draft AI context generation for advanced llama translation.
- Added the new nOCR splitter/baselines and image-matcher text repairs; an OCR regex rule editor; seven selectable local llama OCR models with a separate profile and model-specific framing/prompts; optional video preview synchronized to the selected OCR cue.
- Completed ASS Draw groups, text/masks, clip-art selection, in/out/loop animations and project round trips; fixed decimal-comma coordinates and animation style/alpha retention.
- Added demand-based Blu-ray SUP palette allocation and overlapping composition, OCR ASSA alignment/line-break handling, bounded MP4 parsing and updated natural-text language detection.
- Added batch-capable process plugins with context/settings/cancellation and function search, plus CLI burn-in/effects/automatic resolution and safe WebM output.
- Added optional player controls and fading native full-screen controls, frame/push-neighbour shortcuts, same-time ASS waveform movement, gap-range highlighting, source Ctrl+Enter, dictionary exclusions/cache refresh, local microphone input and additional editor preferences.
- Added long-job Windows power requests, nested taskbar progress scopes and an isolated local patch installer with hash verification, backup and rollback.
- Final local validation: 1,165 regression cases, 50 nOCR compatibility cases and 59 native media checks passed; real OCR preview, Russian dialogs/full-screen behavior, CLI MP4/WebM/failure retention, Windows power/taskbar scopes, three package scenarios and updater helper success/failure were exercised. Paid APIs, all large-model inference, actual microphone capture, physical DVD hardware and production Inno Setup installation remain unverified.


- Added optional plugin settings context (`ConfigureWithSubtitle`) and hard-subtitle export callbacks. Only an installed plugin creates the extra control or postprocesses a rendered file. Validation runs before encoding, and postprocessing keeps cancellation responsive.
- Audition Markers 1.2 uses this route for actor-filtered Adobe XMP tracks inside MP4, without changing the subtitles burned into the image. The separate plugin remains optional; Audition-side marker display is not yet verified.

- Added optional plugin toolbar metadata (`ToolbarText`) and settings (`Configure(Form)`), with split buttons forwarding the original plugin command. Plugins without these optional members retain their existing behavior.
- Added an optional `DoActionWithSelection` entry point for export plugins to receive the current selected cue indices without replacing the document.
- The separate [Audition Markers plugin](https://github.com/BrainDeLook/subtitleedit-audition-markers) uses these extensions for one-click CSV marker export. It remains a separately installed plugin.

## 4.0.28

- Eight custom shortcut sequences with command, insertion and replacement steps, scopes and AltGr support.
- Speech-only waveform caching, optional fast waveform rendering, independent shot-marker visibility and exact frame-number/time-code modes.
- Batch presets, translation into multiple target languages, additional filters, ASS style/font options, per-file OCR languages and output timestamp preservation.
- The separate `seconv.exe` command-line converter, included in the installer, with JSON reporting, modern translation/OCR routes and image exports.
- ACE-Step background-music generation and selected-track audio/video mixing. Models download on demand.
- An experimental FFmpeg player and actor/layer timeline with seeking, trimming, zoom and Undo.
- CEA-608/708 caption authoring/remux paths and refreshed runtime download pins, including FFmpeg 9.0.2.

### Interface and playback fixes

- Tools, Video, import/export and subtitle context menus are grouped by task. Save, Save As and forced-only export stay together.
- Right-clicking a column header provides the shared column, formatting and spelling settings plus direct access to existing appearance/error-highlighting pages. Context and general settings use the same preferences.
- Forced marking, Forced-column visibility and forced-only export remain separate actions. Existing custom command IDs are retained after menu reorganization.
- The track timeline avoids full redraws during normal playback. Spectrogram rendering caches the scaled viewport instead of rebuilding it for each playhead update.

### Validation and compatibility

The release checks cover native integration/media behavior, batch conversion, real CLI outputs, 325 retained named menu entries, shared settings, Russian/English switching and spectrogram pixel equivalence. Paid services, physical DVD hardware, every GPU decoder and fresh inference with all large models are outside this validation. Classic remains a Windows/.NET Framework application; this is not a full cross-platform 5.3 rewrite.


## 4.0.27

- Publishes the completed Classic integrations developed through local 4.0.25.55 while retaining the Windows Forms interface. Includes the five-block font, ASS, format, import/export and video-tool update, MXF VANC/ARIB caption selection, and main-grid ASS filtering.
- Includes the accumulated grid/actor/style/forced-line tools, Russian live spelling, comparison and synchronization improvements, timing profiles, external-file reload, command palette, expanded translation/batch workflows and the fork's stable-release update source. The entries below document the individual increments and their validation.
- Fixes advanced ASS effects overwriting their first event after a selection change. Settings and existing subtitle files are preserved during installation.
- Release validation also checks the currently installed stable version and a dynamically generated future version, so the update test remains valid after version bumps.
- Local validation: the general regression passed 3,030 checks. The final broadcast/filter binary passed 30 checks on x64 and 30 on x86; ASS event replacement/Undo passed 12 checks; local install/rollback/path rejection passed three scenarios. Paid API calls and physical DVD-drive tests were excluded.

## Development snapshot — local 4.0.25.55

- Adapted stable 5.3 MXF SMPTE 436M VANC caption decoding with separate CEA-608 channels and CEA-708 services. MXF metadata supplies the edit rate; video/audio essence is skipped rather than decoded. The existing text/image MXF import is retained. Invalid or truncated KLV lengths are rejected, and background import supports cancellation.
- Added ARIB STD-B24 transport-stream caption import with named PID/language tracks, profile A/C selection from PMT descriptors and program-clock timing. The streaming reader supports 188-byte TS, 192-byte M2TS and 204-byte framing, bounds PES buffering and rejects broken framing. CEA video captions can be listed alongside ARIB tracks. Updated the B36 file reader and text decoder for `.1hd`, `.2hd`, `.1sd` and `.2sd`.
- Extended File → Import → CEA / MXF VANC / ARIB with a common channel preview and explicit selection. Opening recognized ARIB transport streams and caption-bearing MXF files uses the channel chooser. Cancelling leaves the editor unchanged.
- ASS text/style/actor filters can now hide nonmatching rows in the main editor without changing document indices. A visible counter and Clear filter button restore the complete grid. Selection, native keyboard navigation, edits, list rebuilds and saving retain the underlying cue identity and all filtered-out data. Filters are session-only and reset when the document is replaced.
- DVD testing remains based on generated files and sector/subpicture fixtures. Physical drives, menus and alternate-angle discs are not required for this increment and are not claimed as field-tested. Paid APIs are excluded from validation.

## Development snapshot — local 4.0.25.54

- Fixed advanced ASS effects and drawing replacement retaining the removed cue in the edit controls. Changing selection could overwrite the first generated event with the original text and full duration, causing overlapping events and apparent playback loops. The editor now detaches the old cue before replacement and selects the generated result with refreshed text and timing controls.
- Added a regression reproducing the reported word-flip sequence, checking event text/times after selection changes, actor retention and single-step Undo. The test fails on the previous build.

## Development snapshot — local 4.0.25.53

- Added an ASS/SSA font collector with missing-font detection, folder collection, font attachment import/replacement and HarfBuzz-based glyph trimming. Fixed byte loss in legacy attachment UU encoding. The style manager applies header and attachment changes together through editor Undo; its font chooser separates installed faces and the Subtitle Edit collection. Collected fonts are available to MPV, hard-subtitle export and the new image renderer.
- Adapted the stable 5.3 advanced ASS effect catalog and ASS Draw geometry, SVG import and shape library. Draw includes point editing, transforms, undo/redo, text boxes with wrapping/shrink-to-fit and rotation, colors, outlines, eraser clipping and persistent custom shapes. Effects preview through MPV and use the script resolution. Added a separate ASS text/style/actor search window and session-only hidden layers for MPV preview; subtitle data and exports remain intact.
- Registered the added stable text and binary format readers/writers, including EBU-TT/D, IMSC Rosetta, Final Cut Pro 1.12–1.14/captions, CSV Excel, marker/chapter formats, Grid 608, EZTitles binary and CANVASs SSTG1. Updated teletext decoding/writing support. Both format ordering lists and the classic binary-open paths use the new registrations.
- Added mapped CSV/XLSX/ODS import with actor fields, numeric time units and a result preview, plus configurable CSV/XLSX export column order and headers. Spreadsheet multiline text and quoting round-trip. Added generic XML structure detection, channel/service selection for video-embedded CEA-608/708, and a DVD title/VOB/cell import window. DVD OCR respects cancellation before replacing the current editor document.
- Added native Skia/HarfBuzz IMSC image, BDN RGBA/indexed 8-bit PNG and DVD SUP export, with ASS styles/positions/transparency, text-effect presets, full-frame images and packed stereo placement. A complete image set is staged before its new output folder becomes visible; cancelled/failed jobs remove staging files.
- Added one classic video-tools window for segment cut/join and transitions, short-GOP/All-I H.264 and ProRes editing profiles, named multi-file stream selection, explicit stereo mixing, and chapter editing/import/export/remux. Separate audio tracks remain separate unless mixing is enabled. Media outputs are staged and validated before replacing an output file; source files are protected and cancellation terminates only the job's own process.
- Validation: the complete local regression run passed 2,936 assertions. Two hidden-window native activation assertions were skipped because the desktop refused activation; direct external reload and native MPV state retention passed. A separate x86 run passed 211 checks, and package installation/rollback/path rejection passed three fixture scenarios.
- Added pinned managed/native dependencies, installer entries and redistribution notices. Dedicated checks cover actual font trimming, attachment bytes, all effect/shape generators, format round trips, Russian/English layouts, editor Undo, native image files, spreadsheet round trips, captions, DVD subpictures and FFmpeg exports. Physical DVD navigation/alternate-angle combinations, MXF VANC and ARIB caption extraction remain unverified or outside this increment. This package remains local; it is not a published stable release.

## Development snapshot — local 4.0.25.52

- Adapted stable 5.3 ASS/SSA style import and library transfer conflicts: Overwrite, Keep both or Cancel, with an operation-scoped answer for all conflicts. Matching ignores name casing; overwrite retains the target name and position, while Keep both allocates an available `_2`, `_3` suffix. Cancelling discards the entire transfer. Library categories and their default flags are retained.
- File and library transfers share the same workflow. ASS/SSA imports convert native alignment values. Multiple selected styles can move up, down, to top or bottom together, including Ctrl+Up/Down, while retaining their relative order and selection. Applied file style changes support ordinary editor Undo.
- Validation: 104 dedicated checks cover real ASS/SSA files, Russian/English dialogs, formatting round trips, conflict decisions, library isolation, reordered headers and editor Apply/Undo. This increment remains local; no paid APIs are used.

## Development snapshot — local 4.0.25.51

- Adapted stable 5.3 external subtitle change detection. Returning to the main window compares the open text subtitle's timestamp and size, without a live watcher or an extra setting. Clean work reloads automatically; unsaved working/source edits require confirmation, with No selected by default. Declining acknowledges only that disk revision, so a later external change can ask again. Network sessions, modal dialogs, active open/save operations, converted imports and image-based documents are excluded or deferred.
- Opening and saving remember the file stamp immediately, including a new save path, so Classic's own saves do not trigger reload prompts. The deactivate fallback covers other valid file paths. Missing, empty, locked, oversized and unparseable files leave the current document and its remembered stamp available for retry. Parsing runs on a separate document in the background; file and editor snapshots are checked again before applying. Parser diagnostics are excluded from editable-content snapshots.
- Successful reload retains the original reference, current encoding, selected cues and scroll position, video/player instance, selected audio track, waveform/shot state, video offset and SMPTE setting. Disk times receive the offset exactly once. The parsed format, headers, cue metadata and persisted marks are restored without converting markup or the original reference. Reload establishes a clean disk baseline and resets working edit history, as reopening does. Closing during reading discards the pending result.
- Validation: all 70 feature checks and 2,394 combined regression checks passed, including actual external ASS/SRT writes, clean reload, Yes/No and repeated refusal, source drafts, empty/deleted/locked/corrupt files and recovery, converted/different-file guards, concurrent local edits, offset/reference/selection retention, real own-save and new-save-path writes, format changes and main-window activation in Russian/English. Real muted MPV retains its second audio track, pause state and playback position during reload. This increment remains local; no paid APIs are used.

## Development snapshot — local 4.0.25.50

- Fixed an enabled Actor column disappearing when opening ASS/SSA, including opening a file whose format already matches the editor. Column restoration now runs in the common format/open path, independently of MakeFormatChange, and retains explicit hidden preferences. Empty actor fields do not suppress an enabled column. WebVTT voice aliases and unsupported formats retain their own behavior.
- The legacy column-header Actor toggle now applies and saves the shared logical column preference, so the visible column, Settings.xml flag and custom layout cannot disagree. Subtitle data, selection, column order and editor history are retained.
- Reproduced the first ASS-open failure against 4.0.25.49 before the fix. All 284 affected checks passed: 32 actual file-opening/restart cases plus the 118-column, 55-format-column and 79-picker regressions. Covered same-format ASS/SSA reloads, empty actors, SRT/WebVTT transitions, explicit hiding, header toggles and the legacy setting without a custom layout in Russian/English. This fix remains local; no paid APIs are used.

## Development snapshot — local 4.0.25.49

- Adapted the stable 5.3 actor and ASS/SSA style pickers as one complete Classic workflow. Tools → Actors and styles and the existing grid Actor/Style submenus open searchable, resizable pickers with usage counts, current-value markers, 1–9/0 selection, arrows/Enter, double-click and Escape. A matching name precedes the create-new row; numeric keys remain text while filtering.
- Actors start alphabetically per document, retain their shortcut positions during editing/Undo, and append newly encountered names. Alt+Up/Down or arrow buttons reorder the picker draft; applying adopts that session order. Delete/Remove actor clears only selected cues. Legacy actor slots, the context menu and the picker share the same order; restored actor slots 9 and 10 to named command dispatch. Actor creation/removal now also uses ordinary editor Undo.
- Styles follow header order and show a font/color preview plus font, alignment, border, outline/shadow, margins and all colors. Typed new styles use default settings and are added with the actual ASS or SSA style format, together with assignment in one Undo step. Style names are unique ignoring case. Manage styles opens the existing Classic manager. The preview is a font/color sample, not a full ASS effects renderer.
- Added persistent optional shortcuts for both pickers and the first ten styles, with conflict validation against classic shortcuts and other menu commands. They work from the grid, text box and waveform; existing actor shortcuts remain in Options → Settings → Shortcuts. New commands are discoverable through the command palette. No default shortcuts are taken over.
- Assignment checks document/content/header snapshots, preserves unselected cues, text, timing, layers, forced flags and the original reference, and is disabled for formats without ASS/SSA styles/actors. Names that could corrupt comma-separated subtitle records are rejected. Picker drafts and assignment cancel without document changes; actor order is session-only. Startup availability reads the initialized format without invoking the format getter while controls are being populated.
- Validation: 79 feature checks and 2,292 combined regression checks passed, covering real ASS/SSA serialization, actor ordering and creation, multi-cue assignment, header/actor Undo and Redo, original isolation, stale-result rejection, shortcut persistence/conflicts and native dispatch from text/waveform focus, plus Russian/English minimum-size rendering. Installed local 4.0.25.49 with verified checksums, a rollback EXE and Settings.xml unchanged. This increment remains local; no paid APIs are used.

## Development snapshot — local 4.0.25.48

- Fixed the dedicated grid spelling popup opening in the upper-left corner. It now opens at the right-click screen position independently of the unattached menu builder. Keyboard opening retains the selected cue anchor; the Standard subtitle menu command retains the original click position.
- Added native WinForms positioning checks for repeated clicks and the standard-menu fallback in both interface languages, without displaying test menus or moving the user's cursor. All 47 popup checks and 2,213 combined regression checks passed. Installed local 4.0.25.48 with verified checksums, a rollback EXE and Settings.xml unchanged. This fix remains local; no paid APIs are used.

## Development snapshot — local 4.0.25.47

- Right-clicking a misspelled grid word now opens a dedicated spelling popup with a bold word-specific heading, top-level native suggestions and shared word-list actions. Its final Standard subtitle menu command opens the normal cue context menu at the original grid location with a bypass that prevents reopening the spelling popup. Correct words and other cells keep the standard menu. Keyboard context actions use the same routing; original references remain read-only.
- Bundled the full Russian Hunspell dictionary from LibreOffice, with unchanged source files, upstream copyright/redistribution notice and pinned source/checksums. The installer adds ru_RU only when no local copy exists; user words, proper names, selected dictionary and other settings are retained. Portable builds include the same dictionary files. Russian is available to both grid and existing classic spell checking; automatic language detection and explicit ru_RU/en_US selection are supported.
- Verified real Russian inflections, typo detection and suggestions, markup-safe correction with Undo/Redo, popup structure and rendering, normal-menu bypass, read-only references, both interface languages and Russian/English dictionary switching. This increment remains local; no paid APIs are used.
- Validation: 35 popup/Russian checks, 97 existing complete spelling-workflow checks and 2,201 combined regression checks passed. Local 4.0.25.47 and the full Russian dictionary were installed together, with checksums verified, a rollback EXE and Settings.xml unchanged.

## Development snapshot — local 4.0.25.46

- Adapted the complete grid live-spelling workflow: separate persistent enable/disable and automatic/manual dictionary selection under Spell check, a resizable settings dialog with the existing dictionary downloader, wavy underlines in all four grid-formatting modes, and mouse / Apps / Shift+F10 context actions. Checking works independently of the edit-box live-spelling and syntax-color settings. Missing dictionaries are reported without blocking subtitle editing.
- Native Hunspell suggestions replace only the selected working word through ordinary editor Undo/Redo. Source mappings retain HTML/ASS tags even when styling splits a word, and handle decoded entities, RTL, selection and clipping. Stale menu snapshots cannot modify changed text; original-column menus are read-only. Display caches and source mappings never modify subtitle content.
- Ignore all is session-only until the dictionary changes; added words and proper names use the classic shared lists and survive restart. Word-list actions refresh both grid and edit-box checkers. Reapplying the same dictionary preserves session ignores. Dictionary errors, malformed user XML and invalid saved dictionary identities disable spelling safely; selecting a valid dictionary restores it. URLs, email, hashtags, numbers, HTML/ASS tags, known names, user words and classic apostrophe/compound rules are respected.
- Checking is restricted to displayed text and cached by dictionary/word-list state; cache size and rendered length are bounded. Subtitle edits, language/settings changes, word-list actions and refresh after external dialogs invalidate the appropriate display state. Russian/English settings, restart, cancel, independent toggles, keyboard menus, source protection, actual English Hunspell and UTF-8 Cyrillic fixtures are covered. This increment remains local; no paid APIs are used.
- Returning from dictionary downloads retries newly available dictionaries without an extra toggle. Validation: 97 complete-workflow checks and 2,166 combined regression checks passed, including missing/malformed dictionaries and recovery. The entire increment was installed once as local 4.0.25.46 with a rollback EXE and Settings.xml unchanged.

## Development snapshot — local 4.0.25.45

- Completed the remaining stable 5.3 grid-column display types: optional Teletext for EBU STL shows the stored row (1–23) and L/C/R alignment; missing/invalid rows stay blank unless the cue explicitly specifies alignment. A valid row without an explicit alignment displays C. Other formats hide the column while retaining its preference.
- Adapted the Style and Actor column preferences to WebVTT class/voice aliases, including numbered WebVTT. Class names come from cue tags, preserve order and remove duplicates; voice displays the first voice tag. Existing text/voice/style edits refresh the derived values. Ordinary ASS style/actor fields resume when leaving WebVTT. Header insertion keeps existing rows aligned; format transitions, visibility and ordering retain the shared preferences.
- Derived metadata is display-only and does not write into Paragraph.Extra/Actor or change cue text/timing. WebVTT parses cache by cue text with weak references. Added Russian/English column explanations and binary EBU STL / text WebVTT test fixtures. This increment remains local; no paid APIs are used.
- Validation: 55 format-column checks and 2,069 combined regression checks passed, including real binary STL export/readback, WebVTT round trips, existing voice edits, duplicate classes, row/alignment boundaries, format transitions, visibility, restart and minimum-size layouts.

## Development snapshot — local 4.0.25.44

- Added optional Layer and Pixel width through Options / grid context menu → Columns. Layer displays ASS stacking order and updates through the existing single/multiple-cue layer editors; other formats hide it while retaining the saved preference. SSA Marked is not treated as an ASS layer. Pixel width displays the widest stripped line, using the classic measurement font, size and bold settings, and highlights values above the configured width limit when width syntax coloring is enabled. This is a text-width estimate, not a renderer for ASS positioning or effects.
- Both columns retain independent visibility/order across restarts and format changes. Existing layouts leave the new keys hidden. Width calculations cache by cue text and measurement font with weak cue references; edits invalidate the cache, settings changes refresh values, and hidden columns do no measurement. Cue text, timing and metadata remain unchanged. This increment remains local; no paid APIs are used.
- Binary EBU STL retains the text-width column; VobSub index files hide both new text metadata columns. Validation: 40 feature checks and 2,014 combined regression checks passed, including font changes, width limits, layer commands, ASS/SRT transitions, persistence and Russian/English minimum-size layouts. Cached width refresh for 10,000 cues took approximately 13 ms.

## Development snapshot — local 4.0.25.43

- Added optional Shot in / Shot out columns through Options / grid context menu → Columns, using stable 5.3 signed cue-minus-cut offsets. Negative values precede the nearest cut; positive values follow it. Values use milliseconds or frames according to the editor time-display mode. The lookup window is at least one second and expands for wider timing-profile zones.
- Highlighted boundaries that the active Beautify time codes profile would move, preserving inclusive red zones, exclusive green edges and separate in/out gap targets. Frame offsets round cue and cut separately, including fractional frame rates. Timing edits and refills refresh immediately; shot-list, video, frame-rate and profile changes refresh through the editor timer. Missing video/shot data clears values and colors.
- Both columns support independent visibility, reordering and restart persistence. Existing saved layouts leave them hidden. The display preserves subtitle text, timing, metadata, selection and undo. This increment remains local; no paid APIs are used.
- Validation: 33 shot-column checks and 1,974 combined regression checks passed. Updating both columns for 10,000 cues took approximately 0.3 seconds. The local EXE was installed with a rollback copy and Settings.xml unchanged.

## Development snapshot — local 4.0.25.42

- Added Options / grid context menu → Columns, adapting the stable 5.3 visibility/order workflow for the existing classic columns. A resizable Russian/English dialog provides checkboxes, Up/Down and Alt+Up/Down, draft-only reset, OK and Cancel. Number, text, original and network visibility stay controlled by the editor; format-dependent actor, region and style columns explain their availability. This does not add the remaining SE5-only column types.
- Saved logical keys separately from native ListView indexes. Header dragging is remembered, and disappearing/reappearing format or original columns retain their place. Applying a layout keeps cue selection, scroll position, text/metadata, original text and undo history intact. Hidden columns stay hidden when format handlers try to show them. The Forced switch and legacy Tools visibility settings update the same preferences; changing grid formatting retains them. Invalid/duplicate keys normalize safely and failed preference writes leave the active layout unchanged.
- Corrected classic header/subitem misalignment when restoring End without Start, restoring Duration without Start/End, and removing the final metadata column. Settings now restores Start through the correct method. With a custom order, spare width goes to the text column instead of an arbitrary last logical column; text columns retain a readable minimum and can scroll horizontally when many columns are enabled.
- Validation includes all eight Start/End/Duration visibility combinations, header dragging, ASS/SRT transitions, original and Forced coexistence, restart, legacy-settings synchronization, reset/cancel/save failure, exact source retention and Russian/English minimum-size forms. This increment remains local; no paid APIs are used.
- Validation: 118 column-workflow checks and 1,941 combined regression checks passed. The local EXE was installed with a rollback copy and Settings.xml unchanged.

## Development snapshot — local 4.0.25.41

- Moved File → Save forced lines as directly below Save as, alongside the other save commands.

## Development snapshot — local 4.0.25.40

- Adapted the complete stable 5.3 forced-narrative workflow: Edit and grid context-menu Toggle forced, a persistent optional Forced column, and File → Save forced lines as. A mixed selection is marked uniformly; an entirely marked selection is cleared. Only selected working cues change, in one ordinary Undo step. Marking makes the column visible; its visibility and the grid-formatting mode are saved without resetting each other.
- Adapted the stable `.SE.bookmarks` sidecar schema for both bookmarks and forced marks, including time-key matching, frame-rounding tolerance, duplicate start times and legacy index-only bookmarks. Existing bookmark editing and saving now retain forced marks. Undo/Redo updates the sidecar, and forced-only edits participate in the editor's unsaved-change hash. Untitled documents never create a relative sidecar. Sidecar writes are atomic and preserve the old file on failure.
- Forced-only export works from copied cues with their header, styling, actor/layer metadata and timing, uses the classic output encoding/video offset, and renumbers only the export. Text formats and EBU STL use the existing format writers. Export cannot overwrite either open subtitle, leaves the current file/history intact and writes no file for an empty result. A companion marks file retains the Forced flag in formats such as SRT/ASS that do not carry it themselves; keep it next to the subtitle when moving files. The output subtitle still contains only the forced cues without that companion.
- Source-view reparsing retains Forced marks by start time, including active video offsets and edited dialogue, without falling back to the next row when a marked cue is deleted. Russian/English checks cover selected and mixed toggles, column insertion/hiding/refill, persistence and normal File Open/Save, source-view edits, bookmark coexistence, undo/redo, unsaved-change detection, locked sidecars, source isolation and SRT/ASS export/reopening. This increment remains local; no paid APIs are used.
- Validation: 86 forced-workflow checks and 1,823 combined regression checks passed. The local EXE was installed with a rollback copy and Settings.xml unchanged.

## Development snapshot — local 4.0.25.39

- Fixed clipped italic glyphs in the formatted subtitle grid. Styled fragments retain their text advance while drawing with glyph overhang; clipping is enforced at the cell boundary instead of at each fragment boundary. A small DPI-scaled leading inset protects the first glyph. Source text, selection colors and existing formatting modes are unchanged.
- Added pixel-coverage checks against an unclipped native reference for Latin/Cyrillic italic text at three font sizes, plus a cell-boundary clipping check. These run with the existing formatting, source-retention and persistence tests. This fix remains local.

## Development snapshot — local 4.0.25.38

- Added a stable 5.3-style display-only formatting selector under Options → Subtitle grid formatting: Show tags (the existing default), Show formatting, Hide tags, and Show formatting and remaining tags. The working and original text columns render HTML/ASS bold, italic, underline, strikeout, primary color, font name and bounded font size. Nonvisual ASS commands, including complete transitions, remain visible in the last mode. Unsupported commands are not simulated as video effects.
- Preserved source markup in ListView subitems and subtitle paragraphs, so selecting, editing, copying and saving continue to use the original text. Mode changes invalidate only the display, keep selection and timing intact, and persist separately from Settings.xml. Russian/English menu labels refresh without duplicate commands. Invalid settings fall back to the legacy tag view.
- Kept classic error backgrounds and selection colors; low-contrast requested text colors fall back to the normal foreground. Drawing is clipped to each cell, fonts are disposed after drawing, and parsed display runs use a bounded cache. Nested HTML, ASS resets, transitions, entities, malformed tags, long override blocks, line separators and supplementary characters have dedicated checks. Real WinForms screenshots and persistence tests cover the working/original columns and light/dark backgrounds. No paid APIs are used; this increment remains local.
- Validation: 56 feature checks and 1,730 checks across the combined regression run passed. The final audio-selection check used the retained eight-second Turkish/English source clip because the original desktop video was no longer available. The local EXE was installed with its previous version backed up and Settings.xml unchanged.

## Development snapshot — local 4.0.25.37

- Adapted the stable 5.3 statistics dashboard through the existing File → Statistics and selected-lines entry points. A new Overview tab shows subtitle/word/character totals and summed cue duration, minimum/average/maximum timing and pacing ranges with meters, profile-limit counters and a two-CPS histogram with optimal/maximum markers and a final 28+ overflow bin. Checks include too many physical lines, CPS/WPM, short/long duration, overlong/overwide physical lines and short gaps. Gap ranges retain signed overlaps; meter drawing alone clamps negative fractions.
- Kept the complete classic text statistics and frequency reports in Details and Most used words and lines tabs, adding separate copy buttons. The resizable dashboard uses an explicit scroll layout above a fixed footer; all sections remain accessible at the minimum Russian/English window size. The same full snapshot, including histogram bins and denominator/sample counts, is exported to UTF-8 text with a suggested `_statistics.txt` name and a saved-file confirmation. The legacy NFO choice and full-report Ctrl+C remain available.
- Corrected the classic gap-average expression and negative-only gap maximum, physical-line and inter-cue percentage denominators, zero-total-duration division and empty-report state. Repeated-word statistics split physical line breaks, reset their totals when recalculated and use numeric frequency ordering without quadratic string prepending. General statistics no longer search for every cue's own index while traversing the file.
- The dashboard reports invalid/missing or zero durations explicitly rather than inventing infinite speed samples; source text, cue IDs, styles, actors and history are retained by calculating from a copy. The total duration is a sum of cue durations, including intentional overlaps, rather than the overall video span. Statistical checks show active rule limits independently of grid-colouring visibility.
- Validation covers known totals/ranges, CPS bins/overflow and markers, empty/zero-duration/missing-time cues, all-negative gaps, denominator correctness, line-count checks, repeated-word/line counts, complete exported reports, source isolation, minimum-size scrolling and Russian/English tabs. A 10,000-cue fixture is processed without sampling. No paid APIs are used; this increment remains local.

## Development snapshot — local 4.0.25.36

- Adapted the complete stable 5.3 List errors workflow through the existing classic Tools entry and configurable Ctrl+F8 binding. The read-only report has counted category filters, a total/affected-cue summary, one row per error, cue times, precise threshold/directional details and source text. It checks duration, CPS, physical line length, pixel width, line count, overlaps and gaps using classic syntax-colouring switches and active limits. EBU teletext width is distinguished from open-subtitling STL. Classic words-per-minute and missing-time-code diagnoses are retained as additional categories.
- Go to, Enter and double-click navigate to the exact source cue and seek the existing player. A stale row cannot select a changed cue. Home/End select the first/last report row; Escape closes. Reports use copied cue metadata and do not edit the subtitle or its undo history. Russian/English forms resize with wrapping category buttons and a fixed footer; coloured dots retain readable category text.
- Export the currently filtered rows to clipboard TSV, UTF-8 text, a real .xlsx workbook or a standalone HTML report with category filters and no scripts or external assets. Export retains Unicode, safely escapes markup, keeps spreadsheet text as inline strings and numbers as numbers, and removes invalid XML control characters. Batch reports additionally export CSV with file-name, cue, text and error columns.
- Batch convert now retains diagnostic snapshots only for successfully saved text outputs, including OCR/transport-stream text paths, with separate source/track file names and totals. A dedicated List errors button sits beside Convert without overlapping the progress bar; starting another run clears old results and disables the report until conversion finishes. Unrecognized bitmap-only text is not presented as an OCR quality diagnosis. Failed saves are excluded.
- Validation covers error thresholds and disabled checks, both sides of gap/overlap boundaries, classic-only diagnoses, teletext/open STL, source isolation, exact/stale editor navigation, filtered report files, OOXML parts and literal spreadsheet text, HTML/CSV escaping, real two-file batch output, report reset and Russian/English minimum-size layouts. This increment remains local; no paid APIs are used.

## Development snapshot — local 4.0.25.35

- Adapted the stable 5.3 continuation merge, actor-label conversion and Unicode replacement tools to classic WinForms. Tools now offers continuation candidates with maximum gap/visible-text limits, checked application, select-all/invert and a complete resulting-cue preview. Sentence endings, ellipses, multilingual punctuation, dialog dashes and music markers use shared rules. Classic additionally preserves independent overlapping cues and differing actor/style/layer boundaries. Consecutively selected boundaries form a chain with the first start, final end and first cue metadata. Speech preparation uses the same engine with its existing 500 ms / 500-character defaults and non-speech exclusions.
- Updated Convert actors with the stable converter: reconstruct bracketed labels broken over a physical line break, split two speakers into separate actor cues, retain subsequent text with its colon-labelled speaker, leave unsupported three-speaker colon cues intact, preserve malformed-bracket text and clear actor metadata when moving a name into text. Corrected ASS/SSA colour detection and RGB HTML colours. The classic preview now applies exactly its checked conversions, including initially unchecked non-name labels; a two-speaker split is atomic. From/to, casing, colour and only-names options persist; a selected-subtitles-only switch limits the editor action without affecting other cues.
- Added scalar-aware Unicode scanning for characters above Latin-1, including supplementary emoji as single entries, counts, cue references, editable removal/replacement mappings and select-all/invert/Space selection. A complete result preview makes affected alphabets visible before OK. Replacements run in one pass to avoid cascading into other replacement text. Non-empty mappings persist, clearing a mapping forgets it and mappings absent from the subtitle are retained. Malformed UTF-16 does not discard adjacent text. Cancellation leaves the source unchanged.
- Added independent Batch convert actions for continuation merge, actor conversion and Unicode control removal, with persisted options and shared processing. These actions prevent bitmap-to-bitmap shortcuts from bypassing text recognition. The matching command-line actions use the same merge and actor engines. General Unicode removal remains a reviewed interactive action; control removal only strips the existing editor's directional controls.
- New editor actions use one ordinary undo step and reject stale result snapshots. Validation covers complete batch output files, actor selection and split atomicity, settings persistence, Unicode and replacement edge cases, source isolation, editor Undo and Russian/English resizable forms. No paid services are tested. This increment is local and is not a published stable release.

## Development snapshot — local 4.0.25.34

- Adapted the stable 5.3 assisted split and assisted move workflow as one classic editing block. Grid context-menu and Tools entries offer up to five ranked split points and six context-aware word, sentence-fragment, balancing or within-cue moves. The stable candidate generators, proportional split timing, continuation handling and HTML/ASS word-move implementation are adapted to .NET Framework without replacing the classic dependency DLLs. Decimal numbers, addresses, tags, completed sentences and dialog boundaries are handled by the candidate rules.
- Every card holds an exact result snapshot with text, time codes, character counts and reading speed. Numbered titles or digit/numpad keys apply it; Escape discards it. Long candidate lists scroll above a fixed footer in resizable Russian/English windows. Optional shortcuts are persisted separately, unassigned by default and checked against existing editor and palette bindings. The normal command palette also discovers the new Tools actions.
- Apply validates both working and original source snapshots before creating one normal editor undo step. Split preserves the first cue ID, allocates a new second cue and reveals it; editable original text is split at its own language boundary with synchronized times. Read-only originals remain untouched. Moves apply both sides and their proportional boundary together while retaining outer time bounds, actors, styles and other cue metadata. Within-cue moves retain timing. Fixed split tag closure to follow actual HTML nesting order, including mixed font/italic/bold tags.
- Validation covers punctuation ranking, dialog dashes, decimal/address exclusion, word retention, HTML/ASS state, tiny durations, positive gaps, original-reference isolation, previous/next and within-cue moves, exact editor application and Undo, stale-source rejection, shortcut persistence/conflicts, digit selection and Russian/English resizable layouts. Existing classic media, speech, OCR, translation, comparison and synchronization regressions remain enabled. This increment remains local; no paid APIs are used.

## Development snapshot — local 4.0.25.33

- Adapted the stable 5.3 Visual sync, Point sync and Point sync via other subtitle workflow to the classic forms. Visual sync and the point-time picker reuse matching cached editor audio, support draggable waveform separators with remembered heights, and retain the selected player audio track. Visual sync links separator heights across panes and preserves ASS header/format context. Its manual dialog applies offset and speed from a frozen input copy without changing cue identity or metadata. Fine seek commands respect configured timing shortcuts before built-in 100/500/1000 ms steps; Shift+plus/minus changes waveform vertical zoom. One-second buttons, verification playback, text search and help remain available.
- The point-time picker accepts manual values without a video, does not let the playback timer overwrite a focused input, and remembers its size. Point lists remain sorted, replace existing anchors when repointed and support context-menu/Delete/Backspace removal. Apply retains anchors and is idempotent; empty or invalid anchors cannot be committed. Piecewise transforms preserve intentional overlaps and reject out-of-range times or reversed anchors before altering the working copy. The existing main-editor undo and original-subtitle timing paths are retained.
- Reference browsing now belongs to the synchronization window. Text and selected MKV/MP4 subtitle tracks are supported, including SUP and embedded PGS/VobSub/DVB image references without OCR. Image references have bounded thumbnail caching, adjustable row height and a separate image viewer with arrow navigation. Text search is disabled for image references. Both grids display local Gap after badges at 3/6/12/25 seconds; reference replacement clears its anchors and image resources. A separate video-point action covers lines absent from the reference. Unsupported MP4 layouts use a cancellable FFmpeg remux of the selected subtitle stream, with temporary-file cleanup, rather than silently choosing another stream.
- Added Russian/English form and timing checks, plain-text and two-track MKV/MP4 fixtures, generated SUP/PGS/VobSub image fixtures and real MPV checks for the selected audio track in all three video panes. These checks join the existing media/speech/OCR/translation regression suite. No paid APIs are used; this increment remains local.

## Development snapshot — local 4.0.25.32

- Completed the remaining documented stable 5.3 Compare workflow in the classic window. F2, double-click on either pane or Edit opens a current-cue text/timing panel in the same window. Ctrl+Enter saves one working-copy undo step, Escape cancels the draft and Ctrl+Z in the text box retains ordinary typing undo. Invalid/reversed times are rejected; reference text/timing can be taken separately into the draft. Actors, styles and cue IDs are retained. Reference-only rows and externally loaded current files remain read-only. Compare-level mutation actions are suspended during a draft; editor Apply still validates the original source and creates one normal editor undo step.
- Added All, Differences and Text differences views with independent counts; persistent ignore-numbering; load the current file's saved disk version as reference; violet working-edit marks; and a clickable overview of all aligned rows that retains differences outside the active filter. Existing tolerance, ASS/HTML formatting, whitespace and line-break options feed the same alignment/count logic. Empty files and identical text with changed timing now receive accurate summaries, rather than the old misleading no-similarity warning. Changed-word percentage is retained.
- Fixed HTML export after alignment tags changed: resolve source paragraphs through the pair map, retain missing rows, encode names/text, preserve line breaks, sync markers and edit colors, and declare UTF-8. Kept the classic paired lists, rich-text difference previews and export action. Footer options/status are laid out separately so the longer summary cannot cover formatting options; time columns are initialized consistently for both opening paths.
- Validation: complete edit/save/cancel/invalid-time/undo/apply scenarios, current/reference isolation and metadata, all view counts, number-only filtering, ASS/HTML and whitespace handling, saved-file vs unsaved-current comparison, whole-file navigation, HTML rows/line breaks, empty state, and Russian/English minimum-size editor/footer layouts. Prior sync-point/alignment/transfer tests and the full media/speech/translation/OCR regression are retained. No paid APIs are used. This increment remains local.

## Development snapshot — local 4.0.25.31

- Ported the stable v5.3.0 CompareAligner to .NET Framework, retaining its content/timing anchors, fuzzy matching, bounded dynamic programming and large-file fallback. Missing cues now realign in retimed files and translations can align by timing without matching text. Time-format equality is cached per alignment to avoid repeated frame-display formatting.
- Added session-only manual sync points to classic Compare through a second toolbar and per-side context menus. Pick a current cue and a reference cue in either order; the pinned pair splits independent alignment segments and has a visible link marker. The newest pair replaces crossing/shared-line anchors. Default timing sync shifts the current cue and following cues up to the next point, preserving durations and metadata; disabling Shift current timing performs pairing only. Read-only comparisons always pair without changing timing. Out-of-range shifts are rejected atomically.
- Point creation/removal/clearing, cue deletion and timing shifts share local undo snapshots. Removing points retains pending timing edits; Undo restores both content and anchors. Escape cancels a half-picked pair. Loading a different reference clears its anchors while retaining valid current-file undo, and replacing the current file resets the view state. Apply uses the existing editor change guard and undo path; anchors remain in the comparison session and are not saved into subtitle files.
- Validation: upstream-derived missing/retimed cue and repeated/fuzzy text cases; 3,000-line bilingual alignment; segment boundaries, crossing anchors, pair-only/read-only operation, deletion/restoration of linked cues, remove/clear undo, two-step picking and cancellation, reference replacement, negative-time rejection, Apply isolation and Russian/English minimum-size controls. Existing transfer, metadata, timing-tolerance and editor-undo checks are retained. Full regression runs use no paid services. This increment remains local.

## Development snapshot — local 4.0.25.30

- Adapted stable 5.3 Compare actions to the classic two-pane window: persisted millisecond time tolerance, signed start/end deltas, reference text/timing/both transfer, insertion of reference-only cues, deletion of current-only cues and local undo. F8/Shift+F8 navigate differences, Alt+Left takes text and timing, Ctrl+Z undoes a working-copy edit. Aligned rows retain explicit source indices through filtering; missing-line insertion uses the full alignment rather than only visible rows.
- The current file is edited on a copy. Apply validates the original editor content and filename, creates a normal editor undo entry and retains current-file metadata. Close discards unapplied edits. Replacing or reloading the left file switches merging off. Timing-only/text-only transfer does not replace actors/styles. This increment retains the existing classic alignment engine; manual pair/sync points and inline editing remain pending.
- A blocked or pending Beautify preview now says it has not been calculated instead of incorrectly reporting no changes.
- Validation: actual aligned/filtered cue transfer, hidden following-row insertion, deletion and undo, empty reference, tolerance boundaries and real difference counts, source/reference isolation, editor Apply/Undo, repeated Apply, concurrent-change rejection and Russian/English minimum-size windows. Full existing media/speech/translation/OCR regression is run without paid requests. This increment remains local.

## Development snapshot — local 4.0.25.29

- Adapted stable 5.3's live Beautify time codes workflow to the classic tool: synchronized Original/Beautified timelines, cached editor waveform reuse, previous/next/first/last change navigation, original cue numbers, old/new times and signed millisecond/frame deltas. The stats line reports the cue/change counts, frame rate, exact-time-code mode and active shot changes. Reason hints are inferred from the result (frame/shot alignment, gaps, duration limits or other profile rules), not an engine trace.
- Preview calculations run in the background on a copy of the subtitle, with debounced refresh after profile/settings changes. Apply returns the displayed result through the existing main-window undo path; stale/missing-input previews cannot be applied. Cancel and closing during processing retain the editor's source. Shared waveform controls gain an opt-in read-only mode; ordinary editor dragging remains unchanged. Gap warnings also inspect the final adjacent pair.
- Without audio peaks, the tool explicitly shows cue timelines only. Load waveform extracts the selected audio track with FFmpeg, shares peaks between both views and removes its owned temporary files. Both whole-subtitle and selected-lines entries forward the editor's current peaks/audio selection. The window is resizable with scrollable legacy settings and a separate footer; closing cancels preview/audio work and waits for cleanup.
- Validation: actual beautifier/preview equivalence, source/metadata retention, exact displayed-result application, invalidation, change navigation and cue numbering, zoom synchronization, read-only views, cancellation on 10,000 cues and Russian/English normal/minimum-size layouts. A generated two-audio-track MKV verifies that waveform extraction uses the selected sounding track instead of the silent first track. Existing media/speech/translation/OCR regressions are also run. This increment remains local; no paid requests are used.

## Development snapshot — local 4.0.25.28

- Adapted stable 5.3's command palette to the classic main window: Edit → Command palette, default Ctrl+Shift+K. The catalog combines the current main menus with named main/grid/waveform shortcut actions, including actions without assigned keys and menu-only Classic additions. Text-box-only actions and the palette itself are excluded. Existing action handlers retain their guards and undo behavior; named dispatch does not modify key assignments.
- Added localized name/group/shortcut search, all-word matching in any order, initials and ranked results. Successful actions are remembered in session only (last ten), including distinct IDs for dynamically generated menu entries. Enter/double-click/Run chooses an action; arrows and PageUp/PageDown navigate, Escape cancels and the configured Help key opens the pinned stable documentation. Actions run after the palette closes.
- The palette's Shortcut button provides a separate persistent binding or menu-only operation, preserving the legacy Settings.xml schema. Existing assignments are checked for conflicts; an occupied default Ctrl+Shift+K is left with its original command. Media-dependent named actions and unavailable menu commands are disabled where their context is absent. The classic window resizes without hiding footer controls.
- Validation: actual main-window execution of an unassigned next-line command, ordinary assigned-key routing, merge/undo with text and actors restored, conflict rejection and shortcut persistence; ranking, initials, group/key search, recent-history limits, disabled actions, no-match state, keyboard navigation, cancellation and Russian/English normal/minimum-size windows. Existing media/speech/translation/OCR regressions are also run. Paid API requests are not used. This increment remains local.

## Development snapshot — local 4.0.25.27

- Adapted stable 5.3 custom Beautify time codes profiles to the classic profile editor: Save as profile, load named entries alongside Default/Netflix/SDI, and delete individual custom profiles. Overwrite and deletion require confirmation. The separate, atomically written Classic profile library retains all timing fields, including hidden per-section shot-change behaviors, without changing the legacy Settings.xml schema. Explicitly saved library entries survive cancelling the current editor, matching stable 5.3.
- Profile editing now uses a working copy: presets, named profiles and Simple mode do not change the active engine profile until the parent editor's OK. Loading suppresses general-gap propagation and resets zone constraints before restoring values, preventing one profile from clamping another's smaller zones or overwriting independent gaps.
- Validation: full-value JSON round trips, Unicode/case-insensitive names, overwrite/deletion, backup files, corrupt-library preservation, named entries in the actual Russian/English classic windows, wide/narrow zone switching, hidden behaviors, cancellation and Simple-mode isolation. A synthetic subtitle verifies actual timing changes with its text and original source retained. This increment remains local; paid services are not used.

## Development snapshot — local 4.0.25.26

- Routed both startup and Help-menu update checks to stable releases of BrainDeLook/subtitleedit-classic. Download opens the matching Classic release; version normalization avoids offering an older published installer over a newer local build. Drafts, prereleases and invalid version tags are rejected. GitHub API rate limits use the same fork's public latest-stable redirect, validated before use; there is no upstream application-release fallback. Proxy settings are retained. Rate-limited checks show a release-notes link rather than API release-body text.
- Adapted stable 5.3 nOCR training additions to the classic window: checked font selection with a live preview, multiple integer sizes (10–200 px), and incremental training from an existing database. Training runs in the background. Stop allows an explicit save of learned glyphs; closing cancels without showing a save dialog. Existing databases are unchanged until Save, which preserves the previous version as a backup. The scrollable form keeps footer actions accessible at smaller sizes.
- Validation: real unauthenticated GitHub stable-channel check, simulated stable/draft/prerelease/error/foreign-redirect responses, version comparison, real Latin/Cyrillic multi-size training, incremental database retention, cancellation, backup/reload, preview rendering and minimum-size scrolling. Paid APIs are not used. This increment remains local and is not a new release.

## Development snapshot — local 4.0.25.25

- Adapted stable 5.3 AI review categories and filters, warnings for large rewrites (unchecked by default), editable suggestions and Select none. Selections persist when filtering/sorting; checked suggestions are counted across categories. Formatting tags and line breaks are validated again after manual edits.
- Main-window AI review applies checked fixes in separate passes without closing. Each successful pass uses the normal undo history and changes text only; timing, actors, styles and unchecked cues are retained. Applied proposals disappear, the next review uses the updated text, and stale source text rejects a pass before changing anything. Added the selected-lines context-menu entry.
- Added Play current using the selected suggestion's actual cue number, managed-server start/stop and a persisted request delay. Closing waits for active cancellation, stops preview playback and releases the review's managed model; Stop retains completed suggestions. Settings scroll above the results and footer actions wrap at smaller widths.
- Validation: actual main-window application and two separate Undo operations, category/warning filters, sorting, edited proposals, stale-source rejection, request pacing, stop/close cleanup and normal/minimum-width rendering. Native managed Qwen corrects a known English grammar error and passes server stop/restart/close checks. Paid API tests use simulated responses only. Playback callback routing is checked; arbitrary video/player combinations still need normal user testing. This increment remains local.

## Development snapshot — local 4.0.25.24

- Added the stable 5.3 advanced translation workflow for llama.cpp, Ollama and LM Studio to both ordinary translation and Batch Convert: numbered cue batches, bounded translated history, synopsis/context, glossary, formality and strict JSON-schema output with compatibility fallbacks. Cue numbers, completeness, duplicate keys, tags and optional line-break preservation are validated before applying a batch; invalid/echoed output retries once and then fails explicitly. Completion-only managed models are rejected with guidance to use the ordinary engine.
- Connected all seven previously adapted translators and the three advanced variants to classic Batch Convert. A separate Translation settings button reuses the existing provider settings and managed-model downloads. Language choices survive engine changes where supported, and missing local components open setup before conversion begins.
- Each queued file starts with fresh translation history. The modern batch path keeps Cancel responsive, forwards cancellation into requests, preserves cue metadata and does not return a partial file. Transport-stream translation failures now skip the failed track rather than writing untranslated content as a successful conversion.
- Validation: real Convert-button runs write two translated SRT files and write none after failed translations; mocked APIs cover schema fallbacks, malformed/missing/duplicate keys, tag/line-break loss, bounded history and cancellation without paid calls. Native managed Qwen CUDA 13 translates a two-cue batch to Russian. Classic dialogs were rendered and inspected. This increment is local and is not a new stable release.

## 4.0.25

### Local increment 4.0.25.23

- Matched per-request voice startup behavior to stable 5.3: Pocket/VibeVoice and per-line MOSS no longer receive a duplicate startup reference. Native MOSS output no longer includes the original reference sentence.
- Added stable Higgs Audio v3's single retry when sampling reaches max_tokens without EOC. A repeated failure remains an error; no incomplete WAV is written. The real synthesis path is also exercised with simulated first-failure/success and repeated-failure responses.
- Corrected the audio-only per-line capability list to thirteen engines: OmniVoice requires original transcripts for this workflow. Its transcript-conditioned two-reference test produces the intended target phrases; normal built-in/reference voice choices are retained.
- VibeVoice CUDA now uses the runtime's CPU reference-encoder path while keeping GPU synthesis. Tests with complete synthetic English/Russian references recover the intended phrases on CPU and this mixed path; a short synthetic reference still produces incorrect speech. Settings document this reference sensitivity. No guarantee of arbitrary-reference quality or voice similarity is implied.
- Native coverage: all seventeen Crisp ASR backends recovered the known synthetic English phrase (GigaAM used Russian), and all eight CrispEmbed choices recognized a known English bitmap. Supported per-line TTS backends were checked with two references and independent Parakeet recognition; CosyVoice retained a pronunciation error. Managed Qwen translation, source-matched grammar review, line breaks and context generation passed on CPU, Vulkan and CUDA. Google Cloud/OpenRouter/DashScope and other paid APIs used simulated responses only. These are small functional checks, not accuracy benchmarks or exhaustive quantization/hardware coverage.
- Native Faster-Whisper-XXL multilingual recognition retained English and Russian with explicit batched VAD and four-second chunks. The small model still made word errors; merged long segments can miss a short language switch. Application defaults remain aligned with stable 5.3.
- Fresh CI media tests provision a pinned, SHA-256-checked official MPV dependency and architecture-specific extraction libraries. Hosted runners use MPV's null output for real decode/clock/pause/seek tests because no sound device is present; local playback checks retain the normal output.
### Local increment 4.0.25.21

- Added a managed local llama.cpp server with the stable 5.3 model catalog, pinned b11553 CPU/Vulkan/CUDA 12/CUDA 13 runtime downloads and archive SHA-256 verification. Classic settings provide model download/import, a custom model folder, context/GPU controls and start/stop. Requests use an owned loopback-only server, reuse a loaded model and terminate the server on application exit. Model-specific template/thinking/sampling flags are retained.
- AI review/current-line assistance can use the managed local model. Added the full stable ASR-cleanup, machine-translation and SDH prompts, a separate persistent custom-template editor and context generation from bounded subtitle parts. Generated names/terms must occur in the source text; summaries merge into a synopsis. Review remains explicit, source-matched and undoable.
- Compatible translation gains editable prompt placeholders, terminology, formality and read-only recent context. The stable untranslated-source guard retries once at a higher temperature. Optional strict line-break preservation retries a drifted response before applying it and bypasses classic automatic rewrapping. Managed llama.cpp translation starts its configured model automatically; external servers remain supported.
- Google Cloud ASR v2 detects a transcript ending before 90% of a billed chunk longer than a minute, re-transcribes the tail once with a one-second overlap and restores absolute word times without duplicated overlap. Both remote objects and the local cut are cleaned. Impossible word offsets are filtered using billed/result bounds. Tests use simulated cloud responses and a real local FFmpeg cut, never paid calls.
- Local translation windows cancel active work before closing and dispose their provider clients. Shared download/start actions cannot run concurrently; managed-server settings retain readable controls at the minimum window size.
### Local increment 4.0.25.20

- MADLAD translation now opens its installation settings before starting when the model or selected runtime is missing. The classic model label shows the missing state; settings display installation status, the model path and approximate 2 GB download size. Cancelling setup leaves translation idle and cues untouched. Local translator errors show a concise message while full diagnostics remain in the log. Regression coverage exercises the real Translate button with a missing model and cancelled setup.

### Local increment 4.0.25.19

- Expanded audio-only per-line cloning from four to fourteen local backends: Breeze, Chatterbox, Confucius, CosyVoice, Dots, Fish, Higgs, IndexTTS, IndexTTS 2.5, MOSS, OmniVoice, Pocket, VibeVoice and VoxCPM. Temporary per-line references are explicitly marked; ordinary transcript-dependent references keep their validation. Pocket/VibeVoice and per-line MOSS/VoxCPM/CosyVoice switch references per request, with language-sensitive reloads where required.
- Added OpenRouter ASR, DashScope Qwen3 ASR and Google Cloud ASR v2 to the normal classic ASR selector. Google supports service-account JSON or authorized-user ADC, regional endpoints and optional dynamic batching; only owned temporary audio objects are deleted. Compatible ASR gains optional SSE streaming, completion checks and cancellation/deadline handling while reading responses.
- Added Tools → AI subtitle review and Current-line AI assistant using an existing OpenAI-compatible server. Review includes editable instructions, templates, terminology/context and checked suggestions. Applying changes preserves timing, actors and styles and enters normal undo history. Sorting suggestions does not change which checked edit is applied. The application does not download or manage a chat-model server in this increment.
- Added seven translation adapters: OpenAI-compatible, llama.cpp, NVIDIA, API Route, Perplexity Responses, Lara and local CrispASR MADLAD. Compatible chat translation retains recent read-only context and retries transient/unsupported-parameter responses. MADLAD offers its published 3B q4 model download and exact 419-language token catalog; Lara uses signed requests and its stable language list. Provider settings reuse classic controls and Windows-user-encrypted API keys.
- Added bitmap OCR choices Google Lens Sharp, Mistral OCR, CrispEmbed (eight GGUF choices) and llama.cpp / compatible Vision. CrispEmbed runtime/model downloads are available from Settings; Google Lens needs no local model. These choices reuse the classic bitmap OCR correction/dictionary workflow. The stable Lens visual reading-order correction and isolated-dialogue-dash repair are included.
- Validation: native Pocket/VoxCPM/CosyVoice cloning used two different English/Russian reference recordings without model reload between cues; independent ASR checked all six outputs, with a pronunciation error in the second CosyVoice output. Native MADLAD English→Russian/Japanese, CrispEmbed PP-OCRv6 and live Google Lens on synthetic text passed. Cloud/paid ASR, AI review, translators and Mistral protocol checks used simulated responses; no paid requests were made. Actual local HTTP ASR, SSE completion, source-preserving AI apply, engine selectors and settings-layout regressions passed. The other CrispEmbed models and remaining newly expanded cloning engines have not all received native model-specific tests.


### Earlier local increments

- Exposed all 17 stable v5.3 Crisp ASR backends in the classic selector, including Canary, SenseVoice, Cohere, FireRed-ASR, FunASR, GLM-ASR, Granite, Kyutai, Mega-ASR, MOSS diarization, OmniASR and Ark-ASR. Their existing language/model catalogs and on-demand downloads are reused. Forced aligners are filtered by the selected language, including ISO-639-3/script tags, so switching from English/Russian cannot retain an incompatible aligner for Japanese.
- Added anime-whisper (`anime.ja`) to Faster-Whisper-XXL, CTranslate2 and modern WhisperX. Downloads include the Japanese distilled checkpoint's required 128-band preprocessor settings; incompatible alignment heads are repaired atomically with an original-config backup. WhisperX suppresses verbose transcript printing to avoid Japanese console-encoding crashes on Russian Windows. This model only transcribes Japanese. Faster-Whisper-XXL also gains **Multilingual (per segment)**; automatic detection remains available separately, and explicit custom multilingual arguments are preserved.
- Validated all 17 backend selections and generated commands, language/aligner filtering, anime config repair and XXL language arguments. Native CUDA 13 tests cover Canary English/Russian and SenseVoice English/Japanese execution. Native CPU WhisperX anime inference was checked against known Japanese dialogue phrases after fixing preprocessing and console encoding; this is not an accuracy benchmark. The remaining newly exposed backends and mixed-language XXL inference still need native model-specific validation. Paid services were not called.

- Clarified the legacy ASR entry as OpenAI Python (local whisper.exe), separate from OpenAI-compatible / vLLM. Selecting Python no longer opens an executable picker or prevents switching to the API engine. The executable is requested only when starting local Python recognition; cancelling that picker leaves the engine selection intact. A regression test switches Python → API and opens server settings without installing Whisper.

- Added OpenAI-compatible / vLLM to the classic ASR engine selector, including selected-line and batch workflows. Advanced settings provide a server URL or full transcription endpoint, model, optional Windows-user-encrypted bearer key, prompt, chunk duration and per-request timeout. Audio is uploaded as bounded mono WAV chunks; segment or word timestamps retain their full-file offsets. Servers rejecting verbose_json are retried with plain JSON, whose sentence times are explicitly estimated. Cancellation removes temporary clips; HTTP errors omit provider response bodies and credentials. Protocol, real loopback HTTP and classic layout tests passed without paid requests. Live commercial providers and a real vLLM model were not tested; streaming is not included in this local increment.

- Added audio-only per-line cloning for Fish, Higgs, IndexTTS 2.5 and Breeze through the classic Voices from video dialog. Original subtitle files are optional for these per-request engines; translated target text is never used as a reference transcript. Other engines retain their original-transcript requirement. The selected video's audio track supplies a separate reference for each spoken cue, retained in speech sessions and cleaned from the temporary voice library after generation. Short references expand only into available gaps and are padded to at least one second. The classic options panel wraps without clipping. Real Higgs synthesis with separate English/Russian references passed independent ASR checks without reloading the model; legacy cast and portable session regressions also passed.

- Removed duplicate audio-track prompts when dropping video onto the main waveform. The named editor picker is used once, and the selected track is passed into video opening and waveform generation. Manual waveform creation reuses the current editor track; standalone waveform dialogs retain their own picker. A real drag-drop handler test covers the reported two-language MKV with automatic waveform generation disabled.

- Fixed multi-audio video opening in the classic editor: opening a new local video now offers its named audio tracks before replacing the current video. MPV applies the chosen audio ordinal after file loading, without caching an early empty track list or assuming native IDs are ordinal plus one. Automatic waveforms extract the selected track into a track-specific cache; switching to an uncached track rebuilds it. Obsolete background waveform results cannot replace the current selection. Native MPV and main-window tests cover the reported Turkish/English MKV, existing subtitles, menu switching, independent caches, rapid changes and cancellation.

- Added Create voice reference to the main waveform context menu, adapting stable v5.3's clone-from-line shortcut. A subtitle or free selection opens classic voice import with its exact range and current audio track. Subtitle text is stripped of formatting and the actor suggests the voice name; free selections leave the transcript blank for editing or ASR. References enter the shared voice library after explicit import and permission. Unsupported ranges are disabled rather than silently shortened. Real two-track extraction/import tests verify the selected stream, interval and unchanged source cue.

- Added a voice-reference waveform to the classic voice manager, with zoom, scroll and MPV playback from the clicked position. Reference timing is read-only; switching voices cancels obsolete waveform loads. Toolbar rows grow with their contents, and waveform time labels avoid overlapping.
- Added Transcribe reference to the voice manager and voice import. Both reuse the normal ASR dialog and selected engine. Import recognizes only the chosen 1–30 second source range; results remain editable and are saved/imported only through the existing explicit actions. Empty results preserve the previous transcript, and voice permission remains required for import. Tests cover real extraction/playback, mocked ASR dialog results, cancellation, rapid selection and classic layout. No paid ASR requests were made.

- Added the stable v5.3 ElevenLabs v4 Turbo, v4 and v3 choices, with model-specific language catalogs. Legacy models enable SSML parsing for explicit break tags; v3/v4 translate them to expressive pause tags. V3 uses the dialogue endpoint and top-level language/stability, omitting unsupported speed/similarity. Request cancellation is supported; API failures no longer echo subtitle text or credentials. Validation uses an in-process HTTP handler with no paid calls.
- Added Import voice for Piper: choose an ONNX model with its adjacent ONNX JSON config. Local custom pairs appear in the normal voice selector and remain available after reopening. Import validates configs, stages both files and preserves existing voices on name collisions. Piper writes to a unique job output instead of a shared out.wav and stops its own process on cancellation. Imported English and Russian voices were synthesized locally and independently transcribed for verification.

- Burn-in audio selection now displays each track's language, embedded title and codec/channel details. The checkbox list spans the audio group below its encoding settings, with complete metadata available in tooltips. Input stream order and checked-track mapping remain unchanged. Verified named Unicode tracks, the reported Turkish/English MKV, classic layout bounds and a real English-only stereo hard-sub export.

- Ported the stable v5.3 selected-lines ASR workflow to the classic speech window. Modern Crisp ASR, Qwen3 ASR CPP, Whisper CPP Vulkan and standalone WhisperX are available alongside legacy Whisper choices. Selected lines keep their existing timing, actor/style metadata and identity; only explicitly applied successful text is changed. Unselected and failed lines remain untouched, including the original-text column.
- Added per-line result/error status, Apply transcribed lines and Retry failed lines. Successful results survive other clips failing, empty transcripts and cancellation; retry excludes completed clips. Each attempt uses an isolated job directory, preventing stale transcripts from being read on retries. A single long clip can still use the explicit context-menu command for segmentation with new timings. Already-demuxed clips use their own first audio stream instead of the video's stream index.
- Validated partial failures, retries, empty results, cancellation, metadata retention, classic layout and real Russian/English Parakeet CUDA 13 transcription. Paid API validation continues to use local protocol tests without paid requests.

- Added a selected-clip waveform to classic speech review, with subtitle timeline labels, overrun coloring, draggable start/end boundaries, zoom/scroll and MPV playback from the clicked audio position. Moving the start shifts the cue and generated clip together; changing the end never trims or stretches the audio.
- Added Fit end to audio and Reset timing, matching stable v5.3 behavior. Fit uses the actual generated clip duration after speed adjustment; reset restores both times captured when review opened. Timing changes are retained in session exports and used by final audio assembly. Waveform loading runs in the background and cancels safely when switching rows or closing review.

- Added portable speech sessions using the stable v5.3 `SubtitleEditTts.json` schema plus Classic cue metadata. Export stores audio and clone references alongside the JSON in the chosen folder; engine/model/voice/instruction, timing, inclusion flags, actors and ASS metadata survive import. Unselected and original-only cues remain on the timeline. Credentials and provider secrets are never exported.
- Imported sessions can be reviewed and assembled from their saved audio without synthesizing every line again. Individual regeneration uses the saved per-line engine and voice, including distinct settings for lines sharing an actor. Session-specific casts do not overwrite the default cast. Imported reference copies are removed when the speech window closes; their portable originals remain in the session folder.
- Added current-review take history, including intermediate successful regenerations. Previous audio, text, voice, model/instructions and speed can be previewed and restored. History is intentionally not included in session exports, matching stable v5.3.
- Session export commits metadata only after assets are copied, preserves previous exports on failure/cancellation and avoids overwriting files still used by takes. Import validates assets and relative paths. Tests cover moving the folder, clone-reference cleanup, unchecked actors, ASS metadata, assembly without synthesis, restored regeneration and classic toolbar bounds. Fixed online-engine buttons being clipped when imported actors expand the window.


- Completed the enabled stable v5.3.0 Windows TTS catalog with Edge TTS, Mistral Speech, Google Cloud Speech and Zonos (CrispASR). An automated audit checks all 30 enabled implementations; legacy extras and experimental F5 remain separate. Removed a duplicate Tortoise selector entry.
- Added classic settings, voice refresh, actor assignment, regeneration, live playback, cancellation and WAV normalization for the three online engines. Edge installs edge-tts 7.3.1 in an isolated Python environment and exposes rate/pitch/volume. Mistral stores its API key encrypted for the current Windows user. Google authenticates using a service-account JSON file and caches OAuth tokens; three-letter language tags are preserved. Failed refreshes retain the previous voice catalog; provider errors do not expose response bodies.
- Added verified Zonos Q8/DAC models and automatic local extraction of the pinned official eSpeak NG 1.52.0 package, with its GPL license/source notice. No Windows MSI installation or custom actions are executed. The backend offers one fixed voice, no cloning, and restarts on target-language changes. The shared local catalog now has 20 engines and 51 bundles.
- Validation: real Edge installation, voice discovery, English/Russian synthesis and cancellation; real Zonos English/Japanese synthesis, language changes and cancellation. Independent ASR recovered the English Zonos and both Edge test sentences. Google/Mistral authorization, request/response handling and audio normalization passed simulated HTTP tests; paid live synthesis was not tested. Classic settings/layout, all-30 catalog coverage and the existing media/speech regressions passed.


- Added the remaining requested stable v5.3 local TTS engines: Kokoro, experimental F5-TTS, Pocket TTS, VibeVoice, IndexTTS 1.5 (CrispASR), Dots-TTS, Confucius4, MOSS-TTS and both OmniVoice runtimes. The shared local catalog had 19 engines and 50 pinned model bundles after that addition. Kokoro and standalone OmniVoice install their exact upstream-pinned Windows runtimes with SHA-256 verification.
- Adapted per-engine startup/request protocols, reference sample rates, language checkpoints, companion models, Confucius/Dots ODE steps and standalone OmniVoice Default-voice instructions to classic forms. Standalone text is delivered through UTF-8 stdin; generated files use the existing output/review path. Preset-only engines ignore per-line cloning references.
- Compatible cloning engines accept reference recordings without a transcript. The voice manager, trimming and ZIP import/export preserve those references; engines requiring transcripts filter them out and retain strict validation. Voice permission checks remain in place.

- Fixed live TTS playback stopping immediately after MPV loaded a speech clip. Playback now waits for the file-loaded pause to finish before starting speech; native checks verify actual position advancement, repeated clips and pause/resume.

- Added Fish Audio S2 Pro, IndexTTS 2.5, Higgs Audio v3, FireRedTTS3, KugelAudio and Breeze TTS 2 from stable v5.3.0. Their shared audio.cpp runtime offers CPU, Vulkan and CUDA builds with pinned archive checksums; twelve model choices download on demand with size/SHA-256 checks. Existing classic voice references, actor casts, review and export are reused. Fish/Higgs/Index/Breeze retain their separate first-download license acceptance.
- IndexTTS exposes its supported language choices, emotion and duration control. FireRed uses the mandatory language tag, exact reference transcript and clone task. Higgs/FireRed reference copies receive the stable fade/silence-tail preparation. Kugel is preset-only; Breeze offers English/Chinese presets/design instructions and reference cloning.
- Speech settings remain open while selecting or editing subtitles in the main editor. Playback starts at the live selection, unchanged preparation refreshes from main-window edits, and conflicting preparation changes cannot overwrite newer edits. Closing cancels active speech work and waits for cleanup.
- Play with speech from the selected main-window line, using the current engine or actor cast. Three-line lookahead follows the video, with pause/resume, seek handling, volume ducking, capped speed-up and waiting for delayed speech. Temporary clips and owned engines are cleaned up on stop.
- Ported the stable nOCR matcher: best candidate selection, exact-size indexing, content/parameter-aware match caches with mutation invalidation, expanded-glyph neighbour checks, small-glyph safeguards, italic retry and Cyrillic case/composition handling. The classic bitmap adapter retains V2 database compatibility and adapts relative word-spacing/baseline detection.
- nOCR training uses the stable font trainer and discriminative glyph lines, with Random, SkeletonDistance and EdgeHough choices in the classic training/character windows. Train from subtitle text or a custom character set, with merged combinations, bold/italic and cancellation. Saving a database keeps a previous-file backup.

Native checks additionally cover the default model of all ten remaining catalog additions on Windows/NVIDIA: English synthesis, cancellation and output cleanup; Russian synthesis with reference switching for Confucius, MOSS and both OmniVoice runtimes; OmniVoice Default-voice switching and standalone whisper instructions. Kokoro used its CPU runtime, standalone OmniVoice used CUDA and the other added engines used the shared CrispASR CUDA 13 runtime. Real mixed OmniVoice/Pocket actor generation preserves unchecked actors. Protocol/layout checks cover all 50 model bundles, companion staging, UTF-8 stdin and transcript-free voice-pack round trips. Other quantizations and compute variants have narrower native coverage. F5 remains experimental and slow; Russian is not supported by every model.

Native CUDA checks cover all six new default TTS models. Independent ASR recovered the English test sentence from all six and Russian from Fish, Higgs, Kugel and FireRed with a Russian reference. FireRed cross-language cloning was poor with an English reference; prefer a same-language reference. IndexTTS does not advertise Russian; Breeze supports English/Chinese. Other quantizations/backends have narrower native coverage. Fifty adapted stable nOCR cases and separate Russian/English training round trips passed. Playback checks include real muted MPV clip transitions and scheduling/cancellation tests. This preview remains local; no release has been published.

## 4.0.24

- Speech recognition: selectable Silero, FireRedVAD, Whisper-VAD and WebRTC; optional Mel-Band RoFormer speech isolation; Sortformer speaker detection in the ordinary ASR window. Crisp-only flags stay disabled for other runtimes. Postprocessing and duplicate removal respect speaker changes; diarized batch output uses ASS to retain actors.
- Added stable v5.3 Parakeet Ultra, Phonon-2 and additional Japanese Parakeet/Reazon models, Voxtral F16 and Index-Echo with its matching decoder. New model bundles carry pinned sizes and SHA-256 hashes. Phonon-2 is English-only; Index-Echo translates Chinese speech into English, Japanese or Spanish, preserving bilingual cue timing while discarding the original-language line.
- Time-code review now contains synchronized original/proposed waveforms. Drag cue boundaries or whole cues, zoom, listen and reset a selected cue. Manual edits mark the cue for selective application; source time codes remain unchanged until Apply, with the existing main-window undo path retained.
- Added twelve language-specific wav2vec2 forced aligners alongside Canary/Qwen. Language-aware ordering and guards avoid selecting an aligner for the wrong language. Speech checks prefer an installed Parakeet Ultra model when available.
- Validation includes native CUDA 13 Russian/English ASR, all four VAD families, ordinary Sortformer labels, speech isolation, English Phonon/Voxtral, Chinese-to-English Index-Echo, English wav2vec2 and Russian Canary alignment. Waveform tests cover repeated mouse moves, grid synchronization, invalid ranges and selective application. Other quantizations and languages have narrower native coverage; diarization can still merge speakers and separation can leave artifacts.

This stable release includes the normal Windows installer and preserves the classic Windows Forms interface. Engines and model weights download on demand.

## 4.0.23

- Added CosyVoice 3, VoxCPM 2 and Chatterbox from stable v5.3.0. Ten model choices include CosyVoice RL variants and Chatterbox Base/F16/Q4_K/Turbo. Model bundles download through the classic interface with pinned sizes and SHA-256 checks; all CosyVoice companion files are staged together.
- These engines share the reference-voice library, support actor-specific casts and audio-review regeneration, and can use original subtitle references for per-line cloning. CosyVoice also exposes eight presets. Chatterbox Turbo is restricted to English; VoxCPM infers the language from text. Compute, model, reference language and voice preferences persist separately for each engine.
- Native CUDA 13 checks covered Russian and English synthesis with the default model of all three engines, CosyVoice preset switching and cancellation. Independent GigaAM/Parakeet checks recovered all six test sentences. Mixed casts with Supertonic and actor-specific regeneration passed for all three engines; VoxCPM per-line cloning and temporary-reference cleanup passed. Other model quantizations and compute variants have not received the same native coverage.
- Fixed burn-in quality hints overlapping the CQ input and moved the total-bitrate explanation into its own bounded row.
- Cast settings persist each actor's engine, voice, model, language and instructions. Qwen3/Supertonic/API casts can be mixed with the existing engines; audio review regenerates each actor through the correct engine. Voice-name tags can be moved into speech-session actor metadata without removing them from the editor text.
- Clone voices from video using Sortformer speaker labels or existing subtitle actors. Review actor names and exact reference transcripts before importing. Per-line Qwen3 cloning uses original-language subtitle text, with temporary references cleaned after synthesis.
- Voice manager: edit names/transcripts, trim a reference into a new copy, import/export voice packs, copy references to another engine's folder and download the stable upstream voice packs. Attribution is retained where supplied.
- Qwen3 VoiceDesign and Sidon reference restoration use the stable v5.3 model/runtime definitions, validated downloads and cancellable local processing.

Native checks covered mixed Qwen3/Supertonic casts, actor-specific regeneration/cancellation, Russian/English VoiceDesign, cross-language per-line cloning, Sidon CPU restoration and an official English voice-pack download/import. Independent ASR recovered the generated test sentences. Sortformer ran successfully but merged two short synthetic voices into one in the test fixture; automatic speaker results require review. Existing subtitle actors offer a direct alternative. Paid cloud-provider synthesis was not exercised.

This stable release preserves the classic Windows Forms interface and includes the normal Windows installer. Engines and model weights download on demand; large model files are not bundled with the installer.

## 4.0.22

Feature ports are based on the stable upstream v5.3.0 tag. This release preserves the classic Windows Forms interface.

- Burn-in: half side-by-side / top-bottom 3D subtitles with depth adjustment and a rendered preview; current NVENC presets and migration of legacy low-latency/lossless presets. The ordinary player does not composite 3D overlays: use the Preview button.
- Speech generation: Supertonic-3 with ten preset voices, 31 languages and speed control; OpenAI-compatible TTS for OpenAI, OpenRouter or a custom endpoint, separate provider settings, MP3/PCM fallback and protected API-key storage on Windows.
- Prepare speech: review continuation merges and silence-only annotations before generation. Actor changes, dialogue dashes and long pauses prevent merges. Annotation text remains in the subtitles; editor changes can be undone.
- Fixed the Russian pixel-format dropdown extending outside the burn-in video column.
- Actor selection: explicit checkboxes limit synthesis and audio review to the selected actors. In selective removal mode, unselected and unnamed actors retain their original audio in video exports. Speech removal is restricted to generated cue intervals, with short internal fades; overlapping unselected actor intervals remain original because timing alone cannot separate simultaneous voices.
- Selective dubbing supports the newer FFmpeg file-argument syntax, with a fallback for older builds.
- Dubbing settings now offer a persisted choice between removing all original speech and removing only selected actors' generated cue intervals. Actor selection for synthesis remains independent; existing settings retain selective removal.
- Dubbing: remove original speech with HTDemucs or Mel-Band RoFormer and mix the remaining music/effects with generated speech. Models download on first use. Video muxing remains cancellable; MP4 uses AAC by default and preserves edit-list timing.
- Improve time codes: Canary/Qwen forced alignment, independent Parakeet word checks, rough synchronization, neighbouring-line safeguards, editable old/new proposals, selective application and optional frame snapping. Preview proposed positions in the main player. Positioned signs, comments and music cues are excluded from speech alignment.
- OCR: Find/Replace with regular expressions, whole-word search and undo; stable upstream CrispEmbed builds (CPU 0.17.12, GPU 0.17.11), Romanian/Croatian correction rules and the Cyrillic nOCR database. nOCR optimization uses the v5.3 pruning algorithm with the classic bitmap/line adapters, previews the reduction and backs up the original file.
- Retained the local speech-ending fix: relative silence thresholds and no unconditional 100 ms cuts from either end.

Validation covers real Russian/English Supertonic and Qwen synthesis, permitted synthetic-reference cloning, independent ASR checks, both native speech-removal models, real forced alignment, 3D/NVENC exports, API protocol/PCM/cancellation tests without paid requests, OCR/nOCR algorithms and classic forms. On the compressed Russian movie crop, GLM made the same spelling errors as the old runtime; this update does not guarantee error-free recognition. Separation can leave residual voices or remove parts of the background; long CPU jobs can be slow.

The full v5 catalog, voice-pack manager, Sidon reference cleaning and automatic per-line voice cloning are not included in this release.

## 4.0.21

Subtitle Edit Classic 4.0.21 brings video OCR and Qwen3 speech generation from stable Subtitle Edit 5.2.0 into the classic Windows Forms interface.

- Extract burned-in subtitles with Paddle OCR or CrispEmbed: GLM-OCR, DeepSeek-OCR-2 and PP-OCRv6. Includes crop selection, frame testing, editable cues, grouping, timing refinement and English/Russian OCR correction tables.
- Generate local speech with Qwen3 TTS CustomVoice or Voice clone. Nine preset speakers, explicit language selection, imported audio/video references, reference normalization and matching transcripts are supported. Engines and models can be downloaded from the interface.
- Choose the destination for the finished WAV or dubbed video before generation. The folder is remembered; temporary render jobs are cleaned up after completion or cancellation.
- Fixed OCR scrolling and clipped crop buttons. Fixed ASS burn-in motion effects moving text outside the script canvas when the video and ASS resolutions differ.
- Preserved existing speech recognition, classic panels, hard-subtitle features and the MP4/AAC timing fix for Adobe Audition.

Validation includes Russian/English OCR and TTS, native process cancellation, timed audio mixing, export replacement and cleanup, and an actual burned-in video sample. Independent speech recognition confirmed generated test sentences. Installer CI checks startup, packaged translations, speech/model scrolling, a clean ASR engine download, OCR algorithms/layout, TTS layout/export and the ASS canvas regression.

For cloning, the transcript must exactly match the selected reference recording. Use a clear single-speaker sample and confirm permission in the import dialog. Cloning validation used a permitted synthetic reference; voice similarity on arbitrary recordings is not guaranteed. Automatic per-line speaker cloning, VoiceDesign and the full v5 engine catalog are not included. The existing Russian WhisperX external-alignment limitation remains: disable word alignment when its provider is unavailable.

Download **SubtitleEdit-Classic-4.0.21-Setup.exe**, the normal Windows installer. Large OCR/TTS/ASR models are downloaded separately and are not bundled. SHA256SUMS.txt contains the installer checksum.


## 4.0.20

- Added local Crisp ASR, Qwen3 ASR CPP, Whisper CPP Vulkan and standalone WhisperX CPU routes, with runtime/model downloads from the Classic interface.
- Improved word-timed cue segmentation, optional VAD/retry, cancellation, quality reporting and model-list scrolling.

## 4.0.19

- Expanded hard-subtitle export with container/audio-codec choices, text effects, logo and Blu-ray SUP overlays, audio-only input and target-size encoding.
- Fixed progress/footer overlap and redundant video-surface resizing.

## Earlier fork changes

- Established the separate Classic installer identity while retaining the Windows Forms interface and legacy editing workflows.
- Enabled MP4 edit lists for hard-subtitle exports to account for AAC encoder delay without stretching the first video sample. The reported Adobe Audition playback issue is documented in [upstream issue #15992](https://github.com/SubtitleEdit/subtitleedit/issues/15992).
