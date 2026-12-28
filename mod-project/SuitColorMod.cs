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

[assembly: MelonInfo(typeof(IronManColorMod.SuitColorMod), "IronManColorMod", "1.7.1", "ArmorForge")]
[assembly: MelonGame("Camouflaj", "Marvel's Iron Man VR")]

namespace IronManColorMod
{
    public enum SuitPartKind
    {
        Excluded = 0,
        Torso = 1,
        Helmet = 2,
        LeftArm = 3,
        RightArm = 4,
        LeftGauntlet = 5,
        RightGauntlet = 6,
        LeftLeg = 7,
        RightLeg = 8,
        Legs = 9,
        Trim = 10,
        Undersuit = 11,
        Reactor = 12,
        Repulsor = 13
    }

    public sealed class ModConfig
    {
        public string PresetName { get; set; } = "Mark LXXXV";
        public bool CustomOverrideEnabled { get; set; } = true;
        public bool KeepOriginalPattern { get; set; } = false;
        public bool UndersuitSplitEnabled { get; set; } = true;
        public bool UndersuitInvert { get; set; } = false;
        public string ColorMode { get; set; } = "SPLIT";
        public string PrimaryColor { get; set; } = "#A8261E";
        public string SecondaryColor { get; set; } = "#D4A244";
        public string TorsoColor { get; set; } = "#A8261E";
        public string HelmetColor { get; set; } = "#A8261E";
        public string ArmsColor { get; set; } = "#A8261E";
        public string LeftArmColor { get; set; } = "#A8261E";
        public string RightArmColor { get; set; } = "#A8261E";
        public string LeftGauntletColor { get; set; } = "#D4A244";
        public string RightGauntletColor { get; set; } = "#D4A244";
        public string LegsColor { get; set; } = "#A8261E";
        public string LeftLegColor { get; set; } = "#A8261E";
        public string RightLegColor { get; set; } = "#A8261E";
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
        public string[] ExcludeKeywords { get; set; } = new[] { "reactorglass", "glass", "shadow", "ui", "hud", "malibu", "floor", "im_weapons" };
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
        private static readonly string MasksDir =
            Path.Combine(UserDataDir, "Masks");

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
            public SuitPartKind PartKind = SuitPartKind.Torso;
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

            public bool IsTorso => PartKind == SuitPartKind.Torso;
            public bool IsHelmet => PartKind == SuitPartKind.Helmet;
            public bool IsLeftArm => PartKind == SuitPartKind.LeftArm;
            public bool IsRightArm => PartKind == SuitPartKind.RightArm;
            public bool IsLeftGauntlet => PartKind == SuitPartKind.LeftGauntlet;
            public bool IsRightGauntlet => PartKind == SuitPartKind.RightGauntlet;
            public bool IsArms => PartKind == SuitPartKind.LeftArm || PartKind == SuitPartKind.RightArm;
            public bool IsLeftLeg => PartKind == SuitPartKind.LeftLeg;
            public bool IsRightLeg => PartKind == SuitPartKind.RightLeg;
            public bool IsLegs => PartKind == SuitPartKind.Legs || PartKind == SuitPartKind.LeftLeg || PartKind == SuitPartKind.RightLeg;
            public bool IsTrim => PartKind == SuitPartKind.Trim;
            public bool IsUndersuit => PartKind == SuitPartKind.Undersuit;
            public bool IsReactor => PartKind == SuitPartKind.Reactor;
            public bool IsRepulsor => PartKind == SuitPartKind.Repulsor;
            public bool IsHand => IsRepulsor;
            public bool IsTrimPart => IsTrim;
        }

        private sealed class ClonedSlot
        {
            public Renderer Rend = null!;
            public int SlotIndex;
            public Material OriginalMat = null!;
            public Material ClonedMat = null!;
        }

        private sealed class TextureSplitData
        {
            public string TexKey = string.Empty;
            public string TexName = string.Empty;
            public int Width;
            public int Height;
            public byte[] Mask = Array.Empty<byte>();
            public byte[] Shade = Array.Empty<byte>();
            public bool HasSplit;
            public float UndersuitRatio;
            public string Source = string.Empty;
        }

        private sealed class PendingReadback
        {
            public string TexKey = string.Empty;
            public string TexName = string.Empty;
            public int Width;
            public int Height;
            public object Request = null!;
            public float StartedAt;
        }

        private sealed class SplitTexEntry
        {
            public Texture2D Tex = null!;
            public string LastSig = string.Empty;
            public int Width;
            public int Height;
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
        private readonly Dictionary<string, Material> _clonedByKey = new(StringComparer.Ordinal);
        private readonly List<ClonedSlot> _clonedSlots = new();
        private readonly HashSet<int> _clonedMatIds = new();
        private readonly Dictionary<string, Texture2D> _swatchTextures = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Texture2D> _reactorShapeTextures = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TextureSplitData> _splitCache = new(StringComparer.Ordinal);
        private readonly Dictionary<int, SplitTexEntry> _splitTextures = new();
        private readonly List<PendingReadback> _pendingReadbacks = new();
        private readonly HashSet<string> _readbackAttemptedKeys = new(StringComparer.Ordinal);
        private bool _asyncReadbackInitDone;
        private bool _asyncReadbackAvailable;
        private bool _asyncReadbackUsesFormat;
        private MethodInfo? _asyncRequestMethod;
        private PropertyInfo? _reqDoneProp;
        private PropertyInfo? _reqErrorProp;
        private PropertyInfo? _reqWidthProp;
        private PropertyInfo? _reqHeightProp;
        private MethodInfo? _reqGetDataByteMethod;
        private MethodInfo? _reqGetDataColor32Method;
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

        public string GetEffectiveColorMode()
        {
            if (!string.IsNullOrWhiteSpace(_config.ColorMode))
            {
                string m = _config.ColorMode.Trim().ToUpperInvariant();
                if (m == "SPLIT" || m == "TINT" || m == "SOLID")
                    return m;
            }
            if (_config.UndersuitSplitEnabled) return "SPLIT";
            if (_config.KeepOriginalPattern) return "TINT";
            return "SOLID";
        }

        public void SetColorMode(string mode)
        {
            string m = (mode ?? "SPLIT").Trim().ToUpperInvariant();
            if (m != "SPLIT" && m != "TINT" && m != "SOLID") m = "SPLIT";
            _config.ColorMode = m;
            _config.UndersuitSplitEnabled = m == "SPLIT";
            _config.KeepOriginalPattern = m == "TINT";
            ForceApplyAndLog($"ColorMode -> {m}", forceEnable: true);
        }

        public void CycleColorMode()
        {
            string cur = GetEffectiveColorMode();
            string next = cur switch
            {
                "SPLIT" => "TINT",
                "TINT" => "SOLID",
                _ => "SPLIT"
            };
            SetColorMode(next);
        }

        public void ToggleUndersuitInvert()
        {
            _config.UndersuitInvert = !_config.UndersuitInvert;
            if (GetEffectiveColorMode() != "SPLIT")
                SetColorMode("SPLIT");
            else
                ForceApplyAndLog($"UndersuitInvert -> {_config.UndersuitInvert}", forceEnable: true);
        }

