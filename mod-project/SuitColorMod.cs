using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(IronManColorMod.SuitColorMod), "IronManColorMod", "1.1.4", "ArmorForge")]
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
        public bool ShowConsoleInGarage { get; set; } = false;
        public bool ConsoleOnlyInGarage { get; set; } = true;
        public float GazeClickSeconds { get; set; } = 0.55f;
        public string[] GarageSceneKeywords { get; set; } = new[] { "garage", "armory", "malibu", "workshop", "hangar", "hub" };
        public bool DumpMaterialsOnBoot { get; set; } = true;
        public bool HotReloadConfig { get; set; } = true;
        public float ScanIntervalSeconds { get; set; } = 3.0f;
        public bool RequireSuitHierarchy { get; set; } = true;
        public string[] ExactMaterialAllowlist { get; set; } = Array.Empty<string>();
        public string[] SuitAnchorKeywords { get; set; } = new[]
        {
            "ironman", "iron_man", "player_suit", "suit_body", "suit_arm", "suit_leg",
            "suit_torso", "suit_helmet", "armor_suit", "gauntlet", "glove", "helmet",
            "chestplate", "pauldron", "forearm", "bicep", "thigh", "shin", "boot",
            "arcreactor", "arc_reactor", "repulsor", "thruster", "unibeam",
            "mk85", "mk_85", "mark85", "mark_", "tony_suit", "armored", "hands_armor"
        };
        public string[] PrimaryKeywords { get; set; } = new[]
        {
            "armor_primary", "suit_primary", "ironman", "iron_man", "helmet",
            "torso", "chestplate", "gauntlet", "glove", "pauldron", "bicep",
            "forearm", "thigh", "shin", "boot"
        };
        public string[] SecondaryKeywords { get; set; } = new[]
        {
            "armor_secondary", "suit_secondary", "armor_gold", "suit_gold",
            "armor_trim", "suit_trim", "faceplate"
        };
        public string[] GlowKeywords { get; set; } = new[]
        {
            "arc_reactor", "arcreactor", "repulsor", "thruster", "unibeam"
        };
        public string[] VisorKeywords { get; set; } = new[]
        {
            "visor", "helmet_eye", "eye_glow", "optic"
        };
        public string[] ExcludeKeywords { get; set; } = new[]
        {
            "hud", "ui", "sky", "terrain", "shadow", "particle", "glass",
            "loading", "transition", "armorforge_garageconsole",
            "malibu", "garage", "floor", "ground", "wall", "ceiling", "roof",
            "table", "cart", "rail", "platform", "pedestal", "stage", "prop",
            "env", "room", "lightmap", "background", "bg_", "ring", "step",
            "stair", "wire", "cable", "deck", "bay", "window", "door", "car",
            "screen", "tablet", "canvas", "button", "arrow", "icon", "swatch",
            "thumbnail", "tile", "menu", "pillar", "beam", "duct", "pipe",
            "vent", "console", "monitor", "desk", "chair", "stool", "crate",
            "shelf", "lamp", "light", "grid", "decoui", "deco_ui"
        };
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
            LoggerInstance.Msg($"Loaded IronManColorMod v1.1.4 preset '{_config.PresetName}' (Malibu-safe suit filter + hierarchy dump).");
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

            if (_config.ShowConsoleInGarage)
            {
                try
                {
                    _console?.Update();
                }
                catch (Exception ex)
                {
                    LoggerInstance.Warning($"Console update error (disabled for this scene): {ex.Message}");
                    _console?.DisableForScene();
                }
            }

            // On Title Scene, avoid auto-mutating menu/transition materials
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

        private static string BuildHierarchyPath(Transform? t, int maxDepth = 8)
        {
            if (t == null) return "(null)";
            var parts = new List<string>(maxDepth);
            Transform? cur = t;
            int depth = 0;
            while (cur != null && depth < maxDepth)
            {
                parts.Add(string.IsNullOrEmpty(cur.name) ? "(unnamed)" : cur.name);
                cur = cur.parent;
                depth++;
            }
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static bool IsExcludedShader(string shaderName)
        {
            if (string.IsNullOrEmpty(shaderName)) return false;
            return shaderName.IndexOf("UI/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   shaderName.IndexOf("Sprites/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   shaderName.IndexOf("Unlit/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   shaderName.IndexOf("TextMeshPro", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   shaderName.IndexOf("Skybox", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   shaderName.IndexOf("Particle", StringComparison.OrdinalIgnoreCase) >= 0;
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
                sb.AppendLine("# Format: [TAG] Parent/Child | Material | Shader");

                var renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
                if (renderers == null)
                {
                    LoggerInstance.Msg("FindObjectsOfType<Renderer> returned null.");
                    return;
                }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var priorityLines = new List<string>();
                var otherLines = new List<string>();

                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || IsInsideConsole(r.transform)) continue;
                    string path = BuildHierarchyPath(r.transform);
                    var mats = r.sharedMaterials;
                    if (mats == null) continue;

                    for (int j = 0; j < mats.Length; j++)
                    {
                        var m = mats[j];
                        if (m == null) continue;
                        string shaderName = m.shader != null ? m.shader.name : "(none)";
                        string matName = m.name ?? "(unnamed)";
                        string key = $"{path} | {matName} | {shaderName}";
                        if (!seen.Add(key)) continue;

                        string label = $"{path} {matName}";
                        bool isExcluded = ContainsAny(label, _config.ExcludeKeywords) || IsExcludedShader(shaderName);
                        bool isSuitCandidate = ContainsAny(label, _config.SuitAnchorKeywords) ||
                                               label.IndexOf("deco", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                               label.IndexOf("armor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                               label.IndexOf("suit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                               label.IndexOf("iron", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                               label.IndexOf("pawn", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                               label.IndexOf("mk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                               label.IndexOf("tony", StringComparison.OrdinalIgnoreCase) >= 0;

                        if (isSuitCandidate && !isExcluded)
                        {
                            priorityLines.Add($"[SUIT] {key}");
                        }
                        else if (isSuitCandidate && isExcluded)
                        {
                            priorityLines.Add($"[EXCLUDED] {key}");
                        }
                        else if (label.IndexOf("malibu", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 label.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 label.IndexOf("plate", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            otherLines.Add($"[ENV] {key}");
                        }
                    }
                }

                int written = 0;
                int limit = 400;
                for (int i = 0; i < priorityLines.Count && written < limit; i++)
                {
                    sb.AppendLine(priorityLines[i]);
                    written++;
                }
                for (int i = 0; i < otherLines.Count && written < limit; i++)
                {
                    sb.AppendLine(otherLines[i]);
                    written++;
                }

                File.AppendAllText(DumpPath, sb.ToString());
                LoggerInstance.Msg($"Appended {written} hierarchy entries (from {seen.Count} unique) for '{sceneName}' to {DumpPath}");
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

                bool hasAllowlist = _config.ExactMaterialAllowlist != null && _config.ExactMaterialAllowlist.Length > 0;
                int touched = 0;
                var renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(false);
                if (renderers == null) return;
                if (_lastAppliedCount < 0)
                    LoggerInstance.Msg($"[Diag] ApplyPalette scanning {renderers.Length} renderers in '{_activeSceneName}' (strictSuitHierarchy={_config.RequireSuitHierarchy}).");

                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || IsInsideConsole(r.transform)) continue;

                    string hierarchyPath = BuildHierarchyPath(r.transform);
                    var shared = r.sharedMaterials;
                    if (shared == null) continue;

                    for (int j = 0; j < shared.Length; j++)
                    {
                        var m = shared[j];
                        if (m == null) continue;
                        string matName = m.name ?? string.Empty;
                        string shaderName = m.shader != null ? m.shader.name : string.Empty;
                        string label = $"{hierarchyPath} {matName}";

                        // Always skip UI/env/Malibu/Garage meshes and non-PBR UI shaders
                        if (ContainsAny(label, _config.ExcludeKeywords) || IsExcludedShader(shaderName))
                            continue;

                        // If an exact material allowlist is configured, only touch those materials
                        if (hasAllowlist && !ContainsAny(matName, _config.ExactMaterialAllowlist))
                            continue;

                        // Safety gate: never recolor arbitrary scene props unless they sit inside a suit anchor
                        if (!hasAllowlist && _config.RequireSuitHierarchy && !ContainsAny(label, _config.SuitAnchorKeywords))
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
                    LoggerInstance.Msg($"Applied '{_config.PresetName}' across {touched} suit material slots in '{_activeSceneName}'.");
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
