# Classic update plan: upstream 5.5 beta9

Reviewed on 18 November 2026. **Implementation record for local 4.0.29.5.** All seven source blocks are integrated on top of the completed beta1–beta8 baseline. Final validation and installation evidence is recorded in [the completion record](CLASSIC_55_BETA9_COMPLETION.md). The sections below retain the original acceptance scope; they are not a claim that every external engine or interactive scenario has been exercised. Stable publication is on hold until upstream releases a stable version and the user authorizes publication again.

## Fixed boundary

- Starting point: beta8, `21becdbcbe401816dd8c4958e01e7444854dbd99`.
- New target: [5.5.0-beta9](https://github.com/SubtitleEdit/subtitleedit/releases/tag/v5.5.0-beta9), published on 18 November 2026 at 06:15:13 UTC (09:15:13 Moscow time).
- Target commit: `295bbace0db39af5b2b8ac51541e74422e5a4284`.
- [Fixed source comparison](https://github.com/SubtitleEdit/subtitleedit/compare/21becdbcbe401816dd8c4958e01e7444854dbd99...295bbace0db39af5b2b8ac51541e74422e5a4284): 57 commits, 116 changed paths and 18 release-note entries. Merge commits, tests, translations and reverted attempts are included in those counts; they are not counts of new features.
- [Machine-readable scope](UPSTREAM_5_5_BETA9_PLAN.json) assigns all 18 entries and all 116 changed paths to the work below. Changes not separately listed in the release notes are included explicitly.

Later main commits and later betas require a dated addendum. The existing [beta8 completion record](CLASSIC_55_COMPLETION.md) and its passing tests remain historical evidence for beta8, not proof that beta9 is integrated.

## Implementation order

Each block is completed across its relevant entry points before requesting user acceptance. Routine fixture checks run locally. Prepare one combined local update and one check guide after all blocks pass; retain the WinForms interface, existing commands and grouped menus. Do not call paid services or download large models for these checks.

### B9-01 — P0: one media timeline throughout the application

**Original finding (addressed below).** mpv used raw timestamps with `rebase-start-time=no`, while the Classic FFmpeg player combined a zero-based clock/seek with raw frame timestamps. Waveform extraction handled some Matroska audio delays but has no shared file-start conversion. Applying upstream's waveform padding alone would leave these players inconsistent.

**Complete change:**

1. Establish and document player-time versus FFmpeg-relative time for both players, including frame stepping. Parse/cache file start metadata once at the media boundary, keyed by file identity/version; pass the resulting typed offset to consumers. Preserve transport-stream behavior and avoid adding negative starts, URL offsets or track delay twice.
2. Route normal/speech-only waveform and spectrogram peaks, shot-change timestamps, cached TTS/removal waveforms and whole-file ASR results through that contract.
3. Convert FFmpeg seeks and ranges for screenshots, thumbnails, cutting, reference/audio clips, selected-line ASR, OCR frame preview/scanning/refinement and burned-in removal. Preserve the actual first extracted frame when an early range crosses the file start.
4. Apply the same contract to alignment WAV padding, burn-in/bitmap subtitle timing and removal masks. Selected-line ASR already has a range origin: do not add the file offset again when restoring clip times.

**Owning Classic code:** `ClassicFfmpegPlayer`, `LibMpvDynamic`, `AddWaveform`, `AddWaveformBatch`, `Main.ClassicAudioSelection`, `Main.ClassicWaveformModes`, `Main.ClassicWorkspace55`, speech runners/alignment, `ClassicVideoOcrPipeline`, `VideoOcrTimingRefiner`, `ClassicBurnedInRemoval` and its preview/export workers.

**Acceptance:** generate short media with a known frame, audio impulse and subtitle at a positive MPEG-PS start (for example +0.9 seconds). Check both players, stepping, waveform/spectrum, shot changes, screenshot, cut, ASR fixture, clone reference, OCR whole/early/late ranges, burn-in and removal masks against that same event. Include zero-start MKV, TS/M2TS and negative-start MP4 controls, nonzero audio-track delay and cache invalidation after replacing the file. No model inference is required for timestamp assertions.

### B9-02 — P0: safe preview, audio export and text round trips

**Complete change:**

- For temporary ASS preview, omit originally nonpositive-duration cues and keep a positive cue at least one centisecond after conversion. Work on copies; preserve editor objects, unknown/max end semantics and secondary subtitle state. Classic rounds rather than floors endpoints, so upstream's exact short-cue example is not sufficient to test our boundary.
- Resolve the effective audio encoder using the output container and **each selected source stream**. Incompatible audio under Copy uses AAC or another supported encoder; a deliberate encoder choice remains explicit. Cover MP4 Opus/Vorbis/FLAC as well as existing PCM/TrueHD/DTS guards, compatible MKV copy, batch jobs and Save As container changes. Show the effective choice and use it in target-size/bitrate calculations. This is a common-player compatibility policy, not a claim that MP4 technically cannot contain Opus.
- Preserve TTML/iTT color declared on a paragraph through its text and nested spans, and correct duplicate Effect separators. Sanitize commas in the ASS/SSA Effect field so metadata cannot shift into cue text; preserve unrelated metadata.
- Bring the short Arabic-script Windows-1256 detector ahead of misleading CJK/fallback guesses while retaining manual encoding selection and non-Arabic controls.

**Owning Classic code:** `VideoPlayerContainer.RefreshMpv`, `GenerateVideoWithHardSubs` and `.Classic`, `TimedText10`, `AdvancedSubStationAlpha`, `SubStationAlpha`, `LanguageAutoDetect`.

**Acceptance:** inspect/render a first preview cue beside tiny/zero/negative cues without changing the document; exercise Save/Open for TTML paragraph color and nested spans, ASS/SSA Effect values containing commas; use one-cue Arabic/Persian and short Urdu/Kurdish samples with uppercase Greek/Czech controls. Real FFmpeg/ffprobe fixtures verify actual AAC versus stream copy, selected multiple audio streams, audible output and target-size calculation.

### B9-03 — P1: advanced compatible translation and complete Batch settings

**Existing reusable behavior:** Classic already has atomic validated batches, context/history/synopsis, tag/line-break checks and bounded retries. Ollama/LM Studio URL/key/model settings already exist, as does model browsing in the advanced settings form. Keep these implementations.

**Complete change:**

- Add a distinct OpenAI-compatible advanced engine with saved endpoint/model/key and route it through ordinary translation, joint translation of selected rows, Batch and `seconv` engine aliases/settings/help. Empty optional model/key must work, including omitting an unspecified model from the request.
- Use the plain chat-completions protocol for a generic endpoint: no automatic llama.cpp-specific fields. Keep explicit advanced JSON options, cancellation, validation and atomic application. Do not import upstream's streaming transport solely for architectural parity; retain the documented bounded Classic transport.
- Detect token exhaustion accompanied by actual reasoning evidence. Allow the bounded larger-budget retry and reuse that budget for subsequent requests in the file. Respect an explicitly supplied token cap, handle a server rejecting the larger budget, and do not expand the budget for ordinary malformed/looping JSON. Report the provider's relevant reasoning field without exposing credentials.
- Route Generate with AI to the selected advanced engine using the values currently entered in the form. Keep Classic's independent per-engine settings rather than silently converting them into upstream's shared settings. Preserve sampling isolation between managed llama and generic endpoints.
- Complete accessible URL/key editing for the relevant regular Batch engines; requests must use the visible values. Add regular LM Studio model browsing with the entered URL/key, retain a chosen model and persist intentional model clearing. An empty LibreTranslate key clears a saved key in both ordinary and Batch settings. Avoid reimplementing settings that already save correctly.

**Owning Classic code:** `ClassicNewTranslator` and `.Advanced`, `ClassicAiClient` in `ClassicAiReview`, `ClassicServiceSettingsForm`, `ClassicTranslationCli`, `AutoTranslate`, `AutoTranslateSettings`, `BatchConvert.ClassicTranslation` and Batch model persistence.

**Acceptance:** a local strict HTTP fixture covers GUI/joint selection, Batch and CLI; optional model/key, unknown-field rejection, tags/schema/history/cancellation, reasoning versus non-reasoning exhaustion, user cap, refused retry and endpoint-specific generation. Reopen settings and verify URL/key/model persistence and deliberate clearing. Browse must reach the endpoint currently entered, rather than the last saved one. Paid API testing remains excluded.

### B9-04 — P1: nOCR recognition and preservation of learned data

**Complete change:**

- Integrate the final steep-italic matching, bounded de-skewing and contextual slash/letter challenges; preserve true slashes and real Scandinavian letters.
- Match composed marks, ogonek and stroked Polish letters; improve touching pairs and punctuation/baseline checks without inventing letter/digit splits. Update case references and the special height behavior of ø/Ø, retaining existing Cyrillic handling.
- Adapt diaeresis merging to the **Classic splitter actually called by `ClassicNOcrBitmap`** so a bold ï stays whole. Extend training/optimization and the factory Latin data for ï/œ and capitals. Use the final beta9 state: a reverted experiment with ÿ/Ÿ is not an extra feature to port.
- Update the embedded factory database while retaining the existing custom-first factory overlay in `NOcrDb.LoadOcrCharacters`. Generated recognition tests verify the new factory glyphs alongside personal glyphs and byte-identical user data. No destructive database migration is necessary; the original plan had overlooked this existing boundary.
- Add bounded Ø/ø-to-zero repair in the real OCR pipeline for numerical contexts only. Classic has no standalone upstream `OcrDigitLetterFixer`, so an unused copied class would not complete this work.
- Verify native accented letters in the actual Classic replacement/guessing paths. Classic does not have upstream's exact accent-repair branch. If equivalent behavior already holds, record it; if importing additional accent repair, bring its alphabet guard and behavior together. Do not add an unused guard or a broad accent-stripping pass.

**Owning Classic code:** `NOcrDb`, `NOcrCaseFixer`, `NOcrTrainer`, `NOcrDbOptimizer`, `NikseBitmapImageSplitter`, `ClassicNOcrBitmap`, `OcrFixEngine`, `VobSubOcr`, `Ocr/Latin.nocr` and the installer/database upgrade boundary.

**Acceptance:** generated glyph fixtures cover steep italics, mark/body composition, touching letter pairs, question/exclamation marks, genuine slash/fraction text, apostrophes and Cyrillic case controls. Recognize a bold ï using the distributed factory data after an upgrade containing personal glyphs. Check numerical `5Ø`, `1Ø`, `5ø%` while preserving `Øksfjord`. Language samples preserve native Czech/Polish/Hungarian/Romanian/Croatian/Turkish accents; foreign-lookalike repair is tested separately if imported.

### B9-05 — P1: explicit Parakeet Ultra defaults

All three Ultra variants already exist in Classic's catalog. The current unsaved-model fallback can select the first non-English-only entry, which is Japanese Haas-ja. Set the initial Parakeet choice explicitly to Ultra q4_k, including the fallback for speech checks in Improve time codes. Preserve saved model selections, Haas availability and explicit language/engine choices. Timing changes belong to B9-01.

**Owning Classic code:** `WhisperAudioToText.Modern`, `ClassicSpeechCatalog`, `speech-models.json` and the speech-check model selector.

**Acceptance:** isolated clean settings select Ultra; reopening a saved Haas/other selection retains it; catalog resolution and alignment selection use valid IDs. No model download or inference is needed to verify selection.

### B9-06 — P2: complete the native URL workflow

Before this block, Classic opened online streams through mpv. Upstream's beta9 change fixes a download-and-open workflow, which has no equivalent native Classic service in the audited code. Treat this as an explicit prerequisite gap, not as a claim that all download UI was newly introduced in beta9.

Add a compact native choice for streaming versus download-and-open, with the upstream subtitle-download behavior where applicable. Retain existing cookie settings and streaming behavior. Downloads must resolve the configured FFmpeg executable, pass its location to yt-dlp, merge separate streams into the chosen supported output, and only open a successful final file. Disable actions for blank input, handle cancellation and partial files, and avoid exposing cookie contents.

**Owning Classic code:** `ClassicOpenVideoUrl`, the open-URL path in `Main`, `LibMpvDynamic`, `DownloadYouTubeDl` and a native download/process boundary.

**Acceptance:** process fixtures check FFmpeg location, merge/output arguments, unavailable FFmpeg, blank input, cancellation and success/failure opening. A public, account-free URL is a separate network check; no personal cookies are required for automated tests.

### B9-07 — P2: native picker/list behavior and localization

**Complete change:**

- Show a noninteractive no-results message for a nonempty filter with no results in actor/style, font, language, format and plugin pickers. Distinguish an empty source collection from an unsuccessful search. Actor creation must remain usable.
- Preserve existing Enter/list-focus behavior in Classic's bookmark and shot-change windows. Audit remaining errors, chapters, Batch and similar lists so initial Space cannot activate an action button. Enter navigates to the selected row where that is the existing command.
- Fill missing Delete/drop behavior in editable dialog lists, guarding text editing, keyboard modifiers and running jobs. Reuse existing commands and delete preferences. Classic already supports Delete/drop in hard-sub and transparent-video batch lists; add missing safety or behavior rather than duplicate handlers. This release entry concerns **lists inside dialogs**, not a new dialogue-script export feature.
- Extend the existing searchable font picker to relevant native burn-in/transparent export, ASS drawing/progress, binary text, merge and WebVTT controls. Retain collected fonts that are not installed in Windows and preserve cancellation.
- Adapt German/Japanese label changes and newly localized no-results, Tesseract-selection and reference-language labels through the existing localization mechanism. Retain Classic/user XML overrides, original controls and grouped menus. Do not copy Avalonia styling/layout wholesale.

**Acceptance:** open the actual native forms with empty/populated filters, keyboard navigation and collected fonts. Test initial focus, Enter, Space, Delete while editing and while a job runs, and file drop into empty list space. Render affected windows at narrow/high-DPI sizes. Verify RU/EN labels and updated DE/JA fallbacks without changing user translations.

## One local acceptance and stable-release gate

1. Complete B9-01 through B9-07, with source/fixture evidence for each of the 18 entries and related changes below. Existing equivalents receive explicit evidence rather than an invented implementation count.
2. Build GUI/core/CLI for net48; run the consolidated and retained suites, plus the new meaningful media/OCR/translation/UI regressions. Earlier beta8 results are a baseline, not beta9 results.
3. Prepare one local package, verify manifest hashes, backup/rollback and an isolated upgrade preserving settings, models, trained OCR data and plugins. No automatic stable tag, GitHub release or update-channel promotion.
4. Install the combined local build through the existing installer workflow and provide one grouped manual check guide. User acceptance concerns actual playback/UI/model behavior, without paid API charges or a physical DVD drive.
5. When upstream 5.5 becomes stable, compare **this pinned beta9** with the final stable commit. Add the final delta explicitly, complete its checks, and request renewed publication authorization. Do not assume beta9 is the final release.

## Related changes included beyond the release-note headings

- File-start correction across all media consumers, not just playback.
- TTML Effect cleanup and safe ASS/SSA Effect serialization.
- Generic endpoint token/reasoning behavior, sampling isolation and Generate with AI routing.
- Final nOCR case, slash, numerical-Ø, trainer, optimizer and factory-data behavior after reverts.
- Batch null saved values and intentional clearing, in addition to URL/model widgets.
- Existing Classic equivalents for list navigation, native row deletion and settings persistence; missing UI behavior is implemented selectively.

Local source evidence is saved beside the checkout under `work/upstream55-beta9-20261118`: release metadata, tag reference, pinned changelog and full GitHub comparison with patches. No runtime engines or model archives were downloaded for this review.
