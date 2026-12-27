import suitConsoleRaw from '../../mod-project/SuitConsole.cs?raw';

export const SUIT_CONSOLE_CS = suitConsoleRaw;

export interface SuitConfig {
  presetName: string;
  customOverrideEnabled: boolean;
  primaryColor: string;
  secondaryColor: string;
  arcReactorColor: string;
  repulsorColor: string;
  visorColor: string;
  metallic: number;
  smoothness: number;
  emissionIntensity: number;
  showOnDecosTablet: boolean;
  showConsoleInGarage: boolean;
  consoleOnlyInGarage: boolean;
  gazeClickSeconds: number;
  garageSceneKeywords: string[];
  dumpMaterialsOnBoot: boolean;
  hotReloadConfig: boolean;
  scanIntervalSeconds: number;
  requireSuitHierarchy: boolean;
  exactMaterialAllowlist: string[];
  suitAnchorKeywords: string[];
  primaryKeywords: string[];
  secondaryKeywords: string[];
  glowKeywords: string[];
  visorKeywords: string[];
  excludeKeywords: string[];
}

export interface SuitPreset {
  id: string;
  name: string;
  note: string;
  primaryColor: string;
  secondaryColor: string;
  arcReactorColor: string;
  repulsorColor: string;
  visorColor: string;
  metallic: number;
  smoothness: number;
  emissionIntensity: number;
}

export const SUIT_PRESETS: SuitPreset[] = [
  {
    id: 'mark85',
    name: 'Mark LXXXV',
    note: 'Classic crimson & titanium gold',
    primaryColor: '#A8261E',
    secondaryColor: '#D4A244',
    arcReactorColor: '#8BE7FF',
    repulsorColor: '#A8F0FF',
    visorColor: '#D8FAFF',
    metallic: 0.88,
    smoothness: 0.72,
    emissionIntensity: 3.2,
  },
  {
    id: 'superior',
    name: 'Superior Chrome',
    note: 'Liquid silver endo-sym finish',
    primaryColor: '#C8D0DC',
    secondaryColor: '#7B8799',
    arcReactorColor: '#6AD8FF',
    repulsorColor: '#7BE2FF',
    visorColor: '#B8EEFF',
    metallic: 0.98,
    smoothness: 0.92,
    emissionIntensity: 3.8,
  },
  {
    id: 'stealth',
    name: 'Stealth Midnight',
    note: 'Matte obsidian & deep amber',
    primaryColor: '#1E232E',
    secondaryColor: '#363E4F',
    arcReactorColor: '#F59E0B',
    repulsorColor: '#FBBF24',
    visorColor: '#FDE68A',
    metallic: 0.48,
    smoothness: 0.34,
    emissionIntensity: 2.8,
  },
  {
    id: 'war-machine',
    name: 'War Machine',
    note: 'Brushed gunmetal & red optics',
    primaryColor: '#3E4552',
    secondaryColor: '#8C94A4',
    arcReactorColor: '#EF4444',
    repulsorColor: '#F87171',
    visorColor: '#FCA5A5',
    metallic: 0.76,
    smoothness: 0.48,
    emissionIntensity: 2.6,
  },
  {
    id: 'hulkbuster',
    name: 'Hulkbuster',
    note: 'Deep iron oxide & warm brass',
    primaryColor: '#821D1A',
    secondaryColor: '#C99B4E',
    arcReactorColor: '#F0F9FF',
    repulsorColor: '#BAE6FD',
    visorColor: '#FEF3C7',
    metallic: 0.82,
    smoothness: 0.58,
    emissionIntensity: 3.6,
  },
  {
    id: 'cobalt',
    name: 'Cobalt Alloy',
    note: 'Anodized slate blue & silver',
    primaryColor: '#22456B',
    secondaryColor: '#B8C4D4',
    arcReactorColor: '#38BDF8',
    repulsorColor: '#7DD3FC',
    visorColor: '#E0F2FE',
    metallic: 0.91,
    smoothness: 0.78,
    emissionIntensity: 3.4,
  },
];

export const DEFAULT_CONFIG: SuitConfig = {
  presetName: 'Mark LXXXV',
  customOverrideEnabled: true,
  primaryColor: '#A8261E',
  secondaryColor: '#D4A244',
  arcReactorColor: '#8BE7FF',
  repulsorColor: '#A8F0FF',
  visorColor: '#D8FAFF',
  metallic: 0.88,
  smoothness: 0.72,
  emissionIntensity: 3.2,
  showOnDecosTablet: true,
  showConsoleInGarage: false,
  consoleOnlyInGarage: true,
  gazeClickSeconds: 0.55,
  garageSceneKeywords: ['garage', 'armory', 'malibu', 'workshop', 'hangar', 'hub'],
  dumpMaterialsOnBoot: true,
  hotReloadConfig: true,
  scanIntervalSeconds: 3.0,
  requireSuitHierarchy: true,
  exactMaterialAllowlist: [],
  suitAnchorKeywords: [],
  primaryKeywords: ['helmet', 'torso', 'legs', 'upperarm', 'gauntlet', 'hand', 'armor', 'suit', 'body'],
  secondaryKeywords: ['greeble', 'gold', 'trim', 'secondary', 'accent', 'faceplate'],
  glowKeywords: ['reactor', 'repulsor', 'thruster', 'unibeam', 'glow', 'emiss'],
  visorKeywords: ['visor', 'eye', 'optic'],
  excludeKeywords: ['reactorglass', 'glass', 'shadow', 'ui', 'hud', 'malibu', 'floor'],
};