        public override void OnInitializeMelon()
        {
            _instance = this;
            EnsureAndLoadConfig();
            _console = new SuitConsole(this);
            InstallHarmonyPatches();
            LoggerInstance.Msg($"Loaded IronManColorMod v1.7.1 preset '{_config.PresetName}' core='{_config.ReactorShape}' mode='{GetEffectiveColorMode()}' splitInvert={_config.UndersuitInvert}.");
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
            ClearSplitTextures();
            _pendingReadbacks.Clear();
            _readbackAttemptedKeys.Clear();
            _splitCache.Clear();
            ClearClonedMaterials();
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

            if (_pendingReadbacks.Count > 0)
            {
                PollPendingReadbacks();
            }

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
                ClearSplitTextures();
                _pendingReadbacks.Clear();
                ClearClonedMaterials();
                _cachedMats.Clear();
                _activeSuitMats.Clear();
                _targetsDirty = true;
                _lastAppliedSignature = string.Empty;
                _lastAppliedCount = 0;
            }
            finally
            {
                _suppressReapply = false;
            }
        }

        private void ClearClonedMaterials()
        {
            for (int i = _clonedSlots.Count - 1; i >= 0; i--)
            {
                var slot = _clonedSlots[i];
                try
                {
                    if (slot.Rend != null && slot.OriginalMat != null)
                    {
                        var shared = slot.Rend.sharedMaterials;
                        if (shared != null && slot.SlotIndex >= 0 && slot.SlotIndex < shared.Length)
                        {
                            shared[slot.SlotIndex] = slot.OriginalMat;
                            slot.Rend.sharedMaterials = shared;
                        }
                    }
                }
                catch { }
            }
            _clonedSlots.Clear();

            foreach (var kv in _clonedByKey)
            {
                try { if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value); } catch { }
            }
            _clonedByKey.Clear();
            _clonedMatIds.Clear();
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
            return $"{GetEffectiveColorMode()}|{_config.UndersuitInvert}|{_config.KeepOriginalPattern}|{_config.TorsoColor}|{_config.HelmetColor}|{_config.LeftArmColor}|{_config.RightArmColor}|{_config.LeftGauntletColor}|{_config.RightGauntletColor}|{_config.LeftLegColor}|{_config.RightLegColor}|{_config.LegsColor}|{_config.TrimColor}|{_config.UndersuitColor}|{_config.LightsColor}|{_config.ArcReactorColor}|{_config.RepulsorColor}|{_config.VisorColor}|{_config.ReactorShape}|{_config.Metallic:F2}|{_config.Smoothness:F2}|{_config.EmissionIntensity:F2}";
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
                Color torsoCol = ParseHex(_config.TorsoColor, primary);
                Color helmetCol = ParseHex(_config.HelmetColor, primary);
                Color armsCol = ParseHex(_config.ArmsColor, primary);
                Color leftArmCol = ParseHex(_config.LeftArmColor, armsCol);
                Color rightArmCol = ParseHex(_config.RightArmColor, armsCol);
                Color leftGntCol = ParseHex(_config.LeftGauntletColor, secondary);
                Color rightGntCol = ParseHex(_config.RightGauntletColor, secondary);
                Color legsCol = ParseHex(_config.LegsColor, primary);
                Color leftLegCol = ParseHex(_config.LeftLegColor, legsCol);
                Color rightLegCol = ParseHex(_config.RightLegColor, legsCol);
                Color trimCol = ParseHex(_config.TrimColor, secondary);
                Color undersuitCol = ParseHex(_config.UndersuitColor, new Color(0.48f, 0.23f, 0.93f, 1f));
                Color arcGlow = ParseHex(_config.ArcReactorColor, new Color(0.55f, 0.91f, 1f, 1f));
                Color repulsorGlow = ParseHex(_config.RepulsorColor, new Color(0.66f, 0.94f, 1f, 1f));
                Color visorGlow = ParseHex(_config.VisorColor, new Color(0.85f, 0.98f, 1f, 1f));
                Color lightsCol = ParseHex(_config.LightsColor, new Color(0.22f, 0.74f, 0.97f, 1f));

                float met = Mathf.Clamp01(_config.Metallic);
                float rough = Mathf.Clamp01(1f - _config.Smoothness);
                float smooth = Mathf.Clamp01(_config.Smoothness);
                float glowMult = Math.Max(0.5f, _config.EmissionIntensity);
                string colorMode = GetEffectiveColorMode();
                bool useSplit = colorMode == "SPLIT";
                bool keepPattern = colorMode == "TINT";
                bool invertSplit = _config.UndersuitInvert;

                Texture2D? torsoSwatch = null;
                Texture2D? helmetSwatch = null;
                Texture2D? leftArmSwatch = null;
                Texture2D? rightArmSwatch = null;
                Texture2D? leftGntSwatch = null;
                Texture2D? rightGntSwatch = null;
                Texture2D? leftLegSwatch = null;
                Texture2D? rightLegSwatch = null;
                Texture2D? legsSwatch = null;
                Texture2D? trimSwatch = null;
                Texture2D? undersuitSwatch = null;
                Texture2D? arcSwatch = null;
                Texture2D? repulsorSwatch = null;

                int texSwapped = 0;
                int splitApplied = 0;
                int colorFallback = 0;

