namespace Freefall.Ui.Engine;

/// <summary>
/// Maps the Settings' provider and saved API key to the environment variables
/// the bundled brain reads (src/freefall/config.py: DEFAULT_KEY_ENVS, FREEFALL_*).
/// </summary>
public static class ProviderEnvironment
{
    /// <summary>The brain's default provider when Settings leaves it blank (config.py: Config.provider).</summary>
    public const string BrainDefaultProvider = "openrouter:anthropic/claude-haiku-5.5";
    public const string DemoProvider = "fake:demo";

    /// <summary>The vendor part of "vendor:model" (the brain's config.py vendor names).</summary>
    public static string VendorOf(string? provider)
    {
        var p = string.IsNullOrWhiteSpace(provider) ? BrainDefaultProvider : provider.Trim();
        var at = p.IndexOf(':');
        return (at > 0 ? p[..at] : p).Trim().ToLowerInvariant();
    }

    /// <summary>The vendor's API key environment variable, or null when the vendor takes no key.</summary>
    public static string? KeyVariableFor(string? provider) => VendorOf(provider) switch
    {
        "openai" => "OPENAI_API_KEY",
        "anthropic" => "ANTHROPIC_API_KEY",
        "gemini" => "GEMINI_API_KEY",
        "openrouter" => "OPENROUTER_API_KEY",
        "deepseek" => "DEEPSEEK_API_KEY",
        "vercel" => "AI_GATEWAY_API_KEY",
        "openai-compatible" => "OPENAI_COMPATIBLE_API_KEY",
        "ollama" => "OLLAMA_API_KEY",
        "deepgram" => "DEEPGRAM_API_KEY",
        "typesafe" => "TYPESAFE_API_KEY",
        "dashscope" => "DASHSCOPE_API_KEY",
        "dexter" => "FREEFALL_DEXTER_KEY",
        "lmstudio" or "vllm" or "fake" or "local" or "whisper-local" => null,
        _ => null,
    };

    public static bool IsDemo(string? provider) =>
        !string.IsNullOrWhiteSpace(provider) && provider.Trim().StartsWith("fake:", StringComparison.OrdinalIgnoreCase);

    public static bool NeedsKey(string? provider) => KeyVariableFor(provider) is not null;

    /// <summary>Environment overrides for the engine process (and the brain it starts).</summary>
    public static Dictionary<string, string?> Build(string? provider, string? apiKey)
    {
        var env = new Dictionary<string, string?>
        {
            // Stale values from elsewhere would make the engine refuse every brain (freefall.cmd does the same).
            ["FREEFALL_OWNER_TOKEN"] = null,
            ["FREEFALL_OWNER_BRAIN"] = null,
        };

        if (!string.IsNullOrWhiteSpace(provider))
        {
            env["FREEFALL_PROVIDER"] = provider.Trim();
            // The Demo model is scripted and local: the safety decider must stay local too, or
            // the brain asks a hosted decider for a key the user never set.
            if (IsDemo(provider)) env["FREEFALL_DECIDER"] = "local";
        }

        var keyVar = KeyVariableFor(provider);
        if (keyVar is not null && !string.IsNullOrEmpty(apiKey))
            env[keyVar] = apiKey;

        return env;
    }
}
