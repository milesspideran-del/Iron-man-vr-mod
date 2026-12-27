using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using HarmonyLib;
using Il2CppSalmon;
using Il2CppSalmon.Garage.SuitStation.Views;
using Il2CppSalmon.Garage.Views.SuitCustomization;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: MelonInfo(typeof(IronManColorMod.SuitColorMod), "IronManColorMod", "1.3.0", "ArmorForge")]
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

    // v1.3.0: Strictly targets verified Camouflaj suit classes (zero global Renderer scan, Malibu Garage stays clean):
    // - SuitDecoApplicator (ActiveMaterials, StaticRenderers, ActiveDynamicRenderers + children)
    // - SuitDecosDisplay (DecoApplicator, _materialsMapper + children)
    // - PlayerSuitRenderers (ArmorRenderers + children)
    // - GarageSuitColorManager (_suitMaterial, _runtimeMaterials, _meshRenderers + children)
    // Also supports MaterialPropertyBlock overrides, auto-discovered shader Color properties,
    // and GarageSuitColorShaderSettings HSV groups (_hsvGroupCurrent01..03).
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

        private static readonly string[] KnownAlbedoProps =
        {
            "_BaseColor", "_Color", "_AlbedoColor", "_TintColor", "_MainColor",
            "_DiffuseColor", "_Color01", "_Color1", "_PrimaryColor", "_SecondaryColor",
            "_Tint", "_MainTint", "_BaseTint", "_AlbedoTint", "_SurfaceColor", "_PaintColor"
        };

        private static readonly string[] KnownEmissionProps =
        {
            "_EmissionColor", "_EmissiveColor", "_GlowColor", "_EmissiveTint", "_EmitColor"
        };

        private static readonly string[] MetallicProps = { "_Metallic", "_Metalness", "_Metal" };
        private static readonly string[] SmoothnessProps = { "_Smoothness", "_Glossiness", "_Roughness", "_Gloss" };

        private static readonly string[] HsvCurrentProps =
        {
            "_hsvGroupCurrent01", "_hsvGroupCurrent02", "_hsvGroupCurrent03"
        };

        private static readonly string[] ColorSkipSubstrings =
        {
            "shadow", "fog", "ambient", "outline", "emiss", "glow", "rim", "fresnel", "glass", "dust", "dirt", "scorch", "burn", "hit", "damage"
        };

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
        private readonly Dictionary<int, List<string>> _shaderColorPropsCache = new();
        private bool _loggedShaderSummaryForScene;

        public ModConfig Config => _config;

        public override void OnInitializeMelon()
        {
            _instance = this;
            EnsureAndLoadConfig();
            _console = new SuitConsole(this);
            InstallHarmonyPatches();
            LoggerInstance.Msg($"Loaded IronManColorMod v1.3.0 preset '{_config.PresetName}' (deep SuitDecoApplicator + GarageSuitColorManager + MPB support).");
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

            TryPatch(
                AccessTools.Method(typeof(GarageSuitColorManager), "SwapColorSchemes", Type.EmptyTypes),
                nameof(Postfix_GarageColorManagerUpdated),
                "GarageSuitColorManager.SwapColorSchemes");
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
                    _instance.LoggerInstance.Msg("[DecosTablet] Opened — attached Armour Design Center.");
                }
                if (_instance._config.CustomOverrideEnabled)
                    _instance.ApplyPaletteToSuits("DecosTablet.Show", verbose: true);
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
            _instance.ApplyPaletteToSuits("EndDecoChange", verbose: true);
        }

        private static void Postfix_SuitDecoApplied(SuitDecoApplicator __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.CustomOverrideEnabled)
                _instance.ApplyPaletteToSuits("SuitDecoApplicator", verbose: false);
        }

        private static void Postfix_GarageDecoDisplayFinished(SuitDecosDisplay __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.CustomOverrideEnabled)
                _instance.ApplyPaletteToSuits("SuitDecosDisplay", verbose: true);
        }

        private static void Postfix_PlayerArmorShown(PlayerSuitRenderers __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.CustomOverrideEnabled)
                _instance.ApplyPaletteToSuits("PlayerSuitRenderers", verbose: false);
        }

        private static void Postfix_GarageColorManagerUpdated()
        {
            if (_instance == null || _suppressReapply || !_instance._config.CustomOverrideEnabled) return;
            _instance.ApplyPaletteToSuits("GarageSuitColorManager", verbose: true);
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            _activeSceneName = sceneName ?? string.Empty;
            _isNonPlayableScene = IsNonPlayableScene(_activeSceneName);
            _loggedFirstUpdate = false;
            _loggedShaderSummaryForScene = false;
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
                ApplyPaletteToSuits("Periodic", verbose: !_loggedShaderSummaryForScene);
            }
        }

        public void ForceApplyAndLog(string reason)
        {
            if (_config.CustomOverrideEnabled)
            {
                ApplyPaletteToSuits(reason, verbose: true);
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
                ApplyPaletteToSuits("OverrideEnabled", verbose: true);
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
            _dumpedMaterials.Clear();
            _dumpedShaders.Clear();
            var targets = CollectSuitTargets(out string countsLabel);
            WriteSuitDump(targets, forceLogSummary: true, countsLabel);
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

        private sealed class SuitTargets
        {
            public readonly Dictionary<int, Renderer> Renderers = new();
            public readonly Dictionary<int, Material> DirectMaterials = new();
            public readonly Dictionary<int, string> Sources = new();
        }

        private SuitTargets CollectSuitTargets(out string countsLabel)
        {
            var targets = new SuitTargets();
            int nApps = 0, nDisps = 0, nArmor = 0, nColorMgr = 0;

            try
            {
                var apps = UnityEngine.Object.FindObjectsOfType<SuitDecoApplicator>(true);
                if (apps != null)
                {
                    nApps = apps.Length;
                    for (int i = 0; i < apps.Length; i++)
                    {
                        var app = apps[i];
                        if (app == null) continue;
                        AddChildrenRenderers(app.gameObject, "SuitDecoApplicator", targets);
                        ExtractMemberTargets(app, "StaticRenderers", "SuitDecoApplicator.Static", targets);
                        ExtractMemberTargets(app, "_staticRenderers", "SuitDecoApplicator._static", targets);
                        ExtractMemberTargets(app, "ActiveDynamicRenderers", "SuitDecoApplicator.Dyn", targets);
                        ExtractMemberTargets(app, "_dynamicRenderers", "SuitDecoApplicator._dyn", targets);
                        ExtractMemberTargets(app, "ActiveMaterials", "SuitDecoApplicator.ActiveMats", targets);
                        ExtractMemberTargets(app, "_runtimeMaterials", "SuitDecoApplicator._runtimeMats", targets);
                    }
                }
            }
            catch (Exception ex) { LoggerInstance.Warning($"Collect SuitDecoApplicator error: {ex.Message}"); }

            try
            {
                var disps = UnityEngine.Object.FindObjectsOfType<SuitDecosDisplay>(true);
                if (disps != null)
                {
                    nDisps = disps.Length;
                    for (int i = 0; i < disps.Length; i++)
                    {
                        var disp = disps[i];
                        if (disp == null) continue;
                        AddChildrenRenderers(disp.gameObject, "SuitDecosDisplay", targets);
                        ExtractMemberTargets(disp, "DecoApplicator", "SuitDecosDisplay.App", targets);
                        ExtractMemberTargets(disp, "_suitDecoApplicator", "SuitDecosDisplay._app", targets);
                        ExtractMemberTargets(disp, "_materialsMapper", "SuitDecosDisplay.Mapper", targets);
                    }
                }
            }
            catch (Exception ex) { LoggerInstance.Warning($"Collect SuitDecosDisplay error: {ex.Message}"); }

            try
            {
                var armor = UnityEngine.Object.FindObjectsOfType<PlayerSuitRenderers>(true);
                if (armor != null)
                {
                    nArmor = armor.Length;
                    for (int i = 0; i < armor.Length; i++)
                    {
                        var pa = armor[i];
                        if (pa == null) continue;
                        AddChildrenRenderers(pa.gameObject, "PlayerSuitRenderers", targets);
                        ExtractMemberTargets(pa, "ArmorRenderers", "PlayerSuitRenderers.Armor", targets);
                        ExtractMemberTargets(pa, "_armorRenderers", "PlayerSuitRenderers._armor", targets);
                    }
                }
            }
            catch (Exception ex) { LoggerInstance.Warning($"Collect PlayerSuitRenderers error: {ex.Message}"); }

            try
            {
                var mgrs = UnityEngine.Object.FindObjectsOfType<GarageSuitColorManager>(true);
                if (mgrs != null)
                {
                    nColorMgr = mgrs.Length;
                    for (int i = 0; i < mgrs.Length; i++)
                    {
                        var mgr = mgrs[i];
                        if (mgr == null) continue;
                        AddChildrenRenderers(mgr.gameObject, "GarageSuitColorManager", targets);
                        ExtractMemberTargets(mgr, "_meshRenderers", "GarageColorMgr.Renderers", targets);
                        ExtractMemberTargets(mgr, "_suitMaterial", "GarageColorMgr.SuitMat", targets);
                        ExtractMemberTargets(mgr, "_runtimeMaterials", "GarageColorMgr.RuntimeMats", targets);
                    }
                }
            }
            catch (Exception ex) { LoggerInstance.Warning($"Collect GarageSuitColorManager error: {ex.Message}"); }

            countsLabel = $"apps={nApps} disps={nDisps} armor={nArmor} colorMgr={nColorMgr} | renderers={targets.Renderers.Count} directMats={targets.DirectMaterials.Count}";
            return targets;
        }

        private static void AddChildrenRenderers(GameObject? go, string source, SuitTargets targets)
        {
            if (go == null) return;
            try
            {
                var renderers = go.GetComponentsInChildren<Renderer>(true);
                if (renderers == null) return;
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || IsInsideConsole(r.transform)) continue;
                    int id = r.GetInstanceID();
                    targets.Renderers[id] = r;
                    if (!targets.Sources.ContainsKey(id))
                        targets.Sources[id] = source;
                }
            }
            catch { }
        }

        private static void ExtractMemberTargets(object? host, string memberName, string source, SuitTargets targets, int depth = 0)
        {
            if (host == null || depth > 2) return;
            try
            {
                object? val = GetMemberValue(host, memberName);
                if (val == null) return;
                CollectObjectValue(val, source, targets, depth + 1);
            }
            catch { }
        }

        private static void CollectObjectValue(object? val, string source, SuitTargets targets, int depth)
        {
            if (val == null || depth > 3) return;

            if (val is Material mat)
            {
                if (mat != null)
                {
                    int id = mat.GetInstanceID();
                    targets.DirectMaterials[id] = mat;
                    if (!targets.Sources.ContainsKey(id))
                        targets.Sources[id] = source;
                }
                return;
            }

            if (val is Renderer rend)
            {
                if (rend != null && !IsInsideConsole(rend.transform))
                {
                    int id = rend.GetInstanceID();
                    targets.Renderers[id] = rend;
                    if (!targets.Sources.ContainsKey(id))
                        targets.Sources[id] = source;
                }
                return;
            }

            if (val is Component comp && comp != null)
            {
                // Recurse into referenced SuitDecoApplicator
                if (comp is SuitDecoApplicator subApp)
                {
                    AddChildrenRenderers(subApp.gameObject, source, targets);
                    ExtractMemberTargets(subApp, "StaticRenderers", source + ".Static", targets, depth);
                    ExtractMemberTargets(subApp, "ActiveMaterials", source + ".ActiveMats", targets, depth);
                    return;
                }
                AddChildrenRenderers(comp.gameObject, source, targets);
                return;
            }

            if (val is Array arr)
            {
                for (int i = 0; i < arr.Length; i++)
                    CollectObjectValue(arr.GetValue(i), source, targets, depth + 1);
                return;
            }

            if (val is IEnumerable en && val is not string)
            {
                foreach (var item in en)
                    CollectObjectValue(item, source, targets, depth + 1);
                return;
            }

            // Il2Cpp generic List / Dictionary support via Count + get_Item
            try
            {
                var countProp = val.GetType().GetProperty("Count", BindingFlags.Instance | BindingFlags.Public);
                var itemMethod = val.GetType().GetMethod("get_Item", BindingFlags.Instance | BindingFlags.Public);
                if (countProp != null && itemMethod != null && itemMethod.GetParameters().Length == 1)
                {
                    var paramType = itemMethod.GetParameters()[0].ParameterType;
                    if (paramType == typeof(int))
                    {
                        int count = Convert.ToInt32(countProp.GetValue(val));
                        int max = Math.Min(count, 128);
                        for (int i = 0; i < max; i++)
                        {
                            CollectObjectValue(itemMethod.Invoke(val, new object[] { i }), source, targets, depth + 1);
                        }
                        return;
                    }
                }
            }
            catch { }

            // SuitDecoMaterialMapper or wrapper object holding _renderer / _material
            if (depth <= 2)
            {
                ExtractMemberTargets(val, "_renderer", source, targets, depth);
                ExtractMemberTargets(val, "_renderers", source, targets, depth);
                ExtractMemberTargets(val, "_material", source, targets, depth);
                ExtractMemberTargets(val, "_materials", source, targets, depth);
            }
        }

        private static object? GetMemberValue(object host, string name)
        {
            Type t = host.GetType();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var prop = t.GetProperty(name, flags);
            if (prop != null && prop.CanRead && prop.GetIndexParameters().Length == 0)
            {
                try { return prop.GetValue(host); } catch { }
            }
            var field = t.GetField(name, flags);
            if (field != null)
            {
                try { return field.GetValue(host); } catch { }
            }
            return null;
        }

        private void ApplyPaletteToSuits(string reason, bool verbose)
        {
            try
            {
                var targets = CollectSuitTargets(out string countsLabel);

                if (_config.DumpMaterialsOnBoot && (verbose || !_loggedShaderSummaryForScene))
                {
                    WriteSuitDump(targets, forceLogSummary: verbose || !_loggedShaderSummaryForScene, countsLabel);
                }

                Color primary = ParseHex(_config.PrimaryColor, new Color(0.66f, 0.15f, 0.12f, 1f));
                Color secondary = ParseHex(_config.SecondaryColor, new Color(0.83f, 0.64f, 0.27f, 1f));
                Color arcGlow = ParseHex(_config.ArcReactorColor, new Color(0.55f, 0.91f, 1f, 1f));
                Color repulsorGlow = ParseHex(_config.RepulsorColor, new Color(0.66f, 0.94f, 1f, 1f));
                Color visorGlow = ParseHex(_config.VisorColor, new Color(0.85f, 0.98f, 1f, 1f));

                bool hasAllowlist = _config.ExactMaterialAllowlist != null && _config.ExactMaterialAllowlist.Length > 0;
                var seenMats = new HashSet<int>();
                var touchedProps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int touched = 0;

                // 1) Renderers + MaterialPropertyBlock handling
                foreach (var kv in targets.Renderers)
                {
                    var r = kv.Value;
                    if (r == null || IsInsideConsole(r.transform)) continue;
                    string objName = r.gameObject != null ? r.gameObject.name : string.Empty;

                    Material[]? shared = null;
                    try { shared = r.sharedMaterials; } catch { }
                    if (shared == null) continue;

                    for (int j = 0; j < shared.Length; j++)
                    {
                        var m = shared[j];
                        if (m == null) continue;
                        string matName = m.name ?? string.Empty;
                        string label = $"{objName} {matName}";

                        if (ContainsAny(label, _config.ExcludeKeywords))
                            continue;
                        if (hasAllowlist && !ContainsAny(matName, _config.ExactMaterialAllowlist))
                            continue;

                        bool isVisor = ContainsAny(label, _config.VisorKeywords);
                        bool isGlow = !isVisor && ContainsAny(label, _config.GlowKeywords);
                        bool isSecondary = !isVisor && !isGlow && ContainsAny(label, _config.SecondaryKeywords);
                        bool isRepulsor = label.IndexOf("repulsor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                          label.IndexOf("thruster", StringComparison.OrdinalIgnoreCase) >= 0;

                        Color chosen = isVisor ? visorGlow :
                                       isGlow ? (isRepulsor ? repulsorGlow : arcGlow) :
                                       isSecondary ? secondary : primary;

                        int matId = m.GetInstanceID();
                        if (seenMats.Add(matId))
                        {
                            if (isVisor || isGlow)
                                ApplyEmission(m, chosen, _config.EmissionIntensity, touchedProps);
                            else
                                ApplyArmor(m, chosen, primary, secondary, _config.Metallic, _config.Smoothness, touchedProps);
                            touched++;
                        }

                        // If the renderer carries a MaterialPropertyBlock, mirror the color there so it can't override us
                        try
                        {
                            if (r.HasPropertyBlock())
                            {
                                var mpb = new MaterialPropertyBlock();
                                r.GetPropertyBlock(mpb);
                                foreach (var prop in KnownAlbedoProps)
                                    if (m.HasProperty(prop)) mpb.SetColor(prop, chosen);
                                if (isVisor || isGlow)
                                {
                                    Color hdr = chosen * _config.EmissionIntensity;
                                    foreach (var prop in KnownEmissionProps)
                                        if (m.HasProperty(prop)) mpb.SetColor(prop, hdr);
                                }
                                r.SetPropertyBlock(mpb);
                            }
                        }
                        catch { }
                    }
                }

                // 2) Direct material references (e.g. ActiveMaterials / _suitMaterial / _runtimeMaterials)
                foreach (var kv in targets.DirectMaterials)
                {
                    var m = kv.Value;
                    if (m == null || !seenMats.Add(m.GetInstanceID())) continue;
                    string matName = m.name ?? string.Empty;
                    if (ContainsAny(matName, _config.ExcludeKeywords))
                        continue;
                    if (hasAllowlist && !ContainsAny(matName, _config.ExactMaterialAllowlist))
                        continue;

                    bool isVisor = ContainsAny(matName, _config.VisorKeywords);
                    bool isGlow = !isVisor && ContainsAny(matName, _config.GlowKeywords);
                    bool isSecondary = !isVisor && !isGlow && ContainsAny(matName, _config.SecondaryKeywords);
                    bool isRepulsor = matName.IndexOf("repulsor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      matName.IndexOf("thruster", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (isVisor)
                        ApplyEmission(m, visorGlow, _config.EmissionIntensity, touchedProps);
                    else if (isGlow)
                        ApplyEmission(m, isRepulsor ? repulsorGlow : arcGlow, _config.EmissionIntensity, touchedProps);
                    else
                        ApplyArmor(m, isSecondary ? secondary : primary, primary, secondary, _config.Metallic, _config.Smoothness, touchedProps);
                    touched++;
                }

                if (verbose || touched != _lastAppliedCount)
                {
                    _lastAppliedCount = touched;
                    string propsStr = touchedProps.Count > 0 ? string.Join(",", touchedProps) : "NONE";
                    LoggerInstance.Msg($"[SuitColor] {reason}: '{_config.PresetName}' | {countsLabel} | touchedMats={touched} | props=[{propsStr}]");
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"ApplyPaletteToSuits error: {ex.Message}");
            }
        }

        private void WriteSuitDump(SuitTargets targets, bool forceLogSummary, string countsLabel)
        {
            try
            {
                var sb = new StringBuilder();
                int added = 0;
                var summaryLines = new List<string>();

                foreach (var kv in targets.Renderers)
                {
                    var r = kv.Value;
                    if (r == null) continue;
                    string src = targets.Sources.TryGetValue(kv.Key, out string? s) ? s : "Renderer";
                    Material[]? mats = null;
                    try { mats = r.sharedMaterials; } catch { }
                    if (mats == null) continue;

                    for (int j = 0; j < mats.Length; j++)
                    {
                        var m = mats[j];
                        if (m == null) continue;
                        AppendMaterialDump(m, src, r.gameObject?.name ?? "?", sb, summaryLines, ref added);
                    }
                }

                foreach (var kv in targets.DirectMaterials)
                {
                    var m = kv.Value;
                    if (m == null) continue;
                    string src = targets.Sources.TryGetValue(kv.Key, out string? s) ? s : "DirectMat";
                    AppendMaterialDump(m, src, "(direct)", sb, summaryLines, ref added);
                }

                if (added > 0)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(DumpPath)!);
                    File.AppendAllText(DumpPath, $"\n# === Scene '{_activeSceneName}' | {countsLabel} ({DateTime.UtcNow:u}) ===\n" + sb);
                }

                if (forceLogSummary && (!_loggedShaderSummaryForScene || added > 0))
                {
                    _loggedShaderSummaryForScene = true;
                    LoggerInstance.Msg($"[SuitDump] {countsLabel} -> wrote {added} new entries to {DumpPath}");
                    int maxLog = Math.Min(summaryLines.Count, 12);
                    for (int i = 0; i < maxLog; i++)
                        LoggerInstance.Msg("  " + summaryLines[i]);
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"WriteSuitDump error: {ex.Message}");
            }
        }

        private void AppendMaterialDump(Material m, string src, string objName, StringBuilder sb, List<string> summaryLines, ref int added)
        {
            string matName = m.name ?? "(unnamed)";
            string shaderName = m.shader != null ? m.shader.name : "(none)";
            string matKey = $"{src}|{objName}|{matName}|{shaderName}";
            if (_dumpedMaterials.Add(matKey))
            {
                string line = $"[{src}] {objName} | {matName} | {shaderName}";
                sb.AppendLine(line);
                if (summaryLines.Count < 16) summaryLines.Add(line);
                added++;
            }

            if (m.shader != null && _dumpedShaders.Add(shaderName))
            {
                sb.AppendLine($"  SHADER PROPS ({shaderName}):");
                try
                {
                    int count = m.shader.GetPropertyCount();
                    var propNames = new List<string>();
                    var colorNames = new List<string>();
                    for (int p = 0; p < count; p++)
                    {
                        var pType = m.shader.GetPropertyType(p);
                        string pName = m.shader.GetPropertyName(p);
                        if (pType == ShaderPropertyType.Color ||
                            pType == ShaderPropertyType.Float ||
                            pType == ShaderPropertyType.Range ||
                            pType == ShaderPropertyType.Vector)
                        {
                            string entry = $"{pName}:{pType}";
                            if (pType == ShaderPropertyType.Color)
                            {
                                try
                                {
                                    Color c = m.GetColor(pName);
                                    entry += $"=#{ColorUtility.ToHtmlStringRGBA(c)}";
                                }
                                catch { }
                                colorNames.Add(entry);
                            }
                            propNames.Add(entry);
                        }
                    }
                    sb.AppendLine("    " + string.Join(", ", propNames));
                    summaryLines.Add($"SHADER '{shaderName}' COLORS: {string.Join(", ", colorNames)}");
                }
                catch (Exception ex)
                {
                    sb.AppendLine($"    (error enumerating shader props: {ex.Message})");
                }
            }
        }

        private List<string> GetAutoColorProps(Material m)
        {
            var result = new List<string>();
            if (m.shader == null) return result;
            int id = m.shader.GetInstanceID();
            if (_shaderColorPropsCache.TryGetValue(id, out var cached))
                return cached;

            try
            {
                int count = m.shader.GetPropertyCount();
                for (int p = 0; p < count; p++)
                {
                    if (m.shader.GetPropertyType(p) != ShaderPropertyType.Color)
                        continue;
                    string pName = m.shader.GetPropertyName(p);
                    if (string.IsNullOrEmpty(pName)) continue;
                    string low = pName.ToLowerInvariant();
                    if (low.Contains("color") || low.Contains("tint") || low.Contains("albedo") || low.Contains("paint"))
                    {
                        if (!ContainsAny(low, ColorSkipSubstrings))
                            result.Add(pName);
                    }
                }
            }
            catch { }

            _shaderColorPropsCache[id] = result;
            return result;
        }

        private void ApplyArmor(Material m, Color color, Color primary, Color secondary, float metallic, float smoothness, HashSet<string> touchedProps)
        {
            for (int i = 0; i < KnownAlbedoProps.Length; i++)
            {
                string prop = KnownAlbedoProps[i];
                if (m.HasProperty(prop))
                {
                    m.SetColor(prop, color);
                    touchedProps.Add(prop);
                }
            }

            // Auto-apply any custom Alloy/Camouflaj shader color property discovered on this material
            var autoProps = GetAutoColorProps(m);
            for (int i = 0; i < autoProps.Count; i++)
            {
                string prop = autoProps[i];
                if (m.HasProperty(prop))
                {
                    m.SetColor(prop, color);
                    touchedProps.Add(prop);
                }
            }

            // GarageSuitColorShaderSettings HSV groups if present
            if (m.HasProperty(HsvCurrentProps[0]))
            {
                SetHsvProp(m, HsvCurrentProps[0], primary, touchedProps);
                if (m.HasProperty(HsvCurrentProps[1])) SetHsvProp(m, HsvCurrentProps[1], secondary, touchedProps);
                if (m.HasProperty(HsvCurrentProps[2])) SetHsvProp(m, HsvCurrentProps[2], color, touchedProps);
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
                    float value = prop.IndexOf("rough", StringComparison.OrdinalIgnoreCase) >= 0 ? 1f - smoothness : smoothness;
                    m.SetFloat(prop, value);
                }
            }
        }

        private static void SetHsvProp(Material m, string prop, Color c, HashSet<string> touchedProps)
        {
            try
            {
                Color.RGBToHSV(c, out float h, out float s, out float v);
                m.SetVector(prop, new Vector4(h, s, v, 1f));
                touchedProps.Add(prop);
            }
            catch { }
        }

        private static void ApplyEmission(Material m, Color color, float intensity, HashSet<string> touchedProps)
        {
            Color hdr = color * intensity;
            for (int i = 0; i < KnownEmissionProps.Length; i++)
            {
                string prop = KnownEmissionProps[i];
                if (m.HasProperty(prop))
                {
                    m.SetColor(prop, hdr);
                    touchedProps.Add(prop);
                }
            }
            for (int i = 0; i < KnownAlbedoProps.Length; i++)
            {
                string prop = KnownAlbedoProps[i];
                if (m.HasProperty(prop))
                {
                    m.SetColor(prop, color);
                    touchedProps.Add(prop);
                }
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
                        ApplyPaletteToSuits("HotReload", verbose: true);
                    else
                        RestoreVanillaDecos();
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"Hot-reload failed: {ex.Message}");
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
