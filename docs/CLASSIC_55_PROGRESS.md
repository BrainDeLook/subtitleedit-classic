# Classic 5.5 integration progress

Local **4.0.29.22** targets upstream **v5.5.0-rc3**, `9ca69c0`. See the [RC3 check guide](CLASSIC_55_RC3_CHECK.ru.md).

Local **4.0.29.21** completes the follow-up for cue seeking, dubbing commands, named speech post-processing profiles, plugin updates and encoding warning preferences. The **4.0.29.20** integration targets upstream **v5.5.0-rc2**, `cb72fc44414f6a9370c1066b0077b74d80e63266`, including beta21 and RC1. See the [Classic changelog](../CLASSIC_CHANGELOG.md), [RC2 check guide](CLASSIC_55_RC2_CHECK.ru.md) and [RC1 check guide](CLASSIC_55_RC1_CHECK.ru.md). Dubbing is available in a WinForms workspace with Classic audio review and export. The macOS title indicator and the Linux fcitx correction apply to their respective platforms.

Local 4.0.29.19 targeted upstream **v5.5.0-beta20**, `77d84126448cedea8727ce400c94c5724dcde56e`. See the [beta20 check guide](CLASSIC_55_BETA20_CHECK.ru.md). Classic keeps the WinForms review layout. The macOS hidden-file flag during CLI overwrite applies to upstream.

Local 4.0.29.18 targeted upstream **v5.5.0-beta19**, `0b33dbb737f716a9324ca28feccddcc384a7ac47`. See the [beta19 check guide](CLASSIC_55_BETA19_CHECK.ru.md). Windows Classic uses standalone FFmpeg 9.1 and displays original-only cues on the track timeline. The WinForms import dialog updates the preview synchronously before confirming the import.

Local 4.0.29.17 targeted upstream **v5.5.0-beta18**, `f83faa7b944411d986af55a43b38121374c55106`. See the [beta18 check guide](CLASSIC_55_BETA18_CHECK.ru.md). The Avalonia update and platform-specific macOS and Linux fixes apply to upstream.

Local 4.0.29.16 targeted upstream **v5.5.0-beta17**, `15ef0417443a7ffc7268da763034481b67f6c36e`. See the [beta17 check guide](CLASSIC_55_BETA17_CHECK.ru.md). Classic and Pastel are available as optional empty-panel backgrounds. The Rapid-MLX instructions concern a compatible server running on Apple Silicon.

Local 4.0.29.15 targeted upstream **v5.5.0-beta16**, `74f79e69a8becae99172d030694068efc19ee5c2`. See the [beta16 check guide](CLASSIC_55_BETA16_CHECK.ru.md). The macOS window conventions and the Linux/macOS Samba fast path apply to their respective upstream platforms. The accessibility review adapts control names, focus and shortcuts to WinForms.

Local 4.0.29.13 targeted upstream **v5.5.0-beta15**, `5eed7d953e6ed9089d0efb0aded42551180bf4fe`. See the [beta15 check guide](CLASSIC_55_BETA15_CHECK.ru.md). The Crisp ASR CUDA warning applies to Linux. The upstream FFmpeg path fix concerns Avalonia's Apply-then-OK workflow. Classic's Windows Settings saves the edited or discovered FFmpeg path on OK.

Local 4.0.29.12 pinned upstream **v5.5.0-beta14**, `5877c63283f5648e38fa8c9c4da010a59eb29da4`. See the [beta14 check guide](CLASSIC_55_BETA14_CHECK.ru.md). Classic uses the native mpv window, whose initialization failures enter the existing player recovery flow. The upstream Metal fullscreen and Avalonia OpenGL attachment fixes apply to different renderers. Fluent 2 control borders and the animated About window are Avalonia UI changes. Classic settings layout import reads panel geometry from a Classic Settings XML file.

Local 4.0.29.11 pinned upstream **v5.5.0-beta13**, `130ca0e7d791375b49144db34767b8a36d7b817e`. See the [beta13 check guide](CLASSIC_55_BETA13_CHECK.ru.md). Classic keeps its WinForms interface and full-row selection. The Avalonia Fluent 2 update and ProPainter Metal progress changes are upstream platform changes. Classic keeps the Windows CPU ProPainter package and its native review timeline.

