import { useState } from 'react';
import { Check, Copy, Download } from 'lucide-react';
import {
  CSPROJ_TEMPLATE,
  INSPECT_SCRIPT_SH,
  MOD_README,
  SUIT_CONSOLE_CS,
  WORKFLOW_YAML,
  generateConfigJson,
  generateSuitColorModCs,
  type SuitConfig,
} from '../lib/modData';

interface ModFilesViewProps {
  config: SuitConfig;
  onDownloadZip: () => void;
}

interface GeneratedFileItem {
  id: string;
  path: string;
  fileName: string;
  description: string;
  content: string;
}

function downloadSingleFile(fileName: string, content: string) {
  const blob = new Blob([content], { type: 'text/plain;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}

export function ModFilesView({ config, onDownloadZip }: ModFilesViewProps) {
  const files: GeneratedFileItem[] = [
    {
      id: 'cs',
      path: 'mod-project/SuitColorMod.cs',
      fileName: 'SuitColorMod.cs',
      description: 'LemonLoader 0.6.5 (net8) MelonMod with hot-reload config, material dumper, and console hook',
      content: generateSuitColorModCs(config),
    },
    {
      id: 'console',
      path: 'mod-project/SuitConsole.cs',
      fileName: 'SuitConsole.cs',
      description: 'In-game floating VR Garage color console (gaze-dwell, zero MonoBehaviours)',
      content: SUIT_CONSOLE_CS,
    },
    {
      id: 'json',
      path: 'mod-project/IronManColorMod.json',
      fileName: 'IronManColorMod.json',
      description: 'Live color preset & keyword config saved under UserData/',
      content: generateConfigJson(config),
    },
    {
      id: 'csproj',
      path: 'mod-project/IronManColorMod.csproj',
      fileName: 'IronManColorMod.csproj',
      description: '.NET 8 project file referencing MelonLoader net8 and Il2CppAssemblies',
      content: CSPROJ_TEMPLATE,
    },
    {
      id: 'workflow',
      path: '.github/workflows/build-mod.yml',
      fileName: 'build-mod.yml',
      description: 'GitHub Actions workflow that compiles IronManColorMod.dll in the cloud',
      content: WORKFLOW_YAML,
    },
    {
      id: 'script',
      path: 'mod-project/scripts/inspect_assemblies.sh',
      fileName: 'inspect_assemblies.sh',
      description: 'Optional Codespaces shell script to dump suit/color symbols from DLLs',
      content: INSPECT_SCRIPT_SH,
    },
    {
      id: 'readme',
      path: 'mod-project/README.md',
      fileName: 'README.md',
      description: 'Build and Quest deployment instructions bundled inside the repo',
      content: MOD_README,
    },
  ];

  const [selectedId, setSelectedId] = useState('cs');
  const [copiedId, setCopiedId] = useState<string | null>(null);

  const active = files.find((f) => f.id === selectedId) ?? files[0];

  function handleCopy() {
    navigator.clipboard.writeText(active.content).catch(() => {});
    setCopiedId(active.id);
    window.setTimeout(() => setCopiedId(null), 1500);
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col md:flex-row md:items-end md:justify-between gap-4">
        <div className="max-w-2xl">
          <h1 className="font-display text-2xl sm:text-3xl font-semibold tracking-tight text-white [text-wrap:balance]">
            Generated Mod Project Files
          </h1>
          <p className="mt-2 text-sm text-[#98A2B3] leading-relaxed">
            Updates automatically from your Designer colors and Inspector keywords. These starter files are already saved inside this repository under <span className="font-mono text-[#CBD2DE]">mod-project/</span> and <span className="font-mono text-[#CBD2DE]">.github/workflows/</span>.
          </p>
        </div>

        <button
          type="button"
          onClick={onDownloadZip}
          className="self-start md:self-auto inline-flex items-center gap-2 rounded-lg bg-[#E5A93B] px-4 py-2.5 text-sm font-semibold text-[#0B0E14] hover:bg-[#F0B84D] transition-colors whitespace-nowrap shrink-0 cursor-pointer"
        >
          <Download className="h-4 w-4" />
          Download Full ZIP
        </button>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
        <div className="lg:col-span-4 rounded-xl border border-[#232A38] bg-[#121620] divide-y divide-[#1C2230]">
          {files.map((file) => {
            const isSelected = file.id === active.id;
            return (
              <button
                key={file.id}
                type="button"
                onClick={() => setSelectedId(file.id)}
                className={`w-full text-left px-4 py-3.5 transition-colors cursor-pointer ${
                  isSelected ? 'bg-[#192030]' : 'hover:bg-[#161B27]'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <span className={`font-mono text-xs font-medium truncate ${isSelected ? 'text-[#E5A93B]' : 'text-[#E6E9EF]'}`}>
                    {file.fileName}
                  </span>
                  <span className="font-mono text-[10px] text-[#6E788B] tabular-nums shrink-0">
                    {file.content.split('\n').length} ln
                  </span>
                </div>
                <p className="mt-1 text-xs text-[#8A94A6] leading-snug">{file.description}</p>
              </button>
            );
          })}
        </div>

        <div className="lg:col-span-8 rounded-xl border border-[#232A38] bg-[#121620] overflow-hidden">
          <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[#232A38] px-4 py-3">
            <span className="font-mono text-xs text-[#CBD2DE] truncate">{active.path}</span>
            <div className="flex items-center gap-2 shrink-0">
              <button
                type="button"
                onClick={handleCopy}
                className="inline-flex items-center gap-1.5 rounded-lg border border-[#2D3648] bg-[#181E2B] px-3 py-1.5 text-xs font-medium text-[#E6E9EF] hover:border-[#E5A93B]/60 whitespace-nowrap cursor-pointer"
              >
                {copiedId === active.id ? (
                  <>
                    <Check className="h-3.5 w-3.5 text-[#E5A93B]" />
                    Copied
                  </>
                ) : (
                  <>
                    <Copy className="h-3.5 w-3.5" />
                    Copy
                  </>
                )}
              </button>
              <button
                type="button"
                onClick={() => downloadSingleFile(active.fileName, active.content)}
                className="inline-flex items-center gap-1.5 rounded-lg border border-[#2D3648] bg-[#181E2B] px-3 py-1.5 text-xs font-medium text-[#E6E9EF] hover:border-[#E5A93B]/60 whitespace-nowrap cursor-pointer"
              >
                <Download className="h-3.5 w-3.5" />
                Save File
              </button>
            </div>
          </div>
          <pre className="max-h-[580px] overflow-auto bg-[#0B0E14] p-5 font-mono text-[12px] leading-relaxed text-[#D7DCE6]">
            <code>{active.content}</code>
          </pre>
        </div>
      </div>

      <p className="text-xs text-[#8A94A6] leading-relaxed">
        Compatibility note: <span className="font-mono text-[#CBD2DE]">SuitColorMod.cs</span> intentionally avoids <span className="font-mono text-[#CBD2DE]">RegisterTypeOptions.LogSuccess</span> and custom MonoBehaviour injection because your <span className="font-mono text-[#CBD2DE]">Latest.log</span> reported a harmless <span className="font-mono text-[#CBD2DE]">set_LogSuccess</span> warning on LemonLoader 0.6.5 Open-Beta (<span className="font-mono text-[#CBD2DE]">net8</span>).
      </p>
    </div>
  );
}