export interface CheckpointEntry {
  label: string;
  value: string;
  notes: string;
}

export const CHECKPOINT_SPECS: CheckpointEntry[] = [
  { label: 'Package ID', value: 'com.camouflaj.salmon', notes: 'Version 0.2.1-443305' },
  { label: 'Unity Engine', value: '2021.2.19f1', notes: 'IL2CPP · arm64-v8a · Stripping Disabled' },
  { label: 'Graphics / XR', value: 'Vulkan + OpenXR', notes: 'OVRPlugin 1.70.0 · 72 FPS verified' },
  { label: 'Mod Loader', value: 'LemonLoader 0.6.5', notes: 'Open-Beta (net8) · avoids set_LogSuccess' },
  { label: 'Dumped Assemblies', value: '126 .dll files', notes: 'MelonLoader/Il2CppAssemblies/' },
  { label: 'Target Suit Bundle', value: 'art_char (815 MB)', notes: 'Unencrypted UnityFS inside Android/obb/' },
  { label: 'Backup Location', value: 'ironmanbackup/', notes: 'Untouched APK, 34-item OBB, save, main.obb' },
  { label: 'Mods Directory', value: 'com.camouflaj.salmon/Mods', notes: 'Drop compiled IronManColorMod.dll here' },
  { label: 'Config Directory', value: 'com.camouflaj.salmon/UserData', notes: 'Hot-reloaded IronManColorMod.json' },
];

export function hexToRgbNormalized(hex: string): { r: number; g: number; b: number } {
  const clean = hex.replace('#', '').trim();
  const full = clean.length === 3
    ? clean.split('').map((c) => c + c).join('')
    : clean.padEnd(6, '0').slice(0, 6);
  const num = Number.parseInt(full, 16);
  if (Number.isNaN(num)) {
    return { r: 1, g: 1, b: 1 };
  }
  return {
    r: Number((((num >> 16) & 255) / 255).toFixed(3)),
    g: Number((((num >> 8) & 255) / 255).toFixed(3)),
    b: Number(((num & 255) / 255).toFixed(3)),
  };
}

export function generateConfigJson(config: SuitConfig): string {
  const payload = {
    presetName: config.presetName,
    customOverrideEnabled: config.customOverrideEnabled,
    primaryColor: config.primaryColor.toUpperCase(),
    secondaryColor: config.secondaryColor.toUpperCase(),
    arcReactorColor: config.arcReactorColor.toUpperCase(),
    repulsorColor: config.repulsorColor.toUpperCase(),
    visorColor: config.visorColor.toUpperCase(),
    metallic: Number(config.metallic.toFixed(2)),
    smoothness: Number(config.smoothness.toFixed(2)),
    emissionIntensity: Number(config.emissionIntensity.toFixed(2)),
    showOnDecosTablet: config.showOnDecosTablet,
    showConsoleInGarage: config.showConsoleInGarage,
    consoleOnlyInGarage: config.consoleOnlyInGarage,
    gazeClickSeconds: Number(config.gazeClickSeconds.toFixed(2)),
    garageSceneKeywords: config.garageSceneKeywords,
    dumpMaterialsOnBoot: config.dumpMaterialsOnBoot,
    hotReloadConfig: config.hotReloadConfig,
    scanIntervalSeconds: Number(config.scanIntervalSeconds.toFixed(1)),
    requireSuitHierarchy: config.requireSuitHierarchy,
    exactMaterialAllowlist: config.exactMaterialAllowlist,
    suitAnchorKeywords: config.suitAnchorKeywords,
    primaryKeywords: config.primaryKeywords,
    secondaryKeywords: config.secondaryKeywords,
    glowKeywords: config.glowKeywords,
    visorKeywords: config.visorKeywords,
    excludeKeywords: config.excludeKeywords,
  };
  return JSON.stringify(payload, null, 2);
}

function csStringArray(items: string[]): string {
  const escaped = items
    .map((s) => s.trim())
    .filter(Boolean)
    .map((s) => `"${s.replace(/\\/g, '\\\\').replace(/"/g, '\\"')}"`);
  return `new[] { ${escaped.join(', ')} }`;
}

