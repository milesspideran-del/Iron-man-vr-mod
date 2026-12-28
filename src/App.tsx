import { useEffect, useState } from 'react';
import JSZip from 'jszip';
import { Check, Copy, Download, RotateCcw } from 'lucide-react';
import { ArmorSchematic } from './components/ArmorSchematic';
import { BuildGuideView } from './components/BuildGuideView';
import { InspectorView } from './components/InspectorView';
import { ModFilesView } from './components/ModFilesView';
import type { ScannedSymbol } from './lib/dllScanner';
import {
  CSPROJ_TEMPLATE,
  DEFAULT_CONFIG,
  INSPECT_SCRIPT_SH,
  MOD_README,
  SUIT_CONSOLE_CS,
  SUIT_PRESETS,
  WORKFLOW_YAML,
  generateConfigJson,
  generateSuitColorModCs,
  type SuitConfig,
  type SuitPreset,
} from './lib/modData';

type ViewId = 'designer' | 'inspector' | 'files' | 'guide';

type ColorChannelKey = keyof Pick<
  SuitConfig,
  | 'torsoColor'
  | 'helmetColor'
  | 'leftArmColor'
  | 'rightArmColor'
  | 'leftGauntletColor'
  | 'rightGauntletColor'
  | 'leftLegColor'
  | 'rightLegColor'
  | 'trimColor'
  | 'lightsColor'
  | 'arcReactorColor'
  | 'repulsorColor'
  | 'visorColor'
>;

const STORAGE_KEY = 'armor_forge_config_v5';

const NAV_ITEMS: { id: ViewId; label: string }[] = [
  { id: 'designer', label: 'Armour Center' },
  { id: 'inspector', label: 'Inspector' },
  { id: 'files', label: 'Mod Files' },
  { id: 'guide', label: 'Build Guide' },
];

// Matches the exact 6x8 (48-swatch) matrix inside mod-project/SuitConsole.cs
const ARMOUR_COLOUR_MATRIX: string[] = [
  '#0E9B72', '#2896CA', '#3B79C4', '#7C73C0', '#D9B4C7', '#F3C69F',
  '#00B58E', '#0095E2', '#2563B8', '#6D4AA8', '#E495C4', '#F5B78E',
  '#0B8A5B', '#0076C4', '#1E40AF', '#9333EA', '#EC4899', '#F97316',
  '#125C43', '#165A8A', '#312E81', '#BE185D', '#F43F5E', '#FB923C',
  '#22C55E', '#38BDF8', '#60A5FA', '#DC2626', '#EF4444', '#FACC15',
  '#84CC16', '#06B6D4', '#8B5CF6', '#A8261E', '#E11D48', '#F59E0B',
  '#4D7C0F', '#0E7490', '#581C87', '#7F1D1D', '#B45309', '#D4A244',
  '#111827', '#262D3A', '#4B5563', '#8C96A6', '#CBD5E1', '#F8FAFC',
];

const SUIT_PARTS: { key: ColorChannelKey; label: string; hint: string }[] = [
  { key: 'torsoColor', label: 'Torso Armor', hint: 'Chest & abdomen plates' },
  { key: 'helmetColor', label: 'Helmet Dome', hint: 'Helmet shell & faceplate' },
  { key: 'leftArmColor', label: 'Left Arm', hint: 'Left shoulder & upper arm' },
  { key: 'rightArmColor', label: 'Right Arm', hint: 'Right shoulder & upper arm' },
  { key: 'leftGauntletColor', label: 'Left Gauntlet', hint: 'Left forearm & hand armor' },
  { key: 'rightGauntletColor', label: 'Right Gauntlet', hint: 'Right forearm & hand armor' },
  { key: 'leftLegColor', label: 'Left Leg', hint: 'Left thigh, shin & boot' },
  { key: 'rightLegColor', label: 'Right Leg', hint: 'Right thigh, shin & boot' },
  { key: 'trimColor', label: 'Wrist Greebles', hint: 'Gauntlet trim hardware' },
  { key: 'lightsColor', label: 'Armor Lights', hint: 'Emissive slits & neon seams' },
  { key: 'arcReactorColor', label: 'Arc Reactor', hint: 'Chest core emission' },
  { key: 'repulsorColor', label: 'Repulsor Glow', hint: 'Palm emitters only' },
  { key: 'visorColor', label: 'Helmet Visor', hint: 'Helmet eyes & visor emission' },
];

