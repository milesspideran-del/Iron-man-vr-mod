import { useRef, useState } from 'react';
import { Copy, Check, Plus, Search, Trash2, Upload } from 'lucide-react';
import { scanFiles, scanPastedText, type ScannedSymbol, type SymbolCategory } from '../lib/dllScanner';
import type { SuitConfig } from '../lib/modData';

type KeywordBucket =
  | 'primaryKeywords'
  | 'secondaryKeywords'
  | 'glowKeywords'
  | 'visorKeywords'
  | 'excludeKeywords';

interface InspectorViewProps {
  config: SuitConfig;
  onAddKeyword: (bucket: KeywordBucket, keyword: string) => void;
  symbols: ScannedSymbol[];
  onSymbolsChange: (next: ScannedSymbol[], summary: string) => void;
  scanSummary: string;
}

const BUCKET_LABELS: { key: KeywordBucket; label: string }[] = [
  { key: 'primaryKeywords', label: 'Primary' },
  { key: 'secondaryKeywords', label: 'Trim' },
  { key: 'glowKeywords', label: 'Glow' },
  { key: 'visorKeywords', label: 'Visor' },
  { key: 'excludeKeywords', label: 'Exclude' },
];

const CATEGORY_TABS: { id: 'all' | SymbolCategory; label: string }[] = [
  { id: 'all', label: 'All' },
  { id: 'suit', label: 'Suit Parts' },
  { id: 'material', label: 'Materials & Shaders' },
  { id: 'color', label: 'Colors & Glow' },
  { id: 'type', label: 'Classes & Types' },
];