export function generateSuitColorModCs(config: SuitConfig): string {
  return `using System;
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
        public string PresetName { get; set; } = "${config.presetName.replace(/"/g, '\\"')}";
        public bool CustomOverrideEnabled { get; set; } = ${config.customOverrideEnabled ? 'true' : 'false'};
        public string PrimaryColor { get; set; } = "${config.primaryColor.toUpperCase()}";
        public string SecondaryColor { get; set; } = "${config.secondaryColor.toUpperCase()}";
        public string ArcReactorColor { get; set; } = "${config.arcReactorColor.toUpperCase()}";
        public string RepulsorColor { get; set; } = "${config.repulsorColor.toUpperCase()}";
        public string VisorColor { get; set; } = "${config.visorColor.toUpperCase()}";
        public float Metallic { get; set; } = ${config.metallic.toFixed(2)}f;
        public float Smoothness { get; set; } = ${config.smoothness.toFixed(2)}f;
        public float EmissionIntensity { get; set; } = ${config.emissionIntensity.toFixed(2)}f;
        public bool ShowOnDecosTablet { get; set; } = ${config.showOnDecosTablet ? 'true' : 'false'};
        public bool ShowConsoleInGarage { get; set; } = ${config.showConsoleInGarage ? 'true' : 'false'};
        public bool ConsoleOnlyInGarage { get; set; } = ${config.consoleOnlyInGarage ? 'true' : 'false'};
        public float GazeClickSeconds { get; set; } = ${config.gazeClickSeconds.toFixed(2)}f;
        public string[] GarageSceneKeywords { get; set; } = ${csStringArray(config.garageSceneKeywords)};
        public bool DumpMaterialsOnBoot { get; set; } = ${config.dumpMaterialsOnBoot ? 'true' : 'false'};
        public bool HotReloadConfig { get; set; } = ${config.hotReloadConfig ? 'true' : 'false'};
        public float ScanIntervalSeconds { get; set; } = ${config.scanIntervalSeconds.toFixed(1)}f;
        public bool RequireSuitHierarchy { get; set; } = ${config.requireSuitHierarchy ? 'true' : 'false'};
        public string[] ExactMaterialAllowlist { get; set; } = ${config.exactMaterialAllowlist.length > 0 ? csStringArray(config.exactMaterialAllowlist) : 'Array.Empty<string>()'};
        public string[] SuitAnchorKeywords { get; set; } = ${config.suitAnchorKeywords.length > 0 ? csStringArray(config.suitAnchorKeywords) : 'Array.Empty<string>()'};
        public string[] PrimaryKeywords { get; set; } = ${csStringArray(config.primaryKeywords)};
        public string[] SecondaryKeywords { get; set; } = ${csStringArray(config.secondaryKeywords)};
        public string[] GlowKeywords { get; set; } = ${csStringArray(config.glowKeywords)};
        public string[] VisorKeywords { get; set; } = ${csStringArray(config.visorKeywords)};
        public string[] ExcludeKeywords { get; set; } = ${csStringArray(config.excludeKeywords)};
    }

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
            TryPatch(AccessTools.Method(typeof(SuitHolotableUIScreenDecos), "Show", Type.EmptyTypes), nameof(Postfix_DecosTabletShow), "SuitHolotableUIScreenDecos.Show");
            TryPatch(AccessTools.Method(typeof(SuitHolotableUIScreenDecos), "Hide", Type.EmptyTypes), nameof(Postfix_DecosTabletHide), "SuitHolotableUIScreenDecos.Hide");
            TryPatch(AccessTools.Method(typeof(SuitHolotableUIScreenDecos), "OnDestroy", Type.EmptyTypes), nameof(Postfix_DecosTabletDestroy), "SuitHolotableUIScreenDecos.OnDestroy");
            TryPatch(AccessTools.Method(typeof(SuitHolotableUIScreenDecos), "EndDecoChange"), nameof(Postfix_DecoChangeFinished), "SuitHolotableUIScreenDecos.EndDecoChange");
            TryPatch(AccessTools.Method(typeof(SuitDecoApplicator), "ApplyActiveDeco", Type.EmptyTypes), nameof(Postfix_SuitDecoApplied), "SuitDecoApplicator.ApplyActiveDeco");
            TryPatch(AccessTools.Method(typeof(SuitDecoApplicator), "SwapActiveDeco", Type.EmptyTypes), nameof(Postfix_SuitDecoApplied), "SuitDecoApplicator.SwapActiveDeco");
            TryPatch(AccessTools.Method(typeof(SuitDecosDisplay), "OnFinalAnimationFinish", Type.EmptyTypes), nameof(Postfix_GarageDecoDisplayFinished), "SuitDecosDisplay.OnFinalAnimationFinish");
            TryPatch(AccessTools.Method(typeof(PlayerSuitRenderers), "ShowArmor", Type.EmptyTypes), nameof(Postfix_PlayerArmorShown), "PlayerSuitRenderers.ShowArmor");
        }

        private void TryPatch(MethodInfo? target, string postfixName, string label)
        {
            try
            {
                if (target == null) { LoggerInstance.Warning($"[Harmony] Method not found: {label}"); return; }
                var postfix = AccessTools.Method(typeof(SuitColorMod), postfixName);
                if (postfix == null) { LoggerInstance.Warning($"[Harmony] Postfix not found: {postfixName}"); return; }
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
                    _instance._console?.AttachToDecosTablet(__instance.transform);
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
            if (_instance._activeDecosTablet == __instance) _instance._activeDecosTablet = null;
            _instance._console?.DetachFromDecosTablet();
        }

        private static void Postfix_DecosTabletDestroy(SuitHolotableUIScreenDecos __instance)
        {
            if (_instance == null) return;
            if (_instance._activeDecosTablet == __instance) { _instance._activeDecosTablet = null; _instance._console?.DetachFromDecosTablet(); }
        }

        private static void Postfix_DecoChangeFinished()
        {
            if (_instance == null || _suppressReapply || !_instance._config.CustomOverrideEnabled) return;
            _instance.ApplyPaletteToSuits("EndDecoChange");
        }

        private static void Postfix_SuitDecoApplied(SuitDecoApplicator __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.DumpMaterialsOnBoot) _instance.DumpObjectSuitMaterials(__instance.gameObject, "SuitDecoApplicator");
            if (_instance._config.CustomOverrideEnabled) _instance.ApplyPaletteToGameObject(__instance.gameObject, "SuitDecoApplicator");
        }

        private static void Postfix_GarageDecoDisplayFinished(SuitDecosDisplay __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.DumpMaterialsOnBoot) _instance.DumpObjectSuitMaterials(__instance.gameObject, "SuitDecosDisplay");
            if (_instance._config.CustomOverrideEnabled) _instance.ApplyPaletteToGameObject(__instance.gameObject, "SuitDecosDisplay");
        }

        private static void Postfix_PlayerArmorShown(PlayerSuitRenderers __instance)
        {
            if (_instance == null || _suppressReapply || __instance == null) return;
            if (_instance._config.DumpMaterialsOnBoot) _instance.DumpObjectSuitMaterials(__instance.gameObject, "PlayerSuitRenderers");
            if (_instance._config.CustomOverrideEnabled) _instance.ApplyPaletteToGameObject(__instance.gameObject, "PlayerSuitRenderers");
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
            try { _console?.OnSceneChanged(_activeSceneName, _isNonPlayableScene); }
            catch (Exception ex) { LoggerInstance.Warning($"Console scene reset failed: {ex.Message}"); }
        }

        public override void OnUpdate()
        {
            if (_isNonPlayableScene) return;
            float now = UnityEngine.Time.unscaledTime;
            if (now < _sceneReadyTime) return;
            if (!_loggedFirstUpdate) { _loggedFirstUpdate = true; LoggerInstance.Msg($"[SafeBoot] Active in scene '{_activeSceneName}'."); }
            if (_activeDecosTablet != null && (_activeDecosTablet.gameObject == null || !_activeDecosTablet.gameObject.activeInHierarchy))
            {
                _activeDecosTablet = null;
                _console?.DetachFromDecosTablet();
            }
            if (_console != null && (_console.IsAttachedToTablet || _config.ShowConsoleInGarage))
            {
                try { _console.Update(); }
                catch (Exception ex) { LoggerInstance.Warning($"Console update error: {ex.Message}"); _console.DisableForScene(); }
            }
            if (IsTitleScene(_activeSceneName) || now < _nextScanTime) return;
            _nextScanTime = now + Math.Max(1.5f, _config.ScanIntervalSeconds);
            if (_config.HotReloadConfig) TryHotReloadConfig();
            if (_config.CustomOverrideEnabled) ApplyPaletteToSuits("Periodic");
        }

        public void ForceApplyAndLog(string reason) { if (_config.CustomOverrideEnabled) ApplyPaletteToSuits(reason); else RestoreVanillaDecos(); LoggerInstance.Msg($"[DecosTablet] {reason}"); }
        public void SetCustomOverrideEnabled(bool enabled) { _config.CustomOverrideEnabled = enabled; if (enabled) ApplyPaletteToSuits("OverrideEnabled"); else RestoreVanillaDecos(); }
        public void RestoreVanillaDecos()
        {
            _suppressReapply = true;
            try
            {
                var apps = UnityEngine.Object.FindObjectsOfType<SuitDecoApplicator>(true);
                if (apps != null) for (int i = 0; i < apps.Length; i++) { try { apps[i]?.ApplyActiveDeco(); } catch { } }
                _lastAppliedCount = 0;
            }
            finally { _suppressReapply = false; }
        }
        public void DumpCurrentSceneMaterials() => DumpAllSuitShaders();
        public void SaveConfig() { try { Directory.CreateDirectory(UserDataDir); File.WriteAllText(ConfigPath, JsonSerializer.Serialize(_config, JsonOpts)); _lastConfigWriteUtc = File.GetLastWriteTimeUtc(ConfigPath); } catch (Exception ex) { LoggerInstance.Warning($"SaveConfig failed: {ex.Message}"); } }
        private static bool IsNonPlayableScene(string s) => string.IsNullOrWhiteSpace(s) || s.IndexOf("bootstrap", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("transition", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("loading", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("splash", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("preload", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("init", StringComparison.OrdinalIgnoreCase) >= 0;
        private static bool IsTitleScene(string s) => s.IndexOf("title", StringComparison.OrdinalIgnoreCase) >= 0;

        private void EnsureAndLoadConfig()
        {
            try
            {
                Directory.CreateDirectory(UserDataDir);
                if (!File.Exists(ConfigPath)) { File.WriteAllText(ConfigPath, JsonSerializer.Serialize(_config, JsonOpts)); _lastConfigWriteUtc = File.GetLastWriteTimeUtc(ConfigPath); return; }
                var parsed = JsonSerializer.Deserialize<ModConfig>(File.ReadAllText(ConfigPath), JsonOpts);
                if (parsed != null) { _config = parsed; _lastConfigWriteUtc = File.GetLastWriteTimeUtc(ConfigPath); }
            }
            catch (Exception ex) { LoggerInstance.Warning($"Config load failed: {ex.Message}"); }
        }

        private void TryHotReloadConfig()
        {
            try
            {
                if (!File.Exists(ConfigPath)) return;
                DateTime w = File.GetLastWriteTimeUtc(ConfigPath);
                if (w <= _lastConfigWriteUtc) return;
                var parsed = JsonSerializer.Deserialize<ModConfig>(File.ReadAllText(ConfigPath), JsonOpts);
                if (parsed != null) { _config = parsed; _lastConfigWriteUtc = w; if (_config.CustomOverrideEnabled) ApplyPaletteToSuits("HotReload"); else RestoreVanillaDecos(); }
            }
            catch (Exception ex) { LoggerInstance.Warning($"Hot-reload failed: {ex.Message}"); }
        }

        private void DumpAllSuitShaders()
        {
            try
            {
                var apps = UnityEngine.Object.FindObjectsOfType<SuitDecoApplicator>(true);
                if (apps != null) for (int i = 0; i < apps.Length; i++) if (apps[i] != null) DumpObjectSuitMaterials(apps[i].gameObject, "SuitDecoApplicator");
                var disps = UnityEngine.Object.FindObjectsOfType<SuitDecosDisplay>(true);
                if (disps != null) for (int i = 0; i < disps.Length; i++) if (disps[i] != null) DumpObjectSuitMaterials(disps[i].gameObject, "SuitDecosDisplay");
                var armor = UnityEngine.Object.FindObjectsOfType<PlayerSuitRenderers>(true);
                if (armor != null) for (int i = 0; i < armor.Length; i++) if (armor[i] != null) DumpObjectSuitMaterials(armor[i].gameObject, "PlayerSuitRenderers");
            }
            catch (Exception ex) { LoggerInstance.Warning($"DumpAllSuitShaders failed: {ex.Message}"); }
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
                        if (_dumpedMaterials.Add($"{source}|{r.gameObject?.name}|{matName}|{shaderName}")) { sb.AppendLine($"[{source}] {r.gameObject?.name} | {matName} | {shaderName}"); added++; }
                        if (m.shader != null && _dumpedShaders.Add(shaderName))
                        {
                            sb.AppendLine($"  SHADER PROPS ({shaderName}):");
                            try
                            {
                                var propNames = new List<string>();
                                for (int p = 0; p < m.shader.GetPropertyCount(); p++)
                                {
                                    var pType = m.shader.GetPropertyType(p);
                                    if (pType == ShaderPropertyType.Color || pType == ShaderPropertyType.Float || pType == ShaderPropertyType.Range)
                                        propNames.Add($"{m.shader.GetPropertyName(p)}:{pType}");
                                }
                                sb.AppendLine("    " + string.Join(", ", propNames));
                            }
                            catch (Exception ex) { sb.AppendLine($"    (error: {ex.Message})"); }
                        }
                    }
                }
                if (added > 0) File.AppendAllText(DumpPath, $"\n# === {source} in '{_activeSceneName}' ({DateTime.UtcNow:u}) ===\n" + sb);
            }
            catch (Exception ex) { LoggerInstance.Warning($"DumpObjectSuitMaterials failed: {ex.Message}"); }
        }

        private void ApplyPaletteToSuits(string reason)
        {
            try
            {
                int total = 0;
                var seen = new HashSet<int>();
                var apps = UnityEngine.Object.FindObjectsOfType<SuitDecoApplicator>(true);
                if (apps != null) for (int i = 0; i < apps.Length; i++) if (apps[i] != null) total += ApplyToSuitRenderers(apps[i].gameObject, seen);
                var disps = UnityEngine.Object.FindObjectsOfType<SuitDecosDisplay>(true);
                if (disps != null) for (int i = 0; i < disps.Length; i++) if (disps[i] != null) total += ApplyToSuitRenderers(disps[i].gameObject, seen);
                var armor = UnityEngine.Object.FindObjectsOfType<PlayerSuitRenderers>(true);
                if (armor != null) for (int i = 0; i < armor.Length; i++) if (armor[i] != null) total += ApplyToSuitRenderers(armor[i].gameObject, seen);
                if (total != _lastAppliedCount) { _lastAppliedCount = total; LoggerInstance.Msg($"Applied '{_config.PresetName}' strictly to {total} suit material(s) ({reason})."); }
            }
            catch (Exception ex) { LoggerInstance.Warning($"ApplyPaletteToSuits error: {ex.Message}"); }
        }

        private void ApplyPaletteToGameObject(GameObject? go, string source)
        {
            if (go == null) return;
            var seen = new HashSet<int>();
            int touched = ApplyToSuitRenderers(go, seen);
            if (touched > 0) LoggerInstance.Msg($"Applied '{_config.PresetName}' to {touched} {source} material(s).");
        }

        private int ApplyToSuitRenderers(GameObject root, HashSet<int> seenMats)
        {
            Color primary = ParseHex(_config.PrimaryColor, new Color(0.66f, 0.15f, 0.12f, 1f));
            Color secondary = ParseHex(_config.SecondaryColor, new Color(0.83f, 0.64f, 0.27f, 1f));
            Color arcGlow = ParseHex(_config.ArcReactorColor, new Color(0.55f, 0.91f, 1f, 1f));
            Color repulsorGlow = ParseHex(_config.RepulsorColor, new Color(0.66f, 0.94f, 1f, 1f));
            Color visorGlow = ParseHex(_config.VisorColor, new Color(0.85f, 0.98f, 1f, 1f));
            bool hasAllow = _config.ExactMaterialAllowlist != null && _config.ExactMaterialAllowlist.Length > 0;
            int touched = 0;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null) return 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || IsInsideConsole(r.transform)) continue;
                var shared = r.sharedMaterials;
                if (shared == null) continue;
                for (int j = 0; j < shared.Length; j++)
                {
                    var m = shared[j];
                    if (m == null || !seenMats.Add(m.GetInstanceID())) continue;
                    string label = $"{r.gameObject?.name} {m.name}";
                    if (ContainsAny(label, _config.ExcludeKeywords)) continue;
                    if (hasAllow && !ContainsAny(m.name ?? string.Empty, _config.ExactMaterialAllowlist)) continue;
                    if (ContainsAny(label, _config.VisorKeywords)) ApplyEmission(m, visorGlow, _config.EmissionIntensity);
                    else if (ContainsAny(label, _config.GlowKeywords)) ApplyEmission(m, label.IndexOf("repulsor", StringComparison.OrdinalIgnoreCase) >= 0 || label.IndexOf("thruster", StringComparison.OrdinalIgnoreCase) >= 0 ? repulsorGlow : arcGlow, _config.EmissionIntensity);
                    else if (ContainsAny(label, _config.SecondaryKeywords)) ApplyArmor(m, secondary, _config.Metallic, _config.Smoothness);
                    else ApplyArmor(m, primary, _config.Metallic, _config.Smoothness);
                    touched++;
                }
            }
            return touched;
        }

        private static bool IsInsideConsole(Transform? t) { while (t != null) { if (t.name == "ArmorForge_GarageConsole") return true; t = t.parent; } return false; }
        private static void ApplyArmor(Material m, Color c, float met, float sm) { for (int i = 0; i < AlbedoProps.Length; i++) if (m.HasProperty(AlbedoProps[i])) m.SetColor(AlbedoProps[i], c); for (int i = 0; i < MetallicProps.Length; i++) if (m.HasProperty(MetallicProps[i])) m.SetFloat(MetallicProps[i], met); for (int i = 0; i < SmoothnessProps.Length; i++) if (m.HasProperty(SmoothnessProps[i])) m.SetFloat(SmoothnessProps[i], SmoothnessProps[i] == "_Roughness" ? 1f - sm : sm); }
        private static void ApplyEmission(Material m, Color c, float intensity) { Color hdr = c * intensity; for (int i = 0; i < EmissionProps.Length; i++) if (m.HasProperty(EmissionProps[i])) m.SetColor(EmissionProps[i], hdr); for (int i = 0; i < AlbedoProps.Length; i++) if (m.HasProperty(AlbedoProps[i])) m.SetColor(AlbedoProps[i], c); }
        private static bool ContainsAny(string h, string[]? n) { if (string.IsNullOrEmpty(h) || n == null) return false; for (int i = 0; i < n.Length; i++) if (!string.IsNullOrWhiteSpace(n[i]) && h.IndexOf(n[i], StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }
        private static Color ParseHex(string? hex, Color fallback) => string.IsNullOrWhiteSpace(hex) ? fallback : (ColorUtility.TryParseHtmlString(hex, out Color p) ? p : fallback);
    }
}
`;
}

