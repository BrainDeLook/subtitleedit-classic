# Classic 4.0.29.7: native interface review

This local revision retains the pinned upstream v5.5.0-beta9 scope (`295bbace0db39af5b2b8ac51541e74422e5a4284`). It is not a stable publication or a new upstream parity claim.

## Method and coverage

Production WinForms windows were opened through `installer/classic55-tests/fixtures/InterfaceReviewApplication.cs`, using isolated Russian-language settings, three sample ASS cues and a generated 12-second video. Personal documents and settings were not used. Interactive observations are recorded in `work/upstream55-beta9-20261118/interfaces-review/interactive-review.log` outside the source tree.

The following 25 top-level interfaces were inspected:

| Area | Windows and checks |
| --- | --- |
| Timing | Speech alignment review, time-code optimization, audio synchronization; waveform loading and compact layouts where checked. |
| Music and OCR | Background music, burned-in OCR, OCR user rules; visible footer/progress/results, scrolling, frame preview and region display. |
| Speech | ASR, additional ASR options, TTS, voice manager; engine switching, Qwen/Piper controls and speech-removal settings. |
| Translation | Joint selected-cue translation and advanced translator settings; compact layouts and lower settings reached by scrolling. |
| Export | Hard subtitles, advanced hard-subtitle settings, Batch, bilingual Batch, bitmap export and nested text layout. |
| ASS and comparison | Advanced effects including actual mpv video preview, Draw with a sample speech bubble, comparison and F2 editing. |
| Editor | Editor preferences, general settings including Tools/Toolbar/Waveform sections, URL-video window, video tools and the main editor loading a generated ASS file. |

This is a practical review of the listed windows, not a claim that every nested dialog, theme, DPI setting, provider or export combination was manually exercised. Time-code optimization and the main hard-subtitle window were observed at normal size; advanced hard-subtitle appearance/effects/logo sections were inspected. Other listed compact-layout checks do not imply all tabs were tested at every size.

## Corrections and final rechecks

- Music settings scroll independently of the footer. Progress, status, output path and result actions remain reachable at the minimum size.
- The OCR keep-existing-cues checkbox spans the settings table, retaining its complete caption.
- Local TTS download/settings buttons use their preferred caption widths; cast headers are localized. Qwen and Piper switching was rechecked.
- Batch reserves output controls' height when the input list shrinks. Format and encoding remain visible in the compact window.
- Bitmap export's minimum width accommodates its fixed right-hand controls.
- Video tools constrain table columns to the available width; wrapped track controls, Open and Save remain visible with a long path at minimum size.
- The spelling group no longer stretches over the added Classic editor options; the scrolled Tools page was visually rechecked.
- Advanced translation settings have a descriptive title and localized key/model captions.
- ASS effects explain missing video/mpv requirements. With an existing local mpv runtime, actual video/effect playback was observed.

## Validation

- Release build: revision 7, zero errors.
- Final integration run: **1,225 passed, 0 failed** (`tests-interfaces-final.log`). Ten interface regression cases cover compact layouts and translated controls.
- The test runner isolates shot-change, time-code and spectrogram caches as well as its other settings/data paths.
- Package and installation verification are separate steps; this report records source/build/UI validation and must not alone be treated as proof of installation.

No paid requests, new large-model downloads, full inference matrix, physical DVD testing or real public-URL download was performed. Existing processing tests and the earlier removal-export review remain relevant; opening a window is not evidence that every backend ran.

## Short user check

1. Open background music: shrink the window and scroll settings. Progress and result actions should stay at the bottom.
2. Open TTS with Qwen and burned-in OCR: check the full download button and keep-existing-cues caption.
3. Open Batch and video tools at a compact size: format/encoding and Save/Open should remain accessible. In Settings → Tools, scroll to the Classic editor options; spelling must not cover them.
