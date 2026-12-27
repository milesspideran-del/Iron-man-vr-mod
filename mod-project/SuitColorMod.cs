using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using MelonLoader;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: MelonInfo(typeof(IronManColorMod.SuitColorMod), "IronManColorMod", "1.0.0", "ArmorForge")]
[assembly: MelonGame("Camouflaj", "Marvel's Iron Man VR")]

namespace IronManColorMod
{
    public sealed class ModConfig
    {
        public string PresetName { get; set; } = "Mark LXXXV";
        public string PrimaryColor { get; set; } = "#A8261E";
        public string SecondaryColor { get; set; } = "#D4A244";
        public string ArcReactorColor { get; set; } = "#8BE7FF";
        public string RepulsorColor { get; set; } = "#A8F0FF";
        public string VisorColor { get; set; } = "#D8FAFF";
        public float Metallic { get; set; } = 0.88f;
        public float Smoothness { get; set; } = 0.72f;
        public float EmissionIntensity { get; set; } = 3.20f;
        public bool DumpMaterialsOnBoot { get; set; } = true;
        public bool HotReloadConfig { get; set; } = true;
        public float ScanIntervalSeconds { get; set; } = 2.5f;
        public string[] PrimaryKeywords { get; set; } = new[] { "armor", "plate", "red", "primary", "torso", "helmet", "suit" };
        public string[] SecondaryKeywords { get; set; } = new[] { "gold", "trim", "secondary", "accent", "frame" };
        public string[] GlowKeywords { get; set; } = new[] { "arc", "reactor", "repulsor", "thruster", "glow", "emissive" };
        public string[] VisorKeywords { get; set; } = new[] { "visor", "eye", "optic" };
        public string[] ExcludeKeywords { get; set; } = new[] { "hud", "ui", "sky", "terrain", "shadow", "particle", "glass" };
    }

    // Uses standard MelonMod hooks only — avoids RegisterTypeOptions.LogSuccess
    // so it stays clean on LemonLoader 0.6.5 Open-Beta (net8).
    public sealed class SuitColorMod : MelonMod
    {
        private static readonly string UserDataDir =
            "/sdcard/MelonLoader/com.camouflaj.salmon/UserData";
        private static readonly string ConfigPath =
            Path.Combine(UserDataDir, "IronManColorMod.json");
        private static readonly string DumpPath =
            "/sdcard/MelonLoader/com.camouflaj.salmon/MelonLoader/SuitDump.txt";

        private static readonly string[] AlbedoProps = { "_BaseColor", "_Color", "_AlbedoColor", "_TintColor", "_MainColor" };
        private static readonly string[] EmissionProps = { "_EmissionColor", "_EmissiveColor", "_GlowColor" };
        private static readonly string[] MetallicProps = { "_Metallic", "_Metalness" };
        private static readonly string[] SmoothnessProps = { "_Smoothness", "_Glossiness", "_Roughness" };

        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };

        private ModConfig _config = new();
        private DateTime _lastConfigWriteUtc = DateTime.MinValue;
        private float _nextScanTime;
        private bool _hasDumpedThisSession;
        private int _lastAppliedCount;

        public override void OnInitializeMelon()
        {
            EnsureAndLoadConfig();
            LoggerInstance.Msg($"Loaded IronManColorMod preset '{_config.PresetName}' (LemonLoader 0.6.5 net8).");
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            LoggerInstance.Msg($"Scene initialized: {sceneName} ({buildIndex})");
            _nextScanTime = Time.unscaledTime + 1.0f;
            if (_config.DumpMaterialsOnBoot && !_hasDumpedThisSession)
            {
                DumpActiveRenderers(sceneName);
            }
        }

        public override void OnUpdate()
        {
            if (Time.unscaledTime < _nextScanTime)
                return;

            _nextScanTime = Time.unscaledTime + Math.Max(0.5f, _config.ScanIntervalSeconds);

            if (_config.HotReloadConfig)
            {
                TryHotReloadConfig();
            }

            ApplyPaletteToScene();
        }

        private void EnsureAndLoadConfig()
        {
            try
            {
                Directory.CreateDirectory(UserDataDir);
                if (!File.Exists(ConfigPath))
                {
                    File.WriteAllText(ConfigPath, JsonSerializer.Serialize(_config, JsonOpts));
                    _lastConfigWriteUtc = File.GetLastWriteTimeUtc(ConfigPath);
                    return;
                }

                string raw = File.ReadAllText(ConfigPath);
                var parsed = JsonSerializer.Deserialize<ModConfig>(raw, JsonOpts);
                if (parsed != null)
                {
                    _config = parsed;
                    _lastConfigWriteUtc = File.GetLastWriteTimeUtc(ConfigPath);
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"Could not load config at {ConfigPath}: {ex.Message}");
            }
        }

        private void TryHotReloadConfig()
        {
            try
            {
                if (!File.Exists(ConfigPath))
                    return;

                DateTime writeUtc = File.GetLastWriteTimeUtc(ConfigPath);
                if (writeUtc <= _lastConfigWriteUtc)
                    return;

                string raw = File.ReadAllText(ConfigPath);
                var parsed = JsonSerializer.Deserialize<ModConfig>(raw, JsonOpts);
                if (parsed != null)
                {
                    _config = parsed;
                    _lastConfigWriteUtc = writeUtc;
                    LoggerInstance.Msg($"Hot-reloaded preset '{_config.PresetName}' from IronManColorMod.json.");
                    ApplyPaletteToScene();
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"Hot-reload failed: {ex.Message}");
            }
        }