export const CSPROJ_TEMPLATE = `<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <AssemblyName>IronManColorMod</AssemblyName>
    <RootNamespace>IronManColorMod</RootNamespace>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <Optimize>true</Optimize>
    <CopyLocalLockFileAssemblies>false</CopyLocalLockFileAssemblies>
    <LibsDir Condition="'$(LibsDir)' == ''">libs</LibsDir>
  </PropertyGroup>

  <!-- References copied from Quest:
       libs/net8/             <- Main storage/MelonLoader/com.camouflaj.salmon/MelonLoader/net8/
       libs/Il2CppAssemblies/ <- Main storage/MelonLoader/com.camouflaj.salmon/MelonLoader/Il2CppAssemblies/ -->
  <ItemGroup>
    <Reference Include="MelonLoader">
      <HintPath>$(LibsDir)/net8/MelonLoader.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="0Harmony">
      <HintPath>$(LibsDir)/net8/0Harmony.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="Il2CppInterop.Runtime">
      <HintPath>$(LibsDir)/net8/Il2CppInterop.Runtime.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="Il2Cppmscorlib">
      <HintPath>$(LibsDir)/Il2CppAssemblies/Il2Cppmscorlib.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.CoreModule">
      <HintPath>$(LibsDir)/Il2CppAssemblies/UnityEngine.CoreModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
  </ItemGroup>

  <!-- Optional: automatically include game assemblies if present -->
  <ItemGroup Condition="Exists('$(LibsDir)/Il2CppAssemblies/Assembly-CSharp.dll')">
    <Reference Include="Assembly-CSharp">
      <HintPath>$(LibsDir)/Il2CppAssemblies/Assembly-CSharp.dll</HintPath>
      <Private>false</Private>
    </Reference>
  </ItemGroup>
</Project>
`;