                for (int i = 0; i < _activeSuitMats.Count; i++)
                {
                    var st = _activeSuitMats[i];
                    var m = st.Mat;
                    if (m == null || st.IsExcluded) continue;

                    Color targetAlbedo = st.PartKind switch
                    {
                        SuitPartKind.Reactor => arcGlow,
                        SuitPartKind.Repulsor => repulsorGlow,
                        SuitPartKind.Helmet => helmetCol,
                        SuitPartKind.LeftArm => leftArmCol,
                        SuitPartKind.RightArm => rightArmCol,
                        SuitPartKind.LeftGauntlet => leftGntCol,
                        SuitPartKind.RightGauntlet => rightGntCol,
                        SuitPartKind.LeftLeg => leftLegCol,
                        SuitPartKind.RightLeg => rightLegCol,
                        SuitPartKind.Legs => legsCol,
                        SuitPartKind.Trim => trimCol,
                        SuitPartKind.Undersuit => undersuitCol,
                        _ => torsoCol
                    };

                    // Always keep OriginalEmissionTex intact so ONLY glowing slits/lines emit (never the whole plate!)
                    if (st.EmissionProp != null && st.OriginalEmissionTex != null)
                    {
                        try { m.SetTexture(st.EmissionProp, st.OriginalEmissionTex); } catch { }
                    }

                    bool isSelfLit = st.PartKind == SuitPartKind.Reactor || st.PartKind == SuitPartKind.Repulsor;

                    if (st.AlbedoProp != null)
                    {
                        bool appliedSplit = false;
                        if (useSplit && !isSelfLit && st.PartKind != SuitPartKind.Undersuit && st.OriginalAlbedoTex != null)
                        {
                            try
                            {
                                var split = GetOrQueueSplitData(st.OriginalAlbedoTex);
                                if (split != null && split.HasSplit)
                                {
                                    var splitTex = GetOrBuildSplitTexture(m.GetInstanceID(), split, targetAlbedo, undersuitCol, invertSplit);
                                    if (splitTex != null)
                                    {
                                        m.SetTexture(st.AlbedoProp, splitTex);
                                        if (st.HasBaseColor) m.SetColor("_BaseColor", Color.white);
                                        splitApplied++;
                                        appliedSplit = true;
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                LoggerInstance.Warning($"[Undersuit] Split skipped for '{st.MatName}': {ex.Message}");
                            }
                        }

                        if (!appliedSplit)
                        {
                            if (keepPattern && !isSelfLit && st.OriginalAlbedoTex != null)
                            {
                                // Explicit TINT mode: keep Camouflaj's original deco texture and tint via _BaseColor
                                m.SetTexture(st.AlbedoProp, st.OriginalAlbedoTex);
                                if (st.HasBaseColor)
                                    m.SetColor("_BaseColor", targetAlbedo);
                                colorFallback++;
                            }
                            else
                            {
                                Texture2D swatch = st.PartKind switch
                                {
                                    SuitPartKind.Reactor => arcSwatch ??= GetOrCreateSwatchTexture(_config.ArcReactorColor, arcGlow),
                                    SuitPartKind.Repulsor => repulsorSwatch ??= GetOrCreateSwatchTexture(_config.RepulsorColor, repulsorGlow),
                                    SuitPartKind.Helmet => helmetSwatch ??= GetOrCreateSwatchTexture(_config.HelmetColor, helmetCol),
                                    SuitPartKind.LeftArm => leftArmSwatch ??= GetOrCreateSwatchTexture(_config.LeftArmColor, leftArmCol),
                                    SuitPartKind.RightArm => rightArmSwatch ??= GetOrCreateSwatchTexture(_config.RightArmColor, rightArmCol),
                                    SuitPartKind.LeftGauntlet => leftGntSwatch ??= GetOrCreateSwatchTexture(_config.LeftGauntletColor, leftGntCol),
                                    SuitPartKind.RightGauntlet => rightGntSwatch ??= GetOrCreateSwatchTexture(_config.RightGauntletColor, rightGntCol),
                                    SuitPartKind.LeftLeg => leftLegSwatch ??= GetOrCreateSwatchTexture(_config.LeftLegColor, leftLegCol),
                                    SuitPartKind.RightLeg => rightLegSwatch ??= GetOrCreateSwatchTexture(_config.RightLegColor, rightLegCol),
                                    SuitPartKind.Legs => legsSwatch ??= GetOrCreateSwatchTexture(_config.LegsColor, legsCol),
                                    SuitPartKind.Trim => trimSwatch ??= GetOrCreateSwatchTexture(_config.TrimColor, trimCol),
                                    SuitPartKind.Undersuit => undersuitSwatch ??= GetOrCreateSwatchTexture(_config.UndersuitColor, undersuitCol),
                                    _ => torsoSwatch ??= GetOrCreateSwatchTexture(_config.TorsoColor, torsoCol)
                                };
                                m.SetTexture(st.AlbedoProp, swatch);
                                if (st.HasBaseColor && !isSelfLit) m.SetColor("_BaseColor", Color.white);
                                texSwapped++;
                            }
                        }
                    }
                    else
                    {
                        if (st.HasBaseColor) m.SetColor("_BaseColor", targetAlbedo);
                        if (m.HasProperty("_MacroColor")) m.SetColor("_MacroColor", targetAlbedo);
                        if (m.HasProperty("_MicroColor")) m.SetColor("_MicroColor", targetAlbedo);
                        if (m.HasProperty("_GrungeAlbedo")) m.SetColor("_GrungeAlbedo", targetAlbedo);
                        colorFallback++;
                    }

                    if (st.PartKind == SuitPartKind.Reactor)
                    {
                        try { m.EnableKeyword("_EMISSION"); } catch { }
                        Color hdrArc = arcGlow * (glowMult * 1.35f);
                        if (st.HasEmissionColor) m.SetColor("_EmissionColor", hdrArc);
                        if (st.HasEmissionWeight) m.SetFloat("_EmissionWeight", glowMult * 1.35f);
                        if (st.HasBaseColor) m.SetColor("_BaseColor", arcGlow * Math.Max(1.0f, glowMult * 0.45f));
                    }
                    else if (st.PartKind == SuitPartKind.Repulsor)
                    {
                        try { m.EnableKeyword("_EMISSION"); } catch { }
                        Color hdrRep = repulsorGlow * (glowMult * 1.50f);
                        if (st.HasEmissionColor) m.SetColor("_EmissionColor", hdrRep);
                        if (st.HasEmissionWeight) m.SetFloat("_EmissionWeight", Math.Max(1.0f, glowMult * 1.25f));
                        if (st.HasBaseColor) m.SetColor("_BaseColor", repulsorGlow * Math.Max(1.0f, glowMult * 0.45f));
                    }
                    else
                    {
                        if (st.HasUsePaintMet) m.SetFloat("_UseSliderForPaintMetallic", 1f);
                        if (st.HasPaintMet) m.SetFloat("_PaintMetallic", met);
                        if (st.HasUsePaintRough) m.SetFloat("_UseSliderForPaintRoughness", 1f);
                        if (st.HasPaintRough) m.SetFloat("_PaintRoughness", rough);
                        if (st.HasMetallic) m.SetFloat("_Metallic", met);
                        if (st.HasSmoothness) m.SetFloat("_Smoothness", smooth);

                        // Recolor emissive slits/lines cleanly via _EmissionColor & _EmissionWeight while keeping _EmissionMap intact!
                        try { m.EnableKeyword("_EMISSION"); } catch { }
                        if (st.PartKind == SuitPartKind.Helmet)
                        {
                            Color hdrVisor = visorGlow * (glowMult * 1.45f);
                            if (st.HasEmissionColor) m.SetColor("_EmissionColor", hdrVisor);
                            if (st.HasEmissionWeight) m.SetFloat("_EmissionWeight", Math.Max(1.0f, glowMult * 1.20f));
                        }
                        else
                        {
                            Color hdrLights = lightsCol * (glowMult * 1.30f);
                            if (st.HasEmissionColor) m.SetColor("_EmissionColor", hdrLights);
                            if (st.HasEmissionWeight) m.SetFloat("_EmissionWeight", Math.Max(0.8f, glowMult * 1.15f));
                        }
                    }
                }

                UpdateReactorOverlay(arcGlow, glowMult);
                _lastAppliedSignature = sig;
                _lastAppliedCount = _activeSuitMats.Count;

                if (verbose)
                {
                    LoggerInstance.Msg($"[SuitPaint] {reason}: '{_config.PresetName}' mode={colorMode} invert={invertSplit} | {_lastCountsLabel} | paintMats={_activeSuitMats.Count} | split={splitApplied} swatch={texSwapped} tint={colorFallback}");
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

                Material[]? shared = null;
                try { shared = r.sharedMaterials; } catch { }
                if (shared == null) continue;

                bool changedShared = false;
                var pendingClones = new List<(int Slot, Material Orig, Material Cloned, SuitPartKind Kind)>();
                for (int j = 0; j < shared.Length; j++)
                {
                    var m = shared[j];
                    if (m == null) continue;
                    if (!IsSuitPaintMaterial(m)) continue;

                    SuitPartKind kind = ClassifySuitPart(gName, m.name ?? string.Empty);
                    if (kind == SuitPartKind.Excluded) continue;

                    int origId = m.GetInstanceID();
                    bool alreadyClone = _clonedMatIds.Contains(origId);
                    Material targetMat = m;

                    // Clone shared materials cleanly per SuitPartKind so shoulders split from torso,
                    // repulsors split from hands, left/right arms & legs stay independent!
                    if (!alreadyClone && ShouldCloneForPart(kind, m.name ?? string.Empty))
                    {
                        try
                        {
                            string cloneKey = $"{origId}|{kind}";
                            if (!_clonedByKey.TryGetValue(cloneKey, out var cloned) || cloned == null)
                            {
                                cloned = new Material(m);
                                cloned.name = $"{m.name}_{kind}";
                                _clonedByKey[cloneKey] = cloned;
                                _clonedMatIds.Add(cloned.GetInstanceID());
                            }
                            pendingClones.Add((j, m, cloned, kind));
                            shared[j] = cloned;
                            targetMat = cloned;
                            changedShared = true;
                        }
                        catch (Exception ex)
                        {
                            LoggerInstance.Warning($"[SuitPaint] Clone failed on '{gName}' slot {j} ({m.name}): {ex.Message} — using live material.");
                            targetMat = m;
                        }
                    }

                    if (!changedShared || pendingClones.Count == 0 || pendingClones[pendingClones.Count - 1].Slot != j)
                    {
                        int targetId = targetMat.GetInstanceID();
                        if (!seen.Add(targetId)) continue;

                        var st = GetOrCaptureMaterialState(targetMat, kind);
                        if (st != null && !st.IsExcluded)
                        {
                            st.PartKind = kind;
                            _activeSuitMats.Add(st);
                        }
                    }
                }
                if (changedShared && pendingClones.Count > 0)
                {
                    bool assignedOk = false;
                    try
                    {
                        r.sharedMaterials = shared;
                        var verify = r.sharedMaterials;
                        if (verify != null && verify.Length == shared.Length)
                        {
                            assignedOk = true;
                            for (int p = 0; p < pendingClones.Count; p++)
                            {
                                var pc = pendingClones[p];
                                if (verify[pc.Slot] == null || verify[pc.Slot].GetInstanceID() != pc.Cloned.GetInstanceID())
                                {
                                    assignedOk = false;
                                    break;
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        LoggerInstance.Warning($"[SuitPaint] sharedMaterials assign failed on '{gName}': {ex.Message}");
                    }

                    if (!assignedOk)
                    {
                        LoggerInstance.Warning($"[SuitPaint] Renderer '{gName}' did not keep cloned sharedMaterials — falling back to live materials.");
                    }

                    for (int p = 0; p < pendingClones.Count; p++)
                    {
                        var pc = pendingClones[p];
                        Material finalMat = assignedOk ? pc.Cloned : pc.Orig;
                        if (assignedOk)
                        {
                            _clonedSlots.Add(new ClonedSlot
                            {
                                Rend = r,
                                SlotIndex = pc.Slot,
                                OriginalMat = pc.Orig,
                                ClonedMat = pc.Cloned
                            });
                        }
                        int targetId = finalMat.GetInstanceID();
                        if (!seen.Add(targetId)) continue;

                        var st = GetOrCaptureMaterialState(finalMat, pc.Kind);
                        if (st != null && !st.IsExcluded)
                        {
                            st.PartKind = pc.Kind;
                            _activeSuitMats.Add(st);
                        }
                    }
                }
            }

            foreach (var kv in targets.DirectMaterials)
            {
                var m = kv.Value;
                if (m == null) continue;
                int id = m.GetInstanceID();
                if (!seen.Add(id)) continue;
                if (!IsSuitPaintMaterial(m)) continue;
                SuitPartKind kind = ClassifySuitPart(string.Empty, m.name ?? string.Empty);
                if (kind == SuitPartKind.Excluded) continue;
                var st = GetOrCaptureMaterialState(m, kind);
                if (st != null && !st.IsExcluded)
                {
                    st.PartKind = kind;
                    _activeSuitMats.Add(st);
                }
            }
        }

        private static bool ShouldCloneForPart(SuitPartKind kind, string matName)
        {
            // Clone whenever a renderer's part could share a material with another part:
            // - Left/Right shoulders share Torso mat
            // - Repulsors share LeftHand/RightHand mat
            // - Right legs sometimes use generic "IM_Part1"
            // - Arms/Gauntlets/Legs split cleanly
            return kind == SuitPartKind.LeftArm ||
                   kind == SuitPartKind.RightArm ||
                   kind == SuitPartKind.LeftGauntlet ||
                   kind == SuitPartKind.RightGauntlet ||
                   kind == SuitPartKind.LeftLeg ||
                   kind == SuitPartKind.RightLeg ||
                   kind == SuitPartKind.Repulsor ||
                   kind == SuitPartKind.Trim ||
                   matName.Equals("IM_Part1", StringComparison.OrdinalIgnoreCase);
        }

        private static SuitPartKind ClassifySuitPart(string gName, string matName)
        {
            // Strip our own clone suffix if present
            if (gName.IndexOf("_old", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.Excluded;

            if (gName.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("ReactorGlass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("IM_Weapons", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.Excluded;

            // Exact GameObject classification from real Iron Man VR SuitDump_93e8b642.txt!
            if (gName.IndexOf("IM_ArcReactor", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.Reactor;

            if (gName.IndexOf("Repulsor", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.Repulsor;

            if (gName.IndexOf("Greeble", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.Trim;

            if (gName.IndexOf("IM_Head", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.Helmet;

            // Gauntlets & Hands (NOTE: Light_R_* is the RIGHT LIGHT GAUNTLET, NOT a glowing light!)
            if (gName.StartsWith("Heavy_L_", StringComparison.OrdinalIgnoreCase) ||
                gName.StartsWith("Light_L_", StringComparison.OrdinalIgnoreCase) ||
                gName.StartsWith("Base_L_", StringComparison.OrdinalIgnoreCase) ||
                gName.IndexOf("IM_L_Hand", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.LeftGauntlet;

            if (gName.StartsWith("Heavy_R_", StringComparison.OrdinalIgnoreCase) ||
                gName.StartsWith("Light_R_", StringComparison.OrdinalIgnoreCase) ||
                gName.StartsWith("Base_R_", StringComparison.OrdinalIgnoreCase) ||
                gName.IndexOf("IM_R_Hand", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.RightGauntlet;

            // Shoulders & Upper/Lower Arms
            if (gName.IndexOf("IM_L_Shoulder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                gName.IndexOf("IM_L_Arm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                gName.IndexOf("IM_L_Forearm", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.LeftArm;

            if (gName.IndexOf("IM_R_Shoulder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                gName.IndexOf("IM_R_Arm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                gName.IndexOf("IM_R_Forearm", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.RightArm;

            // Legs (also catches IM_R_Leg_* even when its material is named generic "IM_Part1"!)
            if (gName.IndexOf("IM_L_Leg", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.LeftLeg;

            if (gName.IndexOf("IM_R_Leg", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.RightLeg;

            if (gName.IndexOf("IM_Chest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                gName.IndexOf("IM_Torso", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.Torso;

            // Material-name fallbacks (for SuitDecosDisplay.Mapper direct entries)
            if (matName.IndexOf("Reactor", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.Reactor;
            if (matName.IndexOf("Greeble", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("Trim", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.Trim;
            if (matName.IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.Helmet;
            if (matName.IndexOf("LeftHeavyGauntlet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("LeftLightGauntlet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("LeftBaseGauntlet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("LeftHand", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.LeftGauntlet;
            if (matName.IndexOf("RightHeavyGauntlet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("RightLightGauntlet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("RightBaseGauntlet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("RightHand", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.RightGauntlet;
            if (matName.IndexOf("LeftUpperArm", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.LeftArm;
            if (matName.IndexOf("RightUpperArm", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.RightArm;
            if (matName.IndexOf("Legs", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.Legs;
            if (matName.IndexOf("Undersuit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("Bodysuit", StringComparison.OrdinalIgnoreCase) >= 0)
                return SuitPartKind.Undersuit;

            return SuitPartKind.Torso;
        }

        private static bool IsSuitPaintMaterial(Material m)
        {
            if (m == null) return false;
            string matName = m.name ?? string.Empty;
            string shaderName = m.shader != null ? m.shader.name : string.Empty;

            if (matName.IndexOf("IM_Weapons", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("ReactorGlass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                matName.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            // Keep strictly to Iron Man armor materials (Manta/Lit/Paint) so environment lights/props are never touched!
            if (string.Equals(shaderName, "Manta/Lit/Paint", StringComparison.OrdinalIgnoreCase))
            {
                return matName.IndexOf("Deco_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                       matName.IndexOf("IM_Part", StringComparison.OrdinalIgnoreCase) >= 0;
            }

            // Also allow Tony's actual CH_TS_Undersuit mesh if inside SuitDecoApplicator
            if (string.Equals(shaderName, "Manta/Lit/Standard", StringComparison.OrdinalIgnoreCase) &&
                matName.IndexOf("CH_TS_Undersuit", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return false;
        }

        private CachedMaterialState? GetOrCaptureMaterialState(Material m, SuitPartKind kind)
        {
            int id = m.GetInstanceID();
            if (_cachedMats.TryGetValue(id, out var existing) && existing.Mat != null)
                return existing;

            string matName = m.name ?? "(unnamed)";
            var st = new CachedMaterialState
            {
                Mat = m,
                MatName = matName,
                PartKind = kind,
                OriginalBaseColor = SafeGetColor(m, "_BaseColor", Color.white),
                OriginalEmissionColor = SafeGetColor(m, "_EmissionColor", Color.white),
                OriginalEmissionWeight = SafeGetFloat(m, "_EmissionWeight", 0f),
                OriginalUsePaintMet = SafeGetFloat(m, "_UseSliderForPaintMetallic", 0f),
                OriginalPaintMet = SafeGetFloat(m, "_PaintMetallic", 0.5f),
                OriginalUsePaintRough = SafeGetFloat(m, "_UseSliderForPaintRoughness", 0f),
                OriginalPaintRough = SafeGetFloat(m, "_PaintRoughness", 0.5f),
                OriginalMetallic = SafeGetFloat(m, "_Metallic", 0.5f),
                OriginalSmoothness = SafeGetFloat(m, "_Smoothness", 0.5f),
                IsExcluded = kind == SuitPartKind.Excluded || ContainsAny(matName, _config.ExcludeKeywords),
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

            _cachedMats[id] = st;
            LoggerInstance.Msg($"[SuitPaint] Cached '{st.MatName}' [{kind}] | albedo={st.AlbedoProp ?? "NONE"} ({(st.OriginalAlbedoTex != null ? $"{st.OriginalAlbedoTex.name} {st.OriginalAlbedoTex.width}x{st.OriginalAlbedoTex.height}" : "-")}) | emiss={st.EmissionProp ?? "NONE"} w={st.OriginalEmissionWeight:F2} col=#{ColorUtility.ToHtmlStringRGB(st.OriginalEmissionColor)}");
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

        private void ClearSplitTextures()
        {
            foreach (var kv in _splitTextures)
            {
                try { if (kv.Value.Tex != null) UnityEngine.Object.Destroy(kv.Value.Tex); } catch { }
            }
            _splitTextures.Clear();
        }

        private static string MakeTexKey(Texture tex)
        {
            string name = string.IsNullOrWhiteSpace(tex.name) ? "tex" : tex.name.Trim();
            return $"{name}|{tex.width}x{tex.height}";
        }

        private static string SanitizeFileName(string name)
        {
            var chars = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                bool invalid = false;
                for (int j = 0; j < chars.Length; j++)
                {
                    if (c == chars[j]) { invalid = true; break; }
                }
                sb.Append(invalid || c == ' ' ? '_' : c);
            }
            return sb.ToString();
        }

        private TextureSplitData? GetOrQueueSplitData(Texture origTex)
        {
            if (origTex == null) return null;
            string texKey = MakeTexKey(origTex);
            if (_splitCache.TryGetValue(texKey, out var cached))
                return cached;

            // 1) Try instant disk cache (.afmk mask)
            string texName = string.IsNullOrWhiteSpace(origTex.name) ? "tex" : origTex.name.Trim();
            var diskSplit = TryLoadDiskMask(texKey, texName);
            if (diskSplit != null)
            {
                _splitCache[texKey] = diskSplit;
                LoggerInstance.Msg($"[Undersuit] Loaded disk mask '{texName}' {diskSplit.Width}x{diskSplit.Height} split={diskSplit.HasSplit} ratio={diskSplit.UndersuitRatio:P1}");
                return diskSplit;
            }

            if (!_readbackAttemptedKeys.Add(texKey))
                return null;

            // 2) Try direct CPU read if texture is marked isReadable
            if (origTex is Texture2D t2d)
            {
                bool readable = false;
                try { readable = t2d.isReadable; } catch { }
                if (readable)
                {
                    try
                    {
                        var pixels = t2d.GetPixels32();
                        if (pixels != null && pixels.Length > 0)
                        {
                            var split = BuildSplitFromColor32(texKey, texName, t2d.width, t2d.height, pixels, "CPU");
                            _splitCache[texKey] = split;
                            TrySaveDiskMask(split);
                            LoggerInstance.Msg($"[Undersuit] CPU split '{texName}' {split.Width}x{split.Height} split={split.HasSplit} ratio={split.UndersuitRatio:P1}");
                            return split;
                        }
                    }
                    catch (Exception ex)
                    {
                        LoggerInstance.Warning($"[Undersuit] CPU GetPixels32 failed on '{texName}': {ex.Message}");
                    }
                }
            }

            // 3) Reflection-safe AsyncGPUReadback (ZERO Graphics.Blit, ZERO RenderTexture.active, Quest XR safe!)
            TryQueueAsyncGpuReadback(origTex, texKey, texName);
            return null;
        }

        private void InitAsyncReadbackReflection()
        {
            if (_asyncReadbackInitDone) return;
            _asyncReadbackInitDone = true;
            try
            {
                if (!SystemInfo.supportsAsyncGPUReadback)
                {
                    LoggerInstance.Msg("[Undersuit] GPU reports supportsAsyncGPUReadback=false.");
                    return;
                }

                Type? agType = Type.GetType("UnityEngine.Rendering.AsyncGPUReadback, UnityEngine.CoreModule");
                Type? reqType = Type.GetType("UnityEngine.Rendering.AsyncGPUReadbackRequest, UnityEngine.CoreModule");
                if (agType == null || reqType == null)
                {
                    LoggerInstance.Msg("[Undersuit] AsyncGPUReadback not present in this IL2CPP build.");
                    return;
                }

                _asyncRequestMethod = agType.GetMethod("Request", BindingFlags.Public | BindingFlags.Static, null,
                    new[] { typeof(Texture), typeof(int), typeof(TextureFormat) }, null);
                if (_asyncRequestMethod != null)
                {
                    _asyncReadbackUsesFormat = true;
                }
                else
                {
                    _asyncRequestMethod = agType.GetMethod("Request", BindingFlags.Public | BindingFlags.Static, null,
                        new[] { typeof(Texture), typeof(int) }, null);
                    _asyncReadbackUsesFormat = false;
                }

                _reqDoneProp = reqType.GetProperty("done", BindingFlags.Public | BindingFlags.Instance);
                _reqErrorProp = reqType.GetProperty("hasError", BindingFlags.Public | BindingFlags.Instance);
                _reqWidthProp = reqType.GetProperty("width", BindingFlags.Public | BindingFlags.Instance);
                _reqHeightProp = reqType.GetProperty("height", BindingFlags.Public | BindingFlags.Instance);

                var methods = reqType.GetMethods(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < methods.Length; i++)
                {
                    var mi = methods[i];
                    if (mi.Name != "GetData" || !mi.IsGenericMethodDefinition) continue;
                    var ps = mi.GetParameters();
                    if (ps.Length == 1 && ps[0].ParameterType == typeof(int))
                    {
                        try { _reqGetDataByteMethod = mi.MakeGenericMethod(typeof(byte)); } catch { }
                        try { _reqGetDataColor32Method = mi.MakeGenericMethod(typeof(Color32)); } catch { }
                        break;
                    }
                }

                _asyncReadbackAvailable = _asyncRequestMethod != null && _reqDoneProp != null &&
                                          (_reqGetDataByteMethod != null || _reqGetDataColor32Method != null);
                LoggerInstance.Msg($"[Undersuit] AsyncGPUReadback ready={_asyncReadbackAvailable} fmt={_asyncReadbackUsesFormat} byte={_reqGetDataByteMethod != null} c32={_reqGetDataColor32Method != null}");
            }
            catch (Exception ex)
            {
                _asyncReadbackAvailable = false;
                LoggerInstance.Warning($"[Undersuit] AsyncGPUReadback init failed: {ex.Message}");
            }
        }

        private void TryQueueAsyncGpuReadback(Texture origTex, string texKey, string texName)
        {
            InitAsyncReadbackReflection();
            if (!_asyncReadbackAvailable || _asyncRequestMethod == null) return;
            try
            {
                int maxDim = Math.Max(origTex.width, origTex.height);
                int mipCount = 1;
                try { mipCount = Math.Max(1, origTex.mipmapCount); } catch { }
                int mip = 0;
                while (maxDim > 256 && mip + 1 < mipCount)
                {
                    maxDim >>= 1;
                    mip++;
                }

                object? req = _asyncReadbackUsesFormat
                    ? _asyncRequestMethod.Invoke(null, new object[] { origTex, mip, TextureFormat.RGBA32 })
                    : _asyncRequestMethod.Invoke(null, new object[] { origTex, mip });
                if (req == null) return;

                _pendingReadbacks.Add(new PendingReadback
                {
                    TexKey = texKey,
                    TexName = texName,
                    Width = Math.Max(1, origTex.width >> mip),
                    Height = Math.Max(1, origTex.height >> mip),
                    Request = req,
                    StartedAt = UnityEngine.Time.unscaledTime
                });
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"[Undersuit] Readback request failed for '{texName}': {ex.Message}");
                _asyncReadbackAvailable = false;
            }
        }

        private void PollPendingReadbacks()
        {
            float now = UnityEngine.Time.unscaledTime;
            bool anyCompleted = false;

            for (int i = _pendingReadbacks.Count - 1; i >= 0; i--)
            {
                var p = _pendingReadbacks[i];
                if (now - p.StartedAt > 8.0f)
                {
                    _pendingReadbacks.RemoveAt(i);
                    LoggerInstance.Warning($"[Undersuit] Readback timed out for '{p.TexName}'.");
                    continue;
                }

                bool done = false;
                try { done = _reqDoneProp != null && (bool)(_reqDoneProp.GetValue(p.Request) ?? false); }
                catch
                {
                    _pendingReadbacks.RemoveAt(i);
                    _asyncReadbackAvailable = false;
                    continue;
                }
                if (!done) continue;

                _pendingReadbacks.RemoveAt(i);
                bool hasErr = false;
                try { hasErr = _reqErrorProp != null && (bool)(_reqErrorProp.GetValue(p.Request) ?? false); } catch { hasErr = true; }
                if (hasErr)
                {
                    LoggerInstance.Warning($"[Undersuit] GPU readback error on '{p.TexName}'.");
                    continue;
                }

                int rw = p.Width;
                int rh = p.Height;
                try { if (_reqWidthProp != null) rw = Math.Max(1, Convert.ToInt32(_reqWidthProp.GetValue(p.Request))); } catch { }
                try { if (_reqHeightProp != null) rh = Math.Max(1, Convert.ToInt32(_reqHeightProp.GetValue(p.Request))); } catch { }

                Color32[]? pixels = TryExtractReadbackPixels(p.Request, rw, rh, p.TexName);
                if (pixels == null || pixels.Length < rw * rh)
                {
                    LoggerInstance.Warning($"[Undersuit] Could not decode pixels for '{p.TexName}' ({rw}x{rh}).");
                    continue;
                }

                var split = BuildSplitFromColor32(p.TexKey, p.TexName, rw, rh, pixels, "AsyncGPU");
                _splitCache[p.TexKey] = split;
                TrySaveDiskMask(split);
                LoggerInstance.Msg($"[Undersuit] AsyncGPU split '{p.TexName}' {split.Width}x{split.Height} split={split.HasSplit} ratio={split.UndersuitRatio:P1}");
                anyCompleted = true;
            }

            if (anyCompleted && _config.CustomOverrideEnabled)
            {
                ApplyPaletteToSuits("UndersuitSplitReady", force: true, verbose: false);
            }
        }

        private Color32[]? TryExtractReadbackPixels(object req, int w, int h, string texName)
        {
            int pixelCount = w * h;
            if (_reqGetDataByteMethod != null)
            {
                try
                {
                    object? native = _reqGetDataByteMethod.Invoke(req, new object[] { 0 });
                    byte[]? bytes = ExtractByteBuffer(native);
                    if (bytes != null && bytes.Length >= pixelCount * 4)
                    {
                        var outPx = new Color32[pixelCount];
                        for (int i = 0; i < pixelCount; i++)
                        {
                            int o = i * 4;
                            outPx[i] = new Color32(bytes[o], bytes[o + 1], bytes[o + 2], bytes[o + 3]);
                        }
                        return outPx;
                    }
                }
                catch (Exception ex)
                {
                    LoggerInstance.Warning($"[Undersuit] GetData<byte> failed on '{texName}': {ex.Message}");
                    _reqGetDataByteMethod = null;
                }
            }

            if (_reqGetDataColor32Method != null)
            {
                try
                {
                    object? native = _reqGetDataColor32Method.Invoke(req, new object[] { 0 });
                    if (native != null)
                    {
                        var toArr = native.GetType().GetMethod("ToArray", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                        object? arrObj = toArr?.Invoke(native, null);
                        if (arrObj is Color32[] cArr && cArr.Length >= pixelCount)
                            return cArr;
                        if (arrObj is IEnumerable<Color32> cEn)
                        {
                            var list = new List<Color32>(pixelCount);
                            foreach (var c in cEn) list.Add(c);
                            if (list.Count >= pixelCount) return list.ToArray();
                        }
                    }
                }
                catch (Exception ex)
                {
                    LoggerInstance.Warning($"[Undersuit] GetData<Color32> failed on '{texName}': {ex.Message}");
                    _reqGetDataColor32Method = null;
                }
            }

            return null;
        }

        private static byte[]? ExtractByteBuffer(object? native)
        {
            if (native == null) return null;
            try
            {
                var toArr = native.GetType().GetMethod("ToArray", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                object? arrObj = toArr?.Invoke(native, null);
                if (arrObj is byte[] managed) return managed;
                if (arrObj is IEnumerable<byte> en)
                {
                    var lenProp = arrObj.GetType().GetProperty("Length", BindingFlags.Public | BindingFlags.Instance);
                    int cap = lenProp != null ? Math.Max(0, Convert.ToInt32(lenProp.GetValue(arrObj))) : 0;
                    var outBytes = cap > 0 ? new List<byte>(cap) : new List<byte>();
                    foreach (var b in en) outBytes.Add(b);
                    return outBytes.ToArray();
                }
            }
            catch { }
            return null;
        }

        private static TextureSplitData BuildSplitFromColor32(string texKey, string texName, int srcW, int srcH, Color32[] src, string method)
        {
            // Downsample to max 256px on the longest edge so live recoloring runs in <1ms on Quest 3S
            int dstW = srcW;
            int dstH = srcH;
            int maxDim = Math.Max(srcW, srcH);
            if (maxDim > 256)
            {
                float s = 256f / maxDim;
                dstW = Math.Max(16, Mathf.RoundToInt(srcW * s));
                dstH = Math.Max(16, Mathf.RoundToInt(srcH * s));
            }

            int count = dstW * dstH;
            var rgb = new float[count * 3];
            var sat = new float[count];
            var lum = new float[count];

            for (int y = 0; y < dstH; y++)
            {
                int sy = Math.Min(srcH - 1, (y * srcH) / dstH);
                for (int x = 0; x < dstW; x++)
                {
                    int sx = Math.Min(srcW - 1, (x * srcW) / dstW);
                    Color32 c = src[sy * srcW + sx];
                    float r = c.r / 255f;
                    float g = c.g / 255f;
                    float b = c.b / 255f;
                    int idx = y * dstW + x;
                    rgb[idx * 3] = r;
                    rgb[idx * 3 + 1] = g;
                    rgb[idx * 3 + 2] = b;

                    float maxC = Math.Max(r, Math.Max(g, b));
                    float minC = Math.Min(r, Math.Min(g, b));
                    sat[idx] = maxC > 0.001f ? (maxC - minC) / maxC : 0f;
                    lum[idx] = 0.299f * r + 0.587f * g + 0.114f * b;
                }
            }

            // Pick 2 well-separated initial seeds (ignore pure black UV gutter pixels!)
            int seedA = 0;
            float bestLum = -1f;
            int step = Math.Max(1, count / 1024);
            for (int i = 0; i < count; i += step)
            {
                if (lum[i] > bestLum) { bestLum = lum[i]; seedA = i; }
            }
            float aR = rgb[seedA * 3], aG = rgb[seedA * 3 + 1], aB = rgb[seedA * 3 + 2], aS = sat[seedA];

            int seedB = seedA;
            float bestDist = -1f;
            for (int i = 0; i < count; i += step)
            {
                if (lum[i] < 0.04f) continue;
                float dr = rgb[i * 3] - aR;
                float dg = rgb[i * 3 + 1] - aG;
                float db = rgb[i * 3 + 2] - aB;
                float ds = (sat[i] - aS) * 0.85f;
                float d = dr * dr + dg * dg + db * db + ds * ds;
                if (d > bestDist) { bestDist = d; seedB = i; }
            }
            float bR = rgb[seedB * 3], bG = rgb[seedB * 3 + 1], bB = rgb[seedB * 3 + 2], bS = sat[seedB];

            // 6 iterations of lightweight 2-cluster k-means in RGB + Saturation space
            int nA = 0, nB = 0;
            float sumAR = 0, sumAG = 0, sumAB = 0, sumAS = 0, sumAL = 0;
            float sumBR = 0, sumBG = 0, sumBB = 0, sumBS = 0, sumBL = 0;
            for (int iter = 0; iter < 6; iter++)
            {
                nA = 0; nB = 0;
                sumAR = sumAG = sumAB = sumAS = sumAL = 0f;
                sumBR = sumBG = sumBB = sumBS = sumBL = 0f;

                for (int i = 0; i < count; i += step)
                {
                    if (lum[i] < 0.03f) continue;
                    float r = rgb[i * 3], g = rgb[i * 3 + 1], b = rgb[i * 3 + 2], s = sat[i];
                    float dA = (r - aR) * (r - aR) + (g - aG) * (g - aG) + (b - aB) * (b - aB) + 0.72f * (s - aS) * (s - aS);
                    float dB = (r - bR) * (r - bR) + (g - bG) * (g - bG) + (b - bB) * (b - bB) + 0.72f * (s - bS) * (s - bS);
                    if (dA <= dB)
                    {
                        nA++; sumAR += r; sumAG += g; sumAB += b; sumAS += s; sumAL += lum[i];
                    }
                    else
                    {
                        nB++; sumBR += r; sumBG += g; sumBB += b; sumBS += s; sumBL += lum[i];
                    }
                }
                if (nA > 0) { aR = sumAR / nA; aG = sumAG / nA; aB = sumAB / nA; aS = sumAS / nA; }
                if (nB > 0) { bR = sumBR / nB; bG = sumBG / nB; bB = sumBB / nB; bS = sumBS / nB; }
            }

            float sep = Mathf.Sqrt((aR - bR) * (aR - bR) + (aG - bG) * (aG - bG) + (aB - bB) * (aB - bB) + 0.55f * (aS - bS) * (aS - bS));
            int total = Math.Max(1, nA + nB);
            float fracA = nA / (float)total;
            float fracB = nB / (float)total;
            float meanAL = nA > 0 ? sumAL / nA : 0.5f;
            float meanBL = nB > 0 ? sumBL / nB : 0.5f;

            // Choose which cluster is the Undersuit (smaller area / higher accent saturation / darker matte fabric)
            float scoreA = (1f - fracA) * 0.55f + aS * 0.30f + (1f - meanAL) * 0.15f;
            float scoreB = (1f - fracB) * 0.55f + bS * 0.30f + (1f - meanBL) * 0.15f;
            bool swapAB = scoreA > scoreB;

            float armR = swapAB ? bR : aR, armG = swapAB ? bG : aG, armB = swapAB ? bB : aB, armS = swapAB ? bS : aS, armL = swapAB ? meanBL : meanAL;
            float undR = swapAB ? aR : bR, undG = swapAB ? aG : bG, undB = swapAB ? aB : bB, undS = swapAB ? aS : bS, undL = swapAB ? meanAL : meanBL;
            float undersuitRatio = swapAB ? fracA : fracB;

            bool hasSplit = sep >= 0.14f && undersuitRatio >= 0.04f && undersuitRatio <= 0.65f;

            var mask = new byte[count];
            var shade = new byte[count];

            if (hasSplit)
            {
                for (int i = 0; i < count; i++)
                {
                    float r = rgb[i * 3], g = rgb[i * 3 + 1], b = rgb[i * 3 + 2], s = sat[i];
                    float dArm = Mathf.Sqrt((r - armR) * (r - armR) + (g - armG) * (g - armG) + (b - armB) * (b - armB) + 0.72f * (s - armS) * (s - armS));
                    float dUnd = Mathf.Sqrt((r - undR) * (r - undR) + (g - undG) * (g - undG) + (b - undB) * (b - undB) + 0.72f * (s - undS) * (s - undS));
                    float denom = Math.Max(0.06f, (dArm + dUnd) * 0.42f);
                    float t = Mathf.Clamp01((dArm - dUnd) / denom * 0.5f + 0.5f);
                    // Crisp smoothstep edge around armor panel seams
                    t = t * t * (3f - 2f * t);
                    mask[i] = (byte)Mathf.RoundToInt(t * 255f);

                    float baseLum = Math.Max(0.09f, Mathf.Lerp(armL, undL, t));
                    float detail = Mathf.Clamp(lum[i] / baseLum, 0.55f, 1.32f);
                    shade[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(detail * 128f), 0, 255);
                }
            }

            return new TextureSplitData
            {
                TexKey = texKey,
                TexName = texName,
                Width = dstW,
                Height = dstH,
                Mask = mask,
                Shade = shade,
                HasSplit = hasSplit,
                UndersuitRatio = undersuitRatio,
                Source = method
            };
        }

        private Texture2D? GetOrBuildSplitTexture(int matId, TextureSplitData split, Color armorCol, Color undersuitCol, bool invert)
        {
            if (!split.HasSplit || split.Mask.Length < split.Width * split.Height)
                return null;

            string armHex = ColorUtility.ToHtmlStringRGB(armorCol);
            string undHex = ColorUtility.ToHtmlStringRGB(undersuitCol);
            string sig = $"{split.TexKey}|{armHex}|{undHex}|{invert}";

            if (_splitTextures.TryGetValue(matId, out var entry) && entry.Tex != null)
            {
                if (entry.LastSig == sig)
                    return entry.Tex;
                if (entry.Width != split.Width || entry.Height != split.Height)
                {
                    try { UnityEngine.Object.Destroy(entry.Tex); } catch { }
                    entry.Tex = new Texture2D(split.Width, split.Height, TextureFormat.RGBA32, false);
                    entry.Tex.filterMode = FilterMode.Bilinear;
                    entry.Tex.wrapMode = TextureWrapMode.Repeat;
                    entry.Width = split.Width;
                    entry.Height = split.Height;
                }
            }
            else
            {
                var tex = new Texture2D(split.Width, split.Height, TextureFormat.RGBA32, false);
                tex.name = $"ArmorForge_Split_{matId}";
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Repeat;
                entry = new SplitTexEntry { Tex = tex, Width = split.Width, Height = split.Height };
                _splitTextures[matId] = entry;
            }

            int count = split.Width * split.Height;
            var px = new Color32[count];
            float aR = armorCol.r, aG = armorCol.g, aB = armorCol.b;
            float uR = undersuitCol.r, uG = undersuitCol.g, uB = undersuitCol.b;
            byte[] mask = split.Mask;
            byte[] shade = split.Shade;

            for (int i = 0; i < count; i++)
            {
                float t = mask[i] / 255f;
                if (invert) t = 1f - t;
                float d = shade[i] / 128f;
                float r = (aR + (uR - aR) * t) * d;
                float g = (aG + (uG - aG) * t) * d;
                float b = (aB + (uB - aB) * t) * d;
                px[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                    255);
            }

            entry.Tex.SetPixels32(px);
            entry.Tex.Apply(false, false);
            entry.LastSig = sig;
            return entry.Tex;
        }

        private static TextureSplitData? TryLoadDiskMask(string texKey, string texName)
        {
            try
            {
                string path = Path.Combine(MasksDir, SanitizeFileName(texName) + ".afmk");
                if (!File.Exists(path)) return null;
                byte[] data = File.ReadAllBytes(path);
                if (data.Length < 13 || data[0] != (byte)'A' || data[1] != (byte)'F' || data[2] != (byte)'M' || data[3] != (byte)'K')
                    return null;
                int w = BitConverter.ToInt32(data, 4);
                int h = BitConverter.ToInt32(data, 8);
                int count = w * h;
                if (w < 8 || h < 8 || w > 1024 || h > 1024 || data.Length < 12 + count * 2 + 1)
                    return null;
                bool hasSplit = data[12] != 0;
                var mask = new byte[count];
                var shade = new byte[count];
                Buffer.BlockCopy(data, 13, mask, 0, count);
                Buffer.BlockCopy(data, 13 + count, shade, 0, count);
                int undCount = 0;
                for (int i = 0; i < count; i++) if (mask[i] >= 128) undCount++;
                return new TextureSplitData
                {
                    TexKey = texKey,
                    TexName = texName,
                    Width = w,
                    Height = h,
                    Mask = mask,
                    Shade = shade,
                    HasSplit = hasSplit,
                    UndersuitRatio = undCount / (float)count,
                    Source = "DiskMask"
                };
            }
            catch { return null; }
        }

        private static void TrySaveDiskMask(TextureSplitData split)
        {
            try
            {
                int count = split.Width * split.Height;
                if (split.Mask.Length < count || split.Shade.Length < count) return;
                Directory.CreateDirectory(MasksDir);
                string path = Path.Combine(MasksDir, SanitizeFileName(split.TexName) + ".afmk");
                byte[] data = new byte[13 + count * 2];
                data[0] = (byte)'A'; data[1] = (byte)'F'; data[2] = (byte)'M'; data[3] = (byte)'K';
                Buffer.BlockCopy(BitConverter.GetBytes(split.Width), 0, data, 4, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(split.Height), 0, data, 8, 4);
                data[12] = (byte)(split.HasSplit ? 1 : 0);
                Buffer.BlockCopy(split.Mask, 0, data, 13, count);
                Buffer.BlockCopy(split.Shade, 0, data, 13 + count, count);
                File.WriteAllBytes(path, data);
            }
            catch { }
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
