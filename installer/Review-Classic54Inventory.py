"""Rebuild source/test traceability for the previously unqualified 5.4 entries.

This validates references, not feature behavior. Runtime results belong to test
logs; never turn a source match into a claim of end-to-end certification.
"""
import json
from pathlib import Path

root = Path(__file__).resolve().parent.parent
inventory_path = root / "docs/UPSTREAM_5_4_AUDIT_ITEMS.json"
inventory = json.loads(inventory_path.read_text(encoding="utf-8-sig"))
files = list((root / "src").rglob("*.cs")) + list((root / "src").rglob("*.json"))
tests = list((root / "installer").rglob("*.cs"))


def references(names, candidates):
    result = []
    for name in names.split():
        matches = [p for p in candidates if p.name == name or p.relative_to(root).as_posix() == name]
        if not matches:
            raise ValueError("Missing reference: " + name)
        result.extend(p.relative_to(root).as_posix() for p in matches)
    return sorted(set(result))


groups = []


def group(key, ids, owners, checks, boundary):
    groups.append(dict(key=key, ids=["54-" + x.zfill(3) for x in ids.split()],
                       source=references(owners, files), tests=references(checks, tests), boundary=boundary))


group("fullscreen-player", "019 032 287 313 404", "ClassicFullscreenControls.cs Main.ClassicEditor54.cs VideoPlayerContainer.cs", "TestClassicPlayer54.cs", "Native controls and keyboard routing; physical focus, all backends and screen-reader products are not certified.")
group("audio-sync", "022 391 392", "AudioSubtitleSync.cs ClassicSyncToAudio.cs ClassicSyncAudioTrack.cs Main.Classic54.cs", "AudioSubtitleSyncTests.cs AudioTrackShiftTests.cs", "Synthetic speech envelopes and generated media; not a guarantee for every recording.")
group("ytt", "023 201", "src/ui/Logic/ClassicFormats/YouTubeTimedText.cs YttToAssa.cs ClassicYttStyles.cs Main.Classic54.cs", "YouTubeTimedTextTest.cs YouTubeTimedTextShadowingTest.cs", "Parser/style round trips and conversion; YouTube website behavior is external.")
group("cinema-xlsx", "024 393 394", "TimedTextMxfWriter.cs ClassicXlsxWriter.cs Main.Classic54.cs", "CinemaMxfExportTests.cs ImageCinemaExportTests.cs TimedTextMxfWriterTest.cs TestClassicFiveBlocksNative.cs", "Generated container/workbook structure; no physical cinema server certification.")
group("updater", "025 363 396", "CheckForUpdates.cs CheckForUpdatesHelper.cs", "ReleaseInstallerTests.cs", "Fork-only release/checksum/download validation; production installer history is separate from fixture tests. Linux/macOS deployment excluded.")
group("editor-rules-wrap-watch", "026 271 295 356 357 374 398 399", "Main.ClassicExternalChanges.cs ClassicSubtitleFileStamp.cs ClassicTextAutoWrap.cs ClassicCustomErrorRulesForm.cs", "TestClassicExternalChanges.cs Complete54IntegrationTests.cs CustomErrorRulesTests.cs", "Real isolated files and editor routes, never personal subtitle files.")
group("microphone", "027 361", "Main.ClassicMicrophone.cs Main.ClassicEditor54.cs", "TestComplete54Windows.cs", "Control/lifecycle only; physical capture and model inference remain untested by agreement.")
group("bookmarks", "028 115", "ClassicBookmarksFile.cs BookmarksGoTo.cs", "BookmarksFileTests.cs", "File import/export round trips.")
group("ffmpeg-overlay-timeline", "033 158 162", "VideoPlayerContainer.cs ClassicFfmpegPlayer.cs", "TestClassicPlayer54.cs TestComplete54Windows.cs", "Source route and bounded player tests; no cross-GPU performance certification, no claim that every ASS tag renders identically.")
group("waveform-frame", "034 092 423 424", "Main.ClassicEditor54.cs Main.cs", "Complete54IntegrationTests.cs TestWaveform54Review.cs", "Same-time stacks, native selection and frame stepping; excludes arbitrary decoder timing.")
group("selected-translation", "037 096 111 112 119 147 282", "AutoTranslate.Classic54.cs Main.Classic54.cs TranslationShiftGuard.cs", "SelectedTranslationTests.cs TranslationSearch54Tests.cs TranslationShiftGuardTests.cs", "Offline provider fixtures and real selected-row UI tests; no paid calls.")
group("translator-settings", "038 090 160 202", "ClassicNewTranslator.cs ClassicNewTranslator.Advanced.cs ClassicLlamaForm.cs", "TranslationAsr54CompletionTests.cs", "Opper/Bing request configuration and local synopsis route; paid provider execution excluded, Linux runtime builds excluded.")
group("ocr-video", "041 207 251 252 281", "VobSubOcr.cs ClassicVideoOcr.cs", "VideoOcrTimeRangesTests.cs TestOcrVideo54.cs TestClassic54OcrPreview.cs", "Range merging/keep-lines and preview lifecycle; OCR model inference is a separate boundary.")
group("ocr-models", "042 171 203 405", "ClassicLlamaCatalog.cs ClassicLlamaServer.cs", "LlamaOcrProfile54Tests.cs", "Catalog, model-specific prompt/frame/profile and CLI handoff; no model downloads or inference.")
group("parser-timing", "046 298 318 321 326 431", "SubRip.cs ItunesTimedText.cs ScenaristClosedCaptions.cs", "SubRipTest.cs ItunesTimedTextTest.cs ScenaristClosedCaptionsTest.cs FuzzFindingsTest.cs Mp4StblMalformedTest.cs Mp4CompactSampleSizeTest.cs", "Malformed inputs and round trips; fuzz regression tests do not constitute exhaustive fuzzing or a parser speed benchmark.")
group("sup", "048 094 114", "ClassicSupCompositionWriter.cs BluRaySupPicture.cs", "BluRaySupPictureHdrPaletteTests.cs BluRaySupPicturePaletteQuantizerTests.cs BluRaySupPictureCompositionTests.cs", "Generated palettes/compositions; no physical player certification.")
group("captions", "049 362 371 395", "Mp4ClosedCaptionWriter.cs ClosedCaptionBytes.cs MacCaption10.cs", "Mp4ClosedCaptionWriterTest.cs ClosedCaptionBytesShiftTest.cs", "Generated SEI/CDP packets and offsets, no broadcast-chain certification.")
group("itt-presets", "050 337", "ItunesTimedText.cs ClassicItunesExportDefaults.cs", "ItunesTimedTextPresetTest.cs", "Preset/template/header round trips.")
group("effects", "054 165 254 256 284 400", "AdvancedEffectSmoothFill.cs ClassicDrawDocument.cs ShapeLibrary.cs", "DrawShapeToAssaTests.cs Complete54IntegrationTests.cs TestClassicAssa54.cs", "ASS output and drawing round trips; physical renderer appearance is separate.")
group("multiple-replace", "058 167", "MultipleReplace.cs", "TestClassicFiveBlocksNative.cs", "Retained Classic categories, editable rules and preview; scope is the actual Classic route.")
group("word-lists", "059 240 314", "WordLists.cs ClassicRemovedDictionaryWords.cs ClassicOcrRegexRulesForm.cs", "SpellCheckRegexTests.cs OcrRegexEditorTests.cs Complete54IntegrationTests.cs", "Isolated word files; no user dictionary deletion.")
group("batch-plugins", "060 364 401 402", "BatchConvert.Classic54.cs ClassicBatchPlugin.cs", "BatchPluginIntegrationTests.cs TestClassicEditor54Completion.cs", "Fixture processes, cancellation, settings and output; third-party plugins remain external.")
group("plugin-search", "061", "PluginsGet.cs", "TestClassicFiveBlocksNative.cs", "Source/UI reachability; no online marketplace request.")
group("runtime-pins", "065 081 082 097 101 195 216 217 218 219 275 376", "ClassicSpeechCatalog.cs ClassicLlamaServer.cs ClassicBitmapOcr.cs ClassicVideoUrl.cs ClassicLocalTtsCatalog.json", "SpeechVad54Tests.cs TestClassicFiveBlocks.cs", "Pinned Windows URLs/catalogs only. Later pinned release supersedes intermediate betas. Avalonia and Linux fixes excluded; downloads/inference not certified.")
group("position-offset", "078 120 123", "Main.cs TimeCode.cs", "TestClassicEditor54Completion.cs TestClassicFiveBlocksNative.cs", "Source timing conversions and bounded editor checks; not every offset/FPS UI combination.")
group("ocr-alignment", "079 145 169", "OcrAssaAlignment.cs", "OcrAssaAlignmentTests.cs", "Tall/multi-region image fixtures and preserved line breaks.")
group("timing-audio-track", "080 244", "BeautifyTimeCodes.LivePreview.cs Main.cs", "TestClassicEditor54Completion.cs", "Selected audio index is forwarded and extracted with -map 0:a:index; test fixtures do not certify every demuxer.")
group("actor-column", "091", "Main.ClassicColumns.cs", "TestClassicFiveBlocksNative.cs", "Format-aware Classic actor column; saved preference retained.")
group("cut-smpte", "098", "GenerateVideo.cs", "TestClassicFiveBlocksNative.cs", "Time conversion source path, no full-file encoding required.")
group("source-apply", "116", "Main.cs", "TestClassicFiveBlocksNative.cs", "Retained source-view apply command.")
group("madlad-gpu", "138", "ClassicNewTranslator.cs", "TestClassicFiveBlocks.cs", "Crisp runtime variant selection; no model inference.")
group("mpv-lifecycle", "146 434", "LibMpvDynamic.cs", "TestClassicPlayer54.cs", "Native bounded startup/close; all driver/native-library versions excluded.")
group("translation-help", "163", "ClassicLlamaForm.cs", "TranslationAsr54CompletionTests.cs", "Local help/settings source; model recommendations do not certify quality.")
group("push-boundary", "168 180", "EditorTiming54.cs Main.ClassicEditor54.cs", "Complete54IntegrationTests.cs TestClassicEditor54Completion.cs", "Minimum duration/gap and blocked-neighbour fixtures.")
group("vad", "185", "ClassicSpeechRunner.cs", "SpeechVad54Tests.cs", "Granite Silero default and generated command; no recognition inference.")
group("video-click", "208", "VideoPlayerContainer.cs", "TestClassicPlayer54.cs", "Mouse button routing source; physical native surfaces differ.")
group("encoding-language", "228 243 255 269 291 342", "LanguageAutoDetect.cs LanguageAutoDetect.cs LanguageAutoDetect.cs", "LanguageAutoDetectTest.cs LanguageAutoDetectCyrillicTest.cs LanguageAutoDetectLanguagesTest.cs", "Language/encoding fixtures; heuristic results are not guaranteed for every short input.")
group("power-taskbar", "241 369", "ClassicMediaJobs.cs", "TestPowerTaskbar54.cs", "Windows request/taskbar lifecycle and native fixture jobs; no other-platform Dock port.")
group("sentence-casing", "242", "FixStartWithUppercaseLetterAfterParagraph.cs", "Complete54IntegrationTests.cs", "iFuera/eBay/iPhone regression cases.")
group("translation-cjk", "258", "MergeAndSplitHelper.cs", "SelectedTranslationTests.cs TranslationShiftGuardTests.cs", "Source split route and provider fixtures; no blanket translation-quality guarantee.")
group("cli-merge", "270", "CommandLineConverter.cs", "TestClassicFiveBlocks.cs", "CLI option and conversion route.")
group("tts", "292 293 324 397", "ClassicLocalTts.cs ClassicLocalTtsCatalog.json", "TestClassicFiveBlocks.cs", "Pinned audio.cpp/VibeVoice/Voxtral catalog and reference processing; no new model inference.")
group("ocr-repairs", "299 322 323 344 372 373 381 382", "OcrFixEngine.cs NikseBitmapImageSplitter.cs NOcrSpaceDetector.cs", "ImageMatcherRepairs54Tests.cs NOcrSpaceDetectorTests.cs NOcrSpaceDetectorNumberSpaceTests.cs SplitterCrumbPartTests.cs DutchOcrFixReplaceListTests.cs", "Synthetic glyph/text cases and stored regressions, not every font/image.")
group("gap-colouring", "311", "ClassicSyntaxGap.cs", "Complete54IntegrationTests.cs", "Millisecond/frame range fixtures.")
group("split-caret", "315", "Main.cs", "TestClassicFiveBlocksNative.cs", "Existing split command and retained caret preference.")
group("performance", "325", "NikseBitmapImageSplitter.cs", "SplitterCrumbLineTests.cs SplitterBaselineTests.cs", "Functional source/test trace only; no throughput benchmark for all listed subsystems.")
group("qwen", "338 343 346 360", "ClassicSpeechCatalog.cs ClassicSpeechRunner.cs", "GgufHeaderTests.cs Complete54IntegrationTests.cs SpeechVad54Tests.cs", "Catalog, GGUF header, selected language and old marker handling; no model inference.")
group("rule-profile-custom-tags", "358 359", "Main.ClassicEditor54.cs CalcFactory.cs", "IgnoreTagsPatternCountTest.cs TestClassicEditor54Completion.cs", "Profile-control wiring and typed length calculator tests.")
group("cli-burn-in", "418", "ClassicBurnInRunner.cs", "Complete54IntegrationTests.cs", "Argument/effect validation plus prior generated MP4/WebM media tests; no arbitrary FFmpeg options certification.")
group("word-list-accessibility", "436", "NikseComboBox.cs WordLists.cs", "TestComboBoxAccessibility.cs", "Actual MSAA role/value/value-change event verified locally. Listening with NVDA/Narrator remains a product-specific manual check.")