export const WORKFLOW_YAML = `name: Build Iron Man VR Color Mod

on:
  workflow_dispatch:
  push:
    paths:
      - "mod-project/**"
      - ".github/workflows/build-mod.yml"
      - "*.zip"

jobs:
  build:
    runs-on: ubuntu-latest
    steps:
      - name: Checkout repository
        uses: actions/checkout@v4

      - name: Locate and extract Quest reference DLLs
        run: |
          mkdir -p mod-project/libs/Il2CppAssemblies mod-project/libs/net8

          ASM_ZIP="$(find . -maxdepth 4 -iname "Il2CppAssemblies.zip" -not -path "./.git/*" | head -n 1 || true)"
          NET8_ZIP="$(find . -maxdepth 4 -iname "net8.zip" -not -path "./.git/*" | head -n 1 || true)"

          if [ -n "$ASM_ZIP" ]; then
            echo "Found Il2CppAssemblies archive at: $ASM_ZIP"
            unzip -o -q -j "$ASM_ZIP" "*.dll" -d mod-project/libs/Il2CppAssemblies
          fi

          if [ -n "$NET8_ZIP" ]; then
            echo "Found net8 archive at: $NET8_ZIP"
            unzip -o -q -j "$NET8_ZIP" "*.dll" -d mod-project/libs/net8
          fi

          if [ ! -f "mod-project/libs/Il2CppAssemblies/UnityEngine.CoreModule.dll" ]; then
            FOUND_UNITY="$(find . -iname "UnityEngine.CoreModule.dll" -not -path "./.git/*" | head -n 1 || true)"
            if [ -n "$FOUND_UNITY" ]; then
              cp -f "$(dirname "$FOUND_UNITY")"/*.dll mod-project/libs/Il2CppAssemblies/ || true
            fi
          fi

          if [ ! -f "mod-project/libs/net8/MelonLoader.dll" ]; then
            FOUND_ML="$(find . -iname "MelonLoader.dll" -not -path "./.git/*" | head -n 1 || true)"
            if [ -n "$FOUND_ML" ]; then
              cp -f "$(dirname "$FOUND_ML")"/*.dll mod-project/libs/net8/ || true
            fi
          fi

          MISSING=0
          if [ ! -f "mod-project/libs/Il2CppAssemblies/UnityEngine.CoreModule.dll" ]; then
            echo "::error::Missing Il2CppAssemblies.zip (UnityEngine.CoreModule.dll not found anywhere in repo)."
            MISSING=1
          fi
          if [ ! -f "mod-project/libs/net8/MelonLoader.dll" ]; then
            echo "::error::Missing net8.zip (MelonLoader.dll not found anywhere in repo). Upload MelonLoader/com.camouflaj.salmon/MelonLoader/net8 as net8.zip."
            MISSING=1
          fi

          if [ "$MISSING" -ne 0 ]; then
            echo "=== Zip/DLL files currently in repo ==="
            find . -maxdepth 4 \\( -iname "*.zip" -o -iname "*.dll" \\) -not -path "./.git/*" || true
            exit 1
          fi

          echo "Il2CppAssemblies count: $(ls -1 mod-project/libs/Il2CppAssemblies/*.dll | wc -l)"
          echo "net8 count: $(ls -1 mod-project/libs/net8/*.dll | wc -l)"

      - name: Setup .NET 8 SDK
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: "8.0.x"

      - name: Build IronManColorMod.dll (Release)
        working-directory: mod-project
        run: dotnet build IronManColorMod.csproj -c Release

      - name: Upload compiled mod artifact
        uses: actions/upload-artifact@v4
        with:
          name: IronManColorMod-Quest-net8
          path: |
            mod-project/bin/Release/net8.0/IronManColorMod.dll
            mod-project/IronManColorMod.json
`;

