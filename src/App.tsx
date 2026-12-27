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

const STORAGE_KEY = 'armor_forge_config_v1';

const NAV_ITEMS: { id: ViewId; label: string }[] = [
  { id: 'designer', label: 'Designer' },
  { id: 'inspector', label: 'Inspector' },
  { id: 'files', label: 'Mod Files' },
  { id: 'guide', label: 'Build Guide' },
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

  const colorControls: { key: keyof Pick<SuitConfig, 'primaryColor' | 'secondaryColor' | 'arcReactorColor' | 'repulsorColor' | 'visorColor'>; label: string; hint: string }[] = [
    { key: 'primaryColor', label: 'Armor Primary', hint: 'Torso, helmet dome, pauldrons' },
    { key: 'secondaryColor', label: 'Armor Trim', hint: 'Faceplate, ribs, accents' },
    { key: 'arcReactorColor', label: 'Arc Reactor', hint: 'Chest core emission' },
    { key: 'repulsorColor', label: 'Repulsor Glow', hint: 'Palms & flight thrusters' },
    { key: 'visorColor', label: 'Helmet Eyes', hint: 'Visor optic slit emission' },
  ];

  return (
    <div className="min-h-screen bg-[#0B0E14] text-[#E6E9EF]">
      {/* Top Bar Contract: 3 clean single-row zones */}
      <header className="sticky top-0 z-30 border-b border-[#1D2432] bg-[#0B0E14]/95 backdrop-blur-sm">
        <div className="mx-auto flex max-w-[1280px] items-center justify-between gap-8 px-5 sm:px-8 h-16">
          {/* Zone 1: Brand wordmark */}
          <button
            type="button"
            onClick={() => setView('designer')}
            className="font-display text-lg font-semibold tracking-tight text-white whitespace-nowrap shrink-0 cursor-pointer"
          >
            Armor Forge
          </button>

          {/* Zone 2: Single-line navigation links */}
          <nav className="flex items-center gap-5 sm:gap-7 overflow-x-auto" aria-label="Primary">
            {NAV_ITEMS.map((item) => {
              const active = view === item.id;
              return (
                <button
                  key={item.id}
                  type="button"
                  onClick={() => setView(item.id)}
                  className={`relative py-1 text-sm font-medium transition-colors whitespace-nowrap shrink-0 cursor-pointer ${
                    active ? 'text-white' : 'text-[#8A94A6] hover:text-[#E6E9EF]'
                  }`}
                >
                  {item.label}
                  {active && (
                    <span className="absolute inset-x-0 -bottom-[19px] h-[2px] bg-[#E5A93B]" />
                  )}
                </button>
              );
            })}
          </nav>

          {/* Zone 3: Single primary action */}
          <button
            type="button"
            onClick={handleDownloadZip}
            className="hidden sm:inline-flex items-center gap-2 rounded-lg bg-[#E5A93B] px-4 py-2 text-xs font-semibold text-[#0B0E14] transition-colors hover:bg-[#F0B84D] whitespace-nowrap shrink-0 cursor-pointer"
          >
            <Download className="h-3.5 w-3.5" />
            Download ZIP
          </button>
        </div>
      </header>

      <main className="mx-auto max-w-[1280px] px-5 sm:px-8 py-8 sm:py-10">
        {view === 'designer' && (
          <div className="space-y-8">
            <div className="flex flex-col md:flex-row md:items-end md:justify-between gap-4">
              <div className="max-w-2xl">
                <h1 className="font-display text-3xl sm:text-4xl font-semibold tracking-tight text-white [text-wrap:balance]">
                  Custom Suit Color Studio
                </h1>
                <p className="mt-2 text-sm text-[#98A2B3] leading-relaxed">
                  Tune your armor palette and PBR material finish, inspect dumped DLLs in your browser, and export the complete LemonLoader 0.6.5 (<span className="font-mono text-[#CBD2DE]">net8</span>) mod project.
                </p>
              </div>
              <div className="flex items-center gap-2">
                <button
                  type="button"
                  onClick={handleCopyConfigJson}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#2D3648] bg-[#121620] px-4 py-2 text-xs font-medium text-[#E6E9EF] hover:border-[#E5A93B]/70 whitespace-nowrap shrink-0 cursor-pointer"
                >
                  {copiedJson ? <Check className="h-3.5 w-3.5 text-[#E5A93B]" /> : <Copy className="h-3.5 w-3.5" />}
                  {copiedJson ? 'Copied JSON' : 'Copy Config JSON'}
                </button>
                <button
                  type="button"
                  onClick={handleReset}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#232A38] bg-[#121620] px-3.5 py-2 text-xs font-medium text-[#8A94A6] hover:text-white whitespace-nowrap shrink-0 cursor-pointer"
                >
                  <RotateCcw className="h-3.5 w-3.5" />
                  Reset
                </button>
              </div>
            </div>

            {/* 2-column balanced Designer split */}
            <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-stretch">
              <div className="lg:col-span-5 flex flex-col">
                <ArmorSchematic config={config} />
              </div>

              <div className="lg:col-span-7 flex flex-col justify-between rounded-xl border border-[#232A38] bg-[#121620] p-6 space-y-6">
                {/* Presets */}
                <div>
                  <div className="flex items-center justify-between mb-3">
                    <h2 className="text-sm font-semibold text-white">Suit Presets</h2>
                    <input
                      type="text"
                      value={config.presetName}
                      onChange={(e) => updateField('presetName', e.target.value)}
                      aria-label="Preset name"
                      className="w-40 rounded border border-[#232A38] bg-[#0B0E14] px-2.5 py-1 text-right text-xs font-medium text-[#E6E9EF] focus:border-[#E5A93B] focus:outline-none"
                    />
                  </div>
                  <div className="grid grid-cols-2 sm:grid-cols-3 gap-2">
                    {SUIT_PRESETS.map((preset) => {
                      const isActive = config.presetName === preset.name && config.primaryColor.toUpperCase() === preset.primaryColor.toUpperCase();
                      return (
                        <button
                          key={preset.id}
                          type="button"
                          onClick={() => applyPreset(preset)}
                          className={`flex items-center gap-2.5 rounded-lg border px-3 py-2.5 text-left transition-colors cursor-pointer ${
                            isActive
                              ? 'border-[#E5A93B] bg-[#1B2231]'
                              : 'border-[#232A38] bg-[#0E121A] hover:border-[#374259]'
                          }`}
                        >
                          <span className="flex h-5 w-5 shrink-0 overflow-hidden rounded border border-white/10">
                            <span className="h-full w-1/2" style={{ backgroundColor: preset.primaryColor }} />
                            <span className="h-full w-1/2" style={{ backgroundColor: preset.secondaryColor }} />
                          </span>
                          <span className="text-xs font-medium text-[#E6E9EF] truncate">{preset.name}</span>
                        </button>
                      );
                    })}
                  </div>
                </div>

                {/* Color Pickers */}
                <div className="border-t border-[#1D2432] pt-5">
                  <h2 className="text-sm font-semibold text-white mb-3">Color Channels</h2>
                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                    {colorControls.map((ctrl) => (
                      <div
                        key={ctrl.key}
                        className="flex items-center justify-between gap-3 rounded-lg bg-[#0B0E14] px-3 py-2.5 border border-[#1D2432]"
                      >
                        <div className="min-w-0">
                          <div className="text-xs font-medium text-[#E6E9EF]">{ctrl.label}</div>
                          <div className="text-[11px] text-[#7C8699] truncate">{ctrl.hint}</div>
                        </div>
                        <div className="flex items-center gap-2 shrink-0">
                          <input
                            type="text"
                            value={config[ctrl.key].toUpperCase()}
                            onChange={(e) => {
                              const val = e.target.value;
                              if (/^#?[0-9A-Fa-f]{0,6}$/.test(val)) {
                                updateField(ctrl.key, val.startsWith('#') ? val : `#${val}`);
                              }
                            }}
                            aria-label={`${ctrl.label} hex value`}
                            className="w-[70px] rounded border border-[#232A38] bg-[#121620] px-1.5 py-1 text-center font-mono text-[11px] text-[#E6E9EF] tabular-nums focus:border-[#E5A93B] focus:outline-none"
                          />
                          <input
                            type="color"
                            value={/^#[0-9A-Fa-f]{6}$/.test(config[ctrl.key]) ? config[ctrl.key] : '#ffffff'}
                            onChange={(e) => updateField(ctrl.key, e.target.value.toUpperCase())}
                            aria-label={`Pick ${ctrl.label} color`}
                            className="h-7 w-7 cursor-pointer rounded border border-[#2D3648] bg-transparent p-0"
                          />
                        </div>
                      </div>
                    ))}
                  </div>
                </div>

                {/* PBR Finish Sliders */}
                <div className="border-t border-[#1D2432] pt-5 grid grid-cols-1 sm:grid-cols-3 gap-5">
                  <div>
                    <div className="flex items-center justify-between text-xs mb-2">
                      <label htmlFor="slider-metallic" className="text-[#CBD2DE] font-medium">Metallic</label>
                      <span className="font-mono text-[#E5A93B] tabular-nums">{config.metallic.toFixed(2)}</span>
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
                    <div className="flex items-center justify-between text-xs mb-2">
                      <label htmlFor="slider-smoothness" className="text-[#CBD2DE] font-medium">Smoothness</label>
                      <span className="font-mono text-[#E5A93B] tabular-nums">{config.smoothness.toFixed(2)}</span>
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
                    <div className="flex items-center justify-between text-xs mb-2">
                      <label htmlFor="slider-emission" className="text-[#CBD2DE] font-medium">Glow Intensity</label>
                      <span className="font-mono text-[#E5A93B] tabular-nums">{config.emissionIntensity.toFixed(1)}×</span>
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

                {/* VR Garage Console + Runtime Toggles */}
                <div className="border-t border-[#1D2432] pt-5 space-y-4">
                  <div className="flex flex-wrap items-center justify-between gap-4">
                    <label className="inline-flex items-center gap-2.5 text-xs text-[#CBD2DE] cursor-pointer">
                      <input
                        type="checkbox"
                        checked={config.showConsoleInGarage}
                        onChange={(e) => updateField('showConsoleInGarage', e.target.checked)}
                        className="h-4 w-4 rounded border-[#2D3648] accent-[#E5A93B]"
                      />
                      In-game VR Garage Console (floating panel)
                    </label>
                    <label className="inline-flex items-center gap-2.5 text-xs text-[#CBD2DE] cursor-pointer">
                      <input
                        type="checkbox"
                        checked={config.consoleOnlyInGarage}
                        onChange={(e) => updateField('consoleOnlyInGarage', e.target.checked)}
                        className="h-4 w-4 rounded border-[#2D3648] accent-[#E5A93B]"
                      />
                      Auto-open in Garage only (dock button elsewhere)
                    </label>
                  </div>
                  <div className="flex flex-wrap items-center justify-between gap-4">
                    <label className="inline-flex items-center gap-2.5 text-xs text-[#CBD2DE] cursor-pointer">
                      <input
                        type="checkbox"
                        checked={config.dumpMaterialsOnBoot}
                        onChange={(e) => updateField('dumpMaterialsOnBoot', e.target.checked)}
                        className="h-4 w-4 rounded border-[#2D3648] accent-[#E5A93B]"
                      />
                      Dump material names to SuitDump.txt
                    </label>
                    <label className="inline-flex items-center gap-2.5 text-xs text-[#CBD2DE] cursor-pointer">
                      <input
                        type="checkbox"
                        checked={config.hotReloadConfig}
                        onChange={(e) => updateField('hotReloadConfig', e.target.checked)}
                        className="h-4 w-4 rounded border-[#2D3648] accent-[#E5A93B]"
                      />
                      Auto hot-reload IronManColorMod.json
                    </label>
                  </div>
                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 pt-1">
                    <div>
                      <div className="flex items-center justify-between text-xs mb-1.5">
                        <label htmlFor="slider-dwell" className="text-[#CBD2DE] font-medium">Gaze-click hold time</label>
                        <span className="font-mono text-[#E5A93B] tabular-nums">{config.gazeClickSeconds.toFixed(2)}s</span>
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
                        className="w-full rounded-lg border border-[#232A38] bg-[#0B0E14] px-3 py-1.5 font-mono text-[11px] text-[#E6E9EF] focus:border-[#E5A93B] focus:outline-none"
                      />
                    </div>
                  </div>
                </div>
              </div>
            </div>

            {/* Keyword Mapping Strip */}
            <div className="rounded-xl border border-[#232A38] bg-[#121620] p-6">
              <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2 mb-4">
                <div>
                  <h2 className="text-sm font-semibold text-white">Material Keyword Filters</h2>
                  <p className="text-xs text-[#8A94A6] mt-0.5">
                    Comma-separated substrings used by <span className="font-mono text-[#CBD2DE]">SuitColorMod.cs</span> to match active suit materials.
                  </p>
                </div>
                <button
                  type="button"
                  onClick={() => setView('inspector')}
                  className="self-start sm:self-auto text-xs font-medium text-[#E5A93B] hover:text-[#F2C36B] whitespace-nowrap cursor-pointer"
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
                      className="w-full rounded-lg border border-[#232A38] bg-[#0B0E14] px-3 py-2 font-mono text-[11px] text-[#E6E9EF] focus:border-[#E5A93B] focus:outline-none"
                    />
                  </div>
                ))}
              </div>
            </div>

            {/* Quiet unboxed verified checkpoint strip */}
            <div className="flex flex-wrap items-center gap-x-3 gap-y-1.5 border-t border-[#1D2432] pt-5 text-xs text-[#7C8699]">
              <span className="font-mono text-[#98A2B3]">com.camouflaj.salmon</span>
              <span aria-hidden="true">·</span>
              <span className="tabular-nums">v0.2.1-443305</span>
              <span aria-hidden="true">·</span>
              <span>Unity 2021.2.19f1</span>
              <span aria-hidden="true">·</span>
              <span>LemonLoader 0.6.5 (net8)</span>
              <span aria-hidden="true">·</span>
              <span className="tabular-nums">126 assemblies dumped</span>
              <span aria-hidden="true">·</span>
              <span className="tabular-nums">72 FPS verified</span>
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

        {view === 'files' && (
          <ModFilesView config={config} onDownloadZip={handleDownloadZip} />
        )}

        {view === 'guide' && (
          <BuildGuideView onDownloadZip={handleDownloadZip} />
        )}
      </main>

      {toast && (
        <div
          role="status"
          className="fixed bottom-5 right-5 z-50 rounded-lg border border-[#2D3648] bg-[#161C28] px-4 py-2.5 text-xs font-medium text-white shadow-lg"
        >
          {toast}
        </div>
      )}
    </div>
  );
}