export function InspectorView({
  config,
  onAddKeyword,
  symbols,
  onSymbolsChange,
  scanSummary,
}: InspectorViewProps) {
  const fileInputRef = useRef<HTMLInputElement>(null);
  const [isScanning, setIsScanning] = useState(false);
  const [isDragging, setIsDragging] = useState(false);
  const [errorMsg, setErrorMsg] = useState('');
  const [search, setSearch] = useState('');
  const [activeCategory, setActiveCategory] = useState<'all' | SymbolCategory>('all');
  const [targetBucket, setTargetBucket] = useState<KeywordBucket>('primaryKeywords');
  const [pastedText, setPastedText] = useState('');
  const [copiedName, setCopiedName] = useState<string | null>(null);

  async function handleFiles(fileList: FileList | File[]) {
    if (!fileList || fileList.length === 0) return;
    setIsScanning(true);
    setErrorMsg('');
    try {
      const result = await scanFiles(fileList);
      const mb = (result.totalBytes / (1024 * 1024)).toFixed(2);
      const summary = `${result.symbols.length} matches from ${result.fileNames.length} file${result.fileNames.length === 1 ? '' : 's'} (${mb} MB)`;
      onSymbolsChange(result.symbols, summary);
    } catch (err) {
      setErrorMsg(err instanceof Error ? err.message : 'Could not scan selected files.');
    } finally {
      setIsScanning(false);
    }
  }

  function handleScanPaste() {
    if (!pastedText.trim()) return;
    const found = scanPastedText(pastedText);
    onSymbolsChange(found, `${found.length} entries parsed from pasted dump`);
  }

  function handleCopy(value: string) {
    navigator.clipboard.writeText(value).catch(() => {});
    setCopiedName(value);
    window.setTimeout(() => setCopiedName(null), 1500);
  }

  const filtered = symbols.filter((item) => {
    if (activeCategory !== 'all' && item.category !== activeCategory) return false;
    if (search.trim() && !item.name.toLowerCase().includes(search.trim().toLowerCase()) && !item.source.toLowerCase().includes(search.trim().toLowerCase())) {
      return false;
    }
    return true;
  });

  const existingKeywords = new Set(config[targetBucket].map((k) => k.toLowerCase()));

  return (
    <div className="space-y-8">
      <div className="flex flex-col md:flex-row md:items-end md:justify-between gap-4">
        <div className="max-w-2xl">
          <h1 className="font-display text-2xl sm:text-3xl font-semibold tracking-tight text-white [text-wrap:balance]">
            Browser DLL and Material Inspector
          </h1>
          <p className="mt-2 text-sm text-[#98A2B3] leading-relaxed">
            Scan your dumped <span className="font-mono text-[#CBD2DE]">Il2CppAssemblies</span> files or <span className="font-mono text-[#CBD2DE]">SuitDump.txt</span> directly inside your Quest browser. Nothing leaves your device.
          </p>
        </div>

        <div className="flex items-center gap-2 text-xs text-[#8A94A6]">
          <span>Target list</span>
          <select
            value={targetBucket}
            onChange={(e) => setTargetBucket(e.target.value as KeywordBucket)}
            aria-label="Target keyword list"
            className="rounded-lg border border-[#232A38] bg-[#121620] px-3 py-2 text-xs font-medium text-[#E6E9EF] focus:outline-none focus:border-[#E5A93B]"
          >
            {BUCKET_LABELS.map((b) => (
              <option key={b.key} value={b.key}>
                {b.label} keywords
              </option>
            ))}
          </select>
        </div>
      </div>

      {/* Upload + Paste Grid */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-stretch">
        <div
          onDragOver={(e) => {
            e.preventDefault();
            setIsDragging(true);
          }}
          onDragLeave={() => setIsDragging(false)}
          onDrop={(e) => {
            e.preventDefault();
            setIsDragging(false);
            handleFiles(e.dataTransfer.files);
          }}
          className={`lg:col-span-7 flex flex-col items-center justify-center rounded-xl border border-dashed p-8 text-center transition-colors ${
            isDragging
              ? 'border-[#E5A93B] bg-[#E5A93B]/5'
              : 'border-[#2D3648] bg-[#121620]'
          }`}
        >
          <Upload className="h-7 w-7 text-[#E5A93B] mb-3" />
          <p className="text-base font-medium text-white">
            Select .dll, .zip, or SuitDump.txt files
          </p>
          <p className="mt-1.5 max-w-md text-xs text-[#8A94A6] leading-relaxed">
            Pick <span className="font-mono text-[#CBD2DE]">Assembly-CSharp.dll</span>, any <span className="font-mono text-[#CBD2DE]">Il2Cpp*.dll</span>, or your zipped <span className="font-mono text-[#CBD2DE]">Il2CppAssemblies</span> folder from <span className="font-mono text-[#CBD2DE]">Main storage/MelonLoader/com.camouflaj.salmon/MelonLoader/</span>.
          </p>
          <input
            ref={fileInputRef}
            type="file"
            multiple
            accept=".dll,.zip,.txt,.log,.json"
            className="hidden"
            onChange={(e) => {
              if (e.target.files) handleFiles(e.target.files);
              e.target.value = '';
            }}
          />
          <button
            type="button"
            onClick={() => fileInputRef.current?.click()}
            disabled={isScanning}
            className="mt-5 rounded-lg bg-[#E5A93B] px-5 py-2.5 text-sm font-semibold text-[#0B0E14] transition-colors hover:bg-[#F0B84D] disabled:opacity-60 whitespace-nowrap shrink-0 cursor-pointer"
          >
            {isScanning ? 'Scanning files...' : 'Choose Files'}
          </button>
          {errorMsg && (
            <p className="mt-3 text-xs text-red-400" role="alert">
              {errorMsg}
            </p>
          )}
        </div>

        <div className="lg:col-span-5 flex flex-col rounded-xl border border-[#232A38] bg-[#121620] p-5">
          <label htmlFor="dump-paste" className="text-sm font-medium text-white">
            Or paste SuitDump.txt lines
          </label>
          <p className="mt-1 text-xs text-[#8A94A6]">
            Format: <span className="font-mono text-[#CBD2DE]">ObjectName | MaterialName | Shader</span>
          </p>
          <textarea
            id="dump-paste"
            value={pastedText}
            onChange={(e) => setPastedText(e.target.value)}
            placeholder="IM_Chest_Armor | Mat_Mark85_Red | Camouflaj/ArmorPBR&#10;IM_ArcReactor | Mat_Reactor_Glow | Unlit/Emissive"
            className="mt-3 flex-1 min-h-[120px] w-full resize-none rounded-lg border border-[#232A38] bg-[#0B0E14] p-3 font-mono text-xs text-[#E6E9EF] placeholder:text-[#4E596E] focus:border-[#E5A93B] focus:outline-none"
          />
          <button
            type="button"
            onClick={handleScanPaste}
            disabled={!pastedText.trim()}
            className="mt-3 self-start rounded-lg border border-[#2D3648] bg-[#181E2B] px-4 py-2 text-xs font-medium text-[#E6E9EF] transition-colors hover:border-[#E5A93B]/60 disabled:opacity-40 whitespace-nowrap shrink-0 cursor-pointer"
          >
            Parse Pasted Lines
          </button>
        </div>
      </div>

      {/* Results Area */}
      <div className="rounded-xl border border-[#232A38] bg-[#121620]">
        <div className="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4 border-b border-[#232A38] p-4">
          <div className="flex items-center gap-1 overflow-x-auto">
            {CATEGORY_TABS.map((tab) => (
              <button
                key={tab.id}
                type="button"
                onClick={() => setActiveCategory(tab.id)}
                className={`px-3 py-1.5 text-xs font-medium rounded-md transition-colors whitespace-nowrap shrink-0 cursor-pointer ${
                  activeCategory === tab.id
                    ? 'bg-[#232A38] text-white'
                    : 'text-[#8A94A6] hover:text-[#E6E9EF]'
                }`}
              >
                {tab.label}
              </button>
            ))}
          </div>

          <div className="flex items-center gap-3">
            <div className="relative flex-1 sm:w-64">
              <Search className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 h-3.5 w-3.5 text-[#667287]" />
              <input
                type="text"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder="Filter symbols..."
                className="w-full rounded-lg border border-[#232A38] bg-[#0B0E14] pl-8 pr-3 py-1.5 text-xs text-[#E6E9EF] placeholder:text-[#556075] focus:border-[#E5A93B] focus:outline-none"
              />
            </div>
            {symbols.length > 0 && (
              <button
                type="button"
                onClick={() => onSymbolsChange([], '')}
                className="rounded-lg border border-[#232A38] p-2 text-[#8A94A6] hover:text-red-400 hover:border-red-500/40 transition-colors cursor-pointer"
                title="Clear scan results"
                aria-label="Clear scan results"
              >
                <Trash2 className="h-3.5 w-3.5" />
              </button>
            )}
          </div>
        </div>

        {scanSummary && (
          <div className="border-b border-[#232A38] px-4 py-2 text-xs text-[#8A94A6] flex items-center justify-between">
            <span>{scanSummary}</span>
            <span className="font-mono tabular-nums">{filtered.length} shown</span>
          </div>
        )}

        {symbols.length === 0 ? (
          <div className="px-6 py-14 text-center">
            <p className="text-sm font-medium text-[#CBD2DE]">No assembly files scanned yet</p>
            <p className="mt-1.5 text-xs text-[#8A94A6] max-w-md mx-auto leading-relaxed">
              Upload <span className="font-mono text-[#CBD2DE]">Assembly-CSharp.dll</span> (or paste lines from <span className="font-mono text-[#CBD2DE]">SuitDump.txt</span>) above to list real suit, material, shader, and pawn identifiers and add them directly to your C# mod.
            </p>
          </div>
        ) : filtered.length === 0 ? (
          <div className="px-6 py-10 text-center text-xs text-[#8A94A6]">
            No symbols match your current search or category filter.
          </div>
        ) : (
          <div className="overflow-x-auto max-h-[440px] overflow-y-auto">
            <table className="w-full text-left text-xs">
              <thead className="sticky top-0 bg-[#121620] border-b border-[#232A38] text-[#8A94A6]">
                <tr>
                  <th className="py-2.5 px-4 font-medium">Identifier</th>
                  <th className="py-2.5 px-4 font-medium">Category</th>
                  <th className="py-2.5 px-4 font-medium">Source</th>
                  <th className="py-2.5 px-4 font-medium text-right">Hits</th>
                  <th className="py-2.5 px-4 font-medium text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#1C2230]">
                {filtered.map((item) => {
                  const shortKw = item.name.replace(/^.*\./, '').slice(0, 32);
                  const added = existingKeywords.has(shortKw.toLowerCase());
                  return (
                    <tr key={`${item.source}::${item.name}`} className="hover:bg-[#171C28] transition-colors">
                      <td className="py-2 px-4 font-mono text-[#E6E9EF] max-w-[320px] truncate" title={item.name}>
                        {item.name}
                      </td>
                      <td className="py-2 px-4 text-[#8A94A6] capitalize">{item.category}</td>
                      <td className="py-2 px-4 font-mono text-[#7C8699] truncate max-w-[180px]" title={item.source}>
                        {item.source}
                      </td>
                      <td className="py-2 px-4 font-mono text-right text-[#8A94A6] tabular-nums">
                        {item.count}
                      </td>
                      <td className="py-2 px-4 text-right whitespace-nowrap">
                        <div className="inline-flex items-center gap-2">
                          <button
                            type="button"
                            onClick={() => onAddKeyword(targetBucket, shortKw)}
                            disabled={added}
                            className="inline-flex items-center gap-1 rounded border border-[#2D3648] px-2.5 py-1 text-[11px] font-medium text-[#E6E9EF] hover:border-[#E5A93B] disabled:opacity-45 cursor-pointer"
                          >
                            {added ? <Check className="h-3 w-3 text-[#E5A93B]" /> : <Plus className="h-3 w-3" />}
                            {added ? 'Added' : `Add to ${BUCKET_LABELS.find((b) => b.key === targetBucket)?.label}`}
                          </button>
                          <button
                            type="button"
                            onClick={() => handleCopy(item.name)}
                            className="rounded border border-[#232A38] p-1 text-[#8A94A6] hover:text-white cursor-pointer"
                            title="Copy symbol"
                            aria-label={`Copy ${item.name}`}
                          >
                            {copiedName === item.name ? (
                              <Check className="h-3 w-3 text-[#E5A93B]" />
                            ) : (
                              <Copy className="h-3 w-3" />
                            )}
                          </button>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