export const INSPECT_SCRIPT_SH = `#!/usr/bin/env bash
set -euo pipefail

# Exact DLL inspector for GitHub Codespaces (.NET 8) — no guessing class names.
# Usage:
#   ./mod-project/scripts/inspect_assemblies.sh
#   ./mod-project/scripts/inspect_assemblies.sh --type Full.Namespace.ClassName [DllName.dll]

LIBS_DIR="mod-project/libs"
ASM_DIR="$LIBS_DIR/Il2CppAssemblies"
NET8_DIR="$LIBS_DIR/net8"
OUT_FILE="suit_symbols.txt"

if [ ! -d "$ASM_DIR" ] && [ -f "$LIBS_DIR/Il2CppAssemblies.zip" ]; then
  mkdir -p "$ASM_DIR"
  unzip -o -q "$LIBS_DIR/Il2CppAssemblies.zip" -d "$ASM_DIR"
fi

if [ ! -d "$NET8_DIR" ] && [ -f "$LIBS_DIR/net8.zip" ]; then
  mkdir -p "$NET8_DIR"
  unzip -o -q "$LIBS_DIR/net8.zip" -d "$NET8_DIR"
fi

if [ ! -f "$ASM_DIR/Assembly-CSharp.dll" ] && [ -d "$ASM_DIR/Il2CppAssemblies" ]; then
  ASM_DIR="$ASM_DIR/Il2CppAssemblies"
fi
if [ ! -f "$NET8_DIR/MelonLoader.dll" ] && [ -d "$NET8_DIR/net8" ]; then
  NET8_DIR="$NET8_DIR/net8"
fi

if [ ! -d "$ASM_DIR" ]; then
  echo "ERROR: Could not find Il2CppAssemblies at $ASM_DIR (or mod-project/libs/Il2CppAssemblies.zip)."
  exit 1
fi

if ! command -v ilspycmd >/dev/null 2>&1; then
  if [ -x "$HOME/.dotnet/tools/ilspycmd" ]; then
    export PATH="$PATH:$HOME/.dotnet/tools"
  elif command -v dotnet >/dev/null 2>&1; then
    echo "Installing ilspycmd..."
    dotnet tool install --global ilspycmd >/dev/null 2>&1 || true
    export PATH="$PATH:$HOME/.dotnet/tools"
  fi
fi

if [ "\${1:-}" = "--type" ]; then
  TARGET_TYPE="\${2:?Provide a full type name, e.g. --type Salmon.SuitController}"
  TARGET_DLL="\${3:-Assembly-CSharp.dll}"
  DLL_PATH="$ASM_DIR/$TARGET_DLL"
  if [ ! -f "$DLL_PATH" ]; then
    echo "ERROR: DLL not found: $DLL_PATH"
    exit 1
  fi
  if command -v ilspycmd >/dev/null 2>&1; then
    ilspycmd -t "$TARGET_TYPE" "$DLL_PATH"
  else
    echo "ERROR: ilspycmd is required for --type decompilation."
    exit 1
  fi
  exit 0
fi

{
  echo "# Custom Game Assemblies (excluding System/Unity/Microsoft/Mono)"
  ls -1 "$ASM_DIR"/*.dll 2>/dev/null | xargs -r -n1 basename | grep -viE "^(System|Unity|Microsoft|Mono|mscorlib|netstandard)" || true

  echo ""
  echo "# MelonLoader net8 References"
  if [ -d "$NET8_DIR" ]; then
    ls -1 "$NET8_DIR"/*.dll 2>/dev/null | xargs -r -n1 basename || true
  else
    echo "(net8 folder not uploaded yet)"
  fi

  echo ""
  echo "# Exact Types Matching Suit / Armor / Material / Color / Glow / Pawn"
  PATTERN="(suit|armour|armor|helmet|gauntlet|glove|torso|arc.?reactor|repulsor|thruster|visor|material|shader|colour|color|palette|albedo|emiss|metallic|smoothness|gloss|cosmetic|skin|pawn|darkwind)"

  for dll in "$ASM_DIR"/*.dll; do
    base="$(basename "$dll")"
    if echo "$base" | grep -qiE "^(System|Unity|Microsoft|Mono|mscorlib|netstandard|__Generated)"; then
      continue
    fi

    matches=""
    if command -v ilspycmd >/dev/null 2>&1; then
      matches="$(ilspycmd -l c,s,e,i "$dll" 2>/dev/null | grep -iE "$PATTERN" | sort -u | head -n 300 || true)"
    else
      matches="$(strings "$dll" 2>/dev/null | grep -iE "$PATTERN" | sort -u | head -n 300 || true)"
    fi

    if [ -n "$matches" ]; then
      echo ""
      echo "## $base"
      echo "$matches"
    fi
  done
} > "$OUT_FILE"

echo "Done! Saved exact symbols to $OUT_FILE"
head -n 60 "$OUT_FILE"
`;

