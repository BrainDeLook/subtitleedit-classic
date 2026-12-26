using System;
using System.Collections.Generic;

namespace Nikse.SubtitleEdit.Logic
{
    internal static class ClassicOnlineTranslationModels
    {
        internal const string NvidiaHost = "integrate.api.nvidia.com";
        internal const string NvidiaUrl = "https://" + NvidiaHost + "/v1/chat/completions";
        internal const string OpenCodeGoChatUrl = "https://opencode.ai/inference/go/openai/v1/chat/completions";
        internal const string OpenCodeGoModelsUrl = "https://opencode.ai/inference/go/v1/models";
        internal const string OpenCodeGoHelpUrl = "https://opencode.ai/docs/console/go/";
        internal const string OpenCodeGoDefault = "glm-5.3-flash";

        internal static string[] ForEngine(string id)
        {
            switch (id)
            {
                case "nvidia": return Nvidia;
                case "route": return ApiRoute;
                case "opper": return Opper;
                case "perplexity": return Perplexity;
                case "opencode-go": return new[] { OpenCodeGoDefault };
                default: return Array.Empty<string>();
            }
        }

        private static readonly string[] Nvidia =
        {
            // NVIDIA Nemotron
            "nvidia/nemotron-3-ultra-550b-a55b",
            "nvidia/nemotron-3.5-super-vl-120b-a12b",
            "nvidia/nemotron-3.5-lightning-30b-a3b",

            // NVIDIA Riva (translation-specific)
            "nvidia/riva-translate-4b-instruct-v2",

            // Qwen
            "qwen/qwen4-35b-a3b",

            // Moonshot Kimi
            "moonshotai/kimi-k3.1-pro",

            // Zhipu GLM
            "z-ai/glm-5.3-flash",

            // MiniMax
            "minimaxai/minimax-m3.1-flash",

            // StepFun
            "stepfun-ai/step-5-preview",

            // Google Gemma
            "google/gemma-3-12b-it",
        };

        internal static readonly HashSet<string> NvidiaRetiredModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "google/gemma-4-31b-it",
            "mistralai/mistral-large-4-1t-a52b",
            "meta/llama-4-maverick-17b-128e-instruct",
            "meta/llama-3.3-70b-instruct",
            "nvidia/nemotron-3-super-120b-a12b",
            "nvidia/llama-3.3-nemotron-super-49b-v1.5",
            "nvidia/llama-3.1-nemotron-ultra-253b-v1",
            "nvidia/llama-3.1-nemotron-70b-instruct",
            "nvidia/nemotron-nano-3-30b-a3b",
            "nvidia/nvidia-nemotron-nano-9b-v2",
            "nvidia/riva-translate-4b-instruct-v1.1",
            "nvidia/riva-translate-4b-instruct",
            "deepseek-ai/deepseek-v4.1-flash",
            "deepseek-ai/deepseek-v4-pro",
            "deepseek-ai/deepseek-v4-flash",
            "mistralai/mistral-large-3-675b-instruct-2512",
            "mistralai/mistral-medium-3.5-128b",
            "mistralai/mistral-small-4-119b-2603",
            "mistralai/mistral-nemotron",
            "qwen/qwen3.5-397b-a17b",
            "qwen/qwen3.5-122b-a10b",
            "qwen/qwen3-next-80b-a3b-instruct",
            "moonshotai/kimi-k2.6",
            "z-ai/glm-5.3",
            "z-ai/glm-5.2",
            "openai/gpt-oss-120b",
            "openai/gpt-oss-20b",
            "microsoft/phi-4-mini-instruct",
            "microsoft/phi-3.5-moe-instruct",
        };

        private static readonly string[] ApiRoute =
        {
            // Anthropic Claude
            "claude-sonnet-5",
            "claude-sonnet-5-5",
            "claude-opus-5-5",
            "claude-haiku-5-5",
            "claude-fable-5-2",
            "claude-opus-5",
            "claude-haiku-4-5",
            "claude-sonnet-4-6",

            // OpenAI GPT Series
            "gpt-6.3-astra",
            "gpt-6.2-astra",
            "gpt-6.2-sol",
            "gpt-6.1-sol",
            "gpt-6.1-terra",
            "gpt-6-astra",
            "gpt-6-sol",
            "gpt-6-luna",
            "gpt-5.6-sol",
            "gpt-5.6-terra",

            // DeepSeek
            "deepseek-v4.1-flash",
            "deepseek-v4-pro",

            // Google Gemini
            "gemini-4-neon",
            "gemini-4-carbon",
            "gemini-4-hydrogen",

            // Other chat models
            "glm-5.3",
            "glm-5.3-flash",
            "grok-4.7",
            "kimi-k3.1-pro",
            "minimax-m4",
            "qwen3.8-flash",
            "qwen3.8-max",
        };

        private static readonly string[] Opper =
        {
            // Pooled models: Opper picks the route per request
            "claude-sonnet-5-5",
            "claude-opus-5-5",
            "claude-haiku-5-5",
            "claude-fable-5-2",
            "gpt-6.3-astra",
            "gpt-6.2-sol",
            "gpt-6.2-astra",
            "gpt-6.1-terra",
            "gpt-6-luna",
            "gemini-4-neon",
            "gemini-4-carbon",
            "gemini-4-hydrogen",
            "gemini-3.8-flash",
            "gemini-3.1-flash-lite",
            "deepseek-v4-pro",
            "deepseek-flash",
            "kimi-k3.1-pro",
            "glm-5.4",
            "glm-5.3",
            "qwen4-max",
            "qwen4-35b-a3b",
            "qwen3.8-max",
            "mistral-large-4-0",
            "grok-4.7",
        };

        private static readonly string[] Perplexity =
        {
            "perplexity/sonar",
            "openai/gpt-6.3-astra",
            "openai/gpt-6.2-sol",
            "openai/gpt-6.2-astra",
            "openai/gpt-6.1-sol",
            "openai/gpt-6-astra",
            "openai/gpt-6-sol",
            "openai/gpt-6-luna",
            "openai/gpt-5.6-sol",
            "openai/gpt-5.6-terra",
            "openai/gpt-5.6-luna",
            "openai/gpt-5.5",
            "anthropic/claude-opus-5-5",
            "anthropic/claude-sonnet-5-5",
            "anthropic/claude-haiku-5-5",
            "anthropic/claude-fable-5-2",
            "google/gemini-4-neon",
            "google/gemini-4-carbon",
            "google/gemini-4-argon",
            "google/gemini-4-hydrogen",
            "google/gemini-3.8-flash",
            "xai/grok-4.7",
            "xai/grok-4.6",
            "xai/grok-4.5",
            "perplexity/glm-5.3",
            "perplexity/glm-5.3-flash",
            "perplexity/deepseek-v4-pro-0813",
            "perplexity/kimi-k3",
            "perplexity/nemotron-3.5-super-120b-a12b",
        };
    }
}
