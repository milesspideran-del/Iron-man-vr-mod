using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace IronManColorMod
{
    public enum ColorChannel
    {
        Torso = 0,
        Helmet = 1,
        LeftArm = 2,
        RightArm = 3,
        LeftGauntlet = 4,
        RightGauntlet = 5,
        LeftLeg = 6,
        RightLeg = 7,
        Trim = 8,
        Lights = 9,
        ArcReactor = 10,
        Repulsor = 11,
        Visor = 12,
        Legs = 13,
        Arms = 14,
        Undersuit = 15
    }

    // Pure-math 3D VR "Armour Design Center" console attached above the native CUSTOM DECOS tablet.
    // v1.8.5:
    // - Clean 6x2 Suit Parts grid matching Iron Man VR's real separate Manta/Lit/Paint materials
    //   (TORSO, HELMET, L ARM, R ARM, L GNT, R GNT, LEGS, GREEBL, LIGHTS, ARC, VISOR, MODE).
    // - Live-updating MOD: ON/OFF and SOLID/TINT button labels (pre-rendered once, zero per-frame allocations).
    // - Recalibrated GLOW steps (0.8x–4.0x) matching un-blown-out chromatic _EmissionColor + _EmissionWeight.
    // - Single cached Material per indicator/bar and auto-removed MeshColliders (zero PhysicsModule dependency).
    public sealed class SuitConsole
    {
        private sealed class ConsoleButton
        {
            public string Id = string.Empty;
            public GameObject Go = null!;
            public Transform Tf = null!;
            public Material? CachedMat;
            public bool IsDock;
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
        private readonly Dictionary<ColorChannel, ColorIndicator> _channelBorders = new();
        private readonly Dictionary<string, ColorIndicator> _coreBorders = new(StringComparer.OrdinalIgnoreCase);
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

        private ColorChannel _selectedChannel = ColorChannel.Torso;
        private bool _isOpen;
        private bool _disabledForScene;
        private bool _inGarageScene;
        private string _hoveredId = string.Empty;
        private string _lastClickedId = string.Empty;
        private float _hoverTime;
        private float _clickCooldownUntil;
        private float _sameBtnCooldownUntil;
        private float _flashUntil;
        private ColorIndicator? _saveTrim;
        private ColorIndicator? _dumpTrim;
        private ColorIndicator? _testTrim;
        private string _currentSceneName = string.Empty;
        private bool _dockedInitially;
        private Transform? _attachedTablet;
        private Transform? _cachedBoundsTablet;
        private Vector3 _cachedTabletOffset;
        private float _cachedTabletHalfH = 0.20f;
        private Vector3 _lastTabletPos;
        private string _lastIndicatorSig = string.Empty;
        private ColorIndicator? _overrideToggleDot;
        private ColorIndicator? _modeDot;
        private ColorIndicator? _activeColorPreview;
        private Material? _overrideBtnMat;
        private Material? _modeBtnMat;
        private Texture2D? _texModOn;
        private Texture2D? _texModOff;
        private Texture2D? _texModeSolid;
        private Texture2D? _texModeTint;
        private bool _snapTabletNext;

        public bool IsAttachedToTablet => _attachedTablet != null;

        // 6 columns x 8 rows (48 swatches) inspired by the Iron Man Armour Design Center colour gamut
        private static readonly string[] SwatchHexes =
        {
            // Row 0
            "#0E9B72", "#2896CA", "#3B79C4", "#7C73C0", "#D9B4C7", "#F3C69F",
            // Row 1
            "#00B58E", "#0095E2", "#2563B8", "#6D4AA8", "#E495C4", "#F5B78E",
            // Row 2
            "#0B8A5B", "#0076C4", "#1E40AF", "#9333EA", "#EC4899", "#F97316",
            // Row 3
            "#125C43", "#165A8A", "#312E81", "#BE185D", "#F43F5E", "#FB923C",
            // Row 4
            "#22C55E", "#38BDF8", "#60A5FA", "#DC2626", "#EF4444", "#FACC15",
            // Row 5
            "#84CC16", "#06B6D4", "#8B5CF6", "#A8261E", "#E11D48", "#F59E0B",
            // Row 6
            "#4D7C0F", "#0E7490", "#581C87", "#7F1D1D", "#B45309", "#D4A244",
            // Row 7 (Neutrals & Metallics)
            "#111827", "#262D3A", "#4B5563", "#8C96A6", "#CBD5E1", "#F8FAFC"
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
            new() { Label = "MK85", Primary = "#A8261E", Secondary = "#D4A244", Arc = "#38BDF8", Repulsor = "#7DD3FC", Visor = "#BAE6FD", Metallic = 0.88f, Smoothness = 0.72f, Emission = 2.4f },
            new() { Label = "SUPR", Primary = "#C8D0DC", Secondary = "#7B8799", Arc = "#38BDF8", Repulsor = "#7DD3FC", Visor = "#BAE6FD", Metallic = 0.98f, Smoothness = 0.92f, Emission = 2.4f },
            new() { Label = "STLH", Primary = "#1E232E", Secondary = "#363E4F", Arc = "#F59E0B", Repulsor = "#FBBF24", Visor = "#FDE68A", Metallic = 0.48f, Smoothness = 0.34f, Emission = 2.4f },
            new() { Label = "WARM", Primary = "#3E4552", Secondary = "#8C94A4", Arc = "#EF4444", Repulsor = "#F87171", Visor = "#FCA5A5", Metallic = 0.76f, Smoothness = 0.48f, Emission = 2.4f },
            new() { Label = "HULK", Primary = "#821D1A", Secondary = "#C99B4E", Arc = "#60A5FA", Repulsor = "#93C5FD", Visor = "#FDE68A", Metallic = 0.82f, Smoothness = 0.58f, Emission = 3.2f },
            new() { Label = "CBLT", Primary = "#22456B", Secondary = "#B8C4D4", Arc = "#38BDF8", Repulsor = "#7DD3FC", Visor = "#E0F2FE", Metallic = 0.91f, Smoothness = 0.78f, Emission = 2.4f }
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
            _cachedBoundsTablet = null;
            _lastIndicatorSig = string.Empty;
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
                MelonLogger.Msg($"[SuitConsole] Building Armour Design Center in '{_currentSceneName}'...");
                BuildConsole();
                if (_root == null)
                {
                    _disabledForScene = true;
                    return;
                }
                if (_attachedTablet == null && !_dockedInitially)
                {
                    PositionInFrontOfCamera(cam, 1.30f, 0.0f);
                    _dockedInitially = true;
                }
            }

            if (_attachedTablet != null)
            {
                if (_isOpen && _panelGroup != null)
                    PositionAboveDecosTablet(cam, _attachedTablet, _panelGroup.transform, 0.42f, 1.05f, 0.26f);
                else if (!_isOpen && _dockGroup != null)
                    PositionAboveDecosTablet(cam, _attachedTablet, _dockGroup.transform, 0.10f, 1.05f, 0.16f);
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
            bool showDock = !_isOpen && (_attachedTablet != null || _mod.Config.ShowConsoleInGarage);
            if (_panelGroup != null && _panelGroup.activeSelf != showPanel)
                _panelGroup.SetActive(showPanel);
            if (_dockGroup != null && _dockGroup.activeSelf != showDock)
                _dockGroup.SetActive(showDock);
        }

        private void PositionAboveDecosTablet(Camera cam, Transform tablet, Transform targetTf, float extraY, float scale, float pushBack = 0f)
        {
            if (targetTf == null || tablet == null) return;
            Vector3 tabletPos = tablet.position;

            // Compute combined renderer bounds ONCE per tablet (eliminates GetComponentsInChildren 90x/sec!)
            if (_cachedBoundsTablet != tablet || (tabletPos - _lastTabletPos).sqrMagnitude > 0.0004f)
            {
                bool needFullBounds = _cachedBoundsTablet != tablet;
                if (needFullBounds)
                {
                    Vector3 center = tabletPos;
                    float halfH = 0.20f;
                    try
                    {
                        var renderers = tablet.GetComponentsInChildren<Renderer>(false);
                        if (renderers != null && renderers.Length > 0)
                        {
                            bool hasBounds = false;
                            Bounds combined = new Bounds(tabletPos, Vector3.zero);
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
                    catch { }
                    _cachedBoundsTablet = tablet;
                    _cachedTabletOffset = center - tabletPos;
                    _cachedTabletHalfH = halfH;
                }
                _lastTabletPos = tabletPos;
            }

            Vector3 panelPos = tabletPos + _cachedTabletOffset + Vector3.up * (_cachedTabletHalfH + extraY);
            if (pushBack > 0.001f)
            {
                Vector3 away = panelPos - cam.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.001f)
                    panelPos += away.normalized * pushBack;
            }
            Vector3 look = panelPos - cam.transform.position;
            if (look.sqrMagnitude < 0.001f) look = cam.transform.forward;

            if (_snapTabletNext)
            {
                targetTf.position = panelPos;
                targetTf.rotation = Quaternion.LookRotation(look, Vector3.up);
                targetTf.localScale = Vector3.one * scale;
                _snapTabletNext = false;
            }
            else
            {
                if ((targetTf.position - panelPos).sqrMagnitude > 0.000004f)
                    targetTf.position = Vector3.Lerp(targetTf.position, panelPos, 0.25f);
                Quaternion targetRot = Quaternion.LookRotation(look, Vector3.up);
                if (Quaternion.Angle(targetTf.rotation, targetRot) > 0.15f)
                    targetTf.rotation = targetRot;
                if (Mathf.Abs(targetTf.localScale.x - scale) > 0.005f)
                    targetTf.localScale = Vector3.one * scale;
            }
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
            MelonLogger.Msg($"[SuitConsole] Shaders: color='{_unlitColorShader?.name}' tex='{_unlitTexShader?.name}'");

            _root = new GameObject("ArmorForge_GarageConsole");
            UnityEngine.Object.DontDestroyOnLoad(_root);

            _panelGroup = new GameObject("PanelGroup");
            _panelGroup.transform.SetParent(_root.transform, false);

            _dockGroup = new GameObject("DockGroup");
            _dockGroup.transform.SetParent(_root.transform, false);

            _buttons.Clear();
            _channelDots.Clear();
            _channelBorders.Clear();
            _coreBorders.Clear();
            _metallicBars.Clear();
            _smoothnessBars.Clear();
            _emissionBars.Clear();

            // Outer brushed-steel chassis (layer 0) + dark recessed screen (layer 1)
            CreateQuad(_panelGroup.transform, "SteelFrame", new Vector3(0f, 0f, 0.030f), new Vector2(0.88f, 0.74f), Hex("#2D3944", 1f), 0);
            CreateQuad(_panelGroup.transform, "InnerScreen", new Vector3(0f, 0f, 0.024f), new Vector2(0.84f, 0.70f), Hex("#090F17", 1f), 1);

            // Header bar (layer 2) + gold accent rule (layer 3)
            CreateQuad(_panelGroup.transform, "HeaderBar", new Vector3(0f, 0.312f, 0.018f), new Vector2(0.84f, 0.076f), Hex("#1A232D", 1f), 2);
            CreateQuad(_panelGroup.transform, "TopGoldRule", new Vector3(0f, 0.273f, 0.012f), new Vector2(0.84f, 0.006f), Hex("#D9A441", 1f), 3);

            CreateLabel(_panelGroup.transform, "Title", new Vector3(-0.175f, 0.314f, 0.004f), new Vector2(0.44f, 0.036f), "ARMOUR DESIGN CENTER", Hex("#E8B955", 1f), Hex("#1A232D", 1f), 4);
            _texModOn = RenderLabelTexture("MOD: ON", Hex("#0F2E22", 1f), Hex("#86EFAC", 1f), 58, 11);
            _texModOff = RenderLabelTexture("MOD: OFF", Hex("#3B1418", 1f), Hex("#FCA5A5", 1f), 58, 11);
            _ownedAssets.Add(_texModOn);
            _ownedAssets.Add(_texModOff);

            var modBtn = AddLabeledButton(_panelGroup.transform, "btn_toggle_override", new Vector3(0.175f, 0.316f, 0.004f), new Vector2(0.175f, 0.042f), "MOD: ON", Hex("#0F2E22", 1f), Hex("#86EFAC", 1f), () =>
            {
                _mod.SetCustomOverrideEnabled(!_mod.Config.CustomOverrideEnabled);
            }, layer: 4);
            _overrideBtnMat = modBtn.CachedMat;
            var toggleDotMat = CreateQuad(_panelGroup.transform, "override_dot", new Vector3(0.175f, 0.289f, 0f), new Vector2(0.165f, 0.008f), Hex("#22C55E", 1f), 5);
            _overrideToggleDot = new ColorIndicator { Mat = toggleDotMat };
            AddLabeledButton(_panelGroup.transform, "btn_hide", new Vector3(0.340f, 0.316f, 0.004f), new Vector2(0.11f, 0.042f), "HIDE", Hex("#3D1418", 1f), Hex("#FCA5A5", 1f), () =>
            {
                _isOpen = false;
                _snapTabletNext = true;
            }, layer: 4);

            // Vertical divider between Suit Parts (left) and Colour Selection (right)
            CreateQuad(_panelGroup.transform, "CenterDivider", new Vector3(-0.025f, 0.032f, 0.018f), new Vector2(0.006f, 0.478f), Hex("#2B3844", 1f), 2);

            // LEFT COLUMN: Suit Parts / Channels (6 rows x 2 columns — large, non-overlapping buttons matching real separate suit materials!)
            CreateLabel(_panelGroup.transform, "LblParts", new Vector3(-0.225f, 0.249f, 0.004f), new Vector2(0.24f, 0.022f), "SUIT PARTS", Hex("#E8B955", 1f), Hex("#090F17", 1f), 4);
            (ColorChannel Ch, string Label)[] channels =
            {
                (ColorChannel.Torso, "TORSO"),
                (ColorChannel.Helmet, "HELMET"),
                (ColorChannel.LeftArm, "L ARM"),
                (ColorChannel.RightArm, "R ARM"),
                (ColorChannel.LeftGauntlet, "L GNT"),
                (ColorChannel.RightGauntlet, "R GNT"),
                (ColorChannel.Legs, "LEGS"),
                (ColorChannel.Trim, "GREEBL"),
                (ColorChannel.Lights, "LIGHTS"),
                (ColorChannel.ArcReactor, "ARC"),
                (ColorChannel.Visor, "VISOR")
            };
            for (int i = 0; i < channels.Length; i++)
            {
                var item = channels[i];
                int row = i / 2;
                int col = i % 2;
                float cellX = col == 0 ? -0.309f : -0.141f;
                float y = 0.212f - row * 0.0365f;

                var borderMat = CreateQuad(_panelGroup.transform, $"ch_bdr_{item.Ch}", new Vector3(cellX, y, 0.012f), new Vector2(0.160f, 0.032f), Hex("#1B2733", 1f), 3);
                _channelBorders[item.Ch] = new ColorIndicator { Mat = borderMat };

                var swatchBtn = AddColorButton(_panelGroup.transform, $"ch_sw_{item.Ch}", new Vector3(cellX - 0.056f, y, 0f), new Vector2(0.036f, 0.025f), Hex("#4B5563", 1f), () =>
                {
                    _selectedChannel = item.Ch;
                }, 5);
                _channelDots[item.Ch] = new ColorIndicator { Mat = swatchBtn.CachedMat };

                AddLabeledButton(_panelGroup.transform, $"ch_{item.Ch}", new Vector3(cellX + 0.020f, y, 0.004f), new Vector2(0.112f, 0.027f), item.Label, Hex("#141E28", 1f), Hex("#E6E9EF", 1f), () =>
                {
                    _selectedChannel = item.Ch;
                }, layer: 4);
            }

            // Slot 12 (row 5, col 1): SOLID / TINT toggle
            {
                float cellX = -0.141f;
                float y = 0.212f - 5 * 0.0365f;
                var modeBdrMat = CreateQuad(_panelGroup.transform, "mode_bdr", new Vector3(cellX, y, 0.012f), new Vector2(0.160f, 0.032f), Hex("#22C55E", 1f), 3);
                _modeDot = new ColorIndicator { Mat = modeBdrMat };
                _texModeSolid = RenderLabelTexture("SOLID", Hex("#12261F", 1f), Hex("#86EFAC", 1f), 58, 11);
                _texModeTint = RenderLabelTexture("TINT", Hex("#241736", 1f), Hex("#E9D5FF", 1f), 58, 11);
                _ownedAssets.Add(_texModeSolid);
                _ownedAssets.Add(_texModeTint);
                var modeBtn = AddLabeledButton(_panelGroup.transform, "btn_toggle_pattern", new Vector3(cellX, y, 0.004f), new Vector2(0.148f, 0.027f), "SOLID", Hex("#12261F", 1f), Hex("#86EFAC", 1f), () =>
                {
                    _mod.CycleColorMode();
                    string mode = _mod.GetEffectiveColorMode();
                    TriggerFlash(mode == "TINT" ? Hex("#A855F7", 1f) : Hex("#22C55E", 1f), 0.35f);
                }, layer: 4);
                _modeBtnMat = modeBtn.CachedMat;
            }

            // LEFT COLUMN: Arc Reactor Core Shape Selector (OFF, RING, TRI, SHLD, PENT)
            CreateLabel(_panelGroup.transform, "LblCore", new Vector3(-0.225f, -0.018f, 0.004f), new Vector2(0.24f, 0.018f), "ARC CORE", Hex("#8BE7FF", 1f), Hex("#090F17", 1f), 4);
            string[] coreShapes = { "ORIG", "RING", "TRI", "SHLD", "PENT" };
            string[] coreLabels = { "OFF", "RING", "TRI", "SHLD", "PENT" };
            for (int i = 0; i < coreShapes.Length; i++)
            {
                string shapeKey = coreShapes[i];
                string shapeLbl = coreLabels[i];
                float x = -0.357f + i * 0.066f;
                float y = -0.048f;
                var cBdrMat = CreateQuad(_panelGroup.transform, $"core_bdr_{shapeKey}", new Vector3(x, y, 0.012f), new Vector2(0.065f, 0.030f), Hex("#1B2733", 1f), 3);
                _coreBorders[shapeKey] = new ColorIndicator { Mat = cBdrMat };
                AddLabeledButton(_panelGroup.transform, $"core_{shapeKey}", new Vector3(x, y, 0.004f), new Vector2(0.059f, 0.024f), shapeLbl, Hex("#101A24", 1f), Hex("#DCEBFF", 1f), () =>
                {
                    _mod.Config.ReactorShape = shapeKey;
                    _mod.ForceApplyAndLog($"ArcCore -> {shapeKey}", forceEnable: true);
                    TriggerFlash(Hex("#8BE7FF", 1f), 0.35f);
                }, layer: 4);
            }

            // LEFT COLUMN: Classic 2x3 Presets
            CreateLabel(_panelGroup.transform, "LblPresets", new Vector3(-0.225f, -0.079f, 0.004f), new Vector2(0.20f, 0.020f), "PRESETS", Hex("#9FB0C2", 1f), Hex("#090F17", 1f), 4);
            for (int i = 0; i < Presets.Length; i++)
            {
                var p = Presets[i];
                int col = i % 3;
                int row = i / 3;
                float x = -0.337f + col * 0.112f;
                float y = -0.115f - row * 0.053f;
                AddLabeledButton(_panelGroup.transform, $"pre_{p.Label}", new Vector3(x, y, 0.004f), new Vector2(0.102f, 0.036f), p.Label, Hex(p.Primary, 1f), Hex("#FFFFFF", 1f), () =>
                {
                    var cfg = _mod.Config;
                    cfg.PresetName = p.Label;
                    cfg.PrimaryColor = p.Primary;
                    cfg.SecondaryColor = p.Secondary;
                    cfg.TorsoColor = p.Primary;
                    cfg.HelmetColor = p.Primary;
                    cfg.ArmsColor = p.Primary;
                    cfg.LeftArmColor = p.Primary;
                    cfg.RightArmColor = p.Primary;
                    cfg.LeftGauntletColor = p.Secondary;
                    cfg.RightGauntletColor = p.Secondary;
                    cfg.LegsColor = p.Primary;
                    cfg.LeftLegColor = p.Primary;
                    cfg.RightLegColor = p.Primary;
                    cfg.TrimColor = p.Secondary;
                    cfg.LightsColor = p.Arc;
                    cfg.ArcReactorColor = p.Arc;
                    cfg.RepulsorColor = p.Repulsor;
                    cfg.VisorColor = p.Visor;
                    cfg.Metallic = p.Metallic;
                    cfg.Smoothness = p.Smoothness;
                    cfg.EmissionIntensity = p.Emission;
                    _mod.ForceApplyAndLog($"Preset -> {p.Label}", forceEnable: true);
                    TriggerFlash(Hex("#FFD166", 1f), 0.35f);
                }, layer: 4);
                CreateQuad(_panelGroup.transform, $"pre_trim_{i}", new Vector3(x, y - 0.021f, 0f), new Vector2(0.100f, 0.006f), Hex(p.Secondary, 1f), 5);
            }

            // RIGHT COLUMN: 6x8 Colour Selection Swatch Matrix (48 colours)
            CreateLabel(_panelGroup.transform, "LblSwatches", new Vector3(0.205f, 0.244f, 0.004f), new Vector2(0.36f, 0.024f), "COLOUR SELECTION", Hex("#E8F1F8", 1f), Hex("#090F17", 1f), 4);
            CreateQuad(_panelGroup.transform, "SwatchGridBg", new Vector3(0.205f, 0.028f, 0.018f), new Vector2(0.388f, 0.388f), Hex("#04070B", 1f), 2);

            const int cols = 6;
            const float cellW = 0.058f;
            const float gapX = 0.004f;
            const float cellH = 0.042f;
            const float gapY = 0.004f;
            float startX = 0.205f - ((cols * cellW + (cols - 1) * gapX) * 0.5f) + cellW * 0.5f;
            float startY = 0.028f + ((8 * cellH + 7 * gapY) * 0.5f) - cellH * 0.5f;

            for (int i = 0; i < SwatchHexes.Length; i++)
            {
                int row = i / cols;
                int col = i % cols;
                float x = startX + col * (cellW + gapX);
                float y = startY - row * (cellH + gapY);
                string hex = SwatchHexes[i];
                AddColorButton(_panelGroup.transform, $"sw_{i}", new Vector3(x, y, 0.004f), new Vector2(cellW, cellH), Hex(hex, 1f), () =>
                {
                    ApplyColorToSelectedChannel(hex);
                }, 4);
            }

            // Active colour preview bar right under the matrix
            var previewMat = CreateQuad(_panelGroup.transform, "SelectedColorPreview", new Vector3(0.205f, -0.184f, 0f), new Vector2(0.368f, 0.014f), Hex("#A8261E", 1f), 5);
            _activeColorPreview = new ColorIndicator { Mat = previewMat };

            // FOOTER: Steel Tray (layer 2) + Gold Rule (layer 3)
            CreateQuad(_panelGroup.transform, "FooterBar", new Vector3(0f, -0.280f, 0.018f), new Vector2(0.84f, 0.140f), Hex("#141C25", 1f), 2);
            CreateQuad(_panelGroup.transform, "FooterGoldRule", new Vector3(0f, -0.208f, 0.012f), new Vector2(0.84f, 0.005f), Hex("#D9A441", 1f), 3);

            // Compact PBR stepped controls on left of footer
            BuildSteppedRow("METAL", -0.236f, _metallicBars, 5, (step) =>
            {
                _mod.Config.Metallic = step / 4f;
                _mod.ForceApplyAndLog($"Metallic -> {_mod.Config.Metallic:F2}", forceEnable: true);
            });
            BuildSteppedRow("GLOSS", -0.272f, _smoothnessBars, 5, (step) =>
            {
                _mod.Config.Smoothness = step / 4f;
                _mod.ForceApplyAndLog($"Smoothness -> {_mod.Config.Smoothness:F2}", forceEnable: true);
            });
            BuildSteppedRow("GLOW", -0.308f, _emissionBars, 5, (step) =>
            {
                _mod.Config.EmissionIntensity = 0.8f + step * 0.80f;
                _mod.ForceApplyAndLog($"Glow -> {_mod.Config.EmissionIntensity:F1}x", forceEnable: true);
            });

            // Footer right buttons: SAVE, DUMP, and prominent brushed-gold TEST ARMOUR (with bright flash trims!)
            var saveTrimMat = CreateQuad(_panelGroup.transform, "SaveBtnTrim", new Vector3(0.135f, -0.246f, 0.012f), new Vector2(0.160f, 0.050f), Hex("#2B4736", 1f), 3);
            _saveTrim = new ColorIndicator { Mat = saveTrimMat };
            AddLabeledButton(_panelGroup.transform, "btn_save", new Vector3(0.135f, -0.246f, 0.004f), new Vector2(0.15f, 0.042f), "SAVE", Hex("#1C2F23", 1f), Hex("#86EFAC", 1f), () =>
            {
                _mod.SaveConfig();
                TriggerFlash(Hex("#22C55E", 1f), 0.70f, isSave: true);
            }, layer: 4);
            var dumpTrimMat = CreateQuad(_panelGroup.transform, "DumpBtnTrim", new Vector3(0.310f, -0.246f, 0.012f), new Vector2(0.160f, 0.050f), Hex("#2A3B4F", 1f), 3);
            _dumpTrim = new ColorIndicator { Mat = dumpTrimMat };
            AddLabeledButton(_panelGroup.transform, "btn_dump", new Vector3(0.310f, -0.246f, 0.004f), new Vector2(0.15f, 0.042f), "DUMP", Hex("#1C2532", 1f), Hex("#CBD5E1", 1f), () =>
            {
                _mod.DumpCurrentSceneMaterials();
                TriggerFlash(Hex("#38BDF8", 1f), 0.70f, isDump: true);
            }, layer: 4);
            var testTrimMat = CreateQuad(_panelGroup.transform, "TestBtnTrim", new Vector3(0.2225f, -0.306f, 0.012f), new Vector2(0.335f, 0.056f), Hex("#E8D39E", 1f), 3);
            _testTrim = new ColorIndicator { Mat = testTrimMat };
            AddLabeledButton(_panelGroup.transform, "btn_test_armour", new Vector3(0.2225f, -0.306f, 0f), new Vector2(0.325f, 0.046f), "TEST ARMOUR", Hex("#C6983E", 1f), Hex("#0B0E14", 1f), () =>
            {
                _mod.ForceRescanAndApply("TEST ARMOUR applied");
                TriggerFlash(Hex("#FFFFFF", 1f), 0.65f, isTest: true);
            }, layer: 5);

            // Reopen bar (shown above CUSTOM DECOS after pressing HIDE, or floating dock if ShowConsoleInGarage is true)
            AddLabeledButton(_dockGroup.transform, "btn_open_dock", Vector3.zero, new Vector2(0.22f, 0.052f), "DESIGN CENTER", Hex("#1A232D", 1f), Hex("#E8B955", 1f), () =>
            {
                _isOpen = true;
                _snapTabletNext = true;
                if (_attachedTablet == null)
                {
                    var c = GetActiveCamera();
                    if (c != null) PositionInFrontOfCamera(c, 1.30f, 0.0f);
                }
            }, parentOverride: _dockGroup, layer: 5);

            _reticleMat = CreateQuad(_root.transform, "Reticle", Vector3.zero, new Vector2(0.011f, 0.011f), Hex("#E8B955", 1f), out _reticle, 10);
            _dwellBarMat = CreateQuad(_root.transform, "DwellBar", Vector3.zero, new Vector2(0.048f, 0.006f), Hex("#E8B955", 1f), out _dwellBar, 10);
            if (_reticle != null) _reticle.SetActive(false);
            if (_dwellBar != null) _dwellBar.SetActive(false);

            MelonLogger.Msg($"[SuitConsole] Armour Design Center ready ({_buttons.Count} controls) in '{_currentSceneName}'.");
        }

        private void BuildSteppedRow(string label, float y, List<ColorIndicator> store, int steps, Action<int> onStep)
        {
            if (_panelGroup == null) return;
            CreateLabel(_panelGroup.transform, $"lbl_{label}", new Vector3(-0.340f, y, 0.004f), new Vector2(0.115f, 0.032f), label, Hex("#CBD5E1", 1f), Hex("#141C25", 1f), 4);
            for (int i = 0; i < steps; i++)
            {
                int idx = i;
                float x = -0.245f + i * 0.058f;
                var btn = AddColorButton(_panelGroup.transform, $"step_{label}_{i}", new Vector3(x, y, 0.004f), new Vector2(0.052f, 0.028f), Hex("#25313E", 1f), () => onStep(idx), 4);
                store.Add(new ColorIndicator { Mat = btn.CachedMat });
            }
        }

        private void ApplyColorToSelectedChannel(string hex)
        {
            var cfg = _mod.Config;
            switch (_selectedChannel)
            {
                case ColorChannel.Torso:
                    cfg.TorsoColor = hex;
                    cfg.PrimaryColor = hex;
                    break;
                case ColorChannel.Helmet:
                    cfg.HelmetColor = hex;
                    break;
                case ColorChannel.LeftArm:
                    cfg.LeftArmColor = hex;
                    break;
                case ColorChannel.RightArm:
                    cfg.RightArmColor = hex;
                    break;
                case ColorChannel.LeftGauntlet:
                    cfg.LeftGauntletColor = hex;
                    break;
                case ColorChannel.RightGauntlet:
                    cfg.RightGauntletColor = hex;
                    break;
                case ColorChannel.Arms:
                    cfg.LeftArmColor = hex;
                    cfg.RightArmColor = hex;
                    cfg.ArmsColor = hex;
                    break;
                case ColorChannel.LeftLeg:
                    cfg.LeftLegColor = hex;
                    break;
                case ColorChannel.RightLeg:
                    cfg.RightLegColor = hex;
                    break;
                case ColorChannel.Legs:
                    cfg.LeftLegColor = hex;
                    cfg.RightLegColor = hex;
                    cfg.LegsColor = hex;
                    break;
                case ColorChannel.Trim:
                    cfg.TrimColor = hex;
                    cfg.SecondaryColor = hex;
                    break;
                case ColorChannel.Undersuit:
                    cfg.UndersuitColor = hex;
                    break;
                case ColorChannel.Lights:
                    cfg.LightsColor = hex;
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
            _mod.ForceApplyAndLog($"{_selectedChannel} -> {hex}", forceEnable: true);
        }

        private void TriggerFlash(Color color, float duration, bool isSave = false, bool isDump = false, bool isTest = false)
        {
            _flashUntil = Time.unscaledTime + duration;
            if (isSave && _saveTrim != null) UpdateIndicator(_saveTrim, color);
            else if (isDump && _dumpTrim != null) UpdateIndicator(_dumpTrim, color);
            else if (_testTrim != null) UpdateIndicator(_testTrim, color);
        }

        private string GetSelectedChannelHex()
        {
            var cfg = _mod.Config;
            return _selectedChannel switch
            {
                ColorChannel.Torso => cfg.TorsoColor,
                ColorChannel.Helmet => cfg.HelmetColor,
                ColorChannel.LeftArm => cfg.LeftArmColor,
                ColorChannel.RightArm => cfg.RightArmColor,
                ColorChannel.LeftGauntlet => cfg.LeftGauntletColor,
                ColorChannel.RightGauntlet => cfg.RightGauntletColor,
                ColorChannel.LeftLeg => cfg.LeftLegColor,
                ColorChannel.RightLeg => cfg.RightLegColor,
                ColorChannel.Arms => cfg.ArmsColor,
                ColorChannel.Legs => cfg.LegsColor,
                ColorChannel.Trim => cfg.TrimColor,
                ColorChannel.Undersuit => cfg.UndersuitColor,
                ColorChannel.Lights => cfg.LightsColor,
                ColorChannel.ArcReactor => cfg.ArcReactorColor,
                ColorChannel.Repulsor => cfg.RepulsorColor,
                _ => cfg.VisorColor
            };
        }

        private void RefreshIndicators()
        {
            if (_flashUntil > 0f && Time.unscaledTime >= _flashUntil)
            {
                _flashUntil = 0f;
                if (_saveTrim != null) UpdateIndicator(_saveTrim, Hex("#2B4736", 1f));
                if (_dumpTrim != null) UpdateIndicator(_dumpTrim, Hex("#2A3B4F", 1f));
                if (_testTrim != null) UpdateIndicator(_testTrim, Hex("#E8D39E", 1f));
            }

            var cfg = _mod.Config;
            string activeCore = string.IsNullOrWhiteSpace(cfg.ReactorShape) ? "ORIG" : cfg.ReactorShape.Trim().ToUpperInvariant();
            string mode = _mod.GetEffectiveColorMode();
            string sig = $"{_selectedChannel}|{activeCore}|{cfg.CustomOverrideEnabled}|{mode}|{cfg.TorsoColor}|{cfg.HelmetColor}|{cfg.LeftArmColor}|{cfg.RightArmColor}|{cfg.LeftGauntletColor}|{cfg.RightGauntletColor}|{cfg.LegsColor}|{cfg.TrimColor}|{cfg.LightsColor}|{cfg.ArcReactorColor}|{cfg.VisorColor}|{cfg.Metallic:F2}|{cfg.Smoothness:F2}|{cfg.EmissionIntensity:F2}";
            if (sig == _lastIndicatorSig)
                return;
            _lastIndicatorSig = sig;

            Color activeBorder = Hex("#FFD166", 1f);
            Color idleBorder = Hex("#1B2733", 1f);
            Color activeCoreBorder = Hex("#8BE7FF", 1f);

            foreach (var kv in _coreBorders)
            {
                UpdateIndicator(kv.Value, string.Equals(kv.Key, activeCore, StringComparison.OrdinalIgnoreCase) ? activeCoreBorder : idleBorder);
            }

            foreach (var kv in _channelDots)
            {
                Color c = kv.Key switch
                {
                    ColorChannel.Torso => Hex(cfg.TorsoColor, 1f),
                    ColorChannel.Helmet => Hex(cfg.HelmetColor, 1f),
                    ColorChannel.LeftArm => Hex(cfg.LeftArmColor, 1f),
                    ColorChannel.RightArm => Hex(cfg.RightArmColor, 1f),
                    ColorChannel.LeftGauntlet => Hex(cfg.LeftGauntletColor, 1f),
                    ColorChannel.RightGauntlet => Hex(cfg.RightGauntletColor, 1f),
                    ColorChannel.LeftLeg => Hex(cfg.LeftLegColor, 1f),
                    ColorChannel.RightLeg => Hex(cfg.RightLegColor, 1f),
                    ColorChannel.Arms => Hex(cfg.ArmsColor, 1f),
                    ColorChannel.Legs => Hex(cfg.LegsColor, 1f),
                    ColorChannel.Trim => Hex(cfg.TrimColor, 1f),
                    ColorChannel.Undersuit => Hex(cfg.UndersuitColor, 1f),
                    ColorChannel.Lights => Hex(cfg.LightsColor, 1f),
                    ColorChannel.ArcReactor => Hex(cfg.ArcReactorColor, 1f),
                    ColorChannel.Repulsor => Hex(cfg.RepulsorColor, 1f),
                    _ => Hex(cfg.VisorColor, 1f)
                };
                UpdateIndicator(kv.Value, c);
            }

            foreach (var kv in _channelBorders)
            {
                UpdateIndicator(kv.Value, kv.Key == _selectedChannel ? activeBorder : idleBorder);
            }

            if (_modeDot != null)
                UpdateIndicator(_modeDot, mode == "TINT" ? Hex("#A855F7", 1f) : Hex("#22C55E", 1f));
            if (_modeBtnMat != null)
            {
                var targetModeTex = mode == "TINT" ? _texModeTint : _texModeSolid;
                if (targetModeTex != null && _modeBtnMat.mainTexture != targetModeTex)
                    _modeBtnMat.mainTexture = targetModeTex;
            }

            if (_activeColorPreview != null)
                UpdateIndicator(_activeColorPreview, Hex(GetSelectedChannelHex(), 1f));

            if (_overrideToggleDot != null)
                UpdateIndicator(_overrideToggleDot, cfg.CustomOverrideEnabled ? Hex("#22C55E", 1f) : Hex("#EF4444", 1f));
            if (_overrideBtnMat != null)
            {
                var targetModTex = cfg.CustomOverrideEnabled ? _texModOn : _texModOff;
                if (targetModTex != null && _overrideBtnMat.mainTexture != targetModTex)
                    _overrideBtnMat.mainTexture = targetModTex;
            }

            UpdateStepBar(_metallicBars, Mathf.RoundToInt(Mathf.Clamp01(cfg.Metallic) * 4f));
            UpdateStepBar(_smoothnessBars, Mathf.RoundToInt(Mathf.Clamp01(cfg.Smoothness) * 4f));
            int glowStep = Mathf.Clamp(Mathf.RoundToInt((cfg.EmissionIntensity - 0.8f) / 0.80f), 0, 4);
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
            Color on = Hex("#E8B955", 1f);
            Color off = Hex("#25313E", 1f);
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

            bool checkPanel = _isOpen && _panelGroup != null;
            bool checkDock = !_isOpen && _dockGroup != null && (_attachedTablet != null || _mod.Config.ShowConsoleInGarage);

            // Fast early-out: check single panel plane before testing all ~78 buttons!
            if (checkPanel)
            {
                Transform pt = _panelGroup!.transform;
                Vector3 pNorm = pt.forward;
                float denom = Vector3.Dot(pNorm, rayDir);
                bool nearPanel = false;
                if (Mathf.Abs(denom) >= 0.001f)
                {
                    float d = Vector3.Dot(pt.position - rayOrigin, pNorm) / denom;
                    if (d >= 0.1f && d <= 3.5f)
                    {
                        Vector3 local = pt.InverseTransformPoint(rayOrigin + rayDir * d);
                        nearPanel = Mathf.Abs(local.x) <= 0.48f && Mathf.Abs(local.y) <= 0.42f;
                    }
                }
                if (nearPanel)
                {
                    for (int i = 0; i < _buttons.Count; i++)
                    {
                        var btn = _buttons[i];
                        if (btn.IsDock || btn.Tf == null)
                            continue;
                        if (IntersectButton(rayOrigin, rayDir, btn, out float dist, out Vector3 ptHit) && dist < bestDist)
                        {
                            bestDist = dist;
                            hitBtn = btn;
                            hitPoint = ptHit;
                        }
                    }
                }
            }
            else if (checkDock)
            {
                for (int i = 0; i < _buttons.Count; i++)
                {
                    var btn = _buttons[i];
                    if (!btn.IsDock || btn.Tf == null)
                        continue;
                    if (IntersectButton(rayOrigin, rayDir, btn, out float dist, out Vector3 ptHit) && dist < bestDist)
                    {
                        bestDist = dist;
                        hitBtn = btn;
                        hitPoint = ptHit;
                    }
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
                    Color dColor = progress >= 0.99f ? Color.white : Hex("#E8B955", 1f);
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

                float now = Time.unscaledTime;
                bool cooldownOk = now >= _clickCooldownUntil && (hitBtn.Id != _lastClickedId || now >= _sameBtnCooldownUntil);
                if (_hoverTime >= dwellNeeded && cooldownOk)
                {
                    _hoverTime = 0f;
                    _lastClickedId = hitBtn.Id;
                    _clickCooldownUntil = now + 0.22f;
                    _sameBtnCooldownUntil = now + 1.10f;
                    hitBtn.OnClick?.Invoke();
                }
            }
            else
            {
                _hoveredId = string.Empty;
                _lastClickedId = string.Empty;
                _hoverTime = 0f;
                if (_reticle != null && _reticle.activeSelf) _reticle.SetActive(false);
                if (_dwellBar != null && _dwellBar.activeSelf) _dwellBar.SetActive(false);
            }
        }

        private static bool IntersectButton(Vector3 rayOrigin, Vector3 rayDir, ConsoleButton btn, out float dist, out Vector3 worldHit)
        {
            dist = 0f;
            worldHit = Vector3.zero;
            Transform t = btn.Tf;
            Vector3 normal = t.forward;
            float denom = Vector3.Dot(normal, rayDir);
            if (Mathf.Abs(denom) < 0.001f)
                return false;

            float d = Vector3.Dot(t.position - rayOrigin, normal) / denom;
            if (d < 0.1f || d > 3.5f)
                return false;

            Vector3 p = rayOrigin + rayDir * d;
            Vector3 local = t.InverseTransformPoint(p);
            if (Mathf.Abs(local.x) <= 0.51f && Mathf.Abs(local.y) <= 0.51f)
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

        private ConsoleButton AddColorButton(Transform parent, string id, Vector3 localPos, Vector2 size, Color color, Action onClick, int layer = 4)
        {
            var mat = CreateQuad(parent, id, localPos, size, color, out GameObject go, layer);
            var btn = new ConsoleButton
            {
                Id = id,
                Go = go,
                Tf = go.transform,
                CachedMat = mat,
                IsDock = false,
                OnClick = onClick
            };
            _buttons.Add(btn);
            return btn;
        }

        private ConsoleButton AddLabeledButton(Transform parent, string id, Vector3 localPos, Vector2 size, string text, Color bg, Color fg, Action onClick, GameObject? parentOverride = null, int layer = 4)
        {
            Transform targetParent = parentOverride != null ? parentOverride.transform : parent;
            var go = CreateSafeQuad(targetParent, id, localPos, size);
            var rend = go.GetComponent<Renderer>();
            int texW = Math.Max(40, text.Length * 6 + 6);
            Texture2D tex = RenderLabelTexture(text, bg, fg, texW, 11);
            _ownedAssets.Add(tex);
            var mat = ApplyTexture(rend, tex, layer);

            var btn = new ConsoleButton
            {
                Id = id,
                Go = go,
                Tf = go.transform,
                CachedMat = mat,
                IsDock = parentOverride != null && parentOverride == _dockGroup,
                OnClick = onClick
            };
            _buttons.Add(btn);
            return btn;
        }

        private Material? CreateQuad(Transform parent, string name, Vector3 localPos, Vector2 size, Color color, int layer = 4)
        {
            return CreateQuad(parent, name, localPos, size, color, out _, layer);
        }

        private Material? CreateQuad(Transform parent, string name, Vector3 localPos, Vector2 size, Color color, out GameObject go, int layer = 4)
        {
            go = CreateSafeQuad(parent, name, localPos, size);
            var rend = go.GetComponent<Renderer>();
            if (rend == null || _unlitColorShader == null) return null;
            var mat = new Material(_unlitColorShader);
            _ownedAssets.Add(mat);
            ApplySolidColor(mat, color);
            SetRenderLayer(rend, mat, layer);
            rend.sharedMaterial = mat;
            return mat;
        }

        private void CreateLabel(Transform parent, string name, Vector3 localPos, Vector2 size, string text, Color fg, Color bg, int layer = 4)
        {
            var go = CreateSafeQuad(parent, name, localPos, size);
            int texW = Math.Max(40, text.Length * 6 + 6);
            Texture2D tex = RenderLabelTexture(text, bg, fg, texW, 11);
            _ownedAssets.Add(tex);
            ApplyTexture(go.GetComponent<Renderer>(), tex, layer);
        }

        private static void ApplySolidColor(Material mat, Color color)
        {
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        }

        private Material? ApplyTexture(Renderer r, Texture2D tex, int layer)
        {
            if (r == null || _unlitTexShader == null) return null;
            var mat = new Material(_unlitTexShader);
            _ownedAssets.Add(mat);
            mat.mainTexture = tex;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            SetRenderLayer(r, mat, layer);
            r.sharedMaterial = mat;
            return mat;
        }

        private static void SetRenderLayer(Renderer? r, Material? mat, int layer)
        {
            if (mat != null)
                mat.renderQueue = 3010 + layer;
            if (r != null)
                r.sortingOrder = layer;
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
            _overrideToggleDot = null;
            _modeDot = null;
            _activeColorPreview = null;
            _saveTrim = null;
            _dumpTrim = null;
            _testTrim = null;
            _flashUntil = 0f;
            _lastClickedId = string.Empty;
            _cachedBoundsTablet = null;
            _lastIndicatorSig = string.Empty;
            _buttons.Clear();
            _channelDots.Clear();
            _channelBorders.Clear();
            _coreBorders.Clear();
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