        private void DumpActiveRenderers(string sceneName)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine($"# Iron Man VR Suit Material Dump — Scene: {sceneName} ({DateTime.UtcNow:u})");
                sb.AppendLine();

                var renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var r in renderers)
                {
                    if (r == null) continue;
                    string objName = r.gameObject != null ? r.gameObject.name : "(unknown)";
                    var mats = r.sharedMaterials;
                    if (mats == null) continue;

                    foreach (var m in mats)
                    {
                        if (m == null) continue;
                        string shaderName = m.shader != null ? m.shader.name : "(none)";
                        string key = $"{objName} | {m.name} | {shaderName}";
                        if (!seen.Add(key)) continue;

                        if (ContainsAny(key, _config.PrimaryKeywords) ||
                            ContainsAny(key, _config.SecondaryKeywords) ||
                            ContainsAny(key, _config.GlowKeywords) ||
                            ContainsAny(key, _config.VisorKeywords) ||
                            key.IndexOf("iron", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            key.IndexOf("pawn", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            key.IndexOf("mk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            key.IndexOf("glove", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            key.IndexOf("gauntlet", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            sb.AppendLine(key);
                        }
                    }
                }

                File.WriteAllText(DumpPath, sb.ToString());
                _hasDumpedThisSession = true;
                LoggerInstance.Msg($"Wrote {seen.Count} unique renderer entries to {DumpPath}");
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"Material dump failed: {ex.Message}");
            }
        }

        private void ApplyPaletteToScene()
        {
            Color primary = ParseHex(_config.PrimaryColor, new Color(0.66f, 0.15f, 0.12f, 1f));
            Color secondary = ParseHex(_config.SecondaryColor, new Color(0.83f, 0.64f, 0.27f, 1f));
            Color arcGlow = ParseHex(_config.ArcReactorColor, new Color(0.55f, 0.91f, 1f, 1f));
            Color repulsorGlow = ParseHex(_config.RepulsorColor, new Color(0.66f, 0.94f, 1f, 1f));
            Color visorGlow = ParseHex(_config.VisorColor, new Color(0.85f, 0.98f, 1f, 1f));

            int touched = 0;
            var renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(false);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                string objName = r.gameObject != null ? r.gameObject.name : string.Empty;
                var mats = r.materials;
                if (mats == null) continue;

                foreach (var m in mats)
                {
                    if (m == null) continue;
                    string label = $"{objName} {m.name}";
                    if (ContainsAny(label, _config.ExcludeKeywords))
                        continue;

                    if (ContainsAny(label, _config.VisorKeywords))
                    {
                        ApplyEmission(m, visorGlow, _config.EmissionIntensity);
                        touched++;
                    }
                    else if (ContainsAny(label, _config.GlowKeywords))
                    {
                        bool isRepulsor = label.IndexOf("repulsor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                          label.IndexOf("thruster", StringComparison.OrdinalIgnoreCase) >= 0;
                        ApplyEmission(m, isRepulsor ? repulsorGlow : arcGlow, _config.EmissionIntensity);
                        touched++;
                    }
                    else if (ContainsAny(label, _config.SecondaryKeywords))
                    {
                        ApplyArmor(m, secondary, _config.Metallic, _config.Smoothness);
                        touched++;
                    }
                    else if (ContainsAny(label, _config.PrimaryKeywords))
                    {
                        ApplyArmor(m, primary, _config.Metallic, _config.Smoothness);
                        touched++;
                    }
                }
            }

            if (touched != _lastAppliedCount)
            {
                _lastAppliedCount = touched;
                LoggerInstance.Msg($"Applied '{_config.PresetName}' across {touched} active material slots.");
            }
        }

        private static void ApplyArmor(Material m, Color color, float metallic, float smoothness)
        {
            foreach (string prop in AlbedoProps)
            {
                if (m.HasProperty(prop))
                    m.SetColor(prop, color);
            }
            foreach (string prop in MetallicProps)
            {
                if (m.HasProperty(prop))
                    m.SetFloat(prop, metallic);
            }
            foreach (string prop in SmoothnessProps)
            {
                if (m.HasProperty(prop))
                {
                    float value = prop == "_Roughness" ? 1f - smoothness : smoothness;
                    m.SetFloat(prop, value);
                }
            }
        }

        private static void ApplyEmission(Material m, Color color, float intensity)
        {
            m.EnableKeyword("_EMISSION");
            Color hdr = color * intensity;
            foreach (string prop in EmissionProps)
            {
                if (m.HasProperty(prop))
                    m.SetColor(prop, hdr);
            }
            foreach (string prop in AlbedoProps)
            {
                if (m.HasProperty(prop))
                    m.SetColor(prop, color);
            }
        }

        private static bool ContainsAny(string haystack, string[]? needles)
        {
            if (string.IsNullOrEmpty(haystack) || needles == null)
                return false;
            foreach (string needle in needles)
            {
                if (!string.IsNullOrWhiteSpace(needle) &&
                    haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static Color ParseHex(string? hex, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(hex))
                return fallback;
            return ColorUtility.TryParseHtmlString(hex, out Color parsed) ? parsed : fallback;
        }
    }
}