The preceding local 4.0.29.10 covered the combined beta11 and beta12 changes, pinned to `dfecc1c41317161ef9f652dbce46ce5afb8b14d6`. See the [combined check guide](CLASSIC_55_BETA11_12_CHECK.ru.md). The ProPainter stream protocol is covered with a local fixture, independently of model inference.

The prior beta10 target was 4.0.29.8, pinned to `842f40b999bf359ad6816a12f9a426f0b661eadb`. Its [fixed plan](CLASSIC_55_BETA10_PLAN.md), [completion record](CLASSIC_55_BETA10_COMPLETION.md) and [check guide](CLASSIC_55_BETA10_CHECK.ru.md) document the previous round. The 4.0.29.9 timeline scrollbar is included in the current target.

Windows Forms Classic, existing commands and grouped menus remain. The separate [beta9 fixed scope](CLASSIC_55_BETA9_PLAN.md) was implemented in 4.0.29.5 and subsequently received local usability corrections through 4.0.29.7. Its [completion record](CLASSIC_55_BETA9_COMPLETION.md), the [native interface review](CLASSIC_55_INTERFACE_REVIEW.md) and detailed beta1–beta8 evidence below remain historical. Stable publication remains on hold while upstream is beta.

## Fixed scope

The work follows the 16 November plan: upstream 5.5.0 beta1–beta7 and main snapshot `031e57ebc7ed15dd716538ec12e70cc629a15964`, compared with 5.4.0 (`57273b24c6a107eef8d2ec995bb6ea01f351434f`). The planning inventory contains 148 changelog entries and 504 commits, including intermediate fixes and translations; these are not counts of missing features. At the user's request, [beta8 was added explicitly](CLASSIC_55_BETA8_SCOPE.md), fixing the new boundary at `21becdbcbe401816dd8c4958e01e7444854dbd99`. Later main commits are outside this batch.

The [item-by-item audit](UPSTREAM_5_5_AUDIT_ITEMS.json) resolves all 148 original records plus the eleven beta8 release entries to owning source, evidence and explicit differences. The original records comprise 101 integrations, 32 native equivalents, nine existing equivalents, three intentional Classic differences and three Windows-inapplicable platform changes. No implementation or mapping record remains pending within that fixed scope; this is not a claim of identical internal architecture or universal runtime acceptance.

## Included in this batch

