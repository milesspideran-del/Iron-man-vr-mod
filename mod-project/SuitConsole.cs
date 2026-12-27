using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace IronManColorMod
{
    public enum ColorChannel
    {
        Primary = 0,
        Secondary = 1,
        ArcReactor = 2,
        Repulsor = 3,
        Visor = 4
    }

    // Pure-math 3D VR color console designed for the Garage (or anywhere via the dock button).
    // v1.1.2 performance & crash fix:
    // - Caches a single Material instance per indicator/bar at creation time (zero per-frame r.material calls)
    // - Only writes GPU color properties when a value actually changes
    // - Removes auto-added MeshColliders by string name (zero PhysicsModule dependency)
    // - Never builds during Bootstrap / Splash / Init scenes
    public sealed class SuitConsole
    {
        private sealed class ConsoleButton
        {
            public string Id = string.Empty;
            public GameObject Go = null!;
            public Material? CachedMat;
            public Action OnClick = null!;
        }

        private sealed class ColorIndicator
        {
            public Material? Mat;
            public Color LastColor = new(-1f, -1f, -1f, -1f);
        }

        private readonly SuitColorMod _mod;
        private readonly List<ConsoleButton> _buttons = new();
        private readonly Dictionary<ColorChannel, ColorIndicator> _channelDots = new();
        private readonly List<ColorIndicator> _metallicBars = new();
        private readonly List<ColorIndicator> _smoothnessBars = new();
        private readonly List<ColorIndicator> _emissionBars = new();
        private readonly List<UnityEngine.Object> _ownedAssets = new();

        private GameObject? _root;
        private GameObject? _panelGroup;
        private GameObject? _dockGroup;
        private GameObject? _reticle;
        private GameObject? _dwellBar;
        private Material? _reticleMat;
        private Material? _dwellBarMat;
        private Color _lastReticleColor = new(-1f, -1f, -1f, -1f);
        private Color _lastDwellColor = new(-1f, -1f, -1f, -1f);
        private Shader? _unlitColorShader;
        private Shader? _unlitTexShader;

        private ColorChannel _selectedChannel = ColorChannel.Primary;
        private bool _isOpen;
        private bool _disabledForScene;
        private bool _inGarageScene;
        private string _hoveredId = string.Empty;
        private float _hoverTime;
        private float _clickCooldownUntil;
        private string _currentSceneName = string.Empty;
        private bool _dockedInitially;
        private Transform? _attachedTablet;
        private ColorIndicator? _overrideToggleDot;
        private bool _snapTabletNext;

        public bool IsAttachedToTablet => _attachedTablet != null;

        private static readonly string[] SwatchHexes =
        {
            "#A8261E", "#6E1310", "#D4A244", "#B8860B", "#C8D0DC", "#4B5563", "#1A1E26", "#1E3A5F",
            "#2563EB", "#38BDF8", "#8BE7FF", "#10B981", "#84CC16", "#F59E0B", "#EA580C", "#F3F4F6"
        };

        private struct PresetDef
        {
            public string Label;
            public string Primary;
            public string Secondary;
            public string Arc;
            public string Repulsor;
            public string Visor;
            public float Metallic;
            public float Smoothness;
            public float Emission;
        }

        private static readonly PresetDef[] Presets =
        {
            new() { Label = "MK85", Primary = "#A8261E", Secondary = "#D4A244", Arc = "#8BE7FF", Repulsor = "#A8F0FF", Visor = "#D8FAFF", Metallic = 0.88f, Smoothness = 0.72f, Emission = 3.2f },
            new() { Label = "SUPR", Primary = "#C8D0DC", Secondary = "#7B8799", Arc = "#6AD8FF", Repulsor = "#7BE2FF", Visor = "#B8EEFF", Metallic = 0.98f, Smoothness = 0.92f, Emission = 3.8f },
            new() { Label = "STLH", Primary = "#1E232E", Secondary = "#363E4F", Arc = "#F59E0B", Repulsor = "#FBBF24", Visor = "#FDE68A", Metallic = 0.48f, Smoothness = 0.34f, Emission = 2.8f },
            new() { Label = "WARM", Primary = "#3E4552", Secondary = "#8C94A4", Arc = "#EF4444", Repulsor = "#F87171", Visor = "#FCA5A5", Metallic = 0.76f, Smoothness = 0.48f, Emission = 2.6f },
            new() { Label = "HULK", Primary = "#821D1A", Secondary = "#C99B4E", Arc = "#F0F9FF", Repulsor = "#BAE6FD", Visor = "#FEF3C7", Metallic = 0.82f, Smoothness = 0.58f, Emission = 3.6f },
            new() { Label = "CBLT", Primary = "#22456B", Secondary = "#B8C4D4", Arc = "#38BDF8", Repulsor = "#7DD3FC", Visor = "#E0F2FE", Metallic = 0.91f, Smoothness = 0.78f, Emission = 3.4f }
        };

        public SuitConsole(SuitColorMod mod)
        {
            _mod = mod;
        }

        public void DisableForScene()
        {
            _disabledForScene = true;
            _attachedTablet = null;
            DestroyVisuals();
        }

        public void AttachToDecosTablet(Transform tabletTransform)
        {
            _attachedTablet = tabletTransform;
            _disabledForScene = false;
            _isOpen = true;
            _dockedInitially = true;
            _snapTabletNext = true;
        }

        public void DetachFromDecosTablet()
        {
            _attachedTablet = null;
            if (!_mod.Config.ShowConsoleInGarage)
            {
                _isOpen = false;
                DestroyVisuals();
            }
        }

        public void OnSceneChanged(string sceneName, bool isStartupScene)
        {
            _currentSceneName = sceneName ?? string.Empty;
            _attachedTablet = null;
            _disabledForScene = isStartupScene;
            DestroyVisuals();

            if (_disabledForScene)
                return;

            var cfg = _mod.Config;
            _inGarageScene = MatchesGarageScene(_currentSceneName, cfg.GarageSceneKeywords);
            _isOpen = cfg.ShowConsoleInGarage && (!cfg.ConsoleOnlyInGarage || _inGarageScene);
            _dockedInitially = false;
        }

        public void Update()
        {
            bool allowed = _attachedTablet != null || _mod.Config.ShowConsoleInGarage;
            if (_disabledForScene || !allowed)
            {
                if (_root != null)
                    DestroyVisuals();
                return;
            }

            var cam = GetActiveCamera();
            if (cam == null)
                return;

            if (_root == null || _panelGroup == null || _dockGroup == null)
            {
                DestroyVisuals();
                MelonLogger.Msg($"[SuitConsole] Building CUSTOM DECOS color panel in '{_currentSceneName}'...");
                BuildConsole();
                if (_root == null)
                {
                    _disabledForScene = true;
                    return;
                }
                if (_attachedTablet == null && !_dockedInitially)
                {
                    PositionInFrontOfCamera(cam, 0.95f, -0.05f);
                    _dockedInitially = true;
                }
            }

            if (_attachedTablet != null && _panelGroup != null)
            {
                PositionAboveDecosTablet(cam, _attachedTablet);
            }
            else if (_dockGroup != null && !_isOpen && _mod.Config.ShowConsoleInGarage)
            {
                Vector3 targetPos = cam.transform.position
                                    + cam.transform.forward * 1.15f
                                    - cam.transform.right * 0.42f
                                    + cam.transform.up * 0.24f;
                _dockGroup.transform.position = Vector3.Lerp(_dockGroup.transform.position, targetPos, 0.15f);
                _dockGroup.transform.rotation = Quaternion.LookRotation(_dockGroup.transform.position - cam.transform.position, Vector3.up);
            }

            SyncVisibility();
            if (_isOpen)
            {
                RefreshIndicators();
            }
            UpdateGazeInteraction(cam);
        }

        private void SyncVisibility()
        {
            bool showPanel = _isOpen && (_attachedTablet != null || _mod.Config.ShowConsoleInGarage);
            bool showDock = !_isOpen && _attachedTablet == null && _mod.Config.ShowConsoleInGarage;
            if (_panelGroup != null && _panelGroup.activeSelf != showPanel)
                _panelGroup.SetActive(showPanel);
            if (_dockGroup != null && _dockGroup.activeSelf != showDock)
                _dockGroup.SetActive(showDock);
        }

        private void PositionAboveDecosTablet(Camera cam, Transform tablet)
        {
            if (_panelGroup == null || tablet == null) return;
            Vector3 center = tablet.position;
            float halfH = 0.20f;
            try
            {
                var renderers = tablet.GetComponentsInChildren<Renderer>(false);
                if (renderers != null && renderers.Length > 0)
                {
                    bool hasBounds = false;
                    Bounds combined = new Bounds(tablet.position, Vector3.zero);
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        var r = renderers[i];
                        if (r == null) continue;
                        if (!hasBounds)
                        {
                            combined = r.bounds;
                            hasBounds = true;
                        }
                        else
                        {
                            combined.Encapsulate(r.bounds);
                        }
                    }
                    if (hasBounds)
                    {
                        center = combined.center;
                        halfH = Mathf.Clamp(combined.extents.y, 0.14f, 0.36f);
                    }
                }
            }
            catch
            {
                // Fallback to tablet pivot
            }

            Vector3 panelPos = center + Vector3.up * (halfH + 0.25f);
            Vector3 look = panelPos - cam.transform.position;
            if (look.sqrMagnitude < 0.001f) look = cam.transform.forward;
            _panelGroup.transform.position = _snapTabletNext
                ? panelPos
                : Vector3.Lerp(_panelGroup.transform.position, panelPos, 0.25f);
            _snapTabletNext = false;
            _panelGroup.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
            _panelGroup.transform.localScale = Vector3.one * 0.72f;
        }

        private void BuildConsole()
        {
            _unlitColorShader = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            _unlitTexShader = Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");

            if (_unlitColorShader == null && _unlitTexShader == null)
            {
                MelonLogger.Warning("[SuitConsole] No compatible unlit/default shader found — skipping VR console.");
                return;
            }

            _root = new GameObject("ArmorForge_GarageConsole");
            UnityEngine.Object.DontDestroyOnLoad(_root);

            _panelGroup = new GameObject("PanelGroup");
            _panelGroup.transform.SetParent(_root.transform, false);

            _dockGroup = new GameObject("DockGroup");
            _dockGroup.transform.SetParent(_root.transform, false);

            _buttons.Clear();
            _channelDots.Clear();
            _metallicBars.Clear();
            _smoothnessBars.Clear();
            _emissionBars.Clear();

            CreateQuad(_panelGroup.transform, "Backdrop", new Vector3(0f, -0.02f, 0.008f), new Vector2(0.78f, 0.64f), Hex("#071522", 1f));
            CreateQuad(_panelGroup.transform, "TopAccent", new Vector3(0f, 0.298f, 0.004f), new Vector2(0.78f, 0.008f), Hex("#19A3E8", 1f));
            CreateQuad(_panelGroup.transform, "BottomAccent", new Vector3(0f, -0.338f, 0.004f), new Vector2(0.78f, 0.006f), Hex("#19A3E8", 1f));

            CreateLabel(_panelGroup.transform, "Title", new Vector3(-0.19f, 0.256f, 0f), new Vector2(0.32f, 0.038f), "CUSTOM COLORS", Hex("#E8F6FF", 1f), Hex("#071522", 1f));
            AddLabeledButton(_panelGroup.transform, "btn_toggle_override", new Vector3(0.095f, 0.256f, 0f), new Vector2(0.165f, 0.042f), "MOD ON/OFF", Hex("#0F2A3F", 1f), Hex("#8BE7FF", 1f), () =>
            {
                _mod.SetCustomOverrideEnabled(!_mod.Config.CustomOverrideEnabled);
            });
            var toggleDotMat = CreateQuad(_panelGroup.transform, "override_dot", new Vector3(0.095f, 0.228f, -0.002f), new Vector2(0.155f, 0.009f), Hex("#22C55E", 1f));
            _overrideToggleDot = new ColorIndicator { Mat = toggleDotMat };
            AddLabeledButton(_panelGroup.transform, "btn_hide", new Vector3(0.265f, 0.256f, 0f), new Vector2(0.11f, 0.042f), "HIDE", Hex("#3D1418", 1f), Hex("#FCA5A5", 1f), () =>
            {
                _isOpen = false;
            });

            CreateLabel(_panelGroup.transform, "LblChannel", new Vector3(-0.29f, 0.178f, 0f), new Vector2(0.14f, 0.026f), "CHANNEL", Hex("#8A94A6", 1f), Hex("#0B0E14", 1f));
            (ColorChannel Ch, string Label)[] channels =
            {
                (ColorChannel.Primary, "ARMOR"),
                (ColorChannel.Secondary, "TRIM"),
                (ColorChannel.ArcReactor, "ARC"),
                (ColorChannel.Repulsor, "REPLS"),
                (ColorChannel.Visor, "VISOR")
            };
            for (int i = 0; i < channels.Length; i++)
            {
                var item = channels[i];
                float x = -0.28f + i * 0.14f;
                AddLabeledButton(_panelGroup.transform, $"ch_{item.Ch}", new Vector3(x, 0.142f, 0f), new Vector2(0.128f, 0.046f), item.Label, Hex("#161D2A", 1f), Hex("#E6E9EF", 1f), () =>
                {
                    _selectedChannel = item.Ch;
                });
                var dotMat = CreateQuad(_panelGroup.transform, $"ch_dot_{item.Ch}", new Vector3(x, 0.114f, -0.002f), new Vector2(0.120f, 0.010f), Hex("#333D52", 1f));
                _channelDots[item.Ch] = new ColorIndicator { Mat = dotMat };
            }

            CreateLabel(_panelGroup.transform, "LblSwatches", new Vector3(-0.28f, 0.082f, 0f), new Vector2(0.16f, 0.024f), "SWATCHES", Hex("#8A94A6", 1f), Hex("#0B0E14", 1f));
            for (int i = 0; i < SwatchHexes.Length; i++)
            {
                int row = i / 8;
                int col = i % 8;
                float x = -0.294f + col * 0.084f;
                float y = 0.040f - row * 0.064f;
                string hex = SwatchHexes[i];
                AddColorButton(_panelGroup.transform, $"sw_{i}", new Vector3(x, y, 0f), new Vector2(0.074f, 0.052f), Hex(hex, 1f), () =>
                {
                    ApplyColorToSelectedChannel(hex);
                });
            }

            CreateLabel(_panelGroup.transform, "LblPresets", new Vector3(-0.28f, -0.074f, 0f), new Vector2(0.16f, 0.024f), "PRESETS", Hex("#8A94A6", 1f), Hex("#0B0E14", 1f));
            for (int i = 0; i < Presets.Length; i++)
            {
                var p = Presets[i];
                float x = -0.285f + i * 0.114f;
                AddLabeledButton(_panelGroup.transform, $"pre_{p.Label}", new Vector3(x, -0.116f, 0f), new Vector2(0.104f, 0.046f), p.Label, Hex(p.Primary, 1f), Hex("#FFFFFF", 1f), () =>
                {
                    var cfg = _mod.Config;
                    cfg.PresetName = p.Label;
                    cfg.PrimaryColor = p.Primary;
                    cfg.SecondaryColor = p.Secondary;
                    cfg.ArcReactorColor = p.Arc;
                    cfg.RepulsorColor = p.Repulsor;
                    cfg.VisorColor = p.Visor;
                    cfg.Metallic = p.Metallic;
                    cfg.Smoothness = p.Smoothness;
                    cfg.EmissionIntensity = p.Emission;
                    _mod.ForceApplyAndLog($"Preset -> {p.Label}");
                });
                CreateQuad(_panelGroup.transform, $"pre_trim_{i}", new Vector3(x, -0.143f, -0.002f), new Vector2(0.100f, 0.009f), Hex(p.Secondary, 1f));
            }

            BuildSteppedRow("METAL", -0.180f, _metallicBars, 5, (step) =>
            {
                _mod.Config.Metallic = step / 4f;
                _mod.ForceApplyAndLog($"Metallic -> {_mod.Config.Metallic:F2}");
            });
            BuildSteppedRow("GLOSS", -0.214f, _smoothnessBars, 5, (step) =>
            {
                _mod.Config.Smoothness = step / 4f;
                _mod.ForceApplyAndLog($"Smoothness -> {_mod.Config.Smoothness:F2}");
            });
            BuildSteppedRow("GLOW", -0.248f, _emissionBars, 5, (step) =>
            {
                _mod.Config.EmissionIntensity = 1.0f + step * 1.25f;
                _mod.ForceApplyAndLog($"Glow -> {_mod.Config.EmissionIntensity:F1}x");
            });

            AddLabeledButton(_panelGroup.transform, "btn_save", new Vector3(-0.22f, -0.298f, -0.001f), new Vector2(0.17f, 0.040f), "SAVE JSON", Hex("#1E2E22", 1f), Hex("#86EFAC", 1f), () =>
            {
                _mod.SaveConfig();
            });
            AddLabeledButton(_panelGroup.transform, "btn_dump", new Vector3(0.0f, -0.298f, -0.001f), new Vector2(0.17f, 0.040f), "DUMP MATS", Hex("#1D2433", 1f), Hex("#E5A93B", 1f), () =>
            {
                _mod.DumpCurrentSceneMaterials();
            });
            AddLabeledButton(_panelGroup.transform, "btn_apply", new Vector3(0.22f, -0.298f, -0.001f), new Vector2(0.17f, 0.040f), "REAPPLY", Hex("#1D2433", 1f), Hex("#E6E9EF", 1f), () =>
            {
                _mod.ForceApplyAndLog("Manual reapply");
            });

            AddLabeledButton(_dockGroup.transform, "btn_open_dock", Vector3.zero, new Vector2(0.15f, 0.048f), "COLORS", Hex("#121620", 1f), Hex("#E5A93B", 1f), () =>
            {
                _isOpen = true;
                var c = GetActiveCamera();
                if (c != null) PositionInFrontOfCamera(c, 0.95f, -0.05f);
            }, parentOverride: _dockGroup);

            _reticleMat = CreateQuad(_root.transform, "Reticle", Vector3.zero, new Vector2(0.011f, 0.011f), Hex("#E5A93B", 1f), out _reticle);
            _dwellBarMat = CreateQuad(_root.transform, "DwellBar", Vector3.zero, new Vector2(0.048f, 0.006f), Hex("#E5A93B", 1f), out _dwellBar);
            if (_reticle != null) _reticle.SetActive(false);
            if (_dwellBar != null) _dwellBar.SetActive(false);

            MelonLogger.Msg($"[SuitConsole] Ready ({_buttons.Count} controls) in '{_currentSceneName}'.");
        }

        private void BuildSteppedRow(string label, float y, List<ColorIndicator> store, int steps, Action<int> onStep)
        {
            if (_panelGroup == null) return;
            float baseX = -0.32f;
            float labelW = 0.12f;
            float stepGap = 0.098f;
            float stepW = 0.088f;

            CreateLabel(_panelGroup.transform, $"lbl_{label}", new Vector3(baseX + labelW * 0.5f, y, 0f), new Vector2(labelW, 0.024f), label, Hex("#8A94A6", 1f), Hex("#0B0E14", 1f));
            for (int i = 0; i < steps; i++)
            {
                int idx = i;
                float x = baseX + labelW + 0.068f + i * stepGap;
                var btn = AddColorButton(_panelGroup.transform, $"step_{label}_{i}", new Vector3(x, y, 0f), new Vector2(stepW, 0.024f), Hex("#232A38", 1f), () => onStep(idx));
                store.Add(new ColorIndicator { Mat = btn.CachedMat });
            }
        }

        private void ApplyColorToSelectedChannel(string hex)
        {
            var cfg = _mod.Config;
            switch (_selectedChannel)
            {
                case ColorChannel.Primary:
                    cfg.PrimaryColor = hex;
                    break;
                case ColorChannel.Secondary:
                    cfg.SecondaryColor = hex;
                    break;
                case ColorChannel.ArcReactor:
                    cfg.ArcReactorColor = hex;
                    break;
                case ColorChannel.Repulsor:
                    cfg.RepulsorColor = hex;
                    break;
                case ColorChannel.Visor:
                    cfg.VisorColor = hex;
                    break;
            }
            _mod.ForceApplyAndLog($"{_selectedChannel} -> {hex}");
        }

        private void RefreshIndicators()
        {
            var cfg = _mod.Config;
            foreach (var kv in _channelDots)
            {
                Color c = kv.Key switch
                {
                    ColorChannel.Primary => Hex(cfg.PrimaryColor, 1f),
                    ColorChannel.Secondary => Hex(cfg.SecondaryColor, 1f),
                    ColorChannel.ArcReactor => Hex(cfg.ArcReactorColor, 1f),
                    ColorChannel.Repulsor => Hex(cfg.RepulsorColor, 1f),
                    _ => Hex(cfg.VisorColor, 1f)
                };
                if (kv.Key != _selectedChannel)
                    c = Color.Lerp(c, Hex("#1A2130", 1f), 0.55f);
                UpdateIndicator(kv.Value, c);
            }

            if (_overrideToggleDot != null)
                UpdateIndicator(_overrideToggleDot, cfg.CustomOverrideEnabled ? Hex("#22C55E", 1f) : Hex("#64748B", 1f));

            UpdateStepBar(_metallicBars, Mathf.RoundToInt(Mathf.Clamp01(cfg.Metallic) * 4f));
            UpdateStepBar(_smoothnessBars, Mathf.RoundToInt(Mathf.Clamp01(cfg.Smoothness) * 4f));
            int glowStep = Mathf.Clamp(Mathf.RoundToInt((cfg.EmissionIntensity - 1.0f) / 1.25f), 0, 4);
            UpdateStepBar(_emissionBars, glowStep);
        }

        private static void UpdateIndicator(ColorIndicator ind, Color target)
        {
            if (ind.Mat == null) return;
            if (ColorsEqual(ind.LastColor, target)) return;
            ind.LastColor = target;
            ApplySolidColor(ind.Mat, target);
        }

        private static void UpdateStepBar(List<ColorIndicator> bars, int activeIdx)
        {
            Color on = Hex("#E5A93B", 1f);
            Color off = Hex("#232A38", 1f);
            for (int i = 0; i < bars.Count; i++)
            {
                UpdateIndicator(bars[i], i <= activeIdx ? on : off);
            }
        }

        private void UpdateGazeInteraction(Camera cam)
        {
            Vector3 rayOrigin = cam.transform.position;
            Vector3 rayDir = cam.transform.forward;
            float bestDist = float.MaxValue;
            ConsoleButton? hitBtn = null;
            Vector3 hitPoint = Vector3.zero;

            for (int i = 0; i < _buttons.Count; i++)
            {
                var btn = _buttons[i];
                if (btn.Go == null || !btn.Go.activeInHierarchy)
                    continue;

                if (IntersectButton(rayOrigin, rayDir, btn, out float dist, out Vector3 pt) && dist < bestDist)
                {
                    bestDist = dist;
                    hitBtn = btn;
                    hitPoint = pt;
                }
            }

            if (hitBtn != null)
            {
                if (_reticle != null)
                {
                    if (!_reticle.activeSelf) _reticle.SetActive(true);
                    _reticle.transform.position = hitPoint - rayDir * 0.006f;
                    _reticle.transform.rotation = Quaternion.LookRotation(rayDir, Vector3.up);
                }

                if (_hoveredId == hitBtn.Id)
                {
                    _hoverTime += Time.unscaledDeltaTime;
                }
                else
                {
                    _hoveredId = hitBtn.Id;
                    _hoverTime = 0f;
                }

                float dwellNeeded = Math.Max(0.25f, _mod.Config.GazeClickSeconds);
                float progress = Mathf.Clamp01(_hoverTime / dwellNeeded);

                if (_dwellBar != null)
                {
                    if (!_dwellBar.activeSelf) _dwellBar.SetActive(true);
                    _dwellBar.transform.position = hitPoint - rayDir * 0.007f + cam.transform.up * -0.018f;
                    _dwellBar.transform.rotation = Quaternion.LookRotation(rayDir, Vector3.up);
                    _dwellBar.transform.localScale = new Vector3(0.048f * progress, 0.006f, 1f);
                    Color dColor = progress >= 0.99f ? Color.white : Hex("#E5A93B", 1f);
                    if (_dwellBarMat != null && !ColorsEqual(_lastDwellColor, dColor))
                    {
                        _lastDwellColor = dColor;
                        ApplySolidColor(_dwellBarMat, dColor);
                    }
                }

                if (_reticleMat != null && !ColorsEqual(_lastReticleColor, Color.white))
                {
                    _lastReticleColor = Color.white;
                    ApplySolidColor(_reticleMat, Color.white);
                }

                if (_hoverTime >= dwellNeeded && Time.unscaledTime >= _clickCooldownUntil)
                {
                    _hoverTime = 0f;
                    _clickCooldownUntil = Time.unscaledTime + 0.55f;
                    hitBtn.OnClick?.Invoke();
                }
            }
            else
            {
                _hoveredId = string.Empty;
                _hoverTime = 0f;
                if (_reticle != null && _reticle.activeSelf) _reticle.SetActive(false);
                if (_dwellBar != null && _dwellBar.activeSelf) _dwellBar.SetActive(false);
            }
        }

        private static bool IntersectButton(Vector3 rayOrigin, Vector3 rayDir, ConsoleButton btn, out float dist, out Vector3 worldHit)
        {
            dist = 0f;
            worldHit = Vector3.zero;
            Transform t = btn.Go.transform;
            Vector3 normal = t.forward;
            float denom = Vector3.Dot(normal, rayDir);
            if (Mathf.Abs(denom) < 0.001f)
                return false;

            float d = Vector3.Dot(t.position - rayOrigin, normal) / denom;
            if (d < 0.1f || d > 3.5f)
                return false;

            Vector3 p = rayOrigin + rayDir * d;
            Vector3 local = t.InverseTransformPoint(p);
            if (Mathf.Abs(local.x) <= 0.52f && Mathf.Abs(local.y) <= 0.52f)
            {
                dist = d;
                worldHit = p;
                return true;
            }
            return false;
        }

        private void PositionInFrontOfCamera(Camera cam, float distance, float verticalOffset)
        {
            if (_panelGroup == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 pos = cam.transform.position + fwd * distance + Vector3.up * verticalOffset;
            _panelGroup.transform.position = pos;
            _panelGroup.transform.rotation = Quaternion.LookRotation(pos - cam.transform.position, Vector3.up);
        }

        private static GameObject CreateSafeQuad(Transform parent, string name, Vector3 localPos, Vector2 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            var col = go.GetComponent("MeshCollider");
            if (col != null)
                UnityEngine.Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            return go;
        }

        private ConsoleButton AddColorButton(Transform parent, string id, Vector3 localPos, Vector2 size, Color color, Action onClick)
        {
            var mat = CreateQuad(parent, id, localPos, size, color, out GameObject go);
            var btn = new ConsoleButton
            {
                Id = id,
                Go = go,
                CachedMat = mat,
                OnClick = onClick
            };
            _buttons.Add(btn);
            return btn;
        }

        private ConsoleButton AddLabeledButton(Transform parent, string id, Vector3 localPos, Vector2 size, string text, Color bg, Color fg, Action onClick, GameObject? parentOverride = null)
        {
            Transform targetParent = parentOverride != null ? parentOverride.transform : parent;
            var go = CreateSafeQuad(targetParent, id, localPos, size);
            var rend = go.GetComponent<Renderer>();
            int texW = Math.Max(40, text.Length * 6 + 6);
            Texture2D tex = RenderLabelTexture(text, bg, fg, texW, 11);
            _ownedAssets.Add(tex);
            var mat = ApplyTexture(rend, tex);

            var btn = new ConsoleButton
            {
                Id = id,
                Go = go,
                CachedMat = mat,
                OnClick = onClick
            };
            _buttons.Add(btn);
            return btn;
        }

        private Material? CreateQuad(Transform parent, string name, Vector3 localPos, Vector2 size, Color color)
        {
            return CreateQuad(parent, name, localPos, size, color, out _);
        }

        private Material? CreateQuad(Transform parent, string name, Vector3 localPos, Vector2 size, Color color, out GameObject go)
        {
            go = CreateSafeQuad(parent, name, localPos, size);
            var rend = go.GetComponent<Renderer>();
            if (rend == null || _unlitColorShader == null) return null;
            var mat = new Material(_unlitColorShader);
            _ownedAssets.Add(mat);
            ApplySolidColor(mat, color);
            rend.sharedMaterial = mat;
            return mat;
        }

        private void CreateLabel(Transform parent, string name, Vector3 localPos, Vector2 size, string text, Color fg, Color bg)
        {
            var go = CreateSafeQuad(parent, name, localPos, size);
            int texW = Math.Max(40, text.Length * 6 + 6);
            Texture2D tex = RenderLabelTexture(text, bg, fg, texW, 11);
            _ownedAssets.Add(tex);
            ApplyTexture(go.GetComponent<Renderer>(), tex);
        }

        private static void ApplySolidColor(Material mat, Color color)
        {
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        }

        private Material? ApplyTexture(Renderer r, Texture2D tex)
        {
            if (r == null || _unlitTexShader == null) return null;
            var mat = new Material(_unlitTexShader);
            _ownedAssets.Add(mat);
            mat.mainTexture = tex;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            r.sharedMaterial = mat;
            return mat;
        }

        private static bool ColorsEqual(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.005f &&
                   Mathf.Abs(a.g - b.g) < 0.005f &&
                   Mathf.Abs(a.b - b.b) < 0.005f;
        }

        private static Camera? GetActiveCamera()
        {
            try
            {
                Camera? cam = Camera.main;
                if (cam != null && cam.isActiveAndEnabled) return cam;
                var all = Camera.allCameras;
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i] != null && all[i].isActiveAndEnabled)
                            return all[i];
                    }
                }
            }
            catch { }
            return null;
        }

        private static bool MatchesGarageScene(string sceneName, string[]? keywords)
        {
            if (string.IsNullOrEmpty(sceneName) || keywords == null || keywords.Length == 0)
                return false;
            for (int i = 0; i < keywords.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(keywords[i]) &&
                    sceneName.IndexOf(keywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private void DestroyVisuals()
        {
            if (_root != null)
            {
                try { UnityEngine.Object.Destroy(_root); } catch { }
                _root = null;
            }
            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] != null)
                {
                    try { UnityEngine.Object.Destroy(_ownedAssets[i]); } catch { }
                }
            }
            _ownedAssets.Clear();
            _panelGroup = null;
            _dockGroup = null;
            _reticle = null;
            _dwellBar = null;
            _reticleMat = null;
            _dwellBarMat = null;
            _buttons.Clear();
            _channelDots.Clear();
            _metallicBars.Clear();
            _smoothnessBars.Clear();
            _emissionBars.Clear();
        }

        private static Color Hex(string hex, float alpha)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                c.a = alpha;
                return c;
            }
            return new Color(1f, 1f, 1f, alpha);
        }

        private static readonly Dictionary<char, string[]> GlyphMap = new()
        {
            ['A'] = new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            ['B'] = new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." },
            ['C'] = new[] { ".####", "#....", "#....", "#....", "#....", "#....", ".####" },
            ['D'] = new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." },
            ['E'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" },
            ['F'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." },
            ['G'] = new[] { ".####", "#....", "#....", "#..##", "#...#", "#...#", ".###." },
            ['H'] = new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            ['I'] = new[] { ".###.", "..#..", "..#..", "..#..", "..#..", "..#..", ".###." },
            ['J'] = new[] { "..###", "...#.", "...#.", "...#.", "#..#.", "#..#.", ".##.." },
            ['K'] = new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" },
            ['L'] = new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" },
            ['M'] = new[] { "#...#", "##.##", "#.#.#", "#...#", "#...#", "#...#", "#...#" },
            ['N'] = new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" },
            ['O'] = new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
            ['P'] = new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." },
            ['Q'] = new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" },
            ['R'] = new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" },
            ['S'] = new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." },
            ['T'] = new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." },
            ['U'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
            ['V'] = new[] { "#...#", "#...#", "#...#", "#...#", ".#.#.", ".#.#.", "..#.." },
            ['W'] = new[] { "#...#", "#...#", "#...#", "#...#", "#.#.#", "##.##", "#...#" },
            ['X'] = new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" },
            ['Y'] = new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." },
            ['Z'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" },
            ['0'] = new[] { ".###.", "#..##", "#.#.#", "#.#.#", "##..#", "#...#", ".###." },
            ['1'] = new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." },
            ['2'] = new[] { ".###.", "#...#", "....#", "..##.", ".#...", "#....", "#####" },
            ['3'] = new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." },
            ['4'] = new[] { "#...#", "#...#", "#...#", "#####", "....#", "....#", "....#" },
            ['5'] = new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." },
            ['6'] = new[] { ".###.", "#....", "####.", "#...#", "#...#", "#...#", ".###." },
            ['7'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." },
            ['8'] = new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." },
            ['9'] = new[] { ".###.", "#...#", "#...#", ".####", "....#", "....#", ".###." },
            [' '] = new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." },
            ['-'] = new[] { ".....", ".....", ".....", "#####", ".....", ".....", "....." }
        };

        private static Texture2D RenderLabelTexture(string text, Color bg, Color fg, int width, int height)
        {
            text = (text ?? string.Empty).ToUpperInvariant();
            var tex = new Texture2D(width, height);
            tex.filterMode = FilterMode.Point;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    tex.SetPixel(x, y, bg);
            }

            int charAdvance = 6;
            int totalW = Math.Max(0, text.Length * charAdvance - 1);
            int startX = Math.Max(1, (width - totalW) / 2);
            int startY = Math.Max(1, (height - 7) / 2);

            for (int cIdx = 0; cIdx < text.Length; cIdx++)
            {
                char ch = text[cIdx];
                if (!GlyphMap.TryGetValue(ch, out string[]? glyph))
                    glyph = GlyphMap[' '];

                int ox = startX + cIdx * charAdvance;
                for (int row = 0; row < 7; row++)
                {
                    string line = glyph[6 - row];
                    for (int col = 0; col < 5; col++)
                    {
                        if (line[col] != '#') continue;
                        int px = ox + col;
                        int py = startY + row;
                        if (px >= 0 && px < width && py >= 0 && py < height)
                            tex.SetPixel(px, py, fg);
                    }
                }
            }

            tex.Apply();
            return tex;
        }
    }
}
