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

[assembly: MelonInfo(typeof(IronManColorMod.SuitColorMod), "IronManColorMod", "1.4.0", "ArmorForge")]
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

    // v1.4.0 — Real-time GPU/Texture 2-tone recoloring for Camouflaj's Manta/Lit/Paint shader!
    // Verified from Quest 3S SuitDump.txt:
    //   - Suit armor uses Manta/Lit/Paint with baked _BaseMap/_MainTex atlases (ignores _BaseColor tint!).
    //   - Manta/Lit/Paint exposes _UseSliderForPaintMetallic, _PaintMetallic,
    //     _UseSliderForPaintRoughness, _PaintRoughness, _EmissionColor, _EmissionWeight.
    // This mod clones the active Deco_* suit atlas via RenderTexture -> ReadPixels (capped 512px, once per material),
    // remaps Primary (red/dominant) & Secondary (gold/accent) pixels while preserving exact panel shading/bolts/wear,
    // keeps Manta/Lit/Paint's native car-paint reflections, and restores untouched original textures on MOD OFF!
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

        private sealed class CachedTextureEntry
        {
            public string PropName = string.Empty;
            public Texture OriginalTexture = null!;
            public int Width;
            public int Height;
            public Color32[] OriginalPixels = Array.Empty<Color32>();
            public Texture2D RecoloredTexture = null!;
            public bool IsRedGoldBase;
            public string LastSignature = string.Empty;
        }

        private sealed class CachedMaterialState
        {
            public Material Mat = null!;
            public string MatName = string.Empty;
            public CachedTextureEntry? Albedo;
            public CachedTextureEntry? Emission;
            public Color OriginalBaseColor = Color.white;
            public Color OriginalEmissionColor = Color.black;
            public float OriginalEmissionWeight;
            public float OriginalUsePaintMet;
            public float OriginalPaintMet;
            public float OriginalUsePaintRough;
            public float OriginalPaintRough;
            public float OriginalMetallic;
            public float OriginalSmoothness;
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
        private bool _loggedFirstUpdate;
        private string _activeSceneName = string.Empty;
        private bool _isNonPlayableScene = true;
        private SuitHolotableUIScreenDecos? _activeDecosTablet;

        private readonly Dictionary<int, CachedMaterialState> _cachedMats = new();
        private readonly HashSet<string> _dumpedShaders = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _dumpedMaterials = new(StringComparer.OrdinalIgnoreCase);
        private bool _loggedShaderSummaryForScene;
        private string _lastAppliedSignature = string.Empty;
        private int _lastAppliedCount = -1;

        public ModConfig Config => _config;

        public override void OnInitializeMelon()
        {
            _instance = this;
            EnsureAndLoadConfig();
            _console = new SuitConsole(this);
            InstallHarmonyPatches();
            LoggerInstance.Msg($"Loaded IronManColorMod v1.4.0 preset '{_config.PresetName}' (Manta/Lit/Paint 2-tone atlas recolorer).");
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
                    _instance.ApplyPaletteToSuits("DecosTablet.Show", force: true, verbose: true);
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
            _instance.ApplyPaletteToSuits("EndDecoChange", force: true, verbose: true);
        }

        private static void Postfix_SuitDecoApplied(SuitDecoApplicator __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.CustomOverrideEnabled)
                _instance.ApplyPaletteToSuits("SuitDecoApplicator", force: false, verbose: false);
        }

        private static void Postfix_GarageDecoDisplayFinished(SuitDecosDisplay __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.CustomOverrideEnabled)
                _instance.ApplyPaletteToSuits("SuitDecosDisplay", force: true, verbose: true);
        }

        private static void Postfix_PlayerArmorShown(PlayerSuitRenderers __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.CustomOverrideEnabled)
                _instance.ApplyPaletteToSuits("PlayerSuitRenderers", force: false, verbose: false);
        }

        private static void Postfix_GarageColorManagerUpdated()
        {
            if (_instance == null || _suppressReapply || !_instance._config.CustomOverrideEnabled) return;
            _instance.ApplyPaletteToSuits("GarageSuitColorManager", force: true, verbose: true);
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
            _cachedMats.Clear();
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
                ApplyPaletteToSuits("Periodic", force: false, verbose: !_loggedShaderSummaryForScene);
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
                        if (st.Albedo != null && st.Albedo.OriginalTexture != null)
                            st.Mat.SetTexture(st.Albedo.PropName, st.Albedo.OriginalTexture);
                        if (st.Emission != null && st.Emission.OriginalTexture != null)
                            st.Mat.SetTexture(st.Emission.PropName, st.Emission.OriginalTexture);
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
                var targets = CollectSuitTargets(out string countsLabel);

                if (_config.DumpMaterialsOnBoot && (verbose || !_loggedShaderSummaryForScene))
                {
                    WriteSuitDump(targets, forceLogSummary: verbose || !_loggedShaderSummaryForScene, countsLabel);
                }

                // Collect unique Deco_* / IM_Part suit paint materials ONLY (never touch skin, weapons, VFX, or garage)
                var suitMats = new Dictionary<int, (Material Mat, string ObjName)>();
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
                        if (!IsSuitPaintMaterial(m)) continue;
                        int id = m.GetInstanceID();
                        if (!suitMats.ContainsKey(id))
                            suitMats[id] = (m, objName);
                    }
                }
                foreach (var kv in targets.DirectMaterials)
                {
                    var m = kv.Value;
                    if (m == null || !IsSuitPaintMaterial(m)) continue;
                    int id = m.GetInstanceID();
                    if (!suitMats.ContainsKey(id))
                        suitMats[id] = (m, "(direct)");
                }

                if (!force && sig == _lastAppliedSignature && suitMats.Count == _lastAppliedCount)
                    return;

                Color primary = ParseHex(_config.PrimaryColor, new Color(0.66f, 0.15f, 0.12f, 1f));
                Color secondary = ParseHex(_config.SecondaryColor, new Color(0.83f, 0.64f, 0.27f, 1f));
                Color arcGlow = ParseHex(_config.ArcReactorColor, new Color(0.55f, 0.91f, 1f, 1f));
                Color repulsorGlow = ParseHex(_config.RepulsorColor, new Color(0.66f, 0.94f, 1f, 1f));
                Color visorGlow = ParseHex(_config.VisorColor, new Color(0.85f, 0.98f, 1f, 1f));

                int texRecolored = 0;
                int emissRecolored = 0;

                foreach (var kv in suitMats)
                {
                    var m = kv.Value.Mat;
                    string matName = m.name ?? string.Empty;
                    if (ContainsAny(matName, _config.ExcludeKeywords))
                        continue;

                    bool isReactor = matName.IndexOf("Reactor", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                     matName.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) < 0;
                    bool isHelmet = matName.IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isHand = matName.IndexOf("Hand", StringComparison.OrdinalIgnoreCase) >= 0;

                    var state = GetOrCaptureMaterialState(m);
                    if (state == null) continue;

                    // 1) Recolor the baked albedo texture atlas (preserves panel lines, scratches, bolts, and 2-tone trim!)
                    if (state.Albedo != null && state.Albedo.OriginalPixels.Length > 0)
                    {
                        if (isReactor)
                        {
                            RecolorEntry(state.Albedo, arcGlow, arcGlow, sig, isGlowOnly: true);
                        }
                        else
                        {
                            RecolorEntry(state.Albedo, primary, secondary, sig, isGlowOnly: false);
                        }
                        m.SetTexture(state.Albedo.PropName, state.Albedo.RecoloredTexture);
                        texRecolored++;
                    }

                    // 2) Recolor emission map if present (Helmet visor eyes, arc reactor core, palm repulsors)
                    if (state.Emission != null && state.Emission.OriginalPixels.Length > 0)
                    {
                        Color glowTarget = isReactor ? arcGlow : isHelmet ? visorGlow : isHand ? repulsorGlow : arcGlow;
                        RecolorEntry(state.Emission, glowTarget, glowTarget, sig, isGlowOnly: true);
                        m.SetTexture(state.Emission.PropName, state.Emission.RecoloredTexture);
                        emissRecolored++;
                    }

                    // 3) Apply Manta/Lit/Paint PBR car-paint finish sliders!
                    if (isReactor)
                    {
                        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", arcGlow * Math.Max(1.0f, _config.EmissionIntensity));
                        if (m.HasProperty("_EmissionWeight")) m.SetFloat("_EmissionWeight", Math.Max(1.0f, _config.EmissionIntensity));
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", arcGlow);
                    }
                    else
                    {
                        if (m.HasProperty("_UseSliderForPaintMetallic")) m.SetFloat("_UseSliderForPaintMetallic", 1f);
                        if (m.HasProperty("_PaintMetallic")) m.SetFloat("_PaintMetallic", Mathf.Clamp01(_config.Metallic));
                        if (m.HasProperty("_UseSliderForPaintRoughness")) m.SetFloat("_UseSliderForPaintRoughness", 1f);
                        if (m.HasProperty("_PaintRoughness")) m.SetFloat("_PaintRoughness", Mathf.Clamp01(1f - _config.Smoothness));
                        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", Mathf.Clamp01(_config.Metallic));
                        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Clamp01(_config.Smoothness));
                        if (isHelmet && m.HasProperty("_EmissionColor"))
                        {
                            m.SetColor("_EmissionColor", visorGlow * Math.Max(1.0f, _config.EmissionIntensity));
                        }
                        else if (isHand && m.HasProperty("_EmissionColor"))
                        {
                            m.SetColor("_EmissionColor", repulsorGlow * Math.Max(1.0f, _config.EmissionIntensity));
                        }
                        // Ensure _BaseColor stays white so Manta/Lit/Paint doesn't double-multiply our custom atlas
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                    }
                }

                _lastAppliedSignature = sig;
                _lastAppliedCount = suitMats.Count;

                if (verbose || force)
                {
                    LoggerInstance.Msg($"[SuitPaint] {reason}: '{_config.PresetName}' | {countsLabel} | paintMats={suitMats.Count} | recoloredTex={texRecolored} emissTex={emissRecolored}");
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"ApplyPaletteToSuits error: {ex.Message}");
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

            var st = new CachedMaterialState
            {
                Mat = m,
                MatName = m.name ?? "(unnamed)",
                OriginalBaseColor = SafeGetColor(m, "_BaseColor", Color.white),
                OriginalEmissionColor = SafeGetColor(m, "_EmissionColor", Color.white),
                OriginalEmissionWeight = SafeGetFloat(m, "_EmissionWeight", 0f),
                OriginalUsePaintMet = SafeGetFloat(m, "_UseSliderForPaintMetallic", 0f),
                OriginalPaintMet = SafeGetFloat(m, "_PaintMetallic", 0.5f),
                OriginalUsePaintRough = SafeGetFloat(m, "_UseSliderForPaintRoughness", 0f),
                OriginalPaintRough = SafeGetFloat(m, "_PaintRoughness", 0.5f),
                OriginalMetallic = SafeGetFloat(m, "_Metallic", 0.5f),
                OriginalSmoothness = SafeGetFloat(m, "_Smoothness", 0.5f)
            };

            string? albedoProp = FindFirstTextureProp(m, AlbedoTexProps);
            if (albedoProp != null)
            {
                st.Albedo = CaptureTexture(m, albedoProp, maxDim: 512, detectRedGold: true);
            }

            string? emissProp = FindFirstTextureProp(m, EmissionTexProps);
            if (emissProp != null)
            {
                st.Emission = CaptureTexture(m, emissProp, maxDim: 256, detectRedGold: false);
            }

            _cachedMats[id] = st;
            LoggerInstance.Msg($"[SuitPaint] Captured '{st.MatName}' | albedo={albedoProp ?? "NONE"} ({(st.Albedo != null ? $"{st.Albedo.Width}x{st.Albedo.Height} rg={st.Albedo.IsRedGoldBase}" : "-")}) | emiss={emissProp ?? "NONE"}");
            return st;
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
            // Fallback: scan shader Texture properties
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

        private CachedTextureEntry? CaptureTexture(Material m, string propName, int maxDim, bool detectRedGold)
        {
            Texture? src = null;
            try { src = m.GetTexture(propName); } catch { }
            if (src == null || src.width < 4 || src.height < 4)
                return null;

            int w = src.width;
            int h = src.height;
            if (w > maxDim || h > maxDim)
            {
                float scale = (float)maxDim / Math.Max(w, h);
                w = Math.Max(4, Mathf.RoundToInt(w * scale));
                h = Math.Max(4, Mathf.RoundToInt(h * scale));
            }

            RenderTexture? rt = null;
            RenderTexture? prev = RenderTexture.active;
            try
            {
                rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;

                var readable = new Texture2D(w, h, TextureFormat.RGBA32, true, false);
                readable.name = $"{m.name}_{propName}_Custom";
                readable.filterMode = FilterMode.Bilinear;
                readable.wrapMode = src.wrapMode;
                readable.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                readable.Apply(false, false);

                var rawPixels = readable.GetPixels32();
                int pixelCount = rawPixels != null ? rawPixels.Length : 0;
                Color32[] pixels = new Color32[pixelCount];
                for (int i = 0; i < pixelCount; i++)
                    pixels[i] = rawPixels![i];

                bool isRedGold = false;
                if (detectRedGold && pixels.Length > 0)
                {
                    int redHits = 0;
                    int goldHits = 0;
                    int step = Math.Max(1, pixels.Length / 4096);
                    int samples = 0;
                    for (int i = 0; i < pixels.Length; i += step)
                    {
                        var p = pixels[i];
                        samples++;
                        if (p.r > p.g + 28 && p.r > p.b + 28 && p.r > 65) redHits++;
                        else if (p.r > 115 && p.g > 82 && p.b < (p.g * 78) / 100 && p.r >= p.g) goldHits++;
                    }
                    isRedGold = (redHits + goldHits) > (samples / 25);
                }

                return new CachedTextureEntry
                {
                    PropName = propName,
                    OriginalTexture = src,
                    Width = w,
                    Height = h,
                    OriginalPixels = pixels,
                    RecoloredTexture = readable,
                    IsRedGoldBase = isRedGold
                };
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"CaptureTexture failed for '{m.name}.{propName}': {ex.Message}");
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static void RecolorEntry(CachedTextureEntry entry, Color primary, Color secondary, string sig, bool isGlowOnly)
        {
            if (entry.LastSignature == sig)
                return;
            entry.LastSignature = sig;

            Color32[] src = entry.OriginalPixels;
            var dst = entry.RecoloredTexture.GetPixels32();
            if (dst == null || dst.Length == 0)
                return;
            int count = Math.Min(src.Length, dst.Length);

            Color.RGBToHSV(primary, out _, out float pS, out float pV);
            Color.RGBToHSV(secondary, out _, out float sS, out float sV);

            float pr = primary.r, pg = primary.g, pb = primary.b;
            float sr = secondary.r, sg = secondary.g, sb = secondary.b;
            float pScale = Mathf.Clamp(pV * 1.45f, 0.25f, 1.35f);
            float sScale = Mathf.Clamp(sV * 1.35f, 0.25f, 1.35f);

            for (int i = 0; i < count; i++)
            {
                Color32 px = src[i];
                if (isGlowOnly)
                {
                    float lum = (px.r * 0.299f + px.g * 0.587f + px.b * 0.114f) / 255f;
                    if (lum < 0.08f)
                    {
                        dst[i] = px;
                        continue;
                    }
                    float k = Mathf.Clamp01(lum * 1.15f);
                    dst[i] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(pr * k * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(pg * k * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(pb * k * 255f), 0, 255),
                        px.a);
                    continue;
                }

                float r = px.r / 255f;
                float g = px.g / 255f;
                float b = px.b / 255f;
                float lumPx = r * 0.299f + g * 0.587f + b * 0.114f;
                float maxC = Math.Max(r, Math.Max(g, b));
                float minC = Math.Min(r, Math.Min(g, b));
                float sat = maxC > 0.001f ? (maxC - minC) / maxC : 0f;

                if (entry.IsRedGoldBase)
                {
                    // Detect Mark 85 RED plates (primary armor) vs GOLD plates (trim/faceplate/biceps)
                    bool isRed = r > g + 0.10f && r > b + 0.10f && maxC > 0.20f;
                    bool isGold = !isRed && r > 0.36f && g > 0.26f && b < g * 0.80f && sat > 0.22f;

                    if (isRed)
                    {
                        float shade = Mathf.Clamp(maxC * 1.05f, 0.12f, 1.0f);
                        float nr = Mathf.Clamp01(Mathf.Lerp(shade, pr * shade * pScale, 0.94f));
                        float ng = Mathf.Clamp01(Mathf.Lerp(shade, pg * shade * pScale, 0.94f));
                        float nb = Mathf.Clamp01(Mathf.Lerp(shade, pb * shade * pScale, 0.94f));
                        // Handle very light/chrome colors smoothly
                        if (pS < 0.20f)
                        {
                            float cVal = Mathf.Clamp01(shade * (0.55f + pV * 0.55f));
                            nr = ng = nb = cVal;
                        }
                        dst[i] = new Color32((byte)(nr * 255f), (byte)(ng * 255f), (byte)(nb * 255f), px.a);
                    }
                    else if (isGold)
                    {
                        float shade = Mathf.Clamp(maxC * 1.04f, 0.14f, 1.0f);
                        float nr = Mathf.Clamp01(Mathf.Lerp(shade, sr * shade * sScale, 0.94f));
                        float ng = Mathf.Clamp01(Mathf.Lerp(shade, sg * shade * sScale, 0.94f));
                        float nb = Mathf.Clamp01(Mathf.Lerp(shade, sb * shade * sScale, 0.94f));
                        if (sS < 0.20f)
                        {
                            float cVal = Mathf.Clamp01(shade * (0.52f + sV * 0.55f));
                            nr = ng = nb = cVal;
                        }
                        dst[i] = new Color32((byte)(nr * 255f), (byte)(ng * 255f), (byte)(nb * 255f), px.a);
                    }
                    else
                    {
                        // Keep dark titanium joints, panel grooves, bolts, and vents intact!
                        dst[i] = px;
                    }
                }
                else
                {
                    // Fallback for non-red/gold native decos (e.g. camo, silver, stealth): tint mid/high-brightness pixels
                    if (lumPx < 0.12f)
                    {
                        dst[i] = px;
                    }
                    else if (sat > 0.22f)
                    {
                        float shade = Mathf.Clamp(maxC * 1.05f, 0.15f, 1.0f);
                        dst[i] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(pr * shade * pScale * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(pg * shade * pScale * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(pb * shade * pScale * 255f), 0, 255),
                            px.a);
                    }
                    else
                    {
                        float shade = Mathf.Clamp(lumPx * 1.15f, 0.15f, 1.0f);
                        dst[i] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(sr * shade * sScale * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(sg * shade * sScale * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(sb * shade * sScale * 255f), 0, 255),
                            px.a);
                    }
                }
            }

            entry.RecoloredTexture.SetPixels32(dst);
            entry.RecoloredTexture.Apply(true, false);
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
                    File.AppendAllText(DumpPath, $"\n# === v1.4.0 Scene '{_activeSceneName}' | {countsLabel} ({DateTime.UtcNow:u}) ===\n" + sb);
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
