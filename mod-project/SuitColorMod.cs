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

[assembly: MelonInfo(typeof(IronManColorMod.SuitColorMod), "IronManColorMod", "1.5.0", "ArmorForge")]
[assembly: MelonGame("Camouflaj", "Marvel's Iron Man VR")]

namespace IronManColorMod
{
    public sealed class ModConfig
    {
        public string PresetName { get; set; } = "Mark LXXXV";
        public bool CustomOverrideEnabled { get; set; } = true;
        public string PrimaryColor { get; set; } = "#A8261E";
        public string SecondaryColor { get; set; } = "#D4A244";
        public string TorsoColor { get; set; } = "#A8261E";
        public string HelmetColor { get; set; } = "#A8261E";
        public string ArmsColor { get; set; } = "#A8261E";
        public string LeftArmColor { get; set; } = "#A8261E";
        public string RightArmColor { get; set; } = "#A8261E";
        public string LegsColor { get; set; } = "#A8261E";
        public string TrimColor { get; set; } = "#D4A244";
        public string UndersuitColor { get; set; } = "#7C3AED";
        public string ArcReactorColor { get; set; } = "#8BE7FF";
        public string RepulsorColor { get; set; } = "#A8F0FF";
        public string VisorColor { get; set; } = "#D8FAFF";
        public string LightsColor { get; set; } = "#38BDF8";
        public string ReactorShape { get; set; } = "ORIG";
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

    // v1.4.1 — Quest 3S XR-safe Manta/Lit/Paint recolorer (ZERO RenderTexture / ZERO Graphics.Blit / ZERO ReadPixels!).
    // Why v1.4.0 went pitch black on Quest 3S:
    //   Calling Graphics.Blit / mutating RenderTexture.active inside OnUpdate() corrupts URP Single-Pass Stereo XR!
    // How v1.4.1 works safely at 90Hz:
    //   - Keeps Camouflaj's real Manta/Lit/Paint shader, normal maps, scratches, clearcoat, and grunge intact.
    //   - Swaps ONLY the albedo color map using tiny cached CPU-only 4x4 Texture2D swatches (exact same API SuitConsole uses).
    //   - Maps ARMOR (PrimaryColor) to Torso/Helmet/Legs/Hand, TRIM (SecondaryColor) to UpperArm/Gauntlets/Greeble,
    //     and ARC (ArcReactorColor) to Reactor, while restoring 100% original textures on MOD OFF.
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

        private static readonly string[] AlbedoTexProps =
        {
            "_BaseMap", "_MainTex", "_Albedo", "_AlbedoMap", "_DiffuseMap", "_BaseColorMap", "_ColorMap"
        };

        private static readonly string[] EmissionTexProps =
        {
            "_EmissionMap", "_EmissiveMap", "_GlowMap"
        };

        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };

        private sealed class CachedMaterialState
        {
            public Material Mat = null!;
            public string MatName = string.Empty;
            public string? AlbedoProp;
            public Texture? OriginalAlbedoTex;
            public string? EmissionProp;
            public Texture? OriginalEmissionTex;
            public Color OriginalBaseColor = Color.white;
            public Color OriginalEmissionColor = Color.black;
            public float OriginalEmissionWeight;
            public float OriginalUsePaintMet;
            public float OriginalPaintMet;
            public float OriginalUsePaintRough;
            public float OriginalPaintRough;
            public float OriginalMetallic;
            public float OriginalSmoothness;
            public bool IsTorso;
            public bool IsHelmet;
            public bool IsLeftArm;
            public bool IsRightArm;
            public bool IsArms;
            public bool IsLegs;
            public bool IsTrim;
            public bool IsUndersuit;
            public bool IsReactor;
            public bool IsRepulsor;
            public bool IsVisor;
            public bool IsLights;
            public bool IsHand => IsRepulsor;
            public bool IsTrimPart => IsTrim;
            public bool IsExcluded;
            public bool HasBaseColor;
            public bool HasEmissionColor;
            public bool HasEmissionWeight;
            public bool HasUsePaintMet;
            public bool HasPaintMet;
            public bool HasUsePaintRough;
            public bool HasPaintRough;
            public bool HasMetallic;
            public bool HasSmoothness;
        }

        private sealed class SuitTargets
        {
            public readonly Dictionary<int, Renderer> Renderers = new();
            public readonly Dictionary<int, Material> DirectMaterials = new();
            public readonly Dictionary<int, string> Sources = new();
        }

        private static SuitColorMod? _instance;
        private static bool _suppressReapply;

        private ModConfig _config = new();
        private SuitConsole? _console;
        private DateTime _lastConfigWriteUtc = DateTime.MinValue;
        private float _sceneReadyTime = float.MaxValue;
        private float _nextScanTime;
        private float _pendingApplyTime = -1f;
        private string _pendingApplyReason = string.Empty;
        private bool _targetsDirty = true;
        private bool _loggedFirstUpdate;
        private string _activeSceneName = string.Empty;
        private bool _isNonPlayableScene = true;
        private SuitHolotableUIScreenDecos? _activeDecosTablet;

        private readonly Dictionary<int, CachedMaterialState> _cachedMats = new();
        private readonly List<CachedMaterialState> _activeSuitMats = new();
        private readonly List<Material> _clonedMats = new();
        private readonly Dictionary<string, Texture2D> _swatchTextures = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Texture2D> _reactorShapeTextures = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _dumpedShaders = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _dumpedMaterials = new(StringComparer.OrdinalIgnoreCase);
        private Renderer? _reactorRenderer;
        private Renderer? _chestRenderer;
        private GameObject? _reactorOverlayGo;
        private Material? _reactorOverlayMat;
        private string _lastReactorTexKey = string.Empty;
        private bool _loggedShaderSummaryForScene;
        private bool _loggedPropertyBlockCheck;
        private string _lastAppliedSignature = string.Empty;
        private int _lastAppliedCount = -1;
        private string _lastCountsLabel = "cached";

        public ModConfig Config => _config;

        public override void OnInitializeMelon()
        {
            _instance = this;
            EnsureAndLoadConfig();
            _console = new SuitConsole(this);
            InstallHarmonyPatches();
            LoggerInstance.Msg($"Loaded IronManColorMod v1.5.0 preset '{_config.PresetName}' core='{_config.ReactorShape}' (90Hz + Arc Reactor shapes).");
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
                    _instance.ScheduleRefresh("DecosTablet.Show", 0.05f);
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
            _instance.ScheduleRefresh("EndDecoChange", 0.08f);
        }

