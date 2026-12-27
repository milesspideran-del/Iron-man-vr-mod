import { Download } from 'lucide-react';
import { CHECKPOINT_SPECS } from '../lib/modData';

interface BuildGuideViewProps {
  onDownloadZip: () => void;
}

const STEPS = [
  {
    number: '01',
    title: 'Sync this repository to your GitHub account',
    body: 'Use the GitHub button in the chat panel above to push this workspace (including mod-project/ and .github/workflows/build-mod.yml) straight into your own private GitHub repository.',
  },
  {
    number: '02',
    title: 'Upload your Quest reference DLLs into mod-project/libs/',
    body: 'In Cx File Explorer on your Quest, zip the Il2CppAssemblies folder and the net8 folder from Main storage/MelonLoader/com.camouflaj.salmon/MelonLoader/, then upload Il2CppAssemblies.zip and net8.zip to mod-project/libs/ on GitHub.',
  },
  {
    number: '03',
    title: 'Run the Build Iron Man VR Color Mod action',
    body: 'Open the Actions tab on your private GitHub repo, select Build Iron Man VR Color Mod, and tap Run workflow. GitHub compiles IronManColorMod.dll using .NET 8 and uploads it as a downloadable zip artifact.',
  },
  {
    number: '04',
    title: 'Copy the compiled mod and config onto your Quest',
    body: 'Extract the artifact in Cx File Explorer, place IronManColorMod.dll inside Main storage/MelonLoader/com.camouflaj.salmon/Mods/, and place IronManColorMod.json inside Main storage/MelonLoader/com.camouflaj.salmon/UserData/.',
  },
  {
    number: '05',
    title: 'Launch the game and refine material keywords',
    body: 'Boot Marvel’s Iron Man VR once. It writes real renderer and material names to MelonLoader/SuitDump.txt. Drop SuitDump.txt into the Inspector tab here to fine-tune keywords, then update IronManColorMod.json anytime—no recompile needed.',
  },
];

export function BuildGuideView({ onDownloadZip }: BuildGuideViewProps) {
  return (
    <div className="space-y-10">
      <div className="flex flex-col md:flex-row md:items-end md:justify-between gap-4">
        <div className="max-w-2xl">
          <h1 className="font-display text-2xl sm:text-3xl font-semibold tracking-tight text-white [text-wrap:balance]">
            Zero-PC GitHub Build and Quest Checklist
          </h1>
          <p className="mt-2 text-sm text-[#98A2B3] leading-relaxed">
            Everything needed to compile and install your custom C# mod using only your Meta Quest browser and GitHub Actions—no PC and no aShell required.
          </p>
        </div>

        <button
          type="button"
          onClick={onDownloadZip}
          className="self-start md:self-auto inline-flex items-center gap-2 rounded-lg border border-[#2D3648] bg-[#121620] px-4 py-2.5 text-sm font-medium text-[#E6E9EF] hover:border-[#E5A93B] transition-colors whitespace-nowrap shrink-0 cursor-pointer"
        >
          <Download className="h-4 w-4 text-[#E5A93B]" />
          Download Project ZIP
        </button>
      </div>

      {/* Ordered Checklist */}
      <div className="rounded-xl border border-[#232A38] bg-[#121620] divide-y divide-[#1C2230]">
        {STEPS.map((step) => (
          <div key={step.number} className="grid grid-cols-1 md:grid-cols-12 gap-3 p-5 sm:p-6">
            <div className="md:col-span-1 font-mono text-sm font-semibold text-[#E5A93B] tabular-nums">
              {step.number}
            </div>
            <div className="md:col-span-11">
              <h2 className="text-base font-semibold text-white">{step.title}</h2>
              <p className="mt-1.5 text-sm text-[#98A2B3] leading-relaxed max-w-3xl">{step.body}</p>
            </div>
          </div>
        ))}
      </div>

      {/* Checkpoint Reference */}
      <div className="space-y-4">
        <div>
          <h2 className="font-display text-xl font-semibold text-white">Saved Project Checkpoint</h2>
          <p className="mt-1 text-xs text-[#8A94A6]">
            Verified paths and engine details from your Quest 3S session.
          </p>
        </div>

        <div className="rounded-xl border border-[#232A38] bg-[#121620] overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead className="border-b border-[#232A38] text-[#8A94A6]">
              <tr>
                <th className="py-3 px-4 font-medium">Item</th>
                <th className="py-3 px-4 font-medium">Value</th>
                <th className="py-3 px-4 font-medium">Notes</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#1C2230]">
              {CHECKPOINT_SPECS.map((entry) => (
                <tr key={entry.label}>
                  <td className="py-3 px-4 font-medium text-[#CBD2DE] whitespace-nowrap">{entry.label}</td>
                  <td className="py-3 px-4 font-mono text-[#E6E9EF] whitespace-nowrap">{entry.value}</td>
                  <td className="py-3 px-4 text-[#8A94A6]">{entry.notes}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
