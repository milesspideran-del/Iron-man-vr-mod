import JSZip from 'jszip';

export type SymbolCategory = 'suit' | 'material' | 'color' | 'type';

export interface ScannedSymbol {
  name: string;
  source: string;
  category: SymbolCategory;
  count: number;
}

const KEYWORD_PATTERN =
  /(suit|armour|armor|helmet|gauntlet|glove|torso|chest|pauldron|arc.?reactor|repulsor|thruster|visor|material|shader|colour|color|palette|albedo|emiss|metallic|smoothness|gloss|roughness|tint|cosmetic|skin|pawn|salmon|darkwind|devmenu|developer|mesh|renderer)/i;

const IDENT_PATTERN = /[A-Za-z_][A-Za-z0-9_.]{3,64}/g;

function classifySymbol(name: string): SymbolCategory {
  if (/(material|shader|albedo|metallic|smoothness|gloss|roughness|renderer|mesh)/i.test(name)) {
    return 'material';
  }
  if (/(color|colour|tint|emiss|glow|palette|arc.?reactor|repulsor|thruster|visor|eye|optic)/i.test(name)) {
    return 'color';
  }
  if (/(suit|armour|armor|helmet|gauntlet|glove|torso|chest|pauldron|skin|cosmetic)/i.test(name)) {
    return 'suit';
  }
  return 'type';
}

function extractFromBytes(bytes: Uint8Array, source: string, results: Map<string, ScannedSymbol>): void {
  // Decode ASCII runs cleanly from binary IL metadata without loading entire multi-MB strings into regex
  const decoder = new TextDecoder('latin1');
  const chunkSize = 512 * 1024;
  for (let offset = 0; offset < bytes.length; offset += chunkSize) {
    const slice = bytes.subarray(offset, Math.min(bytes.length, offset + chunkSize + 128));
    const text = decoder.decode(slice);
    IDENT_PATTERN.lastIndex = 0;
    let match: RegExpExecArray | null;
    while ((match = IDENT_PATTERN.exec(text)) !== null) {
      const token = match[0];
      if (token.length < 4 || token.length > 64) continue;
      if (!KEYWORD_PATTERN.test(token)) continue;
      // Filter noisy base names
      if (/^(System\.|Microsoft\.|UnityEngine\.Internal|mscorlib)/i.test(token)) continue;

      const key = `${source}::${token.toLowerCase()}`;
      const existing = results.get(key);
      if (existing) {
        existing.count += 1;
      } else {
        results.set(key, {
          name: token,
          source,
          category: classifySymbol(token),
          count: 1,
        });
      }
    }
  }
}

export async function scanFiles(files: FileList | File[]): Promise<{
  symbols: ScannedSymbol[];
  fileNames: string[];
  totalBytes: number;
}> {
  const results = new Map<string, ScannedSymbol>();
  const fileNames: string[] = [];
  let totalBytes = 0;

  for (const file of Array.from(files)) {
    totalBytes += file.size;
    const lower = file.name.toLowerCase();

    if (lower.endsWith('.zip')) {
      const zip = await JSZip.loadAsync(await file.arrayBuffer());
      const entries = Object.values(zip.files).filter(
        (entry) => !entry.dir && /\.(dll|txt|log|json)$/i.test(entry.name)
      );
      for (const entry of entries) {
        const shortName = entry.name.split('/').pop() || entry.name;
        if (/^(System|Microsoft|Mono|mscorlib|netstandard)\./i.test(shortName)) {
          continue;
        }
        fileNames.push(shortName);
        const bytes = await entry.async('uint8array');
        extractFromBytes(bytes, shortName, results);
      }
    } else if (lower.endsWith('.txt') || lower.endsWith('.log') || lower.endsWith('.json')) {
      fileNames.push(file.name);
      const text = await file.text();
      const lines = text.split(/\r?\n/);
      for (const line of lines) {
        const trimmed = line.trim();
        if (!trimmed || trimmed.startsWith('#')) continue;
        // Support SuitDump.txt rows ("obj | mat | shader")
        const parts = trimmed.split('|').map((p) => p.trim()).filter(Boolean);
        for (const part of parts) {
          const key = `${file.name}::${part.toLowerCase()}`;
          const existing = results.get(key);
          if (existing) {
            existing.count += 1;
          } else {
            results.set(key, {
              name: part,
              source: file.name,
              category: classifySymbol(part),
              count: 1,
            });
          }
        }
      }
    } else {
      fileNames.push(file.name);
      const bytes = new Uint8Array(await file.arrayBuffer());
      extractFromBytes(bytes, file.name, results);
    }
  }

  const symbols = Array.from(results.values())
    .sort((a, b) => {
      const order: Record<SymbolCategory, number> = { suit: 0, material: 1, color: 2, type: 3 };
      if (order[a.category] !== order[b.category]) return order[a.category] - order[b.category];
      if (b.count !== a.count) return b.count - a.count;
      return a.name.localeCompare(b.name);
    })
    .slice(0, 600);

  return { symbols, fileNames, totalBytes };
}

export function scanPastedText(raw: string): ScannedSymbol[] {
  const results = new Map<string, ScannedSymbol>();
  const lines = raw.split(/\r?\n/);
  for (const line of lines) {
    const trimmed = line.trim();
    if (!trimmed || trimmed.startsWith('#')) continue;
    const parts = trimmed.split('|').map((p) => p.trim()).filter(Boolean);
    for (const part of parts) {
      const key = `pasted::${part.toLowerCase()}`;
      const existing = results.get(key);
      if (existing) {
        existing.count += 1;
      } else {
        results.set(key, {
          name: part,
          source: 'Pasted dump',
          category: classifySymbol(part),
          count: 1,
        });
      }
    }
  }
  return Array.from(results.values()).slice(0, 500);
}