| Area | Implemented behavior |
| --- | --- |
| Languages and encoding | Updated short-text/script-aware language detection, Chinese variants, Cyrillic/CJK/Western/Arabic-family heuristics and ANSI encoding detection. Read the complete stream and retain the UTF.Unknown detected encoding. |
| Subtitle timing | Round batch speed changes and assisted split boundaries to integral milliseconds. Parse SMPTE XML attributes and rational multipliers instead of searching fixed header strings. Validate shot-change proposals against the check's frame rate and reject invalid intervals. |
| WebVTT and EBU STL | Preserve italic style copies. Port final STL reader/writer fixes, including G2 symbols, long multi-block captions, alignment, row/color cleanup and header handling. Keep Classic's vertical-position API. |
| DVB teletext | Account for aligned PES data units and the PES header when calculating packet bandwidth. |
| D-Cinema | Offer standard rational EditRate values, validate custom values before saving settings, normalize invalid legacy values during export, and read equivalent rational rates. |
| Speech playback | Do not treat an early paused player state as the end of a clip. Retry playback and use duration/position before completion. Guard mpv commands until initialization succeeds and destroy a failed initialization context. |
| TTS export | Decode each speech clip to common PCM and mix only its occupied region. Write the base track once, retain overlaps, actor selection and silent rows, and extend the output for a late clip's tail. Cancellation cleans partial temporary output. |
| ASR catalog | Add Haas-ja, Granite Speech 5.0 and Qwen3 ForcedAligner Ultra. Pin CrispASR 0.8.54 and update Windows runtime SHA256 values. Auto VAD resolves to FireRed for Qwen3 and Silero otherwise; explicit choices remain effective. |
| Timing review | Previous/next unresolved result buttons and Shift+F7 / Shift+F8 skip accepted results and focus the next result requiring review. |
| OCR rules | Load conditional user regex rules, retain their category when editing/toggling/deleting, normalize escaped newlines, and handle legacy ANSI user files. Preserve known names/words before a dictionary-dependent replacement. |
| OCR editor | Show the dictionary condition, edit and preview it with the actual rule engine, and request the relevant spelling dictionary if absent. No automatic model or dictionary download. |
| File saving | Retain the actual format after joins and text-track MKV import. Use the same favorite-first ordering for the Save as picker and writer, including selected cues, source subtitles and split output. Match extensions to the active filter, preserving allowed alternatives. |
| Large time codes | Support up to 9999 hours in SRT, WebVTT, TTML, SSA and ASS, including clipboard and frame input. Keep ordinary two-digit hours outside editing. Warn about constrained formats in GUI saving and reject unsupported time ranges before Batch/CLI output. |
| Reference TTS | Add KugelAudio reference voices with the audio.cpp 0.9.5 model/encoder protocol and verified CPU/CUDA/Vulkan packages. Keep the selected clone engine when extracting video voices and retain clone choices after voice-list refresh. Voice deletion honors the confirmation setting. |
| TTS review | Wait for the loaded clip's actual ending before advancing, including a delayed player callback. Set useful initial focus in the native TTS dialogs. |
| Translation | Update llama.cpp to b12360 and the model lists. Merge validated custom request JSON, fit synopsis requests to context, preserve whole-cue italics/music markers, and handle malformed/shifted/CJK replies with bounded atomic retries. |
| Translation settings | Share regular/advanced CLI settings, aliases, optional local-server keys and keyless compatible requests with GUI/Batch. Explicit CLI options override settings files. Prompt diagnostics omit credentials. |
| Bilingual Batch | Export original and translation together, using two configurable independent ASS styles. Preserve source metadata and run timing/splitting before translation, with translated-text cleanup before the final merge. Include multiple target languages and TS subtitle paths. |
| ASS properties | Edit paired LayoutRes values and YCbCr Matrix without replacing unrelated headers or styles. Resample LayoutRes with the existing aspect-ratio rule; Cancel leaves the source untouched. |
| ASR workflow | Manage WhisperX installation/cache; preserve SMPTE timing for selected audio cuts; clean temporary clips; keep actors during active-word markup and CJK segmentation. Report completed batch files in a resizable list with full paths. |
| GPU choice | Show cached Windows GPU/driver capabilities and a compatible build hint without changing explicit user choices. CUDA 12 remains selectable. |
| Timing boundaries | Respect start-only/end-only retiming options at shot changes and retain the untouched boundary. |
| OCR runtimes | Pin CrispEmbed 0.17.20 for bitmap/video OCR and Tesseract 5.5.4. Verify Tesseract archives before extraction, retain traineddata and offer updates for older installations without renaming the data folder. |
| Burned-in removal | Complete native review window with editable intervals/regions, rectangles, original/mask/result preview, MI-GAN 512 streaming, black boxes, blur, delogo, ASS masks and transactional MKV export. Preserve audio, subtitle streams, attachments and chapters. Handle cancellation, truncated frames and modern FFmpeg filter scripts; download the optional AI model only through an explicit action. |
| ASS effects and SUP rendering | Marked active-word caption/reveal effects, pause behavior, premultiplied image reads, palette quantization and measured text canvas. Share the overlap compositor across native export, Batch and CLI; retain bitmap/forced associations while sorting a working copy. |
| Image layout and SD | PAL/NTSC 4:3 and 16:9 pixel aspect presets; native text-layout editor, RTL, alignment, background box and padding. Persist layout/export profiles and route the same options through GUI, Batch and CLI. Add independent ASS CLI `--layout-resolution:WxH`. |
| Tracks and original timing | Optional tracks above the waveform in applicable native layouts, stable playback cursor, bounded optional thumbnails and remembered real/empty waveform choice. Edit and shift original timing separately from translation, retain links after a drag, support Undo and per-file read-only/mismatched-line choices. |
| Optional QC panel | Review issues, navigate, apply safe fixes with Undo, list bookmarks, and edit/remove a selected ASS override block without replacing other tags. Keep the existing Classic editor and layouts. |
| Bookmarks and editor | Multiline notes, three configurable colors, waveform markers and persistence. Copy-text spacing preference, optional editable Actor box, formatting-preserving compare, combining-character selection, bounded font-color replacement, decimal CJK statistics and first-selected-line focus. |
| Settings, spelling and help | Search native labels, groups, choices and nested shortcut nodes. Optional theme-colored standard/new toolbar icons retain the original set when disabled. Remember native window geometry, support Enter in spelling, merge maintained dictionaries without discarding user entries, and provide three offline RU/EN F1 guides. |
| Track metadata and localization | Rich MP4 language/name/cue-count choice, TS/MKV forced/default details, per-format column captions, Teletext row/alignment editing, baseline alignment in Binary Edit, optional time-format status indicator, and embedded beta8 localization adapted to Classic XML. |

