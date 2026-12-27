# Iron Man VR Custom Suit Color Mod (LemonLoader 0.6.5 net8)

Target: `com.camouflaj.salmon` (`v0.2.1-443305`, Unity `2021.2.19f1`, IL2CPP `arm64-v8a`)

## Quick Build on GitHub (No PC Needed)

1. From your Quest (**Cx File Explorer**), zip these two folders inside `Main storage/MelonLoader/com.camouflaj.salmon/MelonLoader/`:
   - `Il2CppAssemblies` -> `Il2CppAssemblies.zip`
   - `net8` -> `net8.zip`
2. Upload both zips (or extracted folders) into `mod-project/libs/` in your **private** GitHub repository.
3. Open the **Actions** tab on GitHub and run **Build Iron Man VR Color Mod**.
4. Download the `IronManColorMod-Quest-net8` artifact from your Quest browser.
5. Copy:
   - `IronManColorMod.dll` -> `Main storage/MelonLoader/com.camouflaj.salmon/Mods/`
   - `IronManColorMod.json` -> `Main storage/MelonLoader/com.camouflaj.salmon/UserData/`
6. Launch *Marvel's Iron Man VR*. Edit `IronManColorMod.json` anytime to hot-reload colors without recompiling.