by_id = {}
for entry in groups:
    for item_id in entry["ids"]:
        if item_id in by_id:
            raise ValueError("Duplicate assignment: " + item_id)
        by_id[item_id] = entry
expected = {item["id"] for item in inventory["items"] if item["status"] == "implementation_recorded"} | {"54-436"}
if set(by_id) != expected:
    raise ValueError(f"Unmapped: {expected - set(by_id)}; unexpected: {set(by_id) - expected}")
for item in inventory["items"]:
    if item["id"] in by_id:
        entry = by_id[item["id"]]
        item["review"] = {"date": "2026-11-08", "group": entry["key"], "level": "source_and_test_trace", "source": entry["source"], "tests": entry["tests"], "boundary": entry["boundary"]}
        item["evidence"] = ["Source/test trace: CLASSIC_54_TRACE_REVIEW.md, group " + entry["key"] + "; explicit paths and verification limits are in review.source, review.tests and review.boundary."]
    if item["id"] == "54-436":
        item["status"] = "audit_finding_addressed"
        item["evidence"] = ["NikseComboBox MSAA role/value and ValueChange notification; localized WordLists accessible label; TestComboBoxAccessibility: 10 passed."]
inventory["status_counts"] = {key: sum(item["status"] == key for item in inventory["items"]) for key in inventory["status_counts"]}
inventory["trace_review_date"] = "2026-11-08"
inventory["trace_local_build"] = "4.0.29.1"
inventory["note"] = "Pinned v5.4.0 scope. All 150 previously generic implementation records now have explicit owning source/test references and bounded review notes. Source/test traceability is not end-to-end runtime certification. Screen-reader selection handling (54-436) was incorrectly excluded and is corrected in local 4.0.29.1. See CLASSIC_54_TRACE_REVIEW.md."
inventory_path.write_text(json.dumps(inventory, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
rows = ["# 5.4.0 source and verification trace review", "", "Reviewed 8 November 2026 against the existing pinned v5.4.0 inventory, not later upstream main. Published baseline: Classic 4.0.29; local follow-up: 4.0.29.1.", "", "All 150 entries previously carrying only a generic implementation note now identify their owning files and relevant test sources. Repeated beta/RC/final bullets share a group. This is traceability, **not 150 new end-to-end runtime certificates**. Test references show the bounded suites relevant to a group; they do not mean every phrase in a compound changelog bullet is independently exercised.", "", "A real omission was found: entry 54-436 (screen-reader language selection) had been incorrectly classified as an Avalonia-only exclusion. The custom Classic combo now exposes an MSAA combo role/current value and sends ValueChange events. Word lists supplies a localized accessible label. Native event-hook checks cover the Windows accessibility boundary; no claim of listening with every screen reader.", "", "## Reviewed groups", "", "| Group / inventory IDs | Owning source | Relevant test source | Boundary |", "| --- | --- | --- | --- |"]
for entry in groups:
    links = lambda paths: "<br>".join(f"[{Path(p).name}](../{p})" for p in paths)
    rows.append(f"| {entry['key']}<br>{', '.join(entry['ids'])} | {links(entry['source'])} | {links(entry['tests'])} | {entry['boundary']} |")
rows += ["", "## Deliberate limits", "", "Paid APIs, large-model downloads/inference, physical microphone recording and DVD hardware remain excluded from live testing by agreement. Cross-platform installers/Avalonia presentation are not Classic deliverables. Mixed summary bullets retain their Windows functionality while documenting excluded Linux/macOS/Avalonia parts. Localization outside Russian/English retains the documented English fallback.", "", "Source tracing does not prove the complete absence of other bugs. It also does not turn the historical 33-finding audit into a claim of complete upstream identity. The fixed inventory is retained so later work cannot silently introduce a new scope."]
(root / "docs/CLASSIC_54_TRACE_REVIEW.md").write_text("\n".join(rows) + "\n", encoding="utf-8")
print(f"Traced {len(expected)} records in {len(groups)} groups; all source/test paths exist.")