export const MOD_README = `# Iron Man VR Custom Suit Color Mod (LemonLoader 0.6.5 net8)

Target: \`com.camouflaj.salmon\` (\`v0.2.1-443305\`, Unity \`2021.2.19f1\`, IL2CPP \`arm64-v8a\`)

## Quick Build on GitHub (No PC Needed)

1. From your Quest (**Cx File Explorer**), zip these two folders inside \`Main storage/MelonLoader/com.camouflaj.salmon/MelonLoader/\`:
   - \`Il2CppAssemblies\` -> \`Il2CppAssemblies.zip\`
   - \`net8\` -> \`net8.zip\`
2. Upload both zips (or extracted folders) into \`mod-project/libs/\` in your **private** GitHub repository.
3. Open the **Actions** tab on GitHub and run **Build Iron Man VR Color Mod**.
4. Download the \`IronManColorMod-Quest-net8\` artifact from your Quest browser.
5. Copy:
   - \`IronManColorMod.dll\` -> \`Main storage/MelonLoader/com.camouflaj.salmon/Mods/\`
   - \`IronManColorMod.json\` -> \`Main storage/MelonLoader/com.camouflaj.salmon/UserData/\`
6. Launch *Marvel's Iron Man VR*. Edit \`IronManColorMod.json\` anytime to hot-reload colors without recompiling.
`;
