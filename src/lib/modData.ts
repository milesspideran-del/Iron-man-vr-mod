import suitColorModRaw from '../../mod-project/SuitColorMod.cs?raw';
import suitConsoleRaw from '../../mod-project/SuitConsole.cs?raw';

export const SUIT_CONSOLE_CS = suitConsoleRaw;

export interface SuitConfig {
  presetName: string;
  customOverrideEnabled: boolean;
  keepOriginalPattern: boolean;
  undersuitSplitEnabled: boolean;
  undersuitInvert: boolean;
  colorMode: 'SPLIT' | 'TINT' | 'SOLID';
  primaryColor: string;
  secondaryColor: string;
  torsoColor: string;
  helmetColor: string;
  leftArmColor: string;
  rightArmColor: string;
  leftGauntletColor: string;
  rightGauntletColor: string;
  leftLegColor: string;
  rightLegColor: string;
  armsColor: string;
  legsColor: string;
  trimColor: string;
  undersuitColor: string;
  lightsColor: string;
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
  keepOriginalPattern: false,
  undersuitSplitEnabled: true,
  undersuitInvert: false,
  colorMode: 'SPLIT',
  primaryColor: '#A8261E',
  secondaryColor: '#D4A244',
  torsoColor: '#A8261E',
  helmetColor: '#A8261E',
  leftArmColor: '#A8261E',
  rightArmColor: '#A8261E',
  leftGauntletColor: '#D4A244',
  rightGauntletColor: '#D4A244',
  leftLegColor: '#A8261E',
  rightLegColor: '#A8261E',
  armsColor: '#A8261E',
  legsColor: '#A8261E',
  trimColor: '#D4A244',
  undersuitColor: '#7C3AED',
  lightsColor: '#38BDF8',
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
  excludeKeywords: ['reactorglass', 'glass', 'shadow', 'ui', 'hud', 'malibu', 'floor', 'im_weapons'],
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
    keepOriginalPattern: config.keepOriginalPattern,
    undersuitSplitEnabled: config.undersuitSplitEnabled,
    undersuitInvert: config.undersuitInvert,
    colorMode: config.colorMode,
    primaryColor: config.primaryColor.toUpperCase(),
    secondaryColor: config.secondaryColor.toUpperCase(),
    torsoColor: (config.torsoColor || config.primaryColor).toUpperCase(),
    helmetColor: (config.helmetColor || config.primaryColor).toUpperCase(),
    leftArmColor: (config.leftArmColor || config.armsColor || config.primaryColor).toUpperCase(),
    rightArmColor: (config.rightArmColor || config.armsColor || config.primaryColor).toUpperCase(),
    leftGauntletColor: (config.leftGauntletColor || config.secondaryColor).toUpperCase(),
    rightGauntletColor: (config.rightGauntletColor || config.secondaryColor).toUpperCase(),
    leftLegColor: (config.leftLegColor || config.legsColor || config.primaryColor).toUpperCase(),
    rightLegColor: (config.rightLegColor || config.legsColor || config.primaryColor).toUpperCase(),
    armsColor: (config.armsColor || config.primaryColor).toUpperCase(),
    legsColor: (config.legsColor || config.primaryColor).toUpperCase(),
    trimColor: (config.trimColor || config.secondaryColor).toUpperCase(),
    undersuitColor: (config.undersuitColor || '#7C3AED').toUpperCase(),
    lightsColor: (config.lightsColor || '#38BDF8').toUpperCase(),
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
  const esc = (s: string) => s.replace(/\\/g, "\\\\").replace(/"/g, "\\\"");
  const replacements: [RegExp, string][] = [
    [/(public string PresetName \{ get; set; \} = ")[^"]*(";)/, `$1${esc(config.presetName)}$2`],
    [/(public bool CustomOverrideEnabled \{ get; set; \} = )(true|false)(;)/, `$1${config.customOverrideEnabled ? "true" : "false"}$3`],
    [/(public bool KeepOriginalPattern \{ get; set; \} = )(true|false)(;)/, `$1${config.keepOriginalPattern ? "true" : "false"}$3`],
    [/(public bool UndersuitSplitEnabled \{ get; set; \} = )(true|false)(;)/, `$1${config.undersuitSplitEnabled ? "true" : "false"}$3`],
    [/(public bool UndersuitInvert \{ get; set; \} = )(true|false)(;)/, `$1${config.undersuitInvert ? "true" : "false"}$3`],
    [/(public string ColorMode \{ get; set; \} = ")[^"]*(";)/, `$1${esc(config.colorMode || 'SPLIT')}$2`],
    [/(public string PrimaryColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.primaryColor.toUpperCase()}$2`],
    [/(public string SecondaryColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.secondaryColor.toUpperCase()}$2`],
    [/(public string TorsoColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.torsoColor.toUpperCase()}$2`],
    [/(public string HelmetColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.helmetColor.toUpperCase()}$2`],
    [/(public string LeftArmColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.leftArmColor.toUpperCase()}$2`],
    [/(public string RightArmColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.rightArmColor.toUpperCase()}$2`],
    [/(public string LeftGauntletColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.leftGauntletColor.toUpperCase()}$2`],
    [/(public string RightGauntletColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.rightGauntletColor.toUpperCase()}$2`],
    [/(public string LeftLegColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.leftLegColor.toUpperCase()}$2`],
    [/(public string RightLegColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.rightLegColor.toUpperCase()}$2`],
    [/(public string TrimColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.trimColor.toUpperCase()}$2`],
    [/(public string UndersuitColor \{ get; set; \} = ")[^"]*(";)/, `$1${(config.undersuitColor || '#7C3AED').toUpperCase()}$2`],
    [/(public string LightsColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.lightsColor.toUpperCase()}$2`],
    [/(public string ArcReactorColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.arcReactorColor.toUpperCase()}$2`],
    [/(public string RepulsorColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.repulsorColor.toUpperCase()}$2`],
    [/(public string VisorColor \{ get; set; \} = ")[^"]*(";)/, `$1${config.visorColor.toUpperCase()}$2`],
    [/(public float Metallic \{ get; set; \} = )[^;]+(;)/, `$1${config.metallic.toFixed(2)}f$2`],
    [/(public float Smoothness \{ get; set; \} = )[^;]+(;)/, `$1${config.smoothness.toFixed(2)}f$2`],
    [/(public float EmissionIntensity \{ get; set; \} = )[^;]+(;)/, `$1${config.emissionIntensity.toFixed(2)}f$2`],
    [/(public bool ShowOnDecosTablet \{ get; set; \} = )(true|false)(;)/, `$1${config.showOnDecosTablet ? "true" : "false"}$3`],
    [/(public bool ShowConsoleInGarage \{ get; set; \} = )(true|false)(;)/, `$1${config.showConsoleInGarage ? "true" : "false"}$3`],
    [/(public bool ConsoleOnlyInGarage \{ get; set; \} = )(true|false)(;)/, `$1${config.consoleOnlyInGarage ? "true" : "false"}$3`],
    [/(public float GazeClickSeconds \{ get; set; \} = )[^;]+(;)/, `$1${config.gazeClickSeconds.toFixed(2)}f$2`],
    [/(public string\[\] GarageSceneKeywords \{ get; set; \} = )[^;]+(;)/, `$1${csStringArray(config.garageSceneKeywords)}$2`],
    [/(public bool DumpMaterialsOnBoot \{ get; set; \} = )(true|false)(;)/, `$1${config.dumpMaterialsOnBoot ? "true" : "false"}$3`],
    [/(public bool HotReloadConfig \{ get; set; \} = )(true|false)(;)/, `$1${config.hotReloadConfig ? "true" : "false"}$3`],
    [/(public float ScanIntervalSeconds \{ get; set; \} = )[^;]+(;)/, `$1${config.scanIntervalSeconds.toFixed(1)}f$2`],
    [/(public bool RequireSuitHierarchy \{ get; set; \} = )(true|false)(;)/, `$1${config.requireSuitHierarchy ? "true" : "false"}$3`],
    [/(public string\[\] ExactMaterialAllowlist \{ get; set; \} = )[^;]+(;)/, `$1${config.exactMaterialAllowlist.length > 0 ? csStringArray(config.exactMaterialAllowlist) : "Array.Empty<string>()"}$2`],
    [/(public string\[\] SuitAnchorKeywords \{ get; set; \} = )[^;]+(;)/, `$1${config.suitAnchorKeywords.length > 0 ? csStringArray(config.suitAnchorKeywords) : "Array.Empty<string>()"}$2`],
    [/(public string\[\] PrimaryKeywords \{ get; set; \} = )[^;]+(;)/, `$1${csStringArray(config.primaryKeywords)}$2`],
    [/(public string\[\] SecondaryKeywords \{ get; set; \} = )[^;]+(;)/, `$1${csStringArray(config.secondaryKeywords)}$2`],
    [/(public string\[\] GlowKeywords \{ get; set; \} = )[^;]+(;)/, `$1${csStringArray(config.glowKeywords)}$2`],
    [/(public string\[\] VisorKeywords \{ get; set; \} = )[^;]+(;)/, `$1${csStringArray(config.visorKeywords)}$2`],
    [/(public string\[\] ExcludeKeywords \{ get; set; \} = )[^;]+(;)/, `$1${csStringArray(config.excludeKeywords)}$2`],
  ];
  let out = suitColorModRaw;
  for (const [pattern, replacement] of replacements) {
    out = out.replace(pattern, replacement);
  }
  return out;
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