type KeywordField =
  | 'primaryKeywords'
  | 'secondaryKeywords'
  | 'glowKeywords'
  | 'visorKeywords'
  | 'excludeKeywords';

function loadSavedConfig(): SuitConfig {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return DEFAULT_CONFIG;
    const parsed = JSON.parse(raw) as Partial<SuitConfig>;
    return { ...DEFAULT_CONFIG, ...parsed };
  } catch {
    return DEFAULT_CONFIG;
  }
}

export default function App() {
  const [view, setView] = useState<ViewId>('designer');
  const [config, setConfig] = useState<SuitConfig>(loadSavedConfig);
  const [selectedChannel, setSelectedChannel] = useState<ColorChannelKey>('torsoColor');
  const [symbols, setSymbols] = useState<ScannedSymbol[]>([]);
  const [scanSummary, setScanSummary] = useState('');
  const [toast, setToast] = useState<string | null>(null);
  const [copiedJson, setCopiedJson] = useState(false);

  useEffect(() => {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(config));
    } catch {
      // Ignore quota errors in restricted browsing contexts
    }
  }, [config]);

  function showToast(message: string) {
    setToast(message);
    window.setTimeout(() => setToast(null), 2200);
  }

  function applyPreset(preset: SuitPreset) {
    setConfig((prev) => ({
      ...prev,
      presetName: preset.name,
      primaryColor: preset.primaryColor,
      secondaryColor: preset.secondaryColor,
      torsoColor: preset.primaryColor,
      helmetColor: preset.primaryColor,
      leftArmColor: preset.primaryColor,
      rightArmColor: preset.primaryColor,
      leftGauntletColor: preset.secondaryColor,
      rightGauntletColor: preset.secondaryColor,
      leftLegColor: preset.primaryColor,
      rightLegColor: preset.primaryColor,
      armsColor: preset.primaryColor,
      legsColor: preset.primaryColor,
      trimColor: preset.secondaryColor,
      lightsColor: preset.arcReactorColor,
      arcReactorColor: preset.arcReactorColor,
      repulsorColor: preset.repulsorColor,
      visorColor: preset.visorColor,
      metallic: preset.metallic,
      smoothness: preset.smoothness,
      emissionIntensity: preset.emissionIntensity,
    }));
  }

  function updateField<K extends keyof SuitConfig>(key: K, value: SuitConfig[K]) {
    setConfig((prev) => ({ ...prev, [key]: value }));
  }

  function updateKeywordsFromCsv(field: KeywordField, raw: string) {
    const list = raw
      .split(',')
      .map((s) => s.trim())
      .filter(Boolean);
    setConfig((prev) => ({ ...prev, [field]: list }));
  }

  function handleAddKeyword(field: KeywordField, keyword: string) {
    const clean = keyword.trim();
    if (!clean) return;
    setConfig((prev) => {
      if (prev[field].some((k) => k.toLowerCase() === clean.toLowerCase())) return prev;
      return { ...prev, [field]: [...prev[field], clean] };
    });
    showToast(`Added "${clean}" to ${field.replace('Keywords', '')} keywords`);
  }

  function handleReset() {
    setConfig(DEFAULT_CONFIG);
    showToast('Reset to Mark LXXXV defaults');
  }

  function handleCopyConfigJson() {
    navigator.clipboard.writeText(generateConfigJson(config)).catch(() => {});
    setCopiedJson(true);
    showToast('Copied IronManColorMod.json');
    window.setTimeout(() => setCopiedJson(false), 1600);
  }

  async function handleDownloadZip() {
    const zip = new JSZip();
    zip.file('mod-project/SuitColorMod.cs', generateSuitColorModCs(config));
    zip.file('mod-project/SuitConsole.cs', SUIT_CONSOLE_CS);
    zip.file('mod-project/IronManColorMod.csproj', CSPROJ_TEMPLATE);
    zip.file('mod-project/IronManColorMod.json', generateConfigJson(config));
    zip.file('mod-project/README.md', MOD_README);
    zip.file('mod-project/scripts/inspect_assemblies.sh', INSPECT_SCRIPT_SH);
    zip.file('.github/workflows/build-mod.yml', WORKFLOW_YAML);

    const blob = await zip.generateAsync({ type: 'blob' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'ironman-vr-color-mod.zip';
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
    showToast('Downloaded ironman-vr-color-mod.zip');
  }

  const activePart = SUIT_PARTS.find((p) => p.key === selectedChannel) ?? SUIT_PARTS[0];
  const activeHex = config[selectedChannel].toUpperCase();

  return (
    <div className="min-h-screen bg-[#080C12] text-[#E6E9EF]">
      {/* Brushed-steel top bar */}
      <header className="sticky top-0 z-30 border-b border-[#D9A441]/50 bg-gradient-to-b from-[#232F3B] to-[#141C25] backdrop-blur-sm">
        <div className="mx-auto flex max-w-[1320px] items-center justify-between gap-6 px-5 sm:px-8 h-16">
          <button
            type="button"
            onClick={() => setView('designer')}
            className="flex flex-col items-start whitespace-nowrap shrink-0 cursor-pointer"
          >
            <span className="font-display text-lg font-bold tracking-[0.14em] text-[#E8B955] uppercase leading-none">
              Armour Design Center
            </span>
            <span className="mt-1 font-mono text-[10px] tracking-[0.22em] text-[#9FB0C2] uppercase leading-none">
              Iron Man VR Mod Studio
            </span>
          </button>

          <nav className="flex items-center gap-5 sm:gap-7 overflow-x-auto" aria-label="Primary">
            {NAV_ITEMS.map((item) => {
              const active = view === item.id;
              return (
                <button
                  key={item.id}
                  type="button"
                  onClick={() => setView(item.id)}
                  className={`relative py-1 text-sm font-medium transition-colors whitespace-nowrap shrink-0 cursor-pointer ${
                    active ? 'text-[#E8B955]' : 'text-[#9FB0C2] hover:text-white'
                  }`}
                >
                  {item.label}
                  {active && (
                    <span className="absolute inset-x-0 -bottom-[19px] h-[2px] bg-[#E8B955]" />
                  )}
                </button>
              );
            })}
          </nav>

          <button
            type="button"
            onClick={handleDownloadZip}
            className="hidden sm:inline-flex items-center gap-2 rounded border border-[#F5E1A4]/70 bg-gradient-to-b from-[#E5B856] to-[#B8872C] px-4 py-2 text-xs font-bold tracking-wider uppercase text-[#0B0E14] transition-opacity hover:opacity-90 whitespace-nowrap shrink-0 cursor-pointer"
          >
            <Download className="h-3.5 w-3.5" />
            Download ZIP
          </button>
        </div>
      </header>

      <main className="mx-auto max-w-[1320px] px-4 sm:px-8 py-6 sm:py-8">
        {view === 'designer' && (
          <div className="space-y-6">
            {/* Main Armour Design Center 3-column chassis */}
            <section className="rounded-xl border-2 border-[#394857] bg-gradient-to-b from-[#1A242F] via-[#0B1119] to-[#141D27] p-4 sm:p-5 shadow-2xl">
              <div className="mb-4 flex flex-wrap items-center justify-between gap-3 border-b border-[#D9A441]/60 pb-3">
                <div>
                  <h1 className="font-display text-xl sm:text-2xl font-bold tracking-[0.12em] text-[#E8B955] uppercase">
                    Armour Design Center
                  </h1>
                  <p className="mt-0.5 font-mono text-[11px] tracking-[0.1em] text-[#8FA2B6] uppercase">
                    Select a suit part on the left, then choose a colour swatch on the right.
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  <button
                    type="button"
                    onClick={handleCopyConfigJson}
                    className="inline-flex items-center gap-1.5 rounded border border-[#3B4A59] bg-[#131C26] px-3 py-1.5 text-xs font-medium text-[#E6E9EF] hover:border-[#E8B955] whitespace-nowrap cursor-pointer"
                  >
                    {copiedJson ? <Check className="h-3.5 w-3.5 text-[#E8B955]" /> : <Copy className="h-3.5 w-3.5" />}
                    {copiedJson ? 'Copied JSON' : 'Copy JSON'}
                  </button>
                  <button
                    type="button"
                    onClick={handleReset}
                    className="inline-flex items-center gap-1.5 rounded border border-[#2C3845] bg-[#131C26] px-3 py-1.5 text-xs font-medium text-[#9FB0C2] hover:text-white whitespace-nowrap cursor-pointer"
                  >
                    <RotateCcw className="h-3.5 w-3.5" />
                    Reset
                  </button>
                </div>
              </div>

              <div className="grid grid-cols-1 lg:grid-cols-12 gap-5 items-stretch">
                {/* LEFT: Suit Parts Selector + Suit Presets */}
                <div className="lg:col-span-4 flex flex-col justify-between gap-5 rounded-lg border border-[#2F3D4B] bg-[#0B121A] p-4">
                  <div>
                    <div className="mb-2.5 flex items-center justify-between">
                      <h2 className="font-mono text-xs font-bold tracking-[0.18em] text-[#E8B955] uppercase">
                        Suit Parts
                      </h2>
                      <input
                        type="text"
                        value={config.presetName}
                        onChange={(e) => updateField('presetName', e.target.value)}
                        aria-label="Preset name"
                        className="w-36 rounded border border-[#2F3D4B] bg-[#070B10] px-2 py-0.5 text-right text-[11px] font-medium text-[#E6E9EF] focus:border-[#E8B955] focus:outline-none"
                      />
                    </div>
                    <div className="mb-3 flex flex-wrap items-center gap-1.5">
                      {(['SPLIT', 'TINT', 'SOLID'] as const).map((mode) => {
                        const active = config.colorMode === mode;
                        return (
                          <button
                            key={mode}
                            type="button"
                            onClick={() =>
                              setConfig((prev) => ({
                                ...prev,
                                colorMode: mode,
                                undersuitSplitEnabled: mode === 'SPLIT',
                                keepOriginalPattern: mode === 'TINT',
                              }))
                            }
                            className={`rounded border px-2 py-1 font-mono text-[10px] font-semibold tracking-wider uppercase cursor-pointer ${
                              active
                                ? 'border-[#22C55E] bg-[#14291E] text-[#86EFAC]'
                                : 'border-[#25313E] bg-[#0F1721] text-[#8A9BB0] hover:border-[#415366]'
                            }`}
                          >
                            {mode === 'SPLIT' ? 'Split Suit' : mode === 'TINT' ? 'Tint Deco' : 'Solid'}
                          </button>
                        );
                      })}
                      <button
                        type="button"
                        onClick={() =>
                          setConfig((prev) => ({
                            ...prev,
                            colorMode: 'SPLIT',
                            undersuitSplitEnabled: true,
                            keepOriginalPattern: false,
                            undersuitInvert: !prev.undersuitInvert,
                          }))
                        }
                        className={`ml-auto rounded border px-2 py-1 font-mono text-[10px] font-semibold tracking-wider uppercase cursor-pointer ${
                          config.undersuitInvert
                            ? 'border-[#F59E0B] bg-[#2D2212] text-[#FDE68A]'
                            : 'border-[#25313E] bg-[#0F1721] text-[#8A9BB0] hover:border-[#415366]'
                        }`}
                      >
                        Swap Suit
                      </button>
                    </div>
                    <div className="space-y-2">
                      {SUIT_PARTS.map((part) => {
                        const isSelected = selectedChannel === part.key;
                        return (
                          <button
                            key={part.key}
                            type="button"
                            onClick={() => setSelectedChannel(part.key)}
                            className={`w-full flex items-center gap-3 rounded border px-3 py-2.5 text-left transition-colors cursor-pointer ${
                              isSelected
                                ? 'border-[#E8B955] bg-[#192634]'
                                : 'border-[#25313E] bg-[#0F1721] hover:border-[#415366]'
                            }`}
                          >
                            <span
                              className="h-8 w-8 shrink-0 rounded-sm border border-white/20"
                              style={{ backgroundColor: config[part.key] }}
                            />
                            <div className="min-w-0 flex-1">
                              <div className="text-xs font-semibold tracking-wide text-white uppercase truncate">
                                {part.label}
                              </div>
                              <div className="text-[11px] text-[#8A9BB0] truncate">{part.hint}</div>
                            </div>
                            <span className="font-mono text-[10px] text-[#CBD5E1] tabular-nums">
                              {config[part.key].toUpperCase()}
                            </span>
                          </button>
                        );
                      })}
                    </div>
                  </div>

                  {/* Presets 2x3 */}
                  <div className="border-t border-[#222F3D] pt-4">
                    <h2 className="mb-2.5 font-mono text-xs font-bold tracking-[0.18em] text-[#9FB0C2] uppercase">
                      Suit Presets
                    </h2>
                    <div className="grid grid-cols-2 gap-2">
                      {SUIT_PRESETS.map((preset) => {
                        const isActive =
                          config.presetName === preset.name &&
                          config.primaryColor.toUpperCase() === preset.primaryColor.toUpperCase();
                        return (
                          <button
                            key={preset.id}
                            type="button"
                            onClick={() => applyPreset(preset)}
                            className={`flex items-center gap-2 rounded border px-2.5 py-2 text-left transition-colors cursor-pointer ${
                              isActive
                                ? 'border-[#E8B955] bg-[#1B2836]'
                                : 'border-[#25313E] bg-[#0E151E] hover:border-[#3E5063]'
                            }`}
                          >
                            <span className="flex h-4 w-4 shrink-0 overflow-hidden rounded-sm border border-white/15">
                              <span className="h-full w-1/2" style={{ backgroundColor: preset.primaryColor }} />
                              <span className="h-full w-1/2" style={{ backgroundColor: preset.secondaryColor }} />
                            </span>
                            <span className="text-[11px] font-medium text-[#E6E9EF] truncate">{preset.name}</span>
                          </button>
                        );
                      })}
                    </div>
                  </div>
                </div>

                {/* CENTER: Cylindrical Spotlight Suit Display Chamber */}
                <div className="lg:col-span-4 flex flex-col">
                  <ArmorSchematic config={config} />
                </div>

                {/* RIGHT: Classic 6x8 Colour Selection Matrix + Finish Sliders + TEST ARMOUR */}
                <div className="lg:col-span-4 flex flex-col justify-between gap-4 rounded-lg border border-[#2F3D4B] bg-[#0B121A] p-4">
                  <div>
                    <div className="mb-2.5 flex items-center justify-between">
                      <h2 className="font-mono text-xs font-bold tracking-[0.18em] text-[#E8F1F8] uppercase">
                        Colour Selection
                      </h2>
                      <span className="font-mono text-[10px] uppercase tracking-wider text-[#E8B955]">
                        {activePart.label}
                      </span>
                    </div>

                    {/* 6x8 Colour Swatch Matrix (48 colours) */}
                    <div className="rounded border border-[#2F3D4B] bg-[#04070B] p-1.5">
                      <div className="grid grid-cols-6 gap-1">
                        {ARMOUR_COLOUR_MATRIX.map((hex) => {
                          const selected = activeHex === hex.toUpperCase();
                          return (
                            <button
                              key={hex}
                              type="button"
                              onClick={() => updateField(selectedChannel, hex)}
                              title={`Set ${activePart.label} to ${hex}`}
                              aria-label={`Set ${activePart.label} to ${hex}`}
                              className={`aspect-[4/3] w-full rounded-[2px] transition-transform cursor-pointer ${
                                selected
                                  ? 'ring-2 ring-white ring-offset-1 ring-offset-[#04070B] scale-105 z-10'
                                  : 'hover:scale-105 hover:ring-1 hover:ring-white/60'
                              }`}
                              style={{ backgroundColor: hex }}
                            />
                          );
                        })}
                      </div>
                    </div>

                    <p className="mt-2 font-mono text-[10px] tracking-[0.12em] text-[#9FB0C2] uppercase text-center">
                      Choose colour swatch to paint your armour.
                    </p>

                    {/* Fine-tune active channel hex / native picker */}
                    <div className="mt-3 flex items-center justify-between gap-3 rounded border border-[#25313E] bg-[#0F1721] px-3 py-2">
                      <span className="text-[11px] font-medium text-[#CBD5E1] uppercase tracking-wide truncate">
                        Custom {activePart.label}
                      </span>
                      <div className="flex items-center gap-2 shrink-0">
                        <input
                          type="text"
                          value={activeHex}
                          onChange={(e) => {
                            const val = e.target.value;
                            if (/^#?[0-9A-Fa-f]{0,6}$/.test(val)) {
                              updateField(selectedChannel, val.startsWith('#') ? val : `#${val}`);
                            }
                          }}
                          aria-label={`${activePart.label} hex value`}
                          className="w-[74px] rounded border border-[#2F3D4B] bg-[#070B10] px-1.5 py-1 text-center font-mono text-[11px] text-[#E6E9EF] tabular-nums focus:border-[#E8B955] focus:outline-none"
                        />
                        <input
                          type="color"
                          value={/^#[0-9A-Fa-f]{6}$/.test(config[selectedChannel]) ? config[selectedChannel] : '#ffffff'}
                          onChange={(e) => updateField(selectedChannel, e.target.value.toUpperCase())}
                          aria-label={`Pick custom ${activePart.label} color`}
                          className="h-7 w-7 cursor-pointer rounded border border-[#3B4A59] bg-transparent p-0"
                        />
                      </div>
                    </div>
                  </div>

                  {/* Finish sliders */}
                  <div className="space-y-2.5 border-t border-[#222F3D] pt-3">
                    <div>
                      <div className="flex items-center justify-between text-[11px] mb-1">
                        <label htmlFor="slider-metallic" className="text-[#CBD2DE] font-medium uppercase tracking-wide">
                          Metallic
                        </label>
                        <span className="font-mono text-[#E8B955] tabular-nums">{config.metallic.toFixed(2)}</span>
                      </div>
                      <input
                        id="slider-metallic"
                        type="range"
                        min="0"
                        max="1"
                        step="0.01"
                        value={config.metallic}
                        onChange={(e) => updateField('metallic', Number(e.target.value))}
                        className="studio-slider w-full"
                      />
                    </div>
                    <div>
                      <div className="flex items-center justify-between text-[11px] mb-1">
                        <label htmlFor="slider-smoothness" className="text-[#CBD2DE] font-medium uppercase tracking-wide">
                          Smoothness
                        </label>
                        <span className="font-mono text-[#E8B955] tabular-nums">{config.smoothness.toFixed(2)}</span>
                      </div>
                      <input
                        id="slider-smoothness"
                        type="range"
                        min="0"
                        max="1"
                        step="0.01"
                        value={config.smoothness}
                        onChange={(e) => updateField('smoothness', Number(e.target.value))}
                        className="studio-slider w-full"
                      />
                    </div>
                    <div>
                      <div className="flex items-center justify-between text-[11px] mb-1">
                        <label htmlFor="slider-emission" className="text-[#CBD2DE] font-medium uppercase tracking-wide">
                          Glow Intensity
                        </label>
                        <span className="font-mono text-[#E8B955] tabular-nums">{config.emissionIntensity.toFixed(1)}×</span>
                      </div>
                      <input
                        id="slider-emission"
                        type="range"
                        min="0.5"
                        max="8"
                        step="0.1"
                        value={config.emissionIntensity}
                        onChange={(e) => updateField('emissionIntensity', Number(e.target.value))}
                        className="studio-slider w-full"
                      />
                    </div>
                  </div>

                  {/* Iconic brushed-gold TEST ARMOUR button */}
                  <button
                    type="button"
                    onClick={handleCopyConfigJson}
                    className="w-full rounded-full border-2 border-[#F5E1A4]/80 bg-gradient-to-b from-[#E8BD62] via-[#C99B3E] to-[#9E7322] py-2.5 text-sm font-bold tracking-[0.18em] uppercase text-[#0B0E14] shadow-[0_0_20px_rgba(232,185,85,0.28)] transition-opacity hover:opacity-95 cursor-pointer"
                  >
                    Test Armour · Copy JSON
                  </button>
                </div>
              </div>
            </section>

            {/* Runtime & In-Game Tablet Controls */}
            <div className="rounded-xl border border-[#2B3745] bg-[#0F161F] p-5 space-y-4">
              <div className="flex flex-wrap items-center justify-between gap-4">
                <label className="inline-flex items-center gap-2.5 text-xs text-[#CBD2DE] cursor-pointer">
                  <input
                    type="checkbox"
                    checked={config.showOnDecosTablet}
                    onChange={(e) => updateField('showOnDecosTablet', e.target.checked)}
                    className="h-4 w-4 rounded border-[#3B4A59] accent-[#E8B955]"
                  />
                  Attach Armour Design Center above native CUSTOM DECOS tablet
                </label>
                <label className="inline-flex items-center gap-2.5 text-xs text-[#CBD2DE] cursor-pointer">
                  <input
                    type="checkbox"
                    checked={config.showConsoleInGarage}
                    onChange={(e) => updateField('showConsoleInGarage', e.target.checked)}
                    className="h-4 w-4 rounded border-[#3B4A59] accent-[#E8B955]"
                  />
                  Show floating corner COLORS dock button
                </label>
                <label className="inline-flex items-center gap-2.5 text-xs text-[#CBD2DE] cursor-pointer">
                  <input
                    type="checkbox"
                    checked={config.dumpMaterialsOnBoot}
                    onChange={(e) => updateField('dumpMaterialsOnBoot', e.target.checked)}
                    className="h-4 w-4 rounded border-[#3B4A59] accent-[#E8B955]"
                  />
                  Dump suit shaders to SuitDump.txt
                </label>
                <label className="inline-flex items-center gap-2.5 text-xs text-[#CBD2DE] cursor-pointer">
                  <input
                    type="checkbox"
                    checked={config.hotReloadConfig}
                    onChange={(e) => updateField('hotReloadConfig', e.target.checked)}
                    className="h-4 w-4 rounded border-[#3B4A59] accent-[#E8B955]"
                  />
                  Hot-reload IronManColorMod.json
                </label>
              </div>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 pt-1 border-t border-[#1F2B38]">
                <div>
                  <div className="flex items-center justify-between text-xs mb-1.5">
                    <label htmlFor="slider-dwell" className="text-[#CBD2DE] font-medium">
                      VR gaze-click hold time
                    </label>
                    <span className="font-mono text-[#E8B955] tabular-nums">{config.gazeClickSeconds.toFixed(2)}s</span>
                  </div>
                  <input
                    id="slider-dwell"
                    type="range"
                    min="0.25"
                    max="1.5"
                    step="0.05"
                    value={config.gazeClickSeconds}
                    onChange={(e) => updateField('gazeClickSeconds', Number(e.target.value))}
                    className="studio-slider w-full"
                  />
                </div>
                <div>
                  <label htmlFor="kw-garage" className="block text-xs font-medium text-[#CBD2DE] mb-1.5">
                    Garage scene keywords
                  </label>
                  <input
                    id="kw-garage"
                    type="text"
                    value={config.garageSceneKeywords.join(', ')}
                    onChange={(e) =>
                      updateField(
                        'garageSceneKeywords',
                        e.target.value
                          .split(',')
                          .map((s) => s.trim())
                          .filter(Boolean)
                      )
                    }
                    className="w-full rounded border border-[#2B3745] bg-[#080C12] px-3 py-1.5 font-mono text-[11px] text-[#E6E9EF] focus:border-[#E8B955] focus:outline-none"
                  />
                </div>
              </div>
            </div>

            {/* Keyword Mapping Strip */}
            <div className="rounded-xl border border-[#2B3745] bg-[#0F161F] p-5">
              <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2 mb-4">
                <div>
                  <h2 className="text-sm font-semibold text-white">Suit Material Keyword Filters</h2>
                  <p className="text-xs text-[#8A94A6] mt-0.5">
                    Matched only inside <span className="font-mono text-[#CBD2DE]">SuitDecoApplicator</span>,{' '}
                    <span className="font-mono text-[#CBD2DE]">SuitDecosDisplay</span>, and{' '}
                    <span className="font-mono text-[#CBD2DE]">PlayerSuitRenderers</span>.
                  </p>
                </div>
                <button
                  type="button"
                  onClick={() => setView('inspector')}
                  className="self-start sm:self-auto text-xs font-medium text-[#E8B955] hover:text-[#F2C36B] whitespace-nowrap cursor-pointer"
                >
                  Find keywords in Inspector →
                </button>
              </div>
              <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-5 gap-4">
                {(
                  [
                    { field: 'primaryKeywords', label: 'Primary armor' },
                    { field: 'secondaryKeywords', label: 'Secondary trim' },
                    { field: 'glowKeywords', label: 'Arc & repulsors' },
                    { field: 'visorKeywords', label: 'Helmet visor' },
                    { field: 'excludeKeywords', label: 'Exclude' },
                  ] as { field: KeywordField; label: string }[]
                ).map(({ field, label }) => (
                  <div key={field}>
                    <label htmlFor={`kw-${field}`} className="block text-xs font-medium text-[#CBD2DE] mb-1.5">
                      {label}
                    </label>
                    <input
                      id={`kw-${field}`}
                      type="text"
                      value={config[field].join(', ')}
                      onChange={(e) => updateKeywordsFromCsv(field, e.target.value)}
                      className="w-full rounded border border-[#2B3745] bg-[#080C12] px-3 py-2 font-mono text-[11px] text-[#E6E9EF] focus:border-[#E8B955] focus:outline-none"
                    />
                  </div>
                ))}
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-x-3 gap-y-1.5 border-t border-[#1D2835] pt-4 text-xs text-[#7C8699]">
              <span className="font-mono text-[#98A2B3]">com.camouflaj.salmon</span>
              <span aria-hidden="true">·</span>
              <span className="tabular-nums">v0.2.1-443305</span>
              <span aria-hidden="true">·</span>
              <span>Unity 2021.2.19f1</span>
              <span aria-hidden="true">·</span>
              <span>LemonLoader 0.6.5 (net8)</span>
              <span aria-hidden="true">·</span>
              <span className="tabular-nums">48-swatch Armour Design Center</span>
            </div>
          </div>
        )}

        {view === 'inspector' && (
          <InspectorView
            config={config}
            onAddKeyword={handleAddKeyword}
            symbols={symbols}
            onSymbolsChange={(next, summary) => {
              setSymbols(next);
              setScanSummary(summary);
            }}
            scanSummary={scanSummary}
          />
        )}

        {view === 'files' && <ModFilesView config={config} onDownloadZip={handleDownloadZip} />}

        {view === 'guide' && <BuildGuideView onDownloadZip={handleDownloadZip} />}
      </main>

      {toast && (
        <div
          role="status"
          className="fixed bottom-5 right-5 z-50 rounded border border-[#D9A441]/60 bg-[#141D27] px-4 py-2.5 text-xs font-medium text-white shadow-lg"
        >
          {toast}
        </div>
      )}
    </div>
  );
}
