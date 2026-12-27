using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using HarmonyLib;
using Il2CppSalmon;
using Il2CppSalmon.Garage.SuitStation.Views;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: MelonInfo(typeof(IronManColorMod.SuitColorMod), "IronManColorMod", "1.2.0", "ArmorForge")]
[assembly: MelonGame("Camouflaj", "Marvel's Iron Man VR")]

namespace IronManColorMod
{
    public sealed class ModConfig
    {
        public string PresetName { get; set; } = "Mark LXXXV";
        public bool CustomOverrideEnabled { get; set; } = true;
        public string PrimaryColor { get; set; } = "#A8261E";
        public string SecondaryColor { get; set; } = "#D4A244";
        public string ArcReactorColor { get; set; } = "#8BE7FF";
        public string RepulsorColor { get; set; } = "#A8F0FF";
        public string VisorColor { get; set; } = "#D8FAFF";
        public float Metallic { get; set; } = 0.88f;
        public float Smoothness { get; set; } = 0.72f;
        public float EmissionIntensity { get; set; } = 3.20f;
        public bool ShowOnDecosTablet { get; set; } = true;
        public bool ShowConsoleInGarage { get; set; } = false;
        public bool ConsoleOnlyInGarage { get; set; } = true;
        public float GazeClickSeconds { get; set; } = 0.55f;
        public string[] GarageSceneKeywords { get; set; } = new[] { "garage", "armory", "malibu", "workshop", "hangar", "hub" };
        public bool DumpMaterialsOnBoot { get; set; } = true;
        public bool HotReloadConfig { get; set; } = true;
        public float ScanIntervalSeconds { get; set; } = 3.0f;
        public bool RequireSuitHierarchy { get; set; } = true;
        public string[] ExactMaterialAllowlist { get; set; } = Array.Empty<string>();
        public string[] SuitAnchorKeywords { get; set; } = Array.Empty<string>();
        public string[] PrimaryKeywords { get; set; } = new[] { "helmet", "torso", "legs", "upperarm", "gauntlet", "hand", "armor", "suit", "body" };
        public string[] SecondaryKeywords { get; set; } = new[] { "greeble", "gold", "trim", "secondary", "accent", "faceplate" };
        public string[] GlowKeywords { get; set; } = new[] { "reactor", "repulsor", "thruster", "unibeam", "glow", "emiss" };
        public string[] VisorKeywords { get; set; } = new[] { "visor", "eye", "optic" };
        public string[] ExcludeKeywords { get; set; } = new[] { "reactorglass", "glass", "shadow", "ui", "hud", "malibu", "floor" };
    }

    // Standard MelonMod lifecycle + targeted Harmony hooks on verified Camouflaj classes:
    // - Il2CppSalmon.SuitDecoApplicator
    // - Il2CppSalmon.PlayerSuitRenderers
    // - Il2CppSalmon.Garage.SuitStation.Views.SuitDecosDisplay
    // - Il2CppSalmon.Garage.SuitStation.Views.SuitHolotableUIScreenDecos
    // Zero global FindObjectsOfType<Renderer>() recoloring — Malibu Garage can NEVER be tinted.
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

