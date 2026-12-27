#!/usr/bin/env bash
set -euo pipefail

# Exact DLL inspector for GitHub Codespaces (.NET 8) — no guessing class names.
# Usage:
#   ./mod-project/scripts/inspect_assemblies.sh
#   ./mod-project/scripts/inspect_assemblies.sh --type Full.Namespace.ClassName [DllName.dll]

LIBS_DIR="mod-project/libs"
ASM_DIR="$LIBS_DIR/Il2CppAssemblies"
NET8_DIR="$LIBS_DIR/net8"
OUT_FILE="suit_symbols.txt"

# 1. Auto-extract zip uploads if present
if [ ! -d "$ASM_DIR" ] && [ -f "$LIBS_DIR/Il2CppAssemblies.zip" ]; then
  mkdir -p "$ASM_DIR"
  unzip -o -q "$LIBS_DIR/Il2CppAssemblies.zip" -d "$ASM_DIR"
fi

if [ ! -d "$NET8_DIR" ] && [ -f "$LIBS_DIR/net8.zip" ]; then
  mkdir -p "$NET8_DIR"
  unzip -o -q "$LIBS_DIR/net8.zip" -d "$NET8_DIR"
fi

# Flatten one nested folder level if Cx File Explorer zipped the parent folder name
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

# 2. Ensure ilspycmd is available for exact C# type/member inspection
if ! command -v ilspycmd >/dev/null 2>&1; then
  if [ -x "$HOME/.dotnet/tools/ilspycmd" ]; then
    export PATH="$PATH:$HOME/.dotnet/tools"
  elif command -v dotnet >/dev/null 2>&1; then
    echo "Installing ilspycmd..."
    dotnet tool install --global ilspycmd >/dev/null 2>&1 || true
    export PATH="$PATH:$HOME/.dotnet/tools"
  fi
fi

# 3. Single-type decompile mode: ./inspect_assemblies.sh --type Namespace.Type [DllFile]
if [ "${1:-}" = "--type" ]; then
  TARGET_TYPE="${2:?Provide a full type name, e.g. --type Salmon.SuitController}"
  TARGET_DLL="${3:-Assembly-CSharp.dll}"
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

# 4. Full assembly & suit/color/material type scan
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
echo "Preview (first 60 lines):"
head -n 60 "$OUT_FILE"