## Classic adaptations and acceptance

- QC is an optional native panel; Avalonia layout 14 is not substituted for the Classic editor. Tracks are available in layouts which display the waveform, including before audio analysis. Layouts intentionally hiding the waveform also hide these tracks.
- Original files with different cue counts remain intact. Matching cues appear in the main translation grid; all original cues can be reviewed on the separate tracks without inserting artificial blank translation cues.
- Classic retains bounded non-streaming translation HTTP requests (up to 32 cues) and recursive splitting rather than upstream's streaming governor. Request validation, context handling and result integrity are shared across GUI/Batch/CLI; internal transport/performance is not claimed identical.
- Windows Classic does not import macOS/Apple Silicon runtime packages, Linux Flatpak fixes, Avalonia-only styling or a .NET 10 migration. The forced-cue save command stays next to Save/Save as as the user requested.
- Remaining real-device acceptance concerns playback smoothness, the selected model's inference quality, vendor GPU execution and display/DPI behavior. These are separate from implementing the fixed source inventory; catalog entries and fake-backend protocol fixtures do not certify them. Paid API acceptance remains with users of those services.

## Verification boundaries

- Release GUI, core and CLI 4.0.29.4 compile for .NET Framework 4.8: zero errors, 300 existing warnings.
- The new native test suite covers language detection, SMPTE, STL, PCM overlap/clamping/tails, OCR persistence and dictionary conditions, D-Cinema output, catalog routing and an early-paused speech-player simulation.
- Final consolidated 5.5 run: **1,043 passed, zero failed** (`test-55-final.log`). Retained integration baseline on the final assemblies: **1,215 passed, zero failed** (`test-baseline-complete.log`). These suites overlap and are not counts of independent features. Existing atomic file-replacement tests run outside the restricted file sandbox because of security-metadata permissions. The earlier baseline file-replacement failure and voice-test multi-selection issue were investigated before these final green runs.
- An actual FFmpeg decode/resample feeds the PCM mixer. The OCR rule editor is opened in an isolated offscreen fixture, inspected through its controls and rendered to a bitmap.
- The earlier small CPU CrispASR runtime was checked with `--version`/`--help`: 0.8.53. The current 0.8.54 archive metadata/digests are pinned; this does not imply a new inference run. The actual audio.cpp 0.9.5 CPU server was launched and its health/model-loading protocol exercised without downloading a model.
- LayoutRes/Matrix properties preserve unrelated ASS headers and styles; resampling follows the existing aspect-ratio rule. Isolated native form fixtures cover layout and cancellation.
- Real FFmpeg exports exercise all three non-AI removal methods, two audio tracks, subtitle/attachment preservation and cancellation. A small RGB/mask backend fixture verifies MI-GAN stream framing, process cleanup and transactional output without downloading the neural model. Native control fixtures are rendered and inspected; track geometry is checked over repeated resizing in all twelve layouts.
- No paid API calls, large model downloads, physical DVD checks or installed-user-data changes are part of the automated checks. Native GPU/driver and real media playback remain manual acceptance boundaries. Package/install evidence is recorded separately from test execution.
- Eight additional native playback/cursor/drag checks passed on a 583-cue timeline. Three isolated installer scenarios passed: installation with backup, rollback, and rejection of a path outside the destination. Retained installed runtime dependencies match the build by SHA256; the local patch changes ten application files and retains settings, dictionaries and models.

See [manual checks](CLASSIC_55_CHECK.ru.md). Build/test logs and package hashes are saved in the local `work/upstream55-20261116` directory beside the checkout.

Run the batch suite after a Release build with `installer/Run-Classic55Tests.ps1 -FFmpeg <path-to-ffmpeg.exe>`. It uses an isolated output/data directory and does not install the application. Build command: `installer/Build-Classic54.ps1 -Revision 4 -NoRestore` after dependencies have been restored.