        private static readonly string[] AlbedoProps = { "_BaseColor", "_Color", "_AlbedoColor", "_TintColor", "_MainColor", "_DiffuseColor", "_Color01" };
        private static readonly string[] EmissionProps = { "_EmissionColor", "_EmissiveColor", "_GlowColor" };
        private static readonly string[] MetallicProps = { "_Metallic", "_Metalness" };
        private static readonly string[] SmoothnessProps = { "_Smoothness", "_Glossiness", "_Roughness" };

        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };

        private static SuitColorMod? _instance;
        private static bool _suppressReapply;

        private ModConfig _config = new();
        private SuitConsole? _console;
        private DateTime _lastConfigWriteUtc = DateTime.MinValue;
        private float _sceneReadyTime = float.MaxValue;
        private float _nextScanTime;
        private bool _loggedFirstUpdate;
        private int _lastAppliedCount = -1;
        private string _activeSceneName = string.Empty;
        private bool _isNonPlayableScene = true;
        private SuitHolotableUIScreenDecos? _activeDecosTablet;
        private readonly HashSet<string> _dumpedShaders = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _dumpedMaterials = new(StringComparer.OrdinalIgnoreCase);

        public ModConfig Config => _config;

        public override void OnInitializeMelon()
        {
            _instance = this;
            EnsureAndLoadConfig();
            _console = new SuitConsole(this);
            InstallHarmonyPatches();
            LoggerInstance.Msg($"Loaded IronManColorMod v1.2.0 preset '{_config.PresetName}' (SuitDecoApplicator + CUSTOM DECOS tablet hooks).");
        }

        private void InstallHarmonyPatches()
        {
            TryPatch(
                AccessTools.Method(typeof(SuitHolotableUIScreenDecos), "Show", Type.EmptyTypes),
                nameof(Postfix_DecosTabletShow),
                "SuitHolotableUIScreenDecos.Show");

            TryPatch(
                AccessTools.Method(typeof(SuitHolotableUIScreenDecos), "Hide", Type.EmptyTypes),
                nameof(Postfix_DecosTabletHide),
                "SuitHolotableUIScreenDecos.Hide");

            TryPatch(
                AccessTools.Method(typeof(SuitHolotableUIScreenDecos), "OnDestroy", Type.EmptyTypes),
                nameof(Postfix_DecosTabletDestroy),
                "SuitHolotableUIScreenDecos.OnDestroy");

            TryPatch(
                AccessTools.Method(typeof(SuitHolotableUIScreenDecos), "EndDecoChange"),
                nameof(Postfix_DecoChangeFinished),
                "SuitHolotableUIScreenDecos.EndDecoChange");

            TryPatch(
                AccessTools.Method(typeof(SuitDecoApplicator), "ApplyActiveDeco", Type.EmptyTypes),
                nameof(Postfix_SuitDecoApplied),
                "SuitDecoApplicator.ApplyActiveDeco");

            TryPatch(
                AccessTools.Method(typeof(SuitDecoApplicator), "SwapActiveDeco", Type.EmptyTypes),
                nameof(Postfix_SuitDecoApplied),
                "SuitDecoApplicator.SwapActiveDeco");

            TryPatch(
                AccessTools.Method(typeof(SuitDecosDisplay), "OnFinalAnimationFinish", Type.EmptyTypes),
                nameof(Postfix_GarageDecoDisplayFinished),
                "SuitDecosDisplay.OnFinalAnimationFinish");

            TryPatch(
                AccessTools.Method(typeof(PlayerSuitRenderers), "ShowArmor", Type.EmptyTypes),
                nameof(Postfix_PlayerArmorShown),
                "PlayerSuitRenderers.ShowArmor");
        }

        private void TryPatch(MethodInfo? target, string postfixName, string label)
        {
            try
            {
                if (target == null)
                {
                    LoggerInstance.Warning($"[Harmony] Method not found: {label}");
                    return;
                }
                var postfix = AccessTools.Method(typeof(SuitColorMod), postfixName);
                if (postfix == null)
                {
                    LoggerInstance.Warning($"[Harmony] Postfix not found: {postfixName}");
                    return;
                }
                HarmonyInstance.Patch(target, postfix: new HarmonyMethod(postfix));
                LoggerInstance.Msg($"[Harmony] Hooked {label}");
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"[Harmony] Failed to hook {label}: {ex.Message}");
            }
        }

        private static void Postfix_DecosTabletShow(SuitHolotableUIScreenDecos __instance)
        {
            if (_instance == null || __instance == null) return;
            try
            {
                _instance._activeDecosTablet = __instance;
                if (_instance._config.ShowOnDecosTablet)
                {
                    _instance._console?.AttachToDecosTablet(__instance.transform);
                    _instance.LoggerInstance.Msg("[DecosTablet] Opened — attached Armor Forge controls to CUSTOM DECOS.");
                }
                if (_instance._config.CustomOverrideEnabled)
                    _instance.ApplyPaletteToSuits("DecosTablet.Show");
            }
            catch (Exception ex)
            {
                _instance.LoggerInstance.Warning($"[DecosTablet] Show hook error: {ex.Message}");
            }
        }

        private static void Postfix_DecosTabletHide(SuitHolotableUIScreenDecos __instance)
        {
            if (_instance == null) return;
            try
            {
                if (_instance._activeDecosTablet == __instance)
                    _instance._activeDecosTablet = null;
                _instance._console?.DetachFromDecosTablet();
            }
            catch (Exception ex)
            {
                _instance.LoggerInstance.Warning($"[DecosTablet] Hide hook error: {ex.Message}");
            }
        }

        private static void Postfix_DecosTabletDestroy(SuitHolotableUIScreenDecos __instance)
        {
            if (_instance == null) return;
            if (_instance._activeDecosTablet == __instance)
            {
                _instance._activeDecosTablet = null;
                _instance._console?.DetachFromDecosTablet();
            }
        }

        private static void Postfix_DecoChangeFinished()
        {
            if (_instance == null || _suppressReapply || !_instance._config.CustomOverrideEnabled) return;
            _instance.ApplyPaletteToSuits("EndDecoChange");
        }

        private static void Postfix_SuitDecoApplied(SuitDecoApplicator __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.DumpMaterialsOnBoot)
                _instance.DumpObjectSuitMaterials(__instance.gameObject, "SuitDecoApplicator");
            if (_instance._config.CustomOverrideEnabled)
                _instance.ApplyPaletteToGameObject(__instance.gameObject, "SuitDecoApplicator");
        }

        private static void Postfix_GarageDecoDisplayFinished(SuitDecosDisplay __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.DumpMaterialsOnBoot)
                _instance.DumpObjectSuitMaterials(__instance.gameObject, "SuitDecosDisplay");
            if (_instance._config.CustomOverrideEnabled)
                _instance.ApplyPaletteToGameObject(__instance.gameObject, "SuitDecosDisplay");
        }

        private static void Postfix_PlayerArmorShown(PlayerSuitRenderers __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.DumpMaterialsOnBoot)
                _instance.DumpObjectSuitMaterials(__instance.gameObject, "PlayerSuitRenderers");
            if (_instance._config.CustomOverrideEnabled)
                _instance.ApplyPaletteToGameObject(__instance.gameObject, "PlayerSuitRenderers");
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            _activeSceneName = sceneName ?? string.Empty;
            _isNonPlayableScene = IsNonPlayableScene(_activeSceneName);
            _loggedFirstUpdate = false;
            _lastAppliedCount = -1;
            _activeDecosTablet = null;
            _sceneReadyTime = UnityEngine.Time.unscaledTime + 2.5f;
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

            float now = UnityEngine.Time.unscaledTime;
            if (now < _sceneReadyTime)
                return;

            if (!_loggedFirstUpdate)
            {
                _loggedFirstUpdate = true;
                LoggerInstance.Msg($"[SafeBoot] Active in scene '{_activeSceneName}'.");
            }

            // Auto-hide tablet panel if the native CUSTOM DECOS screen became inactive
            if (_activeDecosTablet != null &&
                (_activeDecosTablet.gameObject == null || !_activeDecosTablet.gameObject.activeInHierarchy))
            {
                _activeDecosTablet = null;
                _console?.DetachFromDecosTablet();
            }

            bool needConsole = _console != null && (_console.IsAttachedToTablet || _config.ShowConsoleInGarage);
            if (needConsole)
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

            if (IsTitleScene(_activeSceneName))
                return;

            if (now < _nextScanTime)
                return;

            _nextScanTime = now + Math.Max(1.5f, _config.ScanIntervalSeconds);

            if (_config.HotReloadConfig)
            {
                TryHotReloadConfig();
            }

            if (_config.CustomOverrideEnabled)
            {
                ApplyPaletteToSuits("Periodic");
            }
        }

        public void ForceApplyAndLog(string reason)
        {
            if (_config.CustomOverrideEnabled)
            {
                ApplyPaletteToSuits(reason);
            }
            else
            {
                RestoreVanillaDecos();
            }
            LoggerInstance.Msg($"[DecosTablet] {reason}");
        }

        public void SetCustomOverrideEnabled(bool enabled)
        {
            _config.CustomOverrideEnabled = enabled;
            if (enabled)
            {
                ApplyPaletteToSuits("OverrideEnabled");
            }
            else
            {
                RestoreVanillaDecos();
            }
            LoggerInstance.Msg($"[DecosTablet] Custom override -> {(enabled ? "ON" : "VANILLA")}");
        }

        public void RestoreVanillaDecos()
        {
            _suppressReapply = true;
            try
            {
                var applicators = UnityEngine.Object.FindObjectsOfType<SuitDecoApplicator>(true);
                if (applicators == null) return;
                for (int i = 0; i < applicators.Length; i++)
                {
                    var app = applicators[i];
                    if (app == null) continue;
                    try
                    {
                        app.ApplyActiveDeco();
                    }
                    catch (Exception ex)
                    {
                        LoggerInstance.Warning($"Could not restore vanilla deco: {ex.Message}");
                    }
                }
                _lastAppliedCount = 0;
            }
            finally
            {
                _suppressReapply = false;
            }
        }

        public void DumpCurrentSceneMaterials()
        {
            DumpAllSuitShaders();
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
                    if (_config.CustomOverrideEnabled)
                        ApplyPaletteToSuits("HotReload");
                    else
                        RestoreVanillaDecos();
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"Hot-reload failed: {ex.Message}");
            }
        }

        private void DumpAllSuitShaders()
        {
            try
            {
                int found = 0;
                var applicators = UnityEngine.Object.FindObjectsOfType<SuitDecoApplicator>(true);
                if (applicators != null)
                {
                    for (int i = 0; i < applicators.Length; i++)
                    {
                        if (applicators[i] != null)
                        {
                            DumpObjectSuitMaterials(applicators[i].gameObject, "SuitDecoApplicator");
                            found++;
                        }
                    }
                }
                var displays = UnityEngine.Object.FindObjectsOfType<SuitDecosDisplay>(true);
                if (displays != null)
                {
                    for (int i = 0; i < displays.Length; i++)
                    {
                        if (displays[i] != null)
                        {
                            DumpObjectSuitMaterials(displays[i].gameObject, "SuitDecosDisplay");
                            found++;
                        }
                    }
                }
                var armor = UnityEngine.Object.FindObjectsOfType<PlayerSuitRenderers>(true);
                if (armor != null)
                {
                    for (int i = 0; i < armor.Length; i++)
                    {
                        if (armor[i] != null)
                        {
                            DumpObjectSuitMaterials(armor[i].gameObject, "PlayerSuitRenderers");
                            found++;
                        }
                    }
                }
                LoggerInstance.Msg($"Dumped suit materials from {found} suit component(s) to {DumpPath}");
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"DumpAllSuitShaders failed: {ex.Message}");
            }
        }

        private void DumpObjectSuitMaterials(GameObject? go, string source)
        {
            if (go == null) return;
            try
            {
                var renderers = go.GetComponentsInChildren<Renderer>(true);
                if (renderers == null || renderers.Length == 0) return;

                var sb = new StringBuilder();
                int added = 0;

                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || IsInsideConsole(r.transform)) continue;
                    var mats = r.sharedMaterials;
                    if (mats == null) continue;

                    for (int j = 0; j < mats.Length; j++)
                    {
                        var m = mats[j];
                        if (m == null) continue;
                        string matName = m.name ?? "(unnamed)";
                        string shaderName = m.shader != null ? m.shader.name : "(none)";
                        string matKey = $"{source}|{r.gameObject?.name}|{matName}|{shaderName}";
                        if (_dumpedMaterials.Add(matKey))
                        {
                            sb.AppendLine($"[{source}] {r.gameObject?.name} | {matName} | {shaderName}");
                            added++;
                        }

                        if (m.shader != null && _dumpedShaders.Add(shaderName))
                        {
                            sb.AppendLine($"  SHADER PROPS ({shaderName}):");
                            try
                            {
                                int count = m.shader.GetPropertyCount();
                                var propNames = new List<string>();
                                for (int p = 0; p < count; p++)
                                {
                                    var pType = m.shader.GetPropertyType(p);
                                    if (pType == ShaderPropertyType.Color ||
                                        pType == ShaderPropertyType.Float ||
                                        pType == ShaderPropertyType.Range)
                                    {
                                        propNames.Add($"{m.shader.GetPropertyName(p)}:{pType}");
                                    }
                                }
                                sb.AppendLine("    " + string.Join(", ", propNames));
                            }
                            catch (Exception ex)
                            {
                                sb.AppendLine($"    (could not enumerate shader properties: {ex.Message})");
                            }
                        }
                    }
                }

                if (added > 0)
                {
                    File.AppendAllText(DumpPath, $"\n# === {source} in '{_activeSceneName}' ({DateTime.UtcNow:u}) ===\n" + sb);
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"DumpObjectSuitMaterials error ({source}): {ex.Message}");
            }
        }

        private void ApplyPaletteToSuits(string reason)
        {
            try
            {
                int totalTouched = 0;
                var seenMats = new HashSet<int>();

                var applicators = UnityEngine.Object.FindObjectsOfType<SuitDecoApplicator>(true);
                if (applicators != null)
                {
                    for (int i = 0; i < applicators.Length; i++)
                    {
                        var app = applicators[i];
                        if (app == null) continue;
                        if (_config.DumpMaterialsOnBoot)
                            DumpObjectSuitMaterials(app.gameObject, "SuitDecoApplicator");
                        totalTouched += ApplyToSuitRenderers(app.gameObject, seenMats);
                    }
                }

                var displays = UnityEngine.Object.FindObjectsOfType<SuitDecosDisplay>(true);
                if (displays != null)
                {
                    for (int i = 0; i < displays.Length; i++)
                    {
                        var disp = displays[i];
                        if (disp == null) continue;
                        if (_config.DumpMaterialsOnBoot)
                            DumpObjectSuitMaterials(disp.gameObject, "SuitDecosDisplay");
                        totalTouched += ApplyToSuitRenderers(disp.gameObject, seenMats);
                    }
                }

                var playerArmor = UnityEngine.Object.FindObjectsOfType<PlayerSuitRenderers>(true);
                if (playerArmor != null)
                {
                    for (int i = 0; i < playerArmor.Length; i++)
                    {
                        var pa = playerArmor[i];
                        if (pa == null) continue;
                        if (_config.DumpMaterialsOnBoot)
                            DumpObjectSuitMaterials(pa.gameObject, "PlayerSuitRenderers");
                        totalTouched += ApplyToSuitRenderers(pa.gameObject, seenMats);
                    }
                }

                if (totalTouched != _lastAppliedCount)
                {
                    _lastAppliedCount = totalTouched;
                    LoggerInstance.Msg($"Applied '{_config.PresetName}' strictly to {totalTouched} suit material(s) ({reason}).");
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"ApplyPaletteToSuits error: {ex.Message}");
            }
        }

        private void ApplyPaletteToGameObject(GameObject? go, string source)
        {
            if (go == null) return;
            var seenMats = new HashSet<int>();
            int touched = ApplyToSuitRenderers(go, seenMats);
            if (touched > 0)
            {
                LoggerInstance.Msg($"Applied '{_config.PresetName}' to {touched} {source} material(s).");
            }
        }

        private int ApplyToSuitRenderers(GameObject root, HashSet<int> seenMats)
        {
            Color primary = ParseHex(_config.PrimaryColor, new Color(0.66f, 0.15f, 0.12f, 1f));
            Color secondary = ParseHex(_config.SecondaryColor, new Color(0.83f, 0.64f, 0.27f, 1f));
            Color arcGlow = ParseHex(_config.ArcReactorColor, new Color(0.55f, 0.91f, 1f, 1f));
            Color repulsorGlow = ParseHex(_config.RepulsorColor, new Color(0.66f, 0.94f, 1f, 1f));
            Color visorGlow = ParseHex(_config.VisorColor, new Color(0.85f, 0.98f, 1f, 1f));

            bool hasAllowlist = _config.ExactMaterialAllowlist != null && _config.ExactMaterialAllowlist.Length > 0;
            int touched = 0;

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null) return 0;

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
                    int id = m.GetInstanceID();
                    if (!seenMats.Add(id)) continue;

                    string matName = m.name ?? string.Empty;
                    string label = $"{objName} {matName}";

                    if (ContainsAny(label, _config.ExcludeKeywords))
                        continue;

                    if (hasAllowlist && !ContainsAny(matName, _config.ExactMaterialAllowlist))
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
                    else
                    {
                        // Safe because this renderer belongs strictly to SuitDecoApplicator / PlayerSuitRenderers / SuitDecosDisplay
                        ApplyArmor(m, primary, _config.Metallic, _config.Smoothness);
                        touched++;
                    }
                }
            }

            return touched;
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
