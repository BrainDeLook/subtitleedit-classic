# Beta 17 translation in Subtitle Edit Classic

## OpenCode Go

Choose **OpenCode Go** in **Auto-translate** or the translation action in **Batch convert**. Enter an OpenCode Go key in the engine settings. The initial model is `glm-5.3-flash`. **Refresh model list** retrieves the public chat model list. The key is used for translation requests. [OpenCode Go documentation](https://opencode.ai/docs/console/go/)

The same engine is available to `seconv` as `--translate-engine:opencode-go`. It reads the selected engine's saved settings and accepts the same model and key options as other translation engines. A translation run keeps one OpenCode session.

## Glossaries and post-processing rules

**Translation settings → Import glossary… / Export glossary…** supports TSV, CSV, TXT and TBX. TXT uses one `source = translation` pair per line. CSV accepts comma- and semicolon-separated files. When a spreadsheet or TBX contains several languages, the selected source and target guide the column choice. For an existing glossary, **Yes** replaces it and **No** merges it, keeping the imported translation when the source term matches. Click **Save** to keep the changes.

**Options → Word lists → Translation post-processing dictionaries** imports and exports JSON, TSV and CSV. Select the translation language and then the import source language for tables with no language column. A headerless table has the columns `Source`, `Engine translation`, `Replacement` and `Note`. An exported table also includes the source language and a `Suggestions` column with alternatives separated by ` | `. A matching rule has the same source language, original cue and engine draft. Choose **No** when asked to replace the current rules to merge matching entries. Click **Save** to keep the changes.

## Compatible servers and thinking

The ordinary **OpenAI-compatible** engine sends `chat_template_kwargs.enable_thinking = false`. If a strict server rejects the option, Classic retries without it and omits it from later requests in that run. A reasoning-only response produces an error and preserves the cue text. Local servers such as llama-server, vLLM, `mlx_lm.server` and Rapid-MLX can use the option when their chat template supports it. Rapid-MLX may run on another machine. For Ollama choose its own engine to use its dedicated settings. [Upstream translation documentation](https://github.com/SubtitleEdit/subtitleedit/blob/v5.5.0-beta17/docs/features/auto-translate.md)
