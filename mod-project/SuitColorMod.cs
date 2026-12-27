using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(IronManColorMod.SuitColorMod), "IronManColorMod", "1.1.3", "ArmorForge")]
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
        public bool ShowConsoleInGarage { get; set; } = true;
        public bool ConsoleOnlyInGarage { get; set; } = true;
        public float GazeClickSeconds { get; set; } = 0.55f;
        public string[] GarageSceneKeywords { get; set; } = new[] { "garage", "armory", "malibu", "workshop", "hangar", "suit", "hub" };
        public bool DumpMaterialsOnBoot { get; set; } = true;
        public bool HotReloadConfig { get; set; } = true;
        public float ScanIntervalSeconds { get; set; } = 3.0f;
        public string[] PrimaryKeywords { get; set; } = new[] { "armor", "plate", "red", "primary", "torso", "helmet", "suit" };
        public string[] SecondaryKeywords { get; set; } = new[] { "gold", "trim", "secondary", "accent", "frame" };
        public string[] GlowKeywords { get; set; } = new[] { "arc", "reactor", "repulsor", "thruster", "glow", "emissive" };
        public string[] VisorKeywords { get; set; } = new[] { "visor", "eye", "optic" };
        public string[] ExcludeKeywords { get; set; } = new[] { "hud", "ui", "sky", "terrain", "shadow", "particle", "glass", "loading", "transition", "armorforge_garageconsole" };
    }

    // Standard MelonMod lifecycle only — avoids custom Il2Cpp MonoBehaviour registration
    // and avoids RegisterTypeOptions.LogSuccess (LemonLoader 0.6.5 Open-Beta net8).
    public sealed class SuitColorMod : MelonMod
    {
        private static readonly string BaseDir =
            "/storage/emulated/0/MelonLoader/com.camouflaj.salmon";
        private static readonly string UserDataDir =
            Path.Combine(BaseDir, "UserData");
        private static readonly string ConfigPath =
            Path.Combine(UserDataDir, "IronManColorMod.json");
        private static readonly string DumpPath =
            Path.Combine(BaseDir, "MelonLoader", "SuitDump.txt");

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
        private SuitConsole? _console;
        private DateTime _lastConfigWriteUtc = DateTime.MinValue;
        private float _sceneReadyTime = float.MaxValue;
        private float _nextScanTime;
        private bool _hasDumpedThisScene;
        private bool _loggedFirstUpdate;
        private int _lastAppliedCount;
        private string _activeSceneName = string.Empty;
        private bool _isNonPlayableScene = true;
        private readonly HashSet<string> _dumpedScenes = new(StringComparer.OrdinalIgnoreCase);

        public ModConfig Config => _config;

        public override void OnInitializeMelon()
        {
            EnsureAndLoadConfig();
            _console = new SuitConsole(this);
            LoggerInstance.Msg($"Loaded IronManColorMod v1.1.3 preset '{_config.PresetName}' (skips loading/transition scenes + leak-free console).");
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            _activeSceneName = sceneName ?? string.Empty;
            _isNonPlayableScene = IsNonPlayableScene(_activeSceneName);
            _hasDumpedThisScene = false;
            _loggedFirstUpdate = false;
            _lastAppliedCount = -1;
            _sceneReadyTime = Time.unscaledTime + 3.0f;
            _nextScanTime = _sceneReadyTime;

            LoggerInstance.Msg($"Scene loaded: '{_activeSceneName}' ({buildIndex}) | skip={_isNonPlayableScene}");

            try
            {
                _console?.OnSceneChanged(_activeSceneName, _isNonPlayableScene);
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"Console scene reset failed: {ex.Message}");
            }
        }

        public override void OnUpdate()
        {
            if (_isNonPlayableScene)
                return;

            float now = Time.unscaledTime;
            if (now < _sceneReadyTime)
                return;

            if (!_loggedFirstUpdate)
            {
                _loggedFirstUpdate = true;
                LoggerInstance.Msg($"[SafeBoot] Active in scene '{_activeSceneName}'.");
                if (_config.DumpMaterialsOnBoot && !_hasDumpedThisScene && !_dumpedScenes.Contains(_activeSceneName))
                {
                    DumpActiveRenderers(_activeSceneName);
                }
            }

            try
            {
                _console?.Update();
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"Console update error (disabled for this scene): {ex.Message}");
                _console?.DisableForScene();
            }

            // On Title Scene, let the player use the console without auto-mutating menu/transition materials
            if (IsTitleScene(_activeSceneName))
                return;

            if (now < _nextScanTime)
                return;

            _nextScanTime = now + Math.Max(1.5f, _config.ScanIntervalSeconds);

            if (_config.HotReloadConfig)
            {
                TryHotReloadConfig();
            }

            ApplyPaletteToScene();
        }

        public void ForceApplyAndLog(string reason)
        {
            ApplyPaletteToScene();
            LoggerInstance.Msg($"[GarageConsole] {reason}");
        }

        public void DumpCurrentSceneMaterials()
        {
            DumpActiveRenderers(_activeSceneName);
        }

        public void SaveConfig()
        {
            try
            {
                Directory.CreateDirectory(UserDataDir);
                File.WriteAllText(ConfigPath, JsonSerializer.Serialize(_config, JsonOpts));
                _lastConfigWriteUtc = File.GetLastWriteTimeUtc(ConfigPath);
                LoggerInstance.Msg($"Saved preset '{_config.PresetName}' to {ConfigPath}.");
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"Could not save config at {ConfigPath}: {ex.Message}");
            }
        }

        private static bool IsNonPlayableScene(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName)) return true;
            return sceneName.IndexOf("bootstrap", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   sceneName.IndexOf("transition", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   sceneName.IndexOf("loading", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   sceneName.IndexOf("splash", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   sceneName.IndexOf("preload", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   sceneName.IndexOf("init", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsTitleScene(string sceneName)
        {
            return sceneName.IndexOf("title", StringComparison.OrdinalIgnoreCase) >= 0;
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
                _hasDumpedThisScene = true;
                _dumpedScenes.Add(sceneName);
                var sb = new StringBuilder();
                sb.AppendLine();
                sb.AppendLine($"# === Scene: {sceneName} ({DateTime.UtcNow:u}) ===");

                var renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
                if (renderers == null)
                {
                    LoggerInstance.Msg("FindObjectsOfType<Renderer> returned null.");
                    return;
                }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int written = 0;

                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || IsInsideConsole(r.transform)) continue;
                    string objName = r.gameObject != null ? r.gameObject.name : "(unknown)";
                    var mats = r.sharedMaterials;
                    if (mats == null) continue;

                    for (int j = 0; j < mats.Length; j++)
                    {
                        var m = mats[j];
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
                            written++;
                        }
                    }
                }

                // Append instead of overwrite so Title + Garage dumps are all preserved
                File.AppendAllText(DumpPath, sb.ToString());
                LoggerInstance.Msg($"Appended {written} entries (from {seen.Count} unique) for '{sceneName}' to {DumpPath}");
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"Material dump failed: {ex.Message}");
            }
        }

        private void ApplyPaletteToScene()
        {
            try
            {
                Color primary = ParseHex(_config.PrimaryColor, new Color(0.66f, 0.15f, 0.12f, 1f));
                Color secondary = ParseHex(_config.SecondaryColor, new Color(0.83f, 0.64f, 0.27f, 1f));
                Color arcGlow = ParseHex(_config.ArcReactorColor, new Color(0.55f, 0.91f, 1f, 1f));
                Color repulsorGlow = ParseHex(_config.RepulsorColor, new Color(0.66f, 0.94f, 1f, 1f));
                Color visorGlow = ParseHex(_config.VisorColor, new Color(0.85f, 0.98f, 1f, 1f));

                int touched = 0;
                var renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(false);
                if (renderers == null) return;
                if (_lastAppliedCount < 0)
                    LoggerInstance.Msg($"[Diag] ApplyPalette scanning {renderers.Length} renderers in '{_activeSceneName}'.");

                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || IsInsideConsole(r.transform)) continue;

                    string objName = r.gameObject != null ? r.gameObject.name : string.Empty;
                    var shared = r.sharedMaterials;
                    if (shared == null) continue;

                    for (int j = 0; j < shared.Length; j++)
                    {
                        var m = shared[j];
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
                    LoggerInstance.Msg($"Applied '{_config.PresetName}' across {touched} active material slots in '{_activeSceneName}'.");
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"ApplyPaletteToScene error: {ex.Message}");
            }
        }

        private static bool IsInsideConsole(Transform? t)
        {
            while (t != null)
            {
                if (t.name == "ArmorForge_GarageConsole")
                    return true;
                t = t.parent;
            }
            return false;
        }

        private static void ApplyArmor(Material m, Color color, float metallic, float smoothness)
        {
            for (int i = 0; i < AlbedoProps.Length; i++)
            {
                if (m.HasProperty(AlbedoProps[i]))
                    m.SetColor(AlbedoProps[i], color);
            }
            for (int i = 0; i < MetallicProps.Length; i++)
            {
                if (m.HasProperty(MetallicProps[i]))
                    m.SetFloat(MetallicProps[i], metallic);
            }
            for (int i = 0; i < SmoothnessProps.Length; i++)
            {
                string prop = SmoothnessProps[i];
                if (m.HasProperty(prop))
                {
                    float value = prop == "_Roughness" ? 1f - smoothness : smoothness;
                    m.SetFloat(prop, value);
                }
            }
        }

        private static void ApplyEmission(Material m, Color color, float intensity)
        {
            Color hdr = color * intensity;
            for (int i = 0; i < EmissionProps.Length; i++)
            {
                if (m.HasProperty(EmissionProps[i]))
                    m.SetColor(EmissionProps[i], hdr);
            }
            for (int i = 0; i < AlbedoProps.Length; i++)
            {
                if (m.HasProperty(AlbedoProps[i]))
                    m.SetColor(AlbedoProps[i], color);
            }
        }

        private static bool ContainsAny(string haystack, string[]? needles)
        {
            if (string.IsNullOrEmpty(haystack) || needles == null)
                return false;
            for (int i = 0; i < needles.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(needles[i]) &&
                    haystack.IndexOf(needles[i], StringComparison.OrdinalIgnoreCase) >= 0)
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
