using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GrappleArena
{
    public static class ModMenuBoot
    {
        private static bool initialized = false;
        private static GameObject modObj;
        private static bool sceneHooked = false;

        public static void Init()
        {
            if (initialized && modObj != null)
            {
                // Re-inject city button on menu scene
                InjectCityButton();
                return;
            }
            modObj = new GameObject("__GrappleModMenu__");
            Object.DontDestroyOnLoad(modObj);
            modObj.AddComponent<ModMenu>();
            modObj.AddComponent<DualGrapple>(); // Arms + extra grapples in ALL levels
            initialized = true;

            if (!sceneHooked)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                sceneHooked = true;
            }

            InjectCityButton();
            Debug.Log("[GrappleMod] Mod menu initialized!");
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Handle city mode scene loading
            CityBoot.OnSceneLoaded(scene);
        }

        static void InjectCityButton()
        {
            // Find Play button in main menu
            var animBtns = Object.FindObjectsOfType<Barji.AnimatedButton>();
            GameObject playObj = null;
            UnityEngine.Transform menuOptions = null;

            foreach (var ab in animBtns)
            {
                if (ab.gameObject.name == "Play Btn" && ab.transform.parent != null && ab.transform.parent.name == "Menu Options")
                {
                    playObj = ab.gameObject;
                    menuOptions = ab.transform.parent;
                    break;
                }
            }

            if (playObj == null || menuOptions == null) return;

            // Don't duplicate
            foreach (UnityEngine.Transform c in menuOptions)
                if (c.name == "City Btn") return;

            // Clone play button
            var cityObj = Object.Instantiate(playObj, menuOptions);
            cityObj.name = "City Btn";
            cityObj.SetActive(true);
            cityObj.transform.SetSiblingIndex(playObj.transform.GetSiblingIndex() + 1);

            // Set text
            var txt = cityObj.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (txt != null) txt.text = "City";

            // Wire click via EventTrigger
            var trigger = cityObj.GetComponent<UnityEngine.EventSystems.EventTrigger>();
            if (trigger != null)
            {
                trigger.triggers.Clear();
                var click = new UnityEngine.EventSystems.EventTrigger.Entry();
                click.eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick;
                click.callback.AddListener((data) => { CityBoot.EnterCity(); });
                trigger.triggers.Add(click);
            }

            var btn = cityObj.GetComponent<UnityEngine.UI.Button>();
            if (btn != null) { btn.onClick.RemoveAllListeners(); btn.onClick.AddListener(() => CityBoot.EnterCity()); }
            else { btn = cityObj.AddComponent<UnityEngine.UI.Button>(); btn.onClick.AddListener(() => CityBoot.EnterCity()); }

            Debug.Log("[GrappleMod] City button injected!");
        }
    }

    public class ModMenu : MonoBehaviour
    {
        private bool menuOpen = false;
        private int currentTab = 0;
        private string[] tabs = { "Graphics", "Lighting", "Shaders", "Rendering", "World", "Gameplay", "Presets" };

        // Cached
        private Volume volume;
        private Barji.Player.PlayerController player;
        private Barji.Camera.CameraController camCtrl;
        private UniversalRenderPipelineAsset urpAsset;
        private UniversalAdditionalCameraData camData;

        // URP effects
        private Bloom bloom;
        private Vignette vignette;
        private ChromaticAberration chromatic;
        private ColorAdjustments colorAdj;
        private FilmGrain filmGrain;
        private MotionBlur motionBlur;
        private DepthOfField dof;
        private LensDistortion lensDist;
        private WhiteBalance whiteBalance;
        private SplitToning splitToning;

        // SCPE effects
        private SCPE.Pixelize pixelize;
        private SCPE.Scanlines scanlines;
        private SCPE.EdgeDetection edgeDetect;
        private SCPE.Dithering dithering;
        private SCPE.Colorize colorize;
        private SCPE.Posterize posterize;
        private SCPE.Sketch sketch;
        private SCPE.Mosaic mosaic;
        private SCPE.HueShift3D hueShift;
        private SCPE.Kuwahara kuwahara;
        private SCPE.TubeDistortion tubeDistort;
        private SCPE.SpeedLines speedLines;
        private SCPE.Sharpen sharpen;
        private SCPE.Blur blur;
        private SCPE.RadialBlur radialBlur;
        private SCPE.BlackBars blackBars;
        private SCPE.LightStreaks lightStreaks;
        private SCPE.Fog fog;
        private SCPE.Sunshafts sunshafts;
        private SCPE.LensFlares lensFlares;
        private SCPE.Gradient gradient;
        private SCPE.ColorSplit colorSplit;

        // HBAO
        private HorizonBasedAmbientOcclusion.Universal.HBAO hbao;

        // Gameplay defaults
        private float defaultSpeed = -1, defaultJump = -1, defaultMaxVel = -1, defaultSens = -1, defaultFov = -1;
        private float speedMult = 1, jumpMult = 1, velMult = 1, sensMult = 1, fov = 80;

        // Rendering settings
        private float renderScale = 1f;
        private int msaa = 1;
        private float shadowDist = 50f;
        private int shadowCascades = 1;
        private bool hdr = true;
        private int antialiasMode = 0; // 0=none,1=FXAA,2=SMAA

        private Vector2 scrollPos;
        private GUIStyle headerStyle, tabStyle, tabActiveStyle, labelStyle, sliderLabelStyle, sectionStyle;
        private GUIStyle bgStyle, presetBtnStyle, smallBtnStyle;
        private Texture2D bgTex, tabBgTex, tabActiveTex, sectionTex;
        private bool stylesBuilt = false;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F2))
            {
                menuOpen = !menuOpen;
                if (menuOpen)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    Time.timeScale = 0f;
                    FindReferences();
                }
                else
                {
                    Time.timeScale = 1f;
                    // In menu scene: keep cursor visible. In game: lock it.
                    if (SceneManager.GetActiveScene().buildIndex == 0)
                    {
                        Cursor.lockState = CursorLockMode.None;
                        Cursor.visible = true;
                    }
                    else
                    {
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                        var uim = FindObjectOfType<Barji.UI.UIManager>();
                        if (uim != null)
                        {
                            var m = uim.GetType().GetMethod("SetCursorState",
                                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            if (m != null) try { m.Invoke(uim, new object[] { false }); } catch {}
                        }
                    }
                }
            }

            if (menuOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        void FindReferences()
        {
            var rm = FindObjectOfType<Barji.Managers.Game.RenderManager>();
            if (rm != null)
            {
                var vf = typeof(Barji.Managers.Game.RenderManager).GetField("volume",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (vf != null) volume = vf.GetValue(rm) as Volume;
            }
            if (volume == null) volume = FindObjectOfType<Volume>();
            if (volume == null)
            {
                var vo = new GameObject("ModVolume");
                volume = vo.AddComponent<Volume>();
                volume.isGlobal = true; volume.priority = 100;
                volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            }
            volume.priority = Mathf.Max(volume.priority, 100);
            if (volume.profile == null) volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();

            bloom = GetOrAdd<Bloom>(); vignette = GetOrAdd<Vignette>();
            chromatic = GetOrAdd<ChromaticAberration>(); colorAdj = GetOrAdd<ColorAdjustments>();
            filmGrain = GetOrAdd<FilmGrain>(); motionBlur = GetOrAdd<MotionBlur>();
            dof = GetOrAdd<DepthOfField>(); lensDist = GetOrAdd<LensDistortion>();
            whiteBalance = GetOrAdd<WhiteBalance>(); splitToning = GetOrAdd<SplitToning>();

            pixelize = GetOrAdd<SCPE.Pixelize>(); scanlines = GetOrAdd<SCPE.Scanlines>();
            edgeDetect = GetOrAdd<SCPE.EdgeDetection>(); dithering = GetOrAdd<SCPE.Dithering>();
            colorize = GetOrAdd<SCPE.Colorize>(); posterize = GetOrAdd<SCPE.Posterize>();
            sketch = GetOrAdd<SCPE.Sketch>(); mosaic = GetOrAdd<SCPE.Mosaic>();
            hueShift = GetOrAdd<SCPE.HueShift3D>(); kuwahara = GetOrAdd<SCPE.Kuwahara>();
            tubeDistort = GetOrAdd<SCPE.TubeDistortion>(); speedLines = GetOrAdd<SCPE.SpeedLines>();
            sharpen = GetOrAdd<SCPE.Sharpen>(); blur = GetOrAdd<SCPE.Blur>();
            radialBlur = GetOrAdd<SCPE.RadialBlur>(); blackBars = GetOrAdd<SCPE.BlackBars>();
            lightStreaks = GetOrAdd<SCPE.LightStreaks>(); fog = GetOrAdd<SCPE.Fog>();
            sunshafts = GetOrAdd<SCPE.Sunshafts>(); lensFlares = GetOrAdd<SCPE.LensFlares>();
            gradient = GetOrAdd<SCPE.Gradient>(); colorSplit = GetOrAdd<SCPE.ColorSplit>();

            hbao = GetOrAdd<HorizonBasedAmbientOcclusion.Universal.HBAO>();

            // URP pipeline asset
            urpAsset = UniversalRenderPipeline.asset;
            if (urpAsset != null)
            {
                renderScale = urpAsset.renderScale;
                msaa = urpAsset.msaaSampleCount;
                shadowDist = urpAsset.shadowDistance;
                shadowCascades = urpAsset.shadowCascadeCount;
                hdr = urpAsset.supportsHDR;
            }

            // Camera data
            if (Camera.main != null)
                camData = Camera.main.GetComponent<UniversalAdditionalCameraData>();

            if (camData != null)
                antialiasMode = (int)camData.antialiasing;

            player = FindObjectOfType<Barji.Player.PlayerController>();
            camCtrl = FindObjectOfType<Barji.Camera.CameraController>();

            if (player != null && defaultSpeed < 0)
            {
                defaultSpeed = GetF<float>(player, "speed");
                defaultJump = GetF<float>(player, "jumpForce");
                defaultMaxVel = GetF<float>(player, "maxVelocity");
            }
            if (camCtrl != null && defaultSens < 0)
                defaultSens = GetF<float>(camCtrl, "sensitivity");
            if (Camera.main != null && defaultFov < 0)
                defaultFov = Camera.main.fieldOfView;
        }

        T GetOrAdd<T>() where T : VolumeComponent
        {
            if (volume == null || volume.profile == null) return null;
            T c; if (!volume.profile.TryGet(out c)) c = volume.profile.Add<T>(false);
            return c;
        }

        void BuildStyles()
        {
            if (stylesBuilt) return;
            bgTex = MkTex(new Color(0.06f, 0.06f, 0.1f, 0.96f));
            tabBgTex = MkTex(new Color(0.1f, 0.1f, 0.16f, 0.9f));
            tabActiveTex = MkTex(new Color(0.18f, 0.35f, 0.75f, 0.95f));
            sectionTex = MkTex(new Color(0.08f, 0.08f, 0.13f, 0.8f));

            bgStyle = new GUIStyle(GUI.skin.box) { normal = { background = bgTex } };
            headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            headerStyle.normal.textColor = Color.white;

            tabStyle = new GUIStyle(GUI.skin.button) { fontSize = 13, fixedHeight = 30 };
            tabStyle.normal.background = tabBgTex; tabStyle.normal.textColor = new Color(0.65f, 0.65f, 0.65f);
            tabStyle.hover.textColor = Color.white;

            tabActiveStyle = new GUIStyle(tabStyle);
            tabActiveStyle.normal.background = tabActiveTex; tabActiveStyle.normal.textColor = Color.white;
            tabActiveStyle.fontStyle = FontStyle.Bold;

            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13 };
            labelStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f);

            sliderLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleRight };
            sliderLabelStyle.normal.textColor = new Color(0.55f, 0.55f, 0.55f);

            sectionStyle = new GUIStyle(GUI.skin.box) { normal = { background = sectionTex }, padding = new RectOffset(6, 6, 4, 4) };

            presetBtnStyle = new GUIStyle(GUI.skin.button) { fontSize = 14, fixedHeight = 36 };
            smallBtnStyle = new GUIStyle(GUI.skin.button) { fontSize = 12, fixedHeight = 24 };
            stylesBuilt = true;
        }

        Texture2D MkTex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

        void OnGUI()
        {
            // In-game crosshair
            if (!menuOpen && SceneManager.GetActiveScene().buildIndex != 0)
            {
                float cx = Screen.width / 2f, cy = Screen.height / 2f;
                GUI.color = new Color(0.9f, 0.1f, 0.1f, 0.85f);
                GUI.DrawTexture(new Rect(cx - 11, cy - 1, 8, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx + 4, cy - 1, 8, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - 1, cy - 11, 2, 8), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - 1, cy + 4, 2, 8), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - 1, cy - 1, 2, 2), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(10, Screen.height - 25, 200, 20), "F2 — Mod Menu",
                    new GUIStyle(GUI.skin.label) { fontSize = 12, normal = { textColor = new Color(1, 1, 1, 0.25f) } });
                return;
            }
            if (!menuOpen) return;

            BuildStyles();

            float w = 600, h = 680;
            float x = (Screen.width - w) / 2f, y = (Screen.height - h) / 2f;

            GUI.Box(new Rect(x, y, w, h), "", bgStyle);
            GUI.Label(new Rect(x + 15, y + 6, 350, 30), "GRAPPLE MOD MENU", headerStyle);
            GUI.Label(new Rect(x + w - 90, y + 12, 80, 18), "[F2] close",
                new GUIStyle(GUI.skin.label) { fontSize = 11, normal = { textColor = new Color(0.45f, 0.45f, 0.45f) }, alignment = TextAnchor.MiddleRight });

            float tabY = y + 38;
            float tabW = (w - 16) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
                if (GUI.Button(new Rect(x + 8 + i * tabW, tabY, tabW - 2, 30), tabs[i], i == currentTab ? tabActiveStyle : tabStyle))
                    currentTab = i;

            float cY = tabY + 36;
            float cH = h - 82;
            Rect cr = new Rect(x + 8, cY, w - 16, cH);
            float iw = w - 40;

            scrollPos = GUI.BeginScrollView(cr, scrollPos, new Rect(0, 0, iw, TabH(currentTab)));
            switch (currentTab)
            {
                case 0: DrawGraphics(iw); break;
                case 1: DrawLighting(iw); break;
                case 2: DrawShaders(iw); break;
                case 3: DrawRendering(iw); break;
                case 4: DrawWorld(iw); break;
                case 5: DrawGameplay(iw); break;
                case 6: DrawPresets(iw); break;
            }
            GUI.EndScrollView();
        }

        float TabH(int t)
        {
            switch (t) { case 0: return 700; case 1: return 700; case 2: return 800; case 3: return 550; case 4: return 750; case 5: return 350; case 6: return 1700; default: return 500; }
        }

        // ============ GRAPHICS TAB ============
        void DrawGraphics(float w)
        {
            float y = 0;
            y = Sec("Bloom", y, w); y = Toggle(bloom, y, w);
            if (bloom != null && bloom.active) { y = Slider("Intensity", bloom.intensity, 0, 10, y, w); y = Slider("Threshold", bloom.threshold, 0, 3, y, w); y = Slider("Scatter", bloom.scatter, 0, 1, y, w); }

            y = Sec("Vignette", y, w); y = Toggle(vignette, y, w);
            if (vignette != null && vignette.active) { y = Slider("Intensity", vignette.intensity, 0, 1, y, w); y = Slider("Smoothness", vignette.smoothness, 0, 1, y, w); }

            y = Sec("Chromatic Aberration", y, w); y = Toggle(chromatic, y, w);
            if (chromatic != null && chromatic.active) y = Slider("Intensity", chromatic.intensity, 0, 1, y, w);

            y = Sec("Color Adjustments", y, w); y = Toggle(colorAdj, y, w);
            if (colorAdj != null && colorAdj.active) { y = Slider("Exposure", colorAdj.postExposure, -3, 3, y, w); y = Slider("Contrast", colorAdj.contrast, -100, 100, y, w); y = Slider("Saturation", colorAdj.saturation, -100, 100, y, w); y = Slider("Hue Shift", colorAdj.hueShift, -180, 180, y, w); }

            y = Sec("Film Grain", y, w); y = Toggle(filmGrain, y, w);
            if (filmGrain != null && filmGrain.active) y = Slider("Intensity", filmGrain.intensity, 0, 1, y, w);

            y = Sec("Motion Blur", y, w); y = Toggle(motionBlur, y, w);
            if (motionBlur != null && motionBlur.active) y = Slider("Intensity", motionBlur.intensity, 0, 1, y, w);

            y = Sec("Depth of Field", y, w); y = Toggle(dof, y, w);

            y = Sec("Lens Distortion", y, w); y = Toggle(lensDist, y, w);
            if (lensDist != null && lensDist.active) y = Slider("Intensity", lensDist.intensity, -1, 1, y, w);

            y = Sec("White Balance", y, w); y = Toggle(whiteBalance, y, w);
            if (whiteBalance != null && whiteBalance.active) { y = Slider("Temperature", whiteBalance.temperature, -100, 100, y, w); y = Slider("Tint", whiteBalance.tint, -100, 100, y, w); }

            y = Sec("HBAO (Ambient Occlusion)", y, w);
            if (hbao != null)
            {
                y = Toggle(hbao, y, w);
                if (hbao.active) { y = Slider("AO Intensity", hbao.intensity, 0, 3, y, w); y = Slider("AO Radius", hbao.radius, 0, 3, y, w); }
            }
        }

        // ============ LIGHTING & FX TAB ============
        void DrawLighting(float w)
        {
            float y = 0;

            y = Sec("Sunshafts / God Rays", y, w); y = Toggle(sunshafts, y, w);
            if (sunshafts != null && sunshafts.active)
            {
                y = Slider("Intensity", sunshafts.sunShaftIntensity, 0, 3, y, w);
                y = Slider("Length", sunshafts.length, 0, 1, y, w);
                y = Slider("Falloff", sunshafts.falloff, 0, 1, y, w);
            }

            y = Sec("Light Streaks (Anamorphic)", y, w); y = Toggle(lightStreaks, y, w);
            if (lightStreaks != null && lightStreaks.active)
            {
                y = Slider("Intensity", lightStreaks.intensity, 0, 1, y, w);
                y = Slider("Threshold", lightStreaks.luminanceThreshold, 0, 2, y, w);
                y = Slider("Blur", lightStreaks.blur, 0, 5, y, w);
            }

            y = Sec("Lens Flares", y, w); y = Toggle(lensFlares, y, w);
            if (lensFlares != null && lensFlares.active)
            {
                y = Slider("Intensity", lensFlares.intensity, 0, 1, y, w);
                y = Slider("Threshold", lensFlares.luminanceThreshold, 0, 2, y, w);
                y = Slider("Chromatic", lensFlares.chromaticAbberation, 0, 3, y, w);
            }

            y = Sec("Fog", y, w); y = Toggle(fog, y, w);
            if (fog != null && fog.active)
            {
                y = Slider("Density", fog.globalDensity, 0, 1, y, w);
                y = Slider("Start Dist", fog.fogStartDistance, 0, 100, y, w);
                y = Slider("End Dist", fog.fogEndDistance, 10, 500, y, w);
            }

            y = Sec("Color Split (Chromatic)", y, w); y = Toggle(colorSplit, y, w);
            if (colorSplit != null && colorSplit.active)
                y = Slider("Offset", colorSplit.offset, 0, 5, y, w);

            y = Sec("Gradient Overlay", y, w); y = Toggle(gradient, y, w);
            if (gradient != null && gradient.active)
                y = Slider("Intensity", gradient.intensity, 0, 1, y, w);

            y = Sec("Sharpen", y, w); y = Toggle(sharpen, y, w);
            if (sharpen != null && sharpen.active)
            {
                y = Slider("Amount", sharpen.amount, 0, 1, y, w);
                y = Slider("Radius", sharpen.radius, 0.5f, 3, y, w);
            }
        }

        // ============ SHADERS TAB ============
        void DrawShaders(float w)
        {
            float y = 0;
            y = Sec("Pixelize", y, w); y = Toggle(pixelize, y, w);
            y = Sec("Scanlines", y, w); y = Toggle(scanlines, y, w);
            y = Sec("Edge Detection (Outline)", y, w); y = Toggle(edgeDetect, y, w);
            if (edgeDetect != null && edgeDetect.active)
            {
                y = Slider("Opacity", edgeDetect.edgeOpacity, 0, 1, y, w);
                y = Slider("Depth Sens", edgeDetect.sensitivityDepth, 0, 1, y, w);
                y = Slider("Normal Sens", edgeDetect.sensitivityNormals, 0, 1, y, w);
            }
            y = Sec("Dithering", y, w); y = Toggle(dithering, y, w);
            y = Sec("Colorize", y, w); y = Toggle(colorize, y, w);
            y = Sec("Posterize", y, w); y = Toggle(posterize, y, w);
            y = Sec("Sketch / Pencil", y, w); y = Toggle(sketch, y, w);
            y = Sec("Mosaic", y, w); y = Toggle(mosaic, y, w);
            y = Sec("Hue Shift 3D", y, w); y = Toggle(hueShift, y, w);
            y = Sec("Kuwahara (Painterly)", y, w); y = Toggle(kuwahara, y, w);
            y = Sec("Tube Distortion (CRT)", y, w); y = Toggle(tubeDistort, y, w);
            y = Sec("Sharpen", y, w); y = Toggle(sharpen, y, w);
            y = Sec("Blur", y, w); y = Toggle(blur, y, w);
            y = Sec("Radial Blur", y, w); y = Toggle(radialBlur, y, w);
            y = Sec("Black Bars (Cinema)", y, w); y = Toggle(blackBars, y, w);
            y = Sec("Speed Lines", y, w); y = Toggle(speedLines, y, w);
        }

        // ============ RENDERING TAB ============
        void DrawRendering(float w)
        {
            float y = 0;

            y = Sec("Render Scale (Resolution)", y, w);
            GUI.Label(new Rect(10, y, 160, 20), "Scale: " + renderScale.ToString("F2") + "x", labelStyle);
            renderScale = GUI.HorizontalSlider(new Rect(170, y + 4, w - 200, 14), renderScale, 0.25f, 2f);
            y += 24;
            if (urpAsset != null) urpAsset.renderScale = renderScale;

            y = Sec("Anti-Aliasing", y, w);
            GUI.Label(new Rect(10, y, 100, 20), "Mode:", labelStyle);
            string[] aaNames = { "None", "FXAA", "SMAA" };
            for (int i = 0; i < 3; i++)
            {
                if (GUI.Button(new Rect(100 + i * 80, y, 75, 24), aaNames[i],
                    antialiasMode == i ? tabActiveStyle : smallBtnStyle))
                {
                    antialiasMode = i;
                    if (camData != null) camData.antialiasing = (AntialiasingMode)i;
                }
            }
            y += 30;

            y = Sec("MSAA", y, w);
            GUI.Label(new Rect(10, y, 100, 20), "Samples:", labelStyle);
            int[] msaaOpts = { 1, 2, 4, 8 };
            string[] msaaNames = { "Off", "2x", "4x", "8x" };
            for (int i = 0; i < 4; i++)
            {
                if (GUI.Button(new Rect(100 + i * 65, y, 60, 24), msaaNames[i],
                    msaa == msaaOpts[i] ? tabActiveStyle : smallBtnStyle))
                {
                    msaa = msaaOpts[i];
                    if (urpAsset != null) urpAsset.msaaSampleCount = msaa;
                }
            }
            y += 30;

            y = Sec("HDR", y, w);
            bool newHdr = GUI.Toggle(new Rect(10, y, w - 20, 20), hdr, " HDR Rendering");
            if (newHdr != hdr) { hdr = newHdr; if (urpAsset != null) urpAsset.supportsHDR = hdr; }
            y += 24;

            y = Sec("Shadows", y, w);
            GUI.Label(new Rect(10, y, 160, 20), "Distance: " + shadowDist.ToString("F0"), labelStyle);
            shadowDist = GUI.HorizontalSlider(new Rect(170, y + 4, w - 200, 14), shadowDist, 10, 200);
            if (urpAsset != null) urpAsset.shadowDistance = shadowDist;
            y += 24;

            GUI.Label(new Rect(10, y, 100, 20), "Cascades:", labelStyle);
            int[] cascOpts = { 1, 2, 3, 4 };
            for (int i = 0; i < 4; i++)
            {
                if (GUI.Button(new Rect(100 + i * 55, y, 50, 24), cascOpts[i].ToString(),
                    shadowCascades == cascOpts[i] ? tabActiveStyle : smallBtnStyle))
                {
                    shadowCascades = cascOpts[i];
                    if (urpAsset != null) urpAsset.shadowCascadeCount = shadowCascades;
                }
            }
            y += 30;

            y = Sec("Shadow Bias", y, w);
            if (urpAsset != null)
            {
                float db = urpAsset.shadowDepthBias;
                GUI.Label(new Rect(10, y, 160, 20), "Depth Bias: " + db.ToString("F2"), labelStyle);
                db = GUI.HorizontalSlider(new Rect(170, y + 4, w - 200, 14), db, 0, 3);
                urpAsset.shadowDepthBias = db;
                y += 24;

                float nb = urpAsset.shadowNormalBias;
                GUI.Label(new Rect(10, y, 160, 20), "Normal Bias: " + nb.ToString("F2"), labelStyle);
                nb = GUI.HorizontalSlider(new Rect(170, y + 4, w - 200, 14), nb, 0, 3);
                urpAsset.shadowNormalBias = nb;
                y += 24;
            }

            y = Sec("Post-Processing", y, w);
            if (camData != null)
            {
                bool pp = camData.renderPostProcessing;
                bool newPP = GUI.Toggle(new Rect(10, y, w - 20, 20), pp, " Post-Processing Enabled");
                if (newPP != pp) camData.renderPostProcessing = newPP;
                y += 24;

                bool dit = camData.dithering;
                bool newDit = GUI.Toggle(new Rect(10, y, w - 20, 20), dit, " Dithering");
                if (newDit != dit) camData.dithering = newDit;
                y += 24;
            }

            y = Sec("SRP Batcher", y, w);
            if (urpAsset != null)
            {
                bool srp = urpAsset.useSRPBatcher;
                bool newSrp = GUI.Toggle(new Rect(10, y, w - 20, 20), srp, " SRP Batcher");
                if (newSrp != srp) urpAsset.useSRPBatcher = newSrp;
                y += 24;
            }
        }

        // ============ WORLD TAB ============
        private float reflectionIntensity = 1f;
        private int reflectionBounces = 1;
        private int reflectionRes = 128;
        private bool realtimeProbes = true;
        private float ambientIntensity = 1f;
        private float lodBias = 1f;
        private int aniso = 1;
        private float materialSmoothBoost = 0f;
        private float materialMetalBoost = 0f;
        private bool worldModified = false;
        private bool probeSpawned = false;

        void DrawWorld(float w)
        {
            float y = 0;

            y = Sec("Reflections", y, w);
            GUI.Label(new Rect(10, y, 170, 20), "Intensity: " + reflectionIntensity.ToString("F2"), labelStyle);
            reflectionIntensity = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), reflectionIntensity, 0, 3);
            RenderSettings.reflectionIntensity = reflectionIntensity;
            y += 24;

            GUI.Label(new Rect(10, y, 170, 20), "Bounces: " + reflectionBounces, labelStyle);
            int[] bounceOpts = {1, 2, 3, 4, 5};
            for (int i = 0; i < 5; i++)
                if (GUI.Button(new Rect(180 + i * 42, y, 38, 22), bounceOpts[i].ToString(), reflectionBounces == bounceOpts[i] ? tabActiveStyle : smallBtnStyle))
                { reflectionBounces = bounceOpts[i]; RenderSettings.reflectionBounces = reflectionBounces; }
            y += 28;

            GUI.Label(new Rect(10, y, 170, 20), "Probe Resolution:", labelStyle);
            int[] resOpts = {64, 128, 256, 512, 1024};
            string[] resNames = {"64", "128", "256", "512", "1024"};
            for (int i = 0; i < 5; i++)
                if (GUI.Button(new Rect(180 + i * 50, y, 46, 22), resNames[i], reflectionRes == resOpts[i] ? tabActiveStyle : smallBtnStyle))
                    reflectionRes = resOpts[i];
            y += 28;

            bool newRtp = GUI.Toggle(new Rect(10, y, w - 20, 20), realtimeProbes, " Realtime Reflection Probes");
            if (newRtp != realtimeProbes) { realtimeProbes = newRtp; QualitySettings.realtimeReflectionProbes = realtimeProbes; }
            y += 24;

            if (GUI.Button(new Rect(10, y, w / 2 - 15, 28), "Add Reflection Probe", smallBtnStyle))
                SpawnReflectionProbe();
            if (GUI.Button(new Rect(w / 2 + 5, y, w / 2 - 15, 28), "Refresh All Probes", smallBtnStyle))
                RefreshAllProbes();
            y += 34;

            y = Sec("Ambient Lighting", y, w);
            GUI.Label(new Rect(10, y, 170, 20), "Intensity: " + ambientIntensity.ToString("F2"), labelStyle);
            ambientIntensity = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), ambientIntensity, 0, 3);
            RenderSettings.ambientIntensity = ambientIntensity;
            y += 24;

            Color skyCol = RenderSettings.ambientSkyColor;
            GUI.Label(new Rect(10, y, 170, 20), "Sky Tint R:", labelStyle);
            skyCol.r = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), skyCol.r, 0, 1); y += 20;
            GUI.Label(new Rect(10, y, 170, 20), "Sky Tint G:", labelStyle);
            skyCol.g = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), skyCol.g, 0, 1); y += 20;
            GUI.Label(new Rect(10, y, 170, 20), "Sky Tint B:", labelStyle);
            skyCol.b = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), skyCol.b, 0, 1); y += 22;
            RenderSettings.ambientSkyColor = skyCol;

            y = Sec("Quality", y, w);
            GUI.Label(new Rect(10, y, 170, 20), "LOD Bias: " + lodBias.ToString("F1"), labelStyle);
            lodBias = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), lodBias, 0.5f, 4);
            QualitySettings.lodBias = lodBias;
            y += 24;

            GUI.Label(new Rect(10, y, 170, 20), "Anisotropic:", labelStyle);
            string[] aniNames = {"Off", "Per-Tex", "Forced"};
            for (int i = 0; i < 3; i++)
                if (GUI.Button(new Rect(180 + i * 70, y, 66, 22), aniNames[i], aniso == i ? tabActiveStyle : smallBtnStyle))
                { aniso = i; QualitySettings.anisotropicFiltering = (AnisotropicFiltering)i; }
            y += 28;

            GUI.Label(new Rect(10, y, 170, 20), "Pixel Lights: " + QualitySettings.pixelLightCount, labelStyle);
            int pl = (int)GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), QualitySettings.pixelLightCount, 0, 16);
            QualitySettings.pixelLightCount = pl;
            y += 24;

            y = Sec("Material Boost (All Surfaces)", y, w);
            GUI.Label(new Rect(10, y, 170, 20), "Smoothness+: " + materialSmoothBoost.ToString("F2"), labelStyle);
            materialSmoothBoost = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), materialSmoothBoost, 0, 0.6f);
            y += 24;

            GUI.Label(new Rect(10, y, 170, 20), "Metallic+: " + materialMetalBoost.ToString("F2"), labelStyle);
            materialMetalBoost = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), materialMetalBoost, 0, 0.5f);
            y += 24;

            if (GUI.Button(new Rect(10, y, w - 20, 28), "Apply Material Boost to Scene", smallBtnStyle))
                BoostMaterials();
            y += 34;

            if (GUI.Button(new Rect(10, y, w - 20, 28), "Make All Surfaces Reflective", smallBtnStyle))
                MakeSurfacesReflective();
            y += 34;

            DrawWater(w, ref y);
        }

        void SpawnReflectionProbe()
        {
            if (Camera.main == null) return;
            var probeObj = new GameObject("ModReflectionProbe");
            probeObj.transform.position = Camera.main.transform.position;
            var probe = probeObj.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.EveryFrame;
            probe.resolution = reflectionRes;
            probe.size = new Vector3(200, 100, 200);
            probe.hdr = true;
            probe.intensity = reflectionIntensity;
            probe.boxProjection = true;
            probe.renderDynamicObjects = true;
            probe.nearClipPlane = 0.1f;
            probe.farClipPlane = 300f;
            probeSpawned = true;
            Debug.Log("[GrappleMod] Spawned reflection probe at " + probeObj.transform.position);
        }

        void RefreshAllProbes()
        {
            var probes = FindObjectsOfType<ReflectionProbe>();
            foreach (var p in probes)
            {
                p.resolution = reflectionRes;
                p.intensity = reflectionIntensity;
                p.RenderProbe();
            }
            Debug.Log("[GrappleMod] Refreshed " + probes.Length + " reflection probes");
        }

        void BoostMaterials()
        {
            var renderers = FindObjectsOfType<Renderer>();
            int count = 0;
            foreach (var r in renderers)
            {
                foreach (var mat in r.materials)
                {
                    if (mat == null) continue;
                    if (mat.HasProperty("_Smoothness"))
                    {
                        float s = mat.GetFloat("_Smoothness");
                        mat.SetFloat("_Smoothness", Mathf.Min(s + materialSmoothBoost, 1f));
                    }
                    if (mat.HasProperty("_Metallic"))
                    {
                        float m = mat.GetFloat("_Metallic");
                        mat.SetFloat("_Metallic", Mathf.Min(m + materialMetalBoost, 1f));
                    }
                    // Also boost glossiness for Standard shader
                    if (mat.HasProperty("_Glossiness"))
                    {
                        float g = mat.GetFloat("_Glossiness");
                        mat.SetFloat("_Glossiness", Mathf.Min(g + materialSmoothBoost, 1f));
                    }
                    count++;
                }
            }
            Debug.Log("[GrappleMod] Boosted " + count + " materials");
        }

        void MakeSurfacesReflective()
        {
            var renderers = FindObjectsOfType<Renderer>();
            int count = 0;
            foreach (var r in renderers)
            {
                foreach (var mat in r.materials)
                {
                    if (mat == null) continue;
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Max(mat.GetFloat("_Smoothness"), 0.7f));
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Max(mat.GetFloat("_Metallic"), 0.3f));
                    if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", Mathf.Max(mat.GetFloat("_Glossiness"), 0.7f));
                    if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 1f);
                    if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 1f);
                    count++;
                }
            }
            // Ensure realtime probes
            QualitySettings.realtimeReflectionProbes = true;
            realtimeProbes = true;
            // Spawn a probe if none exists
            var probes = FindObjectsOfType<ReflectionProbe>();
            if (probes.Length == 0) SpawnReflectionProbe();
            Debug.Log("[GrappleMod] Made " + count + " materials reflective");
        }

        // Water settings
        private float waterClarity = 0.7f;
        private float waterSmoothness = 0.95f;
        private float waterWaveSpeed = 1f;
        private Color waterTint = new Color(0.15f, 0.4f, 0.55f, 0.7f);

        void DrawWater(float w, ref float y)
        {
            y = Sec("Water", y, w);
            GUI.Label(new Rect(10, y, 170, 20), "Clarity: " + waterClarity.ToString("F2"), labelStyle);
            waterClarity = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), waterClarity, 0.1f, 1f); y += 24;
            GUI.Label(new Rect(10, y, 170, 20), "Smoothness: " + waterSmoothness.ToString("F2"), labelStyle);
            waterSmoothness = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), waterSmoothness, 0, 1f); y += 24;
            GUI.Label(new Rect(10, y, 170, 20), "Wave Speed: " + waterWaveSpeed.ToString("F1") + "x", labelStyle);
            waterWaveSpeed = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), waterWaveSpeed, 0, 3f); y += 24;
            GUI.Label(new Rect(10, y, 100, 20), "Tint R:", labelStyle);
            waterTint.r = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), waterTint.r, 0, 1); y += 20;
            GUI.Label(new Rect(10, y, 100, 20), "Tint G:", labelStyle);
            waterTint.g = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), waterTint.g, 0, 1); y += 20;
            GUI.Label(new Rect(10, y, 100, 20), "Tint B:", labelStyle);
            waterTint.b = GUI.HorizontalSlider(new Rect(180, y + 4, w - 210, 14), waterTint.b, 0, 1); y += 24;

            float hw = (w - 25) / 2;
            if (GUI.Button(new Rect(10, y, hw, 26), "Apply", smallBtnStyle)) ApplyWater();
            if (GUI.Button(new Rect(15 + hw, y, hw, 26), "Crystal Clear", smallBtnStyle))
            { waterClarity = 0.92f; waterSmoothness = 0.98f; waterWaveSpeed = 0.4f; waterTint = new Color(0.08f, 0.35f, 0.5f, 0.35f); ApplyWater(); }
            y += 32;
            if (GUI.Button(new Rect(10, y, hw, 26), "Deep Ocean", smallBtnStyle))
            { waterClarity = 0.35f; waterSmoothness = 0.88f; waterWaveSpeed = 1.5f; waterTint = new Color(0.04f, 0.12f, 0.3f, 0.88f); ApplyWater(); }
            if (GUI.Button(new Rect(15 + hw, y, hw, 26), "Tropical", smallBtnStyle))
            { waterClarity = 0.88f; waterSmoothness = 0.95f; waterWaveSpeed = 0.6f; waterTint = new Color(0.04f, 0.5f, 0.55f, 0.4f); ApplyWater(); }
            y += 32;
        }

        void ApplyWater()
        {
            var renderers = FindObjectsOfType<Renderer>();
            int count = 0;
            foreach (var r in renderers)
            {
                if (!IsWater(r.gameObject)) continue;
                foreach (var mat in r.materials)
                {
                    if (mat == null) continue;
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", waterSmoothness);
                    if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", waterSmoothness);
                    if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 1f);
                    if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 1f);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", waterTint);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", waterTint);
                    if (mat.HasProperty("_ShallowColor")) mat.SetColor("_ShallowColor", new Color(waterTint.r + 0.1f, waterTint.g + 0.15f, waterTint.b + 0.1f, waterTint.a * 0.5f));
                    if (mat.HasProperty("_DeepColor")) mat.SetColor("_DeepColor", new Color(waterTint.r * 0.4f, waterTint.g * 0.4f, waterTint.b * 0.6f, waterTint.a));
                    if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", 1f - waterClarity * 0.6f);
                    if (mat.HasProperty("_Transparency")) mat.SetFloat("_Transparency", waterClarity);
                    if (mat.HasProperty("_DepthFade")) mat.SetFloat("_DepthFade", waterClarity * 5f);
                    if (mat.HasProperty("_WaveSpeed")) mat.SetFloat("_WaveSpeed", waterWaveSpeed);
                    if (mat.HasProperty("_Speed")) mat.SetFloat("_Speed", waterWaveSpeed);
                    if (mat.HasProperty("_NormalSpeed")) mat.SetFloat("_NormalSpeed", waterWaveSpeed * 0.5f);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 2f);
                    if (mat.HasProperty("_NormalStrength")) mat.SetFloat("_NormalStrength", 1.5f);
                    if (mat.HasProperty("_FoamColor")) mat.SetColor("_FoamColor", Color.white);
                    if (mat.HasProperty("_RefractionStrength")) mat.SetFloat("_RefractionStrength", (1f - waterClarity) * 0.4f);
                    count++;
                }
            }
            Debug.Log("[GrappleMod] Water: " + count + " materials");
        }

        bool IsWater(GameObject obj)
        {
            string n = obj.name.ToLower();
            if (n.Contains("water") || n.Contains("ocean") || n.Contains("lake") || n.Contains("river")) return true;
            if (obj.GetComponent<Bitgem.VFX.StylisedWater.WaterVolumeBase>() != null) return true;
            var p = obj.transform.parent;
            while (p != null) { if (p.name.ToLower().Contains("water")) return true; p = p.parent; }
            return false;
        }

        void EnhanceWater()
        {
            waterClarity = 0.85f; waterSmoothness = 0.95f; waterWaveSpeed = 0.8f;
            waterTint = new Color(0.1f, 0.38f, 0.52f, 0.5f);
            ApplyWater();
        }

        // ============ GAMEPLAY TAB ============
        void DrawGameplay(float w)
        {
            float y = 0;
            y = Sec("Movement", y, w);

            GUI.Label(new Rect(10, y, 150, 20), "Speed: " + speedMult.ToString("F1") + "x", labelStyle);
            speedMult = GUI.HorizontalSlider(new Rect(170, y + 4, w - 200, 14), speedMult, 0.5f, 5f);
            y += 26;

            GUI.Label(new Rect(10, y, 150, 20), "Jump: " + jumpMult.ToString("F1") + "x", labelStyle);
            jumpMult = GUI.HorizontalSlider(new Rect(170, y + 4, w - 200, 14), jumpMult, 0.5f, 5f);
            y += 26;

            GUI.Label(new Rect(10, y, 150, 20), "Max Speed: " + velMult.ToString("F1") + "x", labelStyle);
            velMult = GUI.HorizontalSlider(new Rect(170, y + 4, w - 200, 14), velMult, 0.5f, 5f);
            y += 26;

            if (player != null && defaultSpeed > 0)
            {
                SetF(player, "speed", defaultSpeed * speedMult);
                SetF(player, "jumpForce", defaultJump * jumpMult);
                SetF(player, "maxVelocity", defaultMaxVel * velMult);
            }

            y = Sec("Camera", y, w);

            GUI.Label(new Rect(10, y, 150, 20), "FOV: " + fov.ToString("F0"), labelStyle);
            fov = GUI.HorizontalSlider(new Rect(170, y + 4, w - 200, 14), fov, 40, 140);
            y += 26;

            GUI.Label(new Rect(10, y, 150, 20), "Sensitivity: " + sensMult.ToString("F1") + "x", labelStyle);
            sensMult = GUI.HorizontalSlider(new Rect(170, y + 4, w - 200, 14), sensMult, 0.2f, 3f);
            y += 26;

            if (Camera.main != null) Camera.main.fieldOfView = fov;
            if (camCtrl != null && defaultSens > 0)
                SetF(camCtrl, "sensitivity", defaultSens * sensMult);

            y = Sec("Extras", y, w);
            bool newArms = GUI.Toggle(new Rect(10, y, w - 20, 20), DualGrapple.showArms, " Show Arms & Fists");
            if (newArms != DualGrapple.showArms) DualGrapple.showArms = newArms;
            y += 26;

            y += 10;
            if (GUI.Button(new Rect(10, y, w - 20, 34), "Reset All to Default", presetBtnStyle))
            { speedMult = 1; jumpMult = 1; velMult = 1; sensMult = 1; fov = defaultFov > 0 ? defaultFov : 80; DualGrapple.showArms = true; }
        }

        // ============ PRESETS TAB ============
        private string textureState = "ultra"; // "original" or "ultra"

        void DrawPresets(float w)
        {
            float y = 0;
            float hw = (w - 25) / 2;

            // === MASTER PRESETS ===
            y = Sec("Master Presets (Graphics + Textures)", y, w);
            var goldBtn = new GUIStyle(presetBtnStyle);
            goldBtn.normal.textColor = new Color(1f, 0.85f, 0.2f);
            goldBtn.fontStyle = FontStyle.Bold;

            if (GUI.Button(new Rect(10, y, w - 20, 40), "ULTRA MAX (Best Graphics)", goldBtn))
            { ApplyPreset("ultra"); }
            y += 46;

            if (GUI.Button(new Rect(10, y, w - 20, 36), "Original (Fully Vanilla)", presetBtnStyle))
            { ApplyPreset("vanilla"); ResetRendering(); }
            y += 48;

            // === GRAPHICS PRESETS ===
            y = Sec("Graphics Presets (shaders only, no texture change)", y, w);

            if (GUI.Button(new Rect(10, y, hw, 34), "Cinematic", presetBtnStyle)) ApplyPreset("cinema");
            if (GUI.Button(new Rect(15 + hw, y, hw, 34), "Dreamy", presetBtnStyle)) ApplyPreset("dreamy");
            y += 40;

            if (GUI.Button(new Rect(10, y, hw, 34), "Cyberpunk", presetBtnStyle)) ApplyPreset("cyber");
            if (GUI.Button(new Rect(15 + hw, y, hw, 34), "Neon Nights", presetBtnStyle)) ApplyPreset("neon");
            y += 40;

            if (GUI.Button(new Rect(10, y, hw, 34), "Noir / B&W", presetBtnStyle)) ApplyPreset("noir");
            if (GUI.Button(new Rect(15 + hw, y, hw, 34), "Horror", presetBtnStyle)) ApplyPreset("horror");
            y += 40;

            if (GUI.Button(new Rect(10, y, hw, 34), "Painterly", presetBtnStyle)) ApplyPreset("paint");
            if (GUI.Button(new Rect(15 + hw, y, hw, 34), "Retro CRT", presetBtnStyle)) ApplyPreset("crt");
            y += 40;

            if (GUI.Button(new Rect(10, y, hw, 34), "Cel-Shaded", presetBtnStyle)) ApplyPreset("cel");
            if (GUI.Button(new Rect(15 + hw, y, hw, 34), "Sketch", presetBtnStyle)) ApplyPreset("sketch");
            y += 40;

            if (GUI.Button(new Rect(10, y, hw, 34), "Pixelated", presetBtnStyle)) ApplyPreset("pixel");
            if (GUI.Button(new Rect(15 + hw, y, hw, 34), "Reset Shaders", presetBtnStyle)) ApplyPreset("vanilla");
            y += 46;

            // === MASTER PRESETS — EVERYTHING ===
            y = Sec("Master Presets (controls EVERYTHING)", y, w);
            GUI.Label(new Rect(10, y, w, 18), "These set graphics, rendering, textures, water, reflections, gameplay — all at once.",
                new GUIStyle(labelStyle) { fontSize = 11, normal = { textColor = new Color(0.5f, 0.5f, 0.5f) } }); y += 22;

            var masterBtn = new GUIStyle(presetBtnStyle);
            masterBtn.fontSize = 15;
            masterBtn.fixedHeight = 42;
            var masterGold = new GUIStyle(masterBtn);
            masterGold.normal.textColor = new Color(1f, 0.85f, 0.15f);
            masterGold.fontStyle = FontStyle.Bold;

            if (GUI.Button(new Rect(10, y, w - 20, 44), "ABSOLUTE MAX — Everything Maxed", masterGold))
                ApplyMaster("absmax");
            y += 50;

            if (GUI.Button(new Rect(10, y, w - 20, 42), "Ultra Realistic — Max + Cinematic Color", masterBtn))
                ApplyMaster("realistic");
            y += 48;

            if (GUI.Button(new Rect(10, y, w - 20, 42), "Performance — Good Looks, Smooth FPS", masterBtn))
                ApplyMaster("performance");
            y += 48;

            if (GUI.Button(new Rect(10, y, w - 20, 42), "Stylized — Cel-Shaded + Clear Water", masterBtn))
                ApplyMaster("stylized");
            y += 48;

            if (GUI.Button(new Rect(10, y, w - 20, 42), "Atmospheric — Fog + God Rays + Dreamy", masterBtn))
                ApplyMaster("atmospheric");
            y += 48;

            if (GUI.Button(new Rect(10, y, w - 20, 42), "Dark Realism — Noir + Deep Water + AO", masterBtn))
                ApplyMaster("darkrealism");
            y += 48;

            if (GUI.Button(new Rect(10, y, w - 20, 42), "Completely Vanilla — Reset Absolutely Everything", masterBtn))
                ApplyMaster("fullreset");
            y += 54;

            // === WATER STYLE PRESETS ===
            y = Sec("Water Style Presets", y, w);
            GUI.Label(new Rect(10, y, w, 18), "Full water overhaul with physics, waves, and material changes.",
                new GUIStyle(labelStyle) { fontSize = 11, normal = { textColor = new Color(0.4f, 0.6f, 0.8f) } }); y += 22;

            var waterBtn = new GUIStyle(masterBtn);
            waterBtn.normal.textColor = new Color(0.3f, 0.7f, 1f);

            if (GUI.Button(new Rect(10, y, w - 20, 42), "Blender Water — Smooth Realistic Waves", waterBtn))
                ApplyWaterPreset("blender");
            y += 48;

            if (GUI.Button(new Rect(10, y, w - 20, 42), "Minecraft Shader Water — Animated Toon Waves", waterBtn))
                ApplyWaterPreset("minecraft");
            y += 48;

            if (GUI.Button(new Rect(10, y, w - 20, 42), "Realistic Ocean — Subtle Deep Waves", waterBtn))
                ApplyWaterPreset("realistic");
            y += 48;

            if (GUI.Button(new Rect(10, y, w - 20, 42), "Reset Water — Vanilla", waterBtn))
                ApplyWaterPreset("reset");
            y += 48;
        }

        void ApplyMaster(string m)
        {
            FindReferences();

            switch (m)
            {
                case "absmax":
                    // Graphics: ultra
                    ApplyPreset("ultra");
                    // Textures: 4K
                    
                    // Water: crystal clear + reflective
                    waterClarity = 0.92f; waterSmoothness = 0.98f; waterWaveSpeed = 0.5f;
                    waterTint = new Color(0.08f, 0.35f, 0.52f, 0.35f); ApplyWater();
                    // Extra: fog, sunshafts, lens flares all on
                    if (fog != null) { fog.active = true; fog.globalDensity.Override(0.15f); fog.fogStartDistance.Override(30f); fog.fogEndDistance.Override(200f); }
                    // Gameplay: slightly wider FOV
                    fov = 90; if (Camera.main != null) Camera.main.fieldOfView = 90;
                    break;

                case "realistic":
                    ApplyPreset("ultra");
                    
                    // Cinematic color grading on top
                    if (colorAdj != null) { colorAdj.active = true; colorAdj.contrast.Override(12f); colorAdj.saturation.Override(-5f); colorAdj.postExposure.Override(-0.1f); }
                    if (whiteBalance != null) { whiteBalance.active = true; whiteBalance.temperature.Override(-5f); }
                    if (filmGrain != null) { filmGrain.active = true; filmGrain.intensity.Override(0.12f); }
                    // Water: tropical realistic
                    waterClarity = 0.85f; waterSmoothness = 0.96f; waterWaveSpeed = 0.7f;
                    waterTint = new Color(0.06f, 0.4f, 0.5f, 0.45f); ApplyWater();
                    // Fog for depth
                    if (fog != null) { fog.active = true; fog.globalDensity.Override(0.08f); fog.fogStartDistance.Override(50f); fog.fogEndDistance.Override(300f); }
                    fov = 85; if (Camera.main != null) Camera.main.fieldOfView = 85;
                    break;

                case "performance":
                    ApplyPreset("vanilla");
                    
                    // Light post-processing only
                    if (bloom != null) { bloom.active = true; bloom.intensity.Override(0.6f); bloom.threshold.Override(1.2f); }
                    if (sharpen != null) { sharpen.active = true; sharpen.amount.Override(0.3f); }
                    // Low rendering
                    if (urpAsset != null) { urpAsset.renderScale = 0.85f; renderScale = 0.85f; urpAsset.msaaSampleCount = 1; msaa = 1; urpAsset.shadowDistance = 40; shadowDist = 40; urpAsset.shadowCascadeCount = 1; shadowCascades = 1; }
                    if (camData != null) { camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing; antialiasMode = 1; }
                    QualitySettings.lodBias = 1f; lodBias = 1f;
                    // Default water
                    waterClarity = 0.7f; waterSmoothness = 0.8f; waterWaveSpeed = 1f;
                    waterTint = new Color(0.15f, 0.4f, 0.55f, 0.7f); ApplyWater();
                    break;

                case "stylized":
                    ApplyPreset("cel");
                    
                    // Crystal clear water
                    waterClarity = 0.95f; waterSmoothness = 0.9f; waterWaveSpeed = 0.3f;
                    waterTint = new Color(0.1f, 0.5f, 0.6f, 0.3f); ApplyWater();
                    // Rendering mid-high
                    if (urpAsset != null) { urpAsset.renderScale = 1.25f; renderScale = 1.25f; urpAsset.msaaSampleCount = 4; msaa = 4; }
                    if (camData != null) { camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; antialiasMode = 2; }
                    // Brighter
                    if (colorAdj != null) { colorAdj.active = true; colorAdj.saturation.Override(30f); colorAdj.contrast.Override(20f); colorAdj.postExposure.Override(0.1f); }
                    break;

                case "atmospheric":
                    ApplyPreset("dreamy");
                    
                    // Heavy fog + god rays
                    if (fog != null) { fog.active = true; fog.globalDensity.Override(0.25f); fog.fogStartDistance.Override(15f); fog.fogEndDistance.Override(120f); }
                    if (sunshafts != null) { sunshafts.active = true; sunshafts.sunShaftIntensity.Override(1.2f); sunshafts.length.Override(0.6f); }
                    if (lightStreaks != null) { lightStreaks.active = true; lightStreaks.intensity.Override(0.4f); }
                    // Deep mysterious water
                    waterClarity = 0.45f; waterSmoothness = 0.92f; waterWaveSpeed = 0.4f;
                    waterTint = new Color(0.05f, 0.2f, 0.35f, 0.8f); ApplyWater();
                    // Max rendering
                    if (urpAsset != null) { urpAsset.renderScale = 1.5f; renderScale = 1.5f; urpAsset.msaaSampleCount = 4; msaa = 4; urpAsset.shadowDistance = 120; shadowDist = 120; urpAsset.shadowCascadeCount = 4; shadowCascades = 4; }
                    if (camData != null) { camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; antialiasMode = 2; }
                    break;

                case "darkrealism":
                    ApplyPreset("noir");
                    
                    // Max AO
                    if (hbao != null) { hbao.active = true; hbao.intensity.Override(2.5f); hbao.radius.Override(1.5f); }
                    // Deep dark water
                    waterClarity = 0.25f; waterSmoothness = 0.85f; waterWaveSpeed = 1.2f;
                    waterTint = new Color(0.02f, 0.05f, 0.12f, 0.95f); ApplyWater();
                    // Rendering
                    if (urpAsset != null) { urpAsset.renderScale = 1.5f; renderScale = 1.5f; urpAsset.shadowDistance = 150; shadowDist = 150; urpAsset.shadowCascadeCount = 4; shadowCascades = 4; }
                    // Subtle fog
                    if (fog != null) { fog.active = true; fog.globalDensity.Override(0.12f); fog.fogStartDistance.Override(20f); fog.fogEndDistance.Override(100f); }
                    // Reflections
                    RenderSettings.reflectionIntensity = 2.5f; reflectionIntensity = 2.5f;
                    RenderSettings.reflectionBounces = 4; reflectionBounces = 4;
                    BoostMaterials();
                    SpawnReflectionProbe();
                    break;

                case "fullreset":
                    ApplyPreset("vanilla");
                    
                    ResetRendering();
                    // Reset water
                    waterClarity = 0.7f; waterSmoothness = 0.8f; waterWaveSpeed = 1f;
                    waterTint = new Color(0.15f, 0.4f, 0.55f, 0.7f);
                    // Reset gameplay
                    speedMult = 1; jumpMult = 1; velMult = 1; sensMult = 1;
                    fov = defaultFov > 0 ? defaultFov : 80;
                    if (Camera.main != null) Camera.main.fieldOfView = fov;
                    RenderSettings.reflectionIntensity = 1f; reflectionIntensity = 1f;
                    RenderSettings.reflectionBounces = 1; reflectionBounces = 1;
                    RenderSettings.ambientIntensity = 1f; ambientIntensity = 1f;
                    // Kill water animator
                    var wa = FindObjectOfType<WaterAnimator>();
                    if (wa != null) wa.Deactivate();
                    break;
            }
        }

        private WaterAnimator waterAnimator;

        void ApplyWaterPreset(string style)
        {
            FindReferences();

            if (style == "reset")
            {
                if (waterAnimator != null) waterAnimator.Deactivate();
                return;
            }

            // Create or get water animator
            if (waterAnimator == null)
            {
                var go = gameObject;
                waterAnimator = go.GetComponent<WaterAnimator>();
                if (waterAnimator == null)
                    waterAnimator = go.AddComponent<WaterAnimator>();
            }

            switch (style)
            {
                case "blender":
                    // Smooth, glassy, realistic — like Blender's ocean modifier
                    waterClarity = 0.8f; waterSmoothness = 0.97f; waterWaveSpeed = 0.6f;
                    waterTint = new Color(0.06f, 0.22f, 0.35f, 0.55f);
                    ApplyWater();
                    waterAnimator.Setup("blender");
                    // Add subtle fog for underwater depth illusion
                    if (fog != null) { fog.active = true; fog.globalDensity.Override(0.06f); fog.fogStartDistance.Override(40f); fog.fogEndDistance.Override(250f); }
                    // Reflections for water
                    RenderSettings.reflectionIntensity = 1.3f; reflectionIntensity = 1.3f;
                    QualitySettings.realtimeReflectionProbes = true;
                    SpawnReflectionProbe();
                    break;

                case "minecraft":
                    // Animated, slightly blocky, bright toon water — like BSL/Complementary shaders
                    waterClarity = 0.75f; waterSmoothness = 0.85f; waterWaveSpeed = 1.2f;
                    waterTint = new Color(0.1f, 0.45f, 0.6f, 0.5f);
                    ApplyWater();
                    waterAnimator.Setup("minecraft");
                    // Boost saturation for shader-pack look
                    if (colorAdj != null) { colorAdj.active = true; colorAdj.saturation.Override(15f); colorAdj.postExposure.Override(-0.1f); }
                    if (bloom != null) { bloom.active = true; bloom.intensity.Override(0.4f); bloom.threshold.Override(1.2f); }
                    break;

                case "realistic":
                    // Subtle, deep, natural ocean
                    waterClarity = 0.6f; waterSmoothness = 0.94f; waterWaveSpeed = 0.4f;
                    waterTint = new Color(0.04f, 0.15f, 0.28f, 0.7f);
                    ApplyWater();
                    waterAnimator.Setup("realistic");
                    if (fog != null) { fog.active = true; fog.globalDensity.Override(0.04f); fog.fogStartDistance.Override(60f); fog.fogEndDistance.Override(350f); }
                    RenderSettings.reflectionIntensity = 1.1f; reflectionIntensity = 1.1f;
                    break;
            }
        }

        void SwapTextures(string mode)
        {
            string gameDir = System.IO.Path.Combine(Application.dataPath);
            string backupDir = gameDir + "_backup";

            if (!System.IO.Directory.Exists(backupDir))
            {
                Debug.LogWarning("[GrappleMod] No texture backup found at " + backupDir);
                return;
            }

            string[] assetFiles = { "sharedassets0.assets", "sharedassets1.assets", "sharedassets3.assets", "sharedassets4.assets", "sharedassets7.assets" };

            if (mode == "original")
            {
                // Restore original assets from backup
                foreach (var f in assetFiles)
                {
                    string src = System.IO.Path.Combine(backupDir, f);
                    string dst = System.IO.Path.Combine(gameDir, f);
                    string srcRes = src + ".resS";
                    string dstRes = dst + ".resS";
                    if (System.IO.File.Exists(src))
                    {
                        try { System.IO.File.Copy(src, dst, true); } catch {}
                    }
                    if (System.IO.File.Exists(srcRes))
                    {
                        try { System.IO.File.Copy(srcRes, dstRes, true); } catch {}
                    }
                }
                textureState = "original";
                Debug.Log("[GrappleMod] Restored original textures (restart to see changes)");
            }
            else if (mode == "ultra")
            {
                // Copy ultra assets (current ones are already ultra from our earlier patch)
                // If we previously restored originals, we need to re-patch
                // For now just track the state - the 4K textures are baked in unless user restored
                textureState = "ultra";
                Debug.Log("[GrappleMod] 4K textures active (if restored, need to re-run texture patcher)");
            }
        }

        void ResetRendering()
        {
            if (urpAsset != null)
            {
                urpAsset.renderScale = 1f; renderScale = 1f;
                urpAsset.msaaSampleCount = 1; msaa = 1;
                urpAsset.shadowDistance = 50; shadowDist = 50;
                urpAsset.shadowCascadeCount = 1; shadowCascades = 1;
            }
            if (camData != null)
            {
                camData.antialiasing = AntialiasingMode.None; antialiasMode = 0;
            }
            QualitySettings.lodBias = 1f; lodBias = 1f;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable; aniso = 0;
            QualitySettings.pixelLightCount = 4;
            RenderSettings.reflectionIntensity = 1f; reflectionIntensity = 1f;
            RenderSettings.reflectionBounces = 1; reflectionBounces = 1;
            speedMult = 1; jumpMult = 1; velMult = 1; sensMult = 1;
            fov = defaultFov > 0 ? defaultFov : 80;
        }

        void ApplyPreset(string p)
        {
            DisableAll();
            // Also max out rendering when ultra
            if (p == "ultra" || p == "cinema")
            {
                if (urpAsset != null)
                {
                    urpAsset.renderScale = 1.5f; renderScale = 1.5f;
                    urpAsset.msaaSampleCount = 4; msaa = 4;
                    urpAsset.shadowDistance = 150; shadowDist = 150;
                    urpAsset.shadowCascadeCount = 4; shadowCascades = 4;
                    urpAsset.supportsHDR = true; hdr = true;
                }
                if (camData != null) { camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; antialiasMode = 2; camData.renderPostProcessing = true; }
            }

            switch (p)
            {
                case "vanilla":
                    if (urpAsset != null) { urpAsset.renderScale = 1f; renderScale = 1f; urpAsset.msaaSampleCount = 1; msaa = 1; }
                    break;
                case "crt":
                    On(scanlines); On(tubeDistort); On(filmGrain); On(chromatic); On(vignette); On(colorAdj);
                    if (filmGrain != null) filmGrain.intensity.Override(0.45f);
                    if (chromatic != null) chromatic.intensity.Override(0.25f);
                    if (vignette != null) { vignette.intensity.Override(0.35f); vignette.smoothness.Override(0.5f); }
                    if (colorAdj != null) colorAdj.postExposure.Override(-0.2f);
                    break;
                case "cel":
                    On(edgeDetect); On(posterize); On(colorAdj);
                    if (colorAdj != null) { colorAdj.saturation.Override(25f); colorAdj.contrast.Override(18f); colorAdj.postExposure.Override(-0.15f); }
                    break;
                case "dreamy":
                    On(bloom); On(chromatic); On(vignette); On(colorAdj);
                    if (bloom != null) { bloom.intensity.Override(0.9f); bloom.scatter.Override(0.65f); bloom.threshold.Override(1f); }
                    if (chromatic != null) chromatic.intensity.Override(0.06f);
                    if (vignette != null) { vignette.intensity.Override(0.25f); vignette.smoothness.Override(0.5f); }
                    if (colorAdj != null) { colorAdj.saturation.Override(10f); colorAdj.postExposure.Override(-0.25f); }
                    break;
                case "noir":
                    On(colorAdj); On(vignette); On(filmGrain);
                    if (colorAdj != null) { colorAdj.saturation.Override(-100f); colorAdj.contrast.Override(30f); }
                    if (vignette != null) vignette.intensity.Override(0.4f);
                    if (filmGrain != null) filmGrain.intensity.Override(0.35f);
                    break;
                case "sketch":
                    On(sketch); On(edgeDetect); On(colorAdj);
                    if (colorAdj != null) colorAdj.saturation.Override(-75f);
                    break;
                case "pixel":
                    On(pixelize); On(posterize); On(colorAdj);
                    if (colorAdj != null) { colorAdj.saturation.Override(18f); colorAdj.contrast.Override(12f); }
                    break;
                case "paint":
                    On(kuwahara); On(colorAdj); On(bloom);
                    if (colorAdj != null) { colorAdj.saturation.Override(20f); colorAdj.postExposure.Override(-0.2f); }
                    if (bloom != null) { bloom.intensity.Override(0.5f); bloom.threshold.Override(1.2f); }
                    break;
                case "cyber":
                    On(bloom); On(chromatic); On(colorAdj); On(scanlines); On(vignette);
                    if (bloom != null) { bloom.intensity.Override(1.2f); bloom.threshold.Override(0.9f); }
                    if (chromatic != null) chromatic.intensity.Override(0.3f);
                    if (colorAdj != null) { colorAdj.saturation.Override(35f); colorAdj.hueShift.Override(30f); colorAdj.contrast.Override(15f); colorAdj.postExposure.Override(-0.3f); }
                    if (vignette != null) vignette.intensity.Override(0.3f);
                    break;
                case "horror":
                    On(vignette); On(filmGrain); On(colorAdj); On(chromatic);
                    if (vignette != null) { vignette.intensity.Override(0.55f); vignette.smoothness.Override(0.4f); }
                    if (filmGrain != null) filmGrain.intensity.Override(0.6f);
                    if (colorAdj != null) { colorAdj.saturation.Override(-40f); colorAdj.contrast.Override(25f); colorAdj.postExposure.Override(-0.4f); }
                    if (chromatic != null) chromatic.intensity.Override(0.2f);
                    break;

                case "ultra":
                    // === MAX QUALITY — tuned to not blow out ===
                    On(bloom);
                    if (bloom != null) { bloom.intensity.Override(0.6f); bloom.threshold.Override(1.1f); bloom.scatter.Override(0.55f); }
                    On(hbao);
                    if (hbao != null) { hbao.intensity.Override(1.5f); hbao.radius.Override(1f); }
                    On(sunshafts);
                    if (sunshafts != null) { sunshafts.sunShaftIntensity.Override(0.35f); sunshafts.length.Override(0.4f); sunshafts.falloff.Override(0.8f); }
                    On(lightStreaks);
                    if (lightStreaks != null) { lightStreaks.intensity.Override(0.12f); lightStreaks.luminanceThreshold.Override(1.3f); lightStreaks.blur.Override(1.5f); }
                    On(lensFlares);
                    if (lensFlares != null) { lensFlares.intensity.Override(0.1f); lensFlares.luminanceThreshold.Override(1.5f); lensFlares.chromaticAbberation.Override(0.4f); }
                    On(sharpen);
                    if (sharpen != null) { sharpen.amount.Override(0.4f); sharpen.radius.Override(0.8f); }
                    On(vignette);
                    if (vignette != null) { vignette.intensity.Override(0.2f); vignette.smoothness.Override(0.4f); }
                    On(colorAdj);
                    if (colorAdj != null) { colorAdj.contrast.Override(6f); colorAdj.saturation.Override(5f); colorAdj.postExposure.Override(-0.15f); }
                    On(chromatic);
                    if (chromatic != null) chromatic.intensity.Override(0.03f);

                    // Reflections — subtle not blinding
                    RenderSettings.reflectionIntensity = 1.2f; reflectionIntensity = 1.2f;
                    RenderSettings.reflectionBounces = 3; reflectionBounces = 3;
                    QualitySettings.realtimeReflectionProbes = true; realtimeProbes = true;
                    QualitySettings.lodBias = 3f; lodBias = 3f;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; aniso = 2;
                    QualitySettings.pixelLightCount = 8;
                    QualitySettings.shadowDistance = 150;
                    QualitySettings.shadowResolution = UnityEngine.ShadowResolution.VeryHigh;

                    // Subtle material boost — not too shiny
                    materialSmoothBoost = 0.05f;
                    materialMetalBoost = 0.02f;
                    BoostMaterials();
                    SpawnReflectionProbe();
                    EnhanceWater();
                    break;

                case "cinema":
                    On(blackBars);
                    On(bloom);
                    if (bloom != null) { bloom.intensity.Override(0.4f); bloom.threshold.Override(1.2f); bloom.scatter.Override(0.5f); }
                    On(vignette);
                    if (vignette != null) { vignette.intensity.Override(0.35f); vignette.smoothness.Override(0.45f); }
                    On(colorAdj);
                    if (colorAdj != null) { colorAdj.contrast.Override(12f); colorAdj.saturation.Override(-10f); colorAdj.postExposure.Override(-0.25f); }
                    On(whiteBalance);
                    if (whiteBalance != null) { whiteBalance.temperature.Override(-8f); }
                    On(filmGrain);
                    if (filmGrain != null) filmGrain.intensity.Override(0.2f);
                    On(chromatic);
                    if (chromatic != null) chromatic.intensity.Override(0.06f);
                    On(sharpen);
                    if (sharpen != null) { sharpen.amount.Override(0.35f); sharpen.radius.Override(0.8f); }
                    On(hbao);
                    if (hbao != null) { hbao.intensity.Override(1.5f); hbao.radius.Override(1f); }
                    On(sunshafts);
                    if (sunshafts != null) { sunshafts.sunShaftIntensity.Override(0.5f); sunshafts.falloff.Override(0.8f); }
                    break;

                case "neon":
                    On(bloom);
                    if (bloom != null) { bloom.intensity.Override(1.5f); bloom.threshold.Override(0.8f); bloom.scatter.Override(0.7f); }
                    On(colorAdj);
                    if (colorAdj != null) { colorAdj.saturation.Override(60f); colorAdj.contrast.Override(20f); colorAdj.postExposure.Override(-0.3f); }
                    On(colorSplit);
                    if (colorSplit != null) colorSplit.offset.Override(2f);
                    On(chromatic);
                    if (chromatic != null) chromatic.intensity.Override(0.5f);
                    On(vignette);
                    if (vignette != null) { vignette.intensity.Override(0.4f); }
                    On(sharpen);
                    if (sharpen != null) sharpen.amount.Override(0.4f);
                    break;
            }
        }

        void DisableAll()
        {
            Off(bloom); Off(vignette); Off(chromatic); Off(colorAdj); Off(filmGrain); Off(motionBlur); Off(dof); Off(lensDist); Off(whiteBalance); Off(splitToning);
            Off(pixelize); Off(scanlines); Off(edgeDetect); Off(dithering); Off(colorize); Off(posterize); Off(sketch); Off(mosaic);
            Off(hueShift); Off(kuwahara); Off(tubeDistort); Off(speedLines); Off(sharpen); Off(blur); Off(radialBlur); Off(blackBars);
            Off(lightStreaks); Off(fog); Off(sunshafts); Off(lensFlares); Off(gradient); Off(colorSplit);
        }

        void On(VolumeComponent c) { if (c != null) c.active = true; }
        void Off(VolumeComponent c) { if (c != null) c.active = false; }

        // UI helpers
        float Sec(string title, float y, float w)
        {
            GUI.Box(new Rect(5, y, w - 10, 22), "", sectionStyle);
            GUI.Label(new Rect(10, y + 1, w, 20), title, new GUIStyle(labelStyle) { fontStyle = FontStyle.Bold, fontSize = 13 });
            return y + 26;
        }

        float Toggle(VolumeComponent e, float y, float w)
        {
            if (e == null) return y;
            bool a = e.active;
            bool n = GUI.Toggle(new Rect(10, y, w - 20, 20), a, a ? " Enabled" : " Disabled");
            if (n != a) e.active = n;
            return y + 22;
        }

        float Slider(string name, ClampedFloatParameter p, float min, float max, float y, float w)
        {
            if (p == null) return y;
            p.overrideState = true;
            GUI.Label(new Rect(10, y, 130, 18), name, labelStyle);
            GUI.Label(new Rect(w - 55, y, 50, 18), p.value.ToString("F2"), sliderLabelStyle);
            p.value = GUI.HorizontalSlider(new Rect(140, y + 4, w - 210, 14), p.value, min, max);
            return y + 22;
        }

        float Slider(string name, FloatParameter p, float min, float max, float y, float w)
        {
            if (p == null) return y;
            p.overrideState = true;
            GUI.Label(new Rect(10, y, 130, 18), name, labelStyle);
            GUI.Label(new Rect(w - 55, y, 50, 18), p.value.ToString("F2"), sliderLabelStyle);
            p.value = GUI.HorizontalSlider(new Rect(140, y + 4, w - 210, 14), p.value, min, max);
            return y + 22;
        }

        static T GetF<T>(object o, string n)
        {
            var f = o.GetType().GetField(n, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return f != null ? (T)f.GetValue(o) : default(T);
        }

        static void SetF(object o, string n, object v)
        {
            var f = o.GetType().GetField(n, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f != null) f.SetValue(o, v);
        }
    }
}