        private static void Postfix_SuitDecoApplied(SuitDecoApplicator __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.CustomOverrideEnabled)
                _instance.ScheduleRefresh("SuitDecoApplicator", 0.12f);
        }

        private static void Postfix_GarageDecoDisplayFinished(SuitDecosDisplay __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.CustomOverrideEnabled)
                _instance.ScheduleRefresh("SuitDecosDisplay", 0.08f);
        }

        private static void Postfix_PlayerArmorShown(PlayerSuitRenderers __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.CustomOverrideEnabled)
                _instance.ScheduleRefresh("PlayerSuitRenderers", 0.12f);
        }

        private static void Postfix_GarageColorManagerUpdated()
        {
            if (_instance == null || _suppressReapply || !_instance._config.CustomOverrideEnabled) return;
            _instance.ScheduleRefresh("GarageSuitColorManager", 0.08f);
        }

        private void ScheduleRefresh(string reason, float delaySeconds)
        {
            _targetsDirty = true;
            _pendingApplyReason = reason;
            _pendingApplyTime = UnityEngine.Time.unscaledTime + delaySeconds;
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            _activeSceneName = sceneName ?? string.Empty;
            _isNonPlayableScene = IsNonPlayableScene(_activeSceneName);
            _loggedFirstUpdate = false;
            _loggedShaderSummaryForScene = false;
            _lastAppliedCount = -1;
            _lastAppliedSignature = string.Empty;
            _activeDecosTablet = null;
            _loggedPropertyBlockCheck = false;
            _targetsDirty = true;
            _pendingApplyTime = -1f;
            _cachedMats.Clear();
            _activeSuitMats.Clear();
            for (int i = 0; i < _clonedMats.Count; i++)
            {
                try { if (_clonedMats[i] != null) UnityEngine.Object.Destroy(_clonedMats[i]); } catch { }
            }
            _clonedMats.Clear();
            _reactorRenderer = null;
            _chestRenderer = null;
            DestroyReactorOverlay();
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

            // Execute debounced Harmony hook refresh (prevents multi-fire lag spikes during deco animations)
            if (_pendingApplyTime >= 0f && now >= _pendingApplyTime)
            {
                string reason = _pendingApplyReason;
                _pendingApplyTime = -1f;
                if (_config.CustomOverrideEnabled)
                {
                    ApplyPaletteToSuits(reason, force: true, verbose: false);
                }
            }

            if (now < _nextScanTime)
                return;

            _nextScanTime = now + Math.Max(2.0f, _config.ScanIntervalSeconds);

            if (_config.HotReloadConfig)
            {
                TryHotReloadConfig();
            }

            // Only scan scene periodically if we haven't cached suit materials yet!
            if (_config.CustomOverrideEnabled && (_activeSuitMats.Count == 0 || _targetsDirty))
            {
                ApplyPaletteToSuits("InitialScan", force: false, verbose: !_loggedShaderSummaryForScene);
            }
        }

        public void ForceApplyAndLog(string reason, bool forceEnable = false)
        {
            if (forceEnable)
                _config.CustomOverrideEnabled = true;

            if (_config.CustomOverrideEnabled)
            {
                ApplyPaletteToSuits(reason, force: true, verbose: true);
            }
            else
            {
                RestoreVanillaDecos();
            }
            LoggerInstance.Msg($"[DecosTablet] {reason}");
        }

        public void ForceRescanAndApply(string reason)
        {
            _config.CustomOverrideEnabled = true;
            _targetsDirty = true;
            ApplyPaletteToSuits(reason, force: true, verbose: true);
            LoggerInstance.Msg($"[DecosTablet] {reason} (rescanned {_activeSuitMats.Count} paint mats)");
        }

        public void SetCustomOverrideEnabled(bool enabled)
        {
            _config.CustomOverrideEnabled = enabled;
            if (enabled)
            {
                _targetsDirty = _activeSuitMats.Count == 0;
                ApplyPaletteToSuits("OverrideEnabled", force: true, verbose: true);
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
                foreach (var kv in _cachedMats)
                {
                    var st = kv.Value;
                    if (st.Mat == null) continue;
                    try
                    {
                        if (st.AlbedoProp != null && st.OriginalAlbedoTex != null)
                            st.Mat.SetTexture(st.AlbedoProp, st.OriginalAlbedoTex);
                        if (st.EmissionProp != null && st.OriginalEmissionTex != null)
                            st.Mat.SetTexture(st.EmissionProp, st.OriginalEmissionTex);
                        if (st.Mat.HasProperty("_BaseColor")) st.Mat.SetColor("_BaseColor", st.OriginalBaseColor);
                        if (st.Mat.HasProperty("_EmissionColor")) st.Mat.SetColor("_EmissionColor", st.OriginalEmissionColor);
                        if (st.Mat.HasProperty("_EmissionWeight")) st.Mat.SetFloat("_EmissionWeight", st.OriginalEmissionWeight);
                        if (st.Mat.HasProperty("_UseSliderForPaintMetallic")) st.Mat.SetFloat("_UseSliderForPaintMetallic", st.OriginalUsePaintMet);
                        if (st.Mat.HasProperty("_PaintMetallic")) st.Mat.SetFloat("_PaintMetallic", st.OriginalPaintMet);
                        if (st.Mat.HasProperty("_UseSliderForPaintRoughness")) st.Mat.SetFloat("_UseSliderForPaintRoughness", st.OriginalUsePaintRough);
                        if (st.Mat.HasProperty("_PaintRoughness")) st.Mat.SetFloat("_PaintRoughness", st.OriginalPaintRough);
                        if (st.Mat.HasProperty("_Metallic")) st.Mat.SetFloat("_Metallic", st.OriginalMetallic);
                        if (st.Mat.HasProperty("_Smoothness")) st.Mat.SetFloat("_Smoothness", st.OriginalSmoothness);
                    }
                    catch { }
                }

                var applicators = UnityEngine.Object.FindObjectsOfType<SuitDecoApplicator>(true);
                if (applicators != null)
                {
                    for (int i = 0; i < applicators.Length; i++)
                    {
                        try { applicators[i]?.ApplyActiveDeco(); } catch { }
                    }
                }
                DestroyReactorOverlay();
                for (int i = 0; i < _clonedMats.Count; i++)
                {
                    try { if (_clonedMats[i] != null) UnityEngine.Object.Destroy(_clonedMats[i]); } catch { }
                }
                _clonedMats.Clear();
                _lastAppliedSignature = string.Empty;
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

        private string BuildConfigSignature()
        {
            return $"{_config.TorsoColor}|{_config.HelmetColor}|{_config.LeftArmColor}|{_config.RightArmColor}|{_config.ArmsColor}|{_config.LegsColor}|{_config.TrimColor}|{_config.UndersuitColor}|{_config.LightsColor}|{_config.ArcReactorColor}|{_config.RepulsorColor}|{_config.VisorColor}|{_config.ReactorShape}|{_config.Metallic:F2}|{_config.Smoothness:F2}|{_config.EmissionIntensity:F2}";
        }

        private void ApplyPaletteToSuits(string reason, bool force, bool verbose)
        {
            try
            {
                string sig = BuildConfigSignature();

                // Rebuild suit material cache ONLY when dirty or empty (zero per-click FindObjectsOfType/reflection lag!)
                if (_targetsDirty || _activeSuitMats.Count == 0)
                {
                    RebuildSuitMaterialCache(verbose || !_loggedShaderSummaryForScene);
                    _targetsDirty = false;
                }
                else
                {
                    // Drop any destroyed Unity Material references cleanly
                    bool removedAny = false;
                    for (int i = _activeSuitMats.Count - 1; i >= 0; i--)
                    {
                        if (_activeSuitMats[i].Mat == null)
                        {
                            _activeSuitMats.RemoveAt(i);
                            removedAny = true;
                        }
                    }
                    if (removedAny && _activeSuitMats.Count == 0)
                    {
                        RebuildSuitMaterialCache(false);
                    }
                }

                if (!force && sig == _lastAppliedSignature && _activeSuitMats.Count == _lastAppliedCount)
                    return;

                Color torsoCol = ParseHex(_config.TorsoColor, ParseHex(_config.PrimaryColor, new Color(0.66f, 0.15f, 0.12f, 1f)));
                Color helmetCol = ParseHex(_config.HelmetColor, ParseHex(_config.PrimaryColor, new Color(0.66f, 0.15f, 0.12f, 1f)));
                Color armsCol = ParseHex(_config.ArmsColor, ParseHex(_config.PrimaryColor, new Color(0.66f, 0.15f, 0.12f, 1f)));
                Color leftArmCol = ParseHex(_config.LeftArmColor, armsCol);
                Color rightArmCol = ParseHex(_config.RightArmColor, armsCol);
                Color legsCol = ParseHex(_config.LegsColor, ParseHex(_config.PrimaryColor, new Color(0.66f, 0.15f, 0.12f, 1f)));
                Color trimCol = ParseHex(_config.TrimColor, ParseHex(_config.SecondaryColor, new Color(0.83f, 0.64f, 0.27f, 1f)));
                Color undersuitCol = ParseHex(_config.UndersuitColor, new Color(0.48f, 0.23f, 0.93f, 1f));
                Color primary = ParseHex(_config.PrimaryColor, new Color(0.66f, 0.15f, 0.12f, 1f));
                Color secondary = ParseHex(_config.SecondaryColor, new Color(0.83f, 0.64f, 0.27f, 1f));
                Color arcGlow = ParseHex(_config.ArcReactorColor, new Color(0.55f, 0.91f, 1f, 1f));
                Color repulsorGlow = ParseHex(_config.RepulsorColor, new Color(0.66f, 0.94f, 1f, 1f));
                Color visorGlow = ParseHex(_config.VisorColor, new Color(0.85f, 0.98f, 1f, 1f));
                Color lightsCol = ParseHex(_config.LightsColor, repulsorGlow);

                float met = Mathf.Clamp01(_config.Metallic);
                float rough = Mathf.Clamp01(1f - _config.Smoothness);
                float smooth = Mathf.Clamp01(_config.Smoothness);
                float glowMult = Math.Max(1.0f, _config.EmissionIntensity);
                float partGlowWeight = Math.Max(0.8f, _config.EmissionIntensity * 0.65f);

                Texture2D? torsoSwatch = null;
                Texture2D? helmetSwatch = null;
                Texture2D? armsSwatch = null;
                Texture2D? leftArmSwatch = null;
                Texture2D? rightArmSwatch = null;
                Texture2D? legsSwatch = null;
                Texture2D? trimSwatch = null;
                Texture2D? undersuitSwatch = null;
                Texture2D? lightsSwatch = null;
                Texture2D? primarySwatch = null;
                Texture2D? secondarySwatch = null;
                Texture2D? arcSwatch = null;
                Texture2D? repulsorSwatch = null;
                Texture2D? visorSwatch = null;

                int texSwapped = 0;
                int colorFallback = 0;

                for (int i = 0; i < _activeSuitMats.Count; i++)
                {
                    var st = _activeSuitMats[i];
                    var m = st.Mat;
                    if (m == null || st.IsExcluded) continue;

                    Color targetAlbedo = st.IsReactor ? arcGlow :
                                         st.IsVisor ? visorGlow :
                                         st.IsRepulsor ? repulsorGlow :
                                         st.IsLights ? lightsCol :
                                         st.IsHelmet ? helmetCol :
                                         st.IsLeftArm ? leftArmCol :
                                         st.IsRightArm ? rightArmCol :
                                         st.IsArms ? armsCol :
                                         st.IsLegs ? legsCol :
                                         st.IsTrim ? trimCol :
                                         st.IsUndersuit ? undersuitCol :
                                         st.IsTorso ? torsoCol : primary;

                    if (st.AlbedoProp != null)
                    {
                        Texture2D swatch;
                        if (st.IsReactor)
                            swatch = arcSwatch ??= GetOrCreateSwatchTexture(_config.ArcReactorColor, arcGlow);
                        else if (st.IsVisor)
                            swatch = visorSwatch ??= GetOrCreateSwatchTexture(_config.VisorColor, visorGlow);
                        else if (st.IsRepulsor)
                            swatch = repulsorSwatch ??= GetOrCreateSwatchTexture(_config.RepulsorColor, repulsorGlow);
                        else if (st.IsLights)
                            swatch = lightsSwatch ??= GetOrCreateSwatchTexture(_config.LightsColor, lightsCol);
                        else if (st.IsHelmet)
                            swatch = helmetSwatch ??= GetOrCreateSwatchTexture(_config.HelmetColor, helmetCol);
                        else if (st.IsLeftArm)
                            swatch = leftArmSwatch ??= GetOrCreateSwatchTexture(_config.LeftArmColor, leftArmCol);
                        else if (st.IsRightArm)
                            swatch = rightArmSwatch ??= GetOrCreateSwatchTexture(_config.RightArmColor, rightArmCol);
                        else if (st.IsArms)
                            swatch = armsSwatch ??= GetOrCreateSwatchTexture(_config.ArmsColor, armsCol);
                        else if (st.IsLegs)
                            swatch = legsSwatch ??= GetOrCreateSwatchTexture(_config.LegsColor, legsCol);
                        else if (st.IsTrim)
                            swatch = trimSwatch ??= GetOrCreateSwatchTexture(_config.TrimColor, trimCol);
                        else if (st.IsUndersuit)
                            swatch = undersuitSwatch ??= GetOrCreateSwatchTexture(_config.UndersuitColor, undersuitCol);
                        else if (st.IsTorso)
                            swatch = torsoSwatch ??= GetOrCreateSwatchTexture(_config.TorsoColor, torsoCol);
                        else
                            swatch = primarySwatch ??= GetOrCreateSwatchTexture(_config.PrimaryColor, primary);

                        m.SetTexture(st.AlbedoProp, swatch);
                        if (st.HasBaseColor && !st.IsReactor && !st.IsLights && !st.IsVisor && !st.IsRepulsor)
                            m.SetColor("_BaseColor", Color.white);
                        else if (st.HasBaseColor && (st.IsLights || st.IsVisor || st.IsRepulsor))
                            m.SetColor("_BaseColor", targetAlbedo);
                        texSwapped++;
                    }
                    else
                    {
                        if (st.HasBaseColor) m.SetColor("_BaseColor", targetAlbedo);
                        if (m.HasProperty("_MacroColor")) m.SetColor("_MacroColor", targetAlbedo);
                        if (m.HasProperty("_MicroColor")) m.SetColor("_MicroColor", targetAlbedo);
                        if (m.HasProperty("_GrungeAlbedo")) m.SetColor("_GrungeAlbedo", targetAlbedo);
                        colorFallback++;
                    }

                    if (st.IsReactor)
                    {
                        try { m.EnableKeyword("_EMISSION"); } catch { }
                        Color hdrArc = arcGlow * (glowMult * 1.35f);
                        if (st.HasEmissionColor) m.SetColor("_EmissionColor", hdrArc);
                        if (st.HasEmissionWeight) m.SetFloat("_EmissionWeight", glowMult * 1.35f);
                        if (st.HasBaseColor) m.SetColor("_BaseColor", arcGlow * Math.Max(1.0f, glowMult * 0.45f));
                        if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", hdrArc);
                    }
                    else
                    {
                        if (st.HasUsePaintMet) m.SetFloat("_UseSliderForPaintMetallic", 1f);
                        if (st.HasPaintMet) m.SetFloat("_PaintMetallic", met);
                        if (st.HasUsePaintRough) m.SetFloat("_UseSliderForPaintRoughness", 1f);
                        if (st.HasPaintRough) m.SetFloat("_PaintRoughness", rough);
                        if (st.HasMetallic) m.SetFloat("_Metallic", met);
                        if (st.HasSmoothness) m.SetFloat("_Smoothness", smooth);
                        if (st.IsHelmet)
                        {
                            try { m.EnableKeyword("_EMISSION"); } catch { }
                            Color hdrVisor = visorGlow * (glowMult * 1.50f);
                            if (st.HasEmissionColor) m.SetColor("_EmissionColor", hdrVisor);
                            if (st.HasEmissionWeight) m.SetFloat("_EmissionWeight", Math.Max(1.0f, glowMult * 1.15f));
                            if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", hdrVisor);
                        }
                        else if (st.IsHand)
                        {
                            try { m.EnableKeyword("_EMISSION"); } catch { }
                            Color hdrRep = repulsorGlow * (glowMult * 1.50f);
                            if (st.HasEmissionColor) m.SetColor("_EmissionColor", hdrRep);
                            if (st.HasEmissionWeight) m.SetFloat("_EmissionWeight", Math.Max(1.0f, glowMult * 1.15f));
                            if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", hdrRep);
                        }
                        else if (st.IsLights)
                        {
                            try { m.EnableKeyword("_EMISSION"); } catch { }
                            Color hdrLights = lightsCol * (glowMult * 1.45f);
                            if (st.HasEmissionColor) m.SetColor("_EmissionColor", hdrLights);
                            if (st.HasEmissionWeight) m.SetFloat("_EmissionWeight", Math.Max(1.0f, glowMult * 1.30f));
                            if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", hdrLights);
                            if (m.HasProperty("_GlowColor")) m.SetColor("_GlowColor", hdrLights);
                            if (m.HasProperty("_Color")) m.SetColor("_Color", lightsCol);
                            if (st.EmissionProp != null)
                            {
                                Texture2D lSwatch = lightsSwatch ??= GetOrCreateSwatchTexture(_config.LightsColor, lightsCol);
                                m.SetTexture(st.EmissionProp, lSwatch);
                            }
                        }
                        else
                        {
                            if (st.HasEmissionWeight) m.SetFloat("_EmissionWeight", partGlowWeight);
                        }
                    }
                }

                UpdateReactorOverlay(arcGlow, glowMult);
                _lastAppliedSignature = sig;
                _lastAppliedCount = _activeSuitMats.Count;

                if (verbose)
                {
                    LoggerInstance.Msg($"[SuitPaint] {reason}: '{_config.PresetName}' | {_lastCountsLabel} | paintMats={_activeSuitMats.Count} | texSwapped={texSwapped} colorFallback={colorFallback}");
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"ApplyPaletteToSuits error: {ex.Message}");
            }
        }

        private void RebuildSuitMaterialCache(bool dumpIfNeeded)
        {
            var targets = CollectSuitTargets(out string countsLabel);
            _lastCountsLabel = countsLabel;

            if (_config.DumpMaterialsOnBoot && dumpIfNeeded && !_loggedShaderSummaryForScene)
            {
                WriteSuitDump(targets, forceLogSummary: true, countsLabel);
            }

            if (!_loggedPropertyBlockCheck && targets.Renderers.Count > 0)
            {
                int withMpb = 0;
                foreach (var kv in targets.Renderers)
                {
                    var r = kv.Value;
                    if (r == null) continue;
                    try { if (r.HasPropertyBlock()) withMpb++; } catch { }
                }
                _loggedPropertyBlockCheck = true;
                LoggerInstance.Msg($"[SuitPaint] PropertyBlock check: {withMpb}/{targets.Renderers.Count} renderers have MPB.");
            }

            _activeSuitMats.Clear();
            _reactorRenderer = null;
            _chestRenderer = null;
            var seen = new HashSet<int>();

            foreach (var kv in targets.Renderers)
            {
                var r = kv.Value;
                if (r == null || IsInsideConsole(r.transform)) continue;
                string gName = r.gameObject != null ? r.gameObject.name : string.Empty;
                if (_reactorRenderer == null &&
                    gName.IndexOf("IM_ArcReactor", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    gName.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    _reactorRenderer = r;
                }
                else if (_chestRenderer == null &&
                         gName.IndexOf("IM_Chest_Geo", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _chestRenderer = r;
                }
            }

            foreach (var kv in targets.Renderers)
            {
                var r = kv.Value;
                if (r == null || IsInsideConsole(r.transform)) continue;
                string gName = r.gameObject != null ? r.gameObject.name : string.Empty;

                bool isArmRend = gName.IndexOf("Arm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 gName.IndexOf("Gauntlet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 gName.IndexOf("Shoulder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 gName.IndexOf("Forearm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 gName.IndexOf("Bicep", StringComparison.OrdinalIgnoreCase) >= 0;

                bool isLeftArm = isArmRend && (
                                 gName.EndsWith("_L", StringComparison.OrdinalIgnoreCase) ||
                                 gName.IndexOf("_L_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 gName.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 (r.transform.parent != null && (
                                     r.transform.parent.name.EndsWith("_L", StringComparison.OrdinalIgnoreCase) ||
                                     r.transform.parent.name.IndexOf("_L_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     r.transform.parent.name.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0)));

                bool isRightArm = isArmRend && !isLeftArm && (
                                 gName.EndsWith("_R", StringComparison.OrdinalIgnoreCase) ||
                                 gName.IndexOf("_R_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 gName.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 (r.transform.parent != null && (
                                     r.transform.parent.name.EndsWith("_R", StringComparison.OrdinalIgnoreCase) ||
                                     r.transform.parent.name.IndexOf("_R_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     r.transform.parent.name.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0)));

                if (isArmRend && !isLeftArm && !isRightArm && _chestRenderer != null)
                {
                    float side = Vector3.Dot(r.bounds.center - _chestRenderer.bounds.center, _chestRenderer.transform.right);
                    if (side < -0.03f) isLeftArm = true;
                    else if (side > 0.03f) isRightArm = true;
                }

                bool isLightRend = gName.IndexOf("Light", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   gName.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   gName.IndexOf("Neon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   gName.IndexOf("Emiss", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   gName.IndexOf("Seam", StringComparison.OrdinalIgnoreCase) >= 0;

                bool isUndersuitRend = gName.IndexOf("Undersuit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       gName.IndexOf("Bodysuit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       gName.IndexOf("Fabric", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       gName.IndexOf("Inner", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       gName.IndexOf("Cloth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       (gName.IndexOf("Suit", StringComparison.OrdinalIgnoreCase) >= 0 && gName.IndexOf("Armor", StringComparison.OrdinalIgnoreCase) < 0);

                Material[]? shared = null;
                try { shared = r.sharedMaterials; } catch { }
                if (shared == null) continue;
                bool changedShared = false;
                for (int j = 0; j < shared.Length; j++)
                {
                    var m = shared[j];
                    if (m == null) continue;
                    if (!IsSuitPaintMaterial(m)) continue;

                    if (isLeftArm)
                    {
                        if (!m.name.EndsWith("_LeftArm", StringComparison.OrdinalIgnoreCase))
                        {
                            Material cloned = new Material(m);
                            cloned.name = m.name + "_LeftArm";
                            _clonedMats.Add(cloned);
                            shared[j] = cloned;
                            m = cloned;
                            changedShared = true;
                        }
                    }
                    else if (isRightArm)
                    {
                        if (!m.name.EndsWith("_RightArm", StringComparison.OrdinalIgnoreCase))
                        {
                            Material cloned = new Material(m);
                            cloned.name = m.name + "_RightArm";
                            _clonedMats.Add(cloned);
                            shared[j] = cloned;
                            m = cloned;
                            changedShared = true;
                        }
                    }

                    int id = m.GetInstanceID();
                    if (!seen.Add(id)) continue;
                    var st = GetOrCaptureMaterialState(m);
                    if (st != null && !st.IsExcluded)
                    {
                        if (isLeftArm) { st.IsLeftArm = true; st.IsArms = true; }
                        else if (isRightArm) { st.IsRightArm = true; st.IsArms = true; }
                        if (isLightRend) st.IsLights = true;
                        if (isUndersuitRend) { st.IsUndersuit = true; st.IsTorso = false; }
                        _activeSuitMats.Add(st);
                    }
                }
                if (changedShared)
                {
                    try { r.sharedMaterials = shared; } catch { }
                }
            }
            foreach (var kv in targets.DirectMaterials)
            {
                var m = kv.Value;
                if (m == null) continue;
                int id = m.GetInstanceID();
                if (!seen.Add(id)) continue;
                if (!IsSuitPaintMaterial(m)) continue;
                var st = GetOrCaptureMaterialState(m);
                if (st != null && !st.IsExcluded)
                    _activeSuitMats.Add(st);
            }
        }

        private static bool IsSuitPaintMaterial(Material m)
        {
            if (m == null) return false;
            string matName = m.name ?? string.Empty;
            string shaderName = m.shader != null ? m.shader.name : string.Empty;

            if (matName.IndexOf("IM_Weapons", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("UI", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            bool isKnownShader = shaderName.IndexOf("Paint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 shaderName.IndexOf("Manta", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 shaderName.IndexOf("Lit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 shaderName.IndexOf("Unlit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 shaderName.IndexOf("Standard", StringComparison.OrdinalIgnoreCase) >= 0;

            if (!isKnownShader) return false;

            return matName.IndexOf("Deco_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("IM_Part", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("IM_ArcReactor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("IM_Chest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("IM_Helmet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("IM_Arm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("IM_Leg", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("IM_Light", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("IM_Glow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("IM_Visor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("IM_Suit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("Light", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("Neon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("Emiss", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("Reactor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("Visor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("Undersuit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("Bodysuit", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private CachedMaterialState? GetOrCaptureMaterialState(Material m)
        {
            int id = m.GetInstanceID();
            if (_cachedMats.TryGetValue(id, out var existing) && existing.Mat != null)
                return existing;

            string matName = m.name ?? "(unnamed)";
            var st = new CachedMaterialState
            {
                Mat = m,
                MatName = matName,
                OriginalBaseColor = SafeGetColor(m, "_BaseColor", Color.white),
                OriginalEmissionColor = SafeGetColor(m, "_EmissionColor", Color.white),
                OriginalEmissionWeight = SafeGetFloat(m, "_EmissionWeight", 0f),
                OriginalUsePaintMet = SafeGetFloat(m, "_UseSliderForPaintMetallic", 0f),
                OriginalPaintMet = SafeGetFloat(m, "_PaintMetallic", 0.5f),
                OriginalUsePaintRough = SafeGetFloat(m, "_UseSliderForPaintRoughness", 0f),
                OriginalPaintRough = SafeGetFloat(m, "_PaintRoughness", 0.5f),
                OriginalMetallic = SafeGetFloat(m, "_Metallic", 0.5f),
                OriginalSmoothness = SafeGetFloat(m, "_Smoothness", 0.5f),
                IsExcluded = ContainsAny(matName, _config.ExcludeKeywords),
                IsReactor = matName.IndexOf("Reactor", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            matName.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) < 0,
                IsVisor = matName.IndexOf("Visor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          matName.IndexOf("Eye", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          matName.IndexOf("Optic", StringComparison.OrdinalIgnoreCase) >= 0,
                IsLights = matName.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           matName.IndexOf("Emiss", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           matName.IndexOf("Light", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           matName.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           matName.IndexOf("Strip", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           matName.IndexOf("Neon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           matName.IndexOf("Seam", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           matName.IndexOf("Deco_Glow", StringComparison.OrdinalIgnoreCase) >= 0,
                IsRepulsor = (matName.IndexOf("Hand", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              matName.IndexOf("Repulsor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              matName.IndexOf("Palm", StringComparison.OrdinalIgnoreCase) >= 0) &&
                             matName.IndexOf("Reactor", StringComparison.OrdinalIgnoreCase) < 0,
                IsHelmet = matName.IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           matName.IndexOf("Mask", StringComparison.OrdinalIgnoreCase) >= 0,
                IsArms = matName.IndexOf("Arm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         matName.IndexOf("Shoulder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         matName.IndexOf("Gauntlet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         matName.IndexOf("Forearm", StringComparison.OrdinalIgnoreCase) >= 0,
                IsLegs = matName.IndexOf("Leg", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         matName.IndexOf("Thigh", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         matName.IndexOf("Shin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         matName.IndexOf("Boot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         matName.IndexOf("Calf", StringComparison.OrdinalIgnoreCase) >= 0,
                IsTrim = matName.IndexOf("Trim", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         matName.IndexOf("Greeble", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         matName.IndexOf("Gold", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         matName.IndexOf("Accent", StringComparison.OrdinalIgnoreCase) >= 0,
                IsUndersuit = matName.IndexOf("Undersuit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              matName.IndexOf("Fabric", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              matName.IndexOf("Cloth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              matName.IndexOf("Inner", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              matName.IndexOf("Bodysuit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              (matName.IndexOf("Suit", StringComparison.OrdinalIgnoreCase) >= 0 && matName.IndexOf("Armor", StringComparison.OrdinalIgnoreCase) < 0),
                IsTorso = (matName.IndexOf("Torso", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           matName.IndexOf("Chest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           matName.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           matName.IndexOf("Spine", StringComparison.OrdinalIgnoreCase) >= 0) &&
                          matName.IndexOf("Bodysuit", StringComparison.OrdinalIgnoreCase) < 0,
                HasBaseColor = m.HasProperty("_BaseColor"),
                HasEmissionColor = m.HasProperty("_EmissionColor"),
                HasEmissionWeight = m.HasProperty("_EmissionWeight"),
                HasUsePaintMet = m.HasProperty("_UseSliderForPaintMetallic"),
                HasPaintMet = m.HasProperty("_PaintMetallic"),
                HasUsePaintRough = m.HasProperty("_UseSliderForPaintRoughness"),
                HasPaintRough = m.HasProperty("_PaintRoughness"),
                HasMetallic = m.HasProperty("_Metallic"),
                HasSmoothness = m.HasProperty("_Smoothness")
            };

            st.AlbedoProp = FindFirstTextureProp(m, AlbedoTexProps);
            if (st.AlbedoProp != null)
            {
                try { st.OriginalAlbedoTex = m.GetTexture(st.AlbedoProp); } catch { }
            }

            st.EmissionProp = FindFirstTextureProp(m, EmissionTexProps);
            if (st.EmissionProp != null)
            {
                try { st.OriginalEmissionTex = m.GetTexture(st.EmissionProp); } catch { }
            }

            bool readable = false;
            try { readable = st.OriginalAlbedoTex is Texture2D t2d && t2d.isReadable; } catch { }

            _cachedMats[id] = st;
            LoggerInstance.Msg($"[SuitPaint] Cached '{st.MatName}' | albedo={st.AlbedoProp ?? "NONE"} ({(st.OriginalAlbedoTex != null ? $"{st.OriginalAlbedoTex.name} {st.OriginalAlbedoTex.width}x{st.OriginalAlbedoTex.height} readable={readable}" : "-")}) | emiss={st.EmissionProp ?? "NONE"}");
            return st;
        }

        private Texture2D GetOrCreateSwatchTexture(string hexKey, Color c)
        {
            string key = string.IsNullOrWhiteSpace(hexKey) ? $"#{ColorUtility.ToHtmlStringRGB(c)}" : hexKey.Trim();
            if (_swatchTextures.TryGetValue(key, out var existing) && existing != null)
                return existing;

            var tex = new Texture2D(4, 4);
            tex.name = $"ArmorForge_Swatch_{key}";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < 4; y++)
            {
                for (int x = 0; x < 4; x++)
                    tex.SetPixel(x, y, c);
            }
            tex.Apply();
            _swatchTextures[key] = tex;
            return tex;
        }

        private void DestroyReactorOverlay()
        {
            if (_reactorOverlayGo != null)
            {
                try { UnityEngine.Object.Destroy(_reactorOverlayGo); } catch { }
                _reactorOverlayGo = null;
            }
            if (_reactorOverlayMat != null)
            {
                try { UnityEngine.Object.Destroy(_reactorOverlayMat); } catch { }
                _reactorOverlayMat = null;
            }
            _lastReactorTexKey = string.Empty;
        }

        private void UpdateReactorOverlay(Color arcGlow, float glowMult)
        {
            string shape = string.IsNullOrWhiteSpace(_config.ReactorShape) ? "ORIG" : _config.ReactorShape.Trim().ToUpperInvariant();
            if (!_config.CustomOverrideEnabled || shape == "ORIG" || shape == "OFF" || _reactorRenderer == null)
            {
                if (_reactorOverlayGo != null && _reactorOverlayGo.activeSelf)
                    _reactorOverlayGo.SetActive(false);
                return;
            }

            try
            {
                if (_reactorOverlayGo == null)
                {
                    Shader? sh = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Unlit/Transparent");
                    if (sh == null)
                        return;

                    _reactorOverlayGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    _reactorOverlayGo.name = "ArmorForge_ArcCoreOverlay";
                    var col = _reactorOverlayGo.GetComponent("MeshCollider");
                    if (col != null) UnityEngine.Object.Destroy(col);
                    UnityEngine.Object.DontDestroyOnLoad(_reactorOverlayGo);

                    _reactorOverlayMat = new Material(sh);
                    _reactorOverlayMat.renderQueue = 3005;
                    var ovRend = _reactorOverlayGo.GetComponent<Renderer>();
                    if (ovRend != null)
                    {
                        ovRend.sortingOrder = 2;
                        ovRend.sharedMaterial = _reactorOverlayMat;
                    }
                }

                if (!_reactorOverlayGo.activeSelf)
                    _reactorOverlayGo.SetActive(true);

                string texKey = $"{shape}|{_config.ArcReactorColor}|{glowMult:F1}";
                if (_lastReactorTexKey != texKey && _reactorOverlayMat != null)
                {
                    _lastReactorTexKey = texKey;
                    var tex = GetOrCreateReactorTexture(shape, arcGlow, glowMult);
                    _reactorOverlayMat.mainTexture = tex;
                    if (_reactorOverlayMat.HasProperty("_Color"))
                        _reactorOverlayMat.SetColor("_Color", Color.white);
                }

                // Compute exact front chest center and outward normal from IM_ArcReactor vs IM_Chest_Geo
                Bounds rb = _reactorRenderer.bounds;
                Vector3 center = rb.center;
                Vector3 outDir = Vector3.zero;
                if (_chestRenderer != null)
                {
                    outDir = center - _chestRenderer.bounds.center;
                    outDir.y *= 0.25f;
                }
                if (outDir.sqrMagnitude < 0.0001f)
                {
                    outDir = _reactorRenderer.transform.forward;
                }
                outDir.Normalize();

                float depthPad = Mathf.Clamp(Mathf.Min(rb.extents.x, rb.extents.z) * 0.55f + 0.008f, 0.009f, 0.025f);
                float baseSize = Mathf.Max(rb.size.x, rb.size.y);
                if (baseSize < 0.04f) baseSize = 0.11f;
                float size = Mathf.Clamp(shape == "PENT" ? baseSize * 1.24f : baseSize * 1.08f, 0.085f, 0.21f);

                Transform tf = _reactorOverlayGo.transform;
                tf.position = center + outDir * depthPad;
                // Unity Quad front face points along -forward, so look along -outDir
                tf.rotation = Quaternion.LookRotation(-outDir, Vector3.up);
                tf.localScale = new Vector3(size, size, 1f);
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"ArcCore overlay error: {ex.Message}");
            }
        }

        private Texture2D GetOrCreateReactorTexture(string shape, Color arcGlow, float glowMult)
        {
            string key = $"{shape}|{_config.ArcReactorColor}|{glowMult:F1}";
            if (_reactorShapeTextures.TryGetValue(key, out var existing) && existing != null)
                return existing;

            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            tex.name = $"ArmorForge_Arc_{shape}";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color frameCol = new Color(0.06f, 0.08f, 0.11f, 1f);
            Color rimCol = new Color(0.18f, 0.22f, 0.28f, 1f);
            float boost = Mathf.Clamp((glowMult - 1.0f) / 6.0f, 0f, 1f);
            Color coreColor = Color.Lerp(arcGlow, Color.white, 0.25f + boost * 0.45f);
            Color glowEdge = Color.Lerp(arcGlow, Color.white, boost * 0.15f);

            for (int py = 0; py < N; py++)
            {
                // Flip y so +y is UP in Unity UV
                float y = ((py + 0.5f) / N) * 2f - 1f;
                for (int px = 0; px < N; px++)
                {
                    float x = ((px + 0.5f) / N) * 2f - 1f;
                    float r = Mathf.Sqrt(x * x + y * y);
                    float ang = Mathf.Atan2(y, x);
                    Color outCol = new Color(0f, 0f, 0f, 0f);

                    if (shape == "RING")
                    {
                        if (r <= 0.98f)
                        {
                            outCol = r > 0.89f ? frameCol : rimCol;
                            if (r >= 0.56f && r <= 0.85f)
                            {
                                float seg = Mathf.Repeat((ang + Mathf.PI) / (2f * Mathf.PI) * 10f, 1f);
                                bool isSpoke = seg < 0.18f || seg > 0.82f;
                                if (isSpoke)
                                    outCol = frameCol;
                                else
                                {
                                    float mid = 1f - Mathf.Abs((r - 0.705f) / 0.145f);
                                    outCol = Color.Lerp(glowEdge, coreColor, mid * 0.7f);
                                }
                            }
                            else if (r >= 0.36f && r < 0.56f)
                            {
                                float tick = Mathf.Repeat((ang + Mathf.PI) / (2f * Mathf.PI) * 20f, 1f);
                                outCol = (r > 0.44f && r < 0.50f && tick > 0.35f && tick < 0.65f) ? rimCol : frameCol;
                            }
                            else if (r >= 0.25f && r < 0.36f)
                            {
                                outCol = glowEdge;
                            }
                            else if (r < 0.25f)
                            {
                                outCol = Color.Lerp(coreColor, Color.white, Mathf.Clamp01(1f - r / 0.25f) * 0.65f);
                            }
                        }
                    }
                    else if (shape == "TRI")
                    {
                        if (r <= 0.98f)
                        {
                            outCol = frameCol;
                            float triOuter = SignedDistInvTriangle(x, y + 0.04f, 0.78f);
                            float triMid = SignedDistInvTriangle(x, y + 0.04f, 0.62f);
                            float triCore = SignedDistInvTriangle(x, y + 0.04f, 0.43f);

                            if (r >= 0.83f && r <= 0.89f)
                            {
                                float spoke = Mathf.Abs(Mathf.Sin((ang + Mathf.PI * 0.5f) * 1.5f));
                                outCol = spoke < 0.16f ? frameCol : glowEdge;
                            }
                            else if (r >= 0.66f && r < 0.83f && triOuter > 0.06f)
                            {
                                float rib = Mathf.Abs(Mathf.Cos((ang + Mathf.PI * 0.5f) * 3f));
                                outCol = rib > 0.92f ? rimCol : frameCol;
                            }

                            if (triOuter <= 0f) outCol = frameCol;
                            if (triOuter <= -0.04f && triMid >= 0.02f) outCol = glowEdge;
                            if (triCore <= 0f)
                            {
                                float k = Mathf.Clamp01(-triCore / 0.24f);
                                outCol = Color.Lerp(glowEdge, coreColor, 0.35f + k * 0.65f);
                            }
                            else if (triMid <= 0f && triMid >= -0.06f)
                            {
                                outCol = rimCol;
                            }
                        }
                    }
                    else if (shape == "SHLD")
                    {
                        if (r <= 0.98f)
                        {
                            outCol = frameCol;
                            float t1 = SignedDistInvTriangle(x, y + 0.06f, 0.88f);
                            float t2 = SignedDistInvTriangle(x, y + 0.06f, 0.72f);
                            float t3 = SignedDistInvTriangle(x, y + 0.06f, 0.55f);
                            float t4 = SignedDistInvTriangle(x, y + 0.06f, 0.36f);

                            if (r >= 0.86f && r <= 0.91f) outCol = glowEdge;
                            if (t1 <= 0f) outCol = frameCol;
                            if (t1 <= -0.04f && t2 >= 0f) outCol = glowEdge;
                            if (t2 <= -0.03f && t3 >= 0f)
                            {
                                float spoke = Mathf.Abs(Mathf.Sin((ang + Mathf.PI * 0.5f) * 3f));
                                outCol = spoke < 0.22f ? frameCol : Color.Lerp(glowEdge, arcGlow, 0.35f);
                            }
                            if (t3 <= 0f && t4 >= 0f) outCol = frameCol;
                            if (t4 <= 0f)
                            {
                                float k = Mathf.Clamp01(-t4 / 0.22f);
                                outCol = Color.Lerp(glowEdge, coreColor, 0.30f + k * 0.70f);
                            }
                        }
                    }
                    else // PENT (MK85 angular chamfered shield housing)
                    {
                        float shield = SignedDistMk85Shield(x, y);
                        if (shield <= 0f)
                        {
                            outCol = frameCol;
                            float tOuter = SignedDistInvTriangle(x, y + 0.06f, 0.64f);
                            float tCore = SignedDistInvTriangle(x, y + 0.06f, 0.42f);

                            if (shield <= -0.06f && shield >= -0.14f)
                            {
                                // Segmented armored glowing rim around the 5-sided MK85 housing
                                float seg = Mathf.Abs(x) < 0.08f && y > 0.2f ? 0f : 1f;
                                if (seg > 0.5f && !(Mathf.Abs(y - 0.15f) < 0.06f && Mathf.Abs(x) > 0.50f))
                                    outCol = glowEdge;
                            }
                            else if (shield < -0.16f && shield >= -0.25f)
                            {
                                outCol = rimCol;
                            }

                            if (tOuter <= 0f && tCore >= 0.05f)
                            {
                                // Upper glowing border + side bevel bars
                                if (y > 0.14f || Mathf.Abs(tOuter) < 0.06f)
                                    outCol = glowEdge;
                                else
                                    outCol = frameCol;
                            }
                            if (tCore <= 0f)
                            {
                                float k = Mathf.Clamp01(-tCore / 0.22f);
                                outCol = Color.Lerp(glowEdge, coreColor, 0.35f + k * 0.65f);
                            }
                        }
                    }

                    // Soft anti-aliased edge fade on circle / shield
                    tex.SetPixel(px, py, outCol);
                }
            }

            tex.Apply();
            _reactorShapeTextures[key] = tex;
            return tex;
        }

        // Exact SDF for an inverted (point-down) equilateral triangle centered near origin
        private static float SignedDistInvTriangle(float x, float y, float r)
        {
            const float k = 1.7320508f; // sqrt(3)
            float px = Mathf.Abs(x) - r;
            float py = -y + r / k;
            if (px + k * py > 0f)
            {
                float nx = (px - k * py) * 0.5f;
                float ny = (-k * px - py) * 0.5f;
                px = nx;
                py = ny;
            }
            px -= Mathf.Clamp(px, -2f * r, 0f);
            float dist = Mathf.Sqrt(px * px + py * py);
            return -Mathf.Sign(py) * dist;
        }

        // Exact symmetric chamfered diamond-shield SDF matching the MK85 / Infinity War housing
        private static float SignedDistMk85Shield(float x, float y)
        {
            float ax = Mathf.Abs(x);
            float top = y - 0.78f;
            float bot = -y - 0.88f;
            float upperSide = (ax * 0.86f + y * 0.50f) - 0.90f;
            float lowerSide = (ax * 0.86f - y * 0.50f) - 0.76f;
            float outerSide = ax - 0.94f;
            return Mathf.Max(Mathf.Max(top, bot), Mathf.Max(Mathf.Max(upperSide, lowerSide), outerSide));
        }

        private static string? FindFirstTextureProp(Material m, string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (m.HasProperty(candidates[i]))
                {
                    try
                    {
                        var t = m.GetTexture(candidates[i]);
                        if (t != null && t.width >= 4 && t.height >= 4)
                            return candidates[i];
                    }
                    catch { }
                }
            }
            // Fallback: scan shader Texture properties safely (never touch normals/masks/grunge/rough/metal)
            if (m.shader != null)
            {
                try
                {
                    int count = m.shader.GetPropertyCount();
                    for (int p = 0; p < count; p++)
                    {
                        if (m.shader.GetPropertyType(p) != ShaderPropertyType.Texture) continue;
                        string name = m.shader.GetPropertyName(p);
                        string low = name.ToLowerInvariant();
                        bool wantEmiss = candidates == EmissionTexProps;
                        if (wantEmiss
                            ? (low.Contains("emiss") || low.Contains("glow"))
                            : (!low.Contains("mask") && !low.Contains("normal") && !low.Contains("bump") &&
                               !low.Contains("grunge") && !low.Contains("rough") && !low.Contains("metal") &&
                               !low.Contains("ao") && !low.Contains("occl") && !low.Contains("detail") &&
                               (low.Contains("base") || low.Contains("albedo") || low.Contains("main") || low.Contains("diffuse"))))
                        {
                            var t = m.GetTexture(name);
                            if (t != null && t.width >= 4 && t.height >= 4)
                                return name;
                        }
                    }
                }
                catch { }
            }
            return null;
        }

        private static Color SafeGetColor(Material m, string prop, Color fallback)
        {
            try { return m.HasProperty(prop) ? m.GetColor(prop) : fallback; }
            catch { return fallback; }
        }

        private static float SafeGetFloat(Material m, string prop, float fallback)
        {
            try { return m.HasProperty(prop) ? m.GetFloat(prop) : fallback; }
            catch { return fallback; }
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

            countsLabel = $"apps={nApps} disps={nDisps} armor={nArmor} colorMgr={nColorMgr} | renderers={targets.Renderers.Count}";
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

            try
            {
                var countProp = val.GetType().GetProperty("Count", BindingFlags.Instance | BindingFlags.Public);
                var itemMethod = val.GetType().GetMethod("get_Item", BindingFlags.Instance | BindingFlags.Public);
                if (countProp != null && itemMethod != null && itemMethod.GetParameters().Length == 1 &&
                    itemMethod.GetParameters()[0].ParameterType == typeof(int))
                {
                    int count = Math.Min(Convert.ToInt32(countProp.GetValue(val)), 128);
                    for (int i = 0; i < count; i++)
                        CollectObjectValue(itemMethod.Invoke(val, new object[] { i }), source, targets, depth + 1);
                    return;
                }
            }
            catch { }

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

                if (added > 0)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(DumpPath)!);
                    File.AppendAllText(DumpPath, $"\n# === v1.5.0 Scene '{_activeSceneName}' | {countsLabel} ({DateTime.UtcNow:u}) ===\n" + sb);
                }

                if (forceLogSummary && (!_loggedShaderSummaryForScene || added > 0))
                {
                    _loggedShaderSummaryForScene = true;
                    LoggerInstance.Msg($"[SuitDump] {countsLabel} -> wrote {added} new entries");
                    int maxLog = Math.Min(summaryLines.Count, 8);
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
                sb.AppendLine($"[{src}] {objName} | {matName} | {shaderName}");
                added++;
            }

            if (m.shader != null && shaderName.IndexOf("Manta/Lit/Paint", StringComparison.OrdinalIgnoreCase) >= 0 && _dumpedShaders.Add(shaderName))
            {
                var texList = new List<string>();
                try
                {
                    int count = m.shader.GetPropertyCount();
                    for (int p = 0; p < count; p++)
                    {
                        if (m.shader.GetPropertyType(p) != ShaderPropertyType.Texture) continue;
                        string pName = m.shader.GetPropertyName(p);
                        var t = m.GetTexture(pName);
                        texList.Add($"{pName}={(t != null ? $"{t.name}({t.width}x{t.height})" : "null")}");
                    }
                }
                catch { }
                string line = $"TEXS '{shaderName}' ({matName}): {string.Join(", ", texList)}";
                sb.AppendLine("  " + line);
                summaryLines.Add(line);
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
                        ApplyPaletteToSuits("HotReload", force: true, verbose: true);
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
