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

[assembly: MelonInfo(typeof(IronManColorMod.SuitColorMod), "IronManColorMod", "1.4.2", "ArmorForge")]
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
            public bool IsReactor;
            public bool IsHelmet;
            public bool IsHand;
            public bool IsTrimPart;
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
        private readonly Dictionary<string, Texture2D> _swatchTextures = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _dumpedShaders = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _dumpedMaterials = new(StringComparer.OrdinalIgnoreCase);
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
            LoggerInstance.Msg($"Loaded IronManColorMod v1.4.2 preset '{_config.PresetName}' (90Hz zero-lag Manta/Lit/Paint).");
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

        public void ForceApplyAndLog(string reason)
        {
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

        public void SetCustomOverrideEnabled(bool enabled)
        {
            _config.CustomOverrideEnabled = enabled;
            if (enabled)
            {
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
            return $"{_config.PrimaryColor}|{_config.SecondaryColor}|{_config.ArcReactorColor}|{_config.RepulsorColor}|{_config.VisorColor}|{_config.Metallic:F2}|{_config.Smoothness:F2}|{_config.EmissionIntensity:F2}";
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

                Color primary = ParseHex(_config.PrimaryColor, new Color(0.66f, 0.15f, 0.12f, 1f));
                Color secondary = ParseHex(_config.SecondaryColor, new Color(0.83f, 0.64f, 0.27f, 1f));
                Color arcGlow = ParseHex(_config.ArcReactorColor, new Color(0.55f, 0.91f, 1f, 1f));
                Color repulsorGlow = ParseHex(_config.RepulsorColor, new Color(0.66f, 0.94f, 1f, 1f));
                Color visorGlow = ParseHex(_config.VisorColor, new Color(0.85f, 0.98f, 1f, 1f));

                float met = Mathf.Clamp01(_config.Metallic);
                float rough = Mathf.Clamp01(1f - _config.Smoothness);
                float smooth = Mathf.Clamp01(_config.Smoothness);
                float glowMult = Math.Max(1.0f, _config.EmissionIntensity);
                float partGlowWeight = Math.Max(0.8f, _config.EmissionIntensity * 0.65f);

                Texture2D? primarySwatch = null;
                Texture2D? secondarySwatch = null;
                Texture2D? arcSwatch = null;

                int texSwapped = 0;
                int colorFallback = 0;

                for (int i = 0; i < _activeSuitMats.Count; i++)
                {
                    var st = _activeSuitMats[i];
                    var m = st.Mat;
                    if (m == null || st.IsExcluded) continue;

                    Color targetAlbedo = st.IsReactor ? arcGlow : (st.IsTrimPart ? secondary : primary);

                    if (st.AlbedoProp != null)
                    {
                        Texture2D swatch;
                        if (st.IsReactor)
                            swatch = arcSwatch ??= GetOrCreateSwatchTexture(_config.ArcReactorColor, arcGlow);
                        else if (st.IsTrimPart)
                            swatch = secondarySwatch ??= GetOrCreateSwatchTexture(_config.SecondaryColor, secondary);
                        else
                            swatch = primarySwatch ??= GetOrCreateSwatchTexture(_config.PrimaryColor, primary);

                        m.SetTexture(st.AlbedoProp, swatch);
                        if (st.HasBaseColor && !st.IsReactor) m.SetColor("_BaseColor", Color.white);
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
                        if (st.HasEmissionColor) m.SetColor("_EmissionColor", arcGlow * glowMult);
                        if (st.HasEmissionWeight) m.SetFloat("_EmissionWeight", glowMult);
                        if (st.HasBaseColor) m.SetColor("_BaseColor", arcGlow);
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
                            if (st.HasEmissionColor) m.SetColor("_EmissionColor", visorGlow * glowMult);
                            if (st.HasEmissionWeight) m.SetFloat("_EmissionWeight", partGlowWeight);
                        }
                        else if (st.IsHand)
                        {
                            if (st.HasEmissionColor) m.SetColor("_EmissionColor", repulsorGlow * glowMult);
                            if (st.HasEmissionWeight) m.SetFloat("_EmissionWeight", partGlowWeight);
                        }
                    }
                }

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
            var seen = new HashSet<int>();

            foreach (var kv in targets.Renderers)
            {
                var r = kv.Value;
                if (r == null || IsInsideConsole(r.transform)) continue;
                Material[]? shared = null;
                try { shared = r.sharedMaterials; } catch { }
                if (shared == null) continue;
                for (int j = 0; j < shared.Length; j++)
                {
                    var m = shared[j];
                    if (m == null) continue;
                    int id = m.GetInstanceID();
                    if (!seen.Add(id)) continue;
                    if (!IsSuitPaintMaterial(m)) continue;
                    var st = GetOrCaptureMaterialState(m);
                    if (st != null && !st.IsExcluded)
                        _activeSuitMats.Add(st);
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
            if (!string.Equals(shaderName, "Manta/Lit/Paint", StringComparison.OrdinalIgnoreCase))
                return false;
            if (matName.IndexOf("IM_Weapons", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
            return matName.IndexOf("Deco_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   matName.IndexOf("IM_Part", StringComparison.OrdinalIgnoreCase) >= 0;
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
                IsHelmet = matName.IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0,
                IsHand = matName.IndexOf("Hand", StringComparison.OrdinalIgnoreCase) >= 0,
                IsTrimPart = matName.IndexOf("UpperArm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             matName.IndexOf("Gauntlet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             matName.IndexOf("Greeble", StringComparison.OrdinalIgnoreCase) >= 0,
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
                    File.AppendAllText(DumpPath, $"\n# === v1.4.2 Scene '{_activeSceneName}' | {countsLabel} ({DateTime.UtcNow:u}) ===\n" + sb);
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
