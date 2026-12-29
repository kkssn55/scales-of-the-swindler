using System;
using System.Collections.Generic;
using RiggedScale.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiggedScale
{
    /// <summary>
    /// 화면의 렌즈와 필름. 장면 카메라는 HDR 그림에 그리고, 이 카메라가 빛줄기, 초점, 빛 번짐, 색을 입혀 화면에 옮긴다.
    /// 등의 그림자 지도도 여기서 그린다. 빛의 값(NoirRig)은 PrototypeGame이 프레임마다 채운다.
    /// 셰이더를 못 쓰는 장치에서는 장면 카메라가 화면에 바로 그린다 (Standard 재질).
    /// </summary>
    public sealed class NoirLook : MonoBehaviour
    {
        /// <summary>그림자를 드리우는 것의 레이어와, 드리우지 않는 것(방, 유령, 표시)의 레이어. 유니티에 처음부터 있는 레이어만 쓴다.</summary>
        public const int CastLayer = 0, PlainLayer = 1;

        public const int LowestStep = SceneSampling.LowestStep;

        /// <summary>0이 가장 좋다. 느린 장치에서는 저절로 올라간다 (PicturePace).</summary>
        public int Step { get; private set; }
        /// <summary>그래픽 카드 없이 CPU로 그리는 장치인가 (CI의 가상 화면).</summary>
        public static bool SoftwareRenderer { get; private set; }
        /// <summary>느와르 셰이더를 쓸 수 있는가.</summary>
        public bool Supported { get; private set; }
        /// <summary>끄면 저절로 화질을 낮추지 않는다 (스크린샷).</summary>
        public bool AutoStep = true;
        public int Still { get; set; }
        public bool PortraitStill { get; set; }
        internal bool ObserveSampling { get; set; }
        internal bool CachesStills { get { return SoftwareRenderer || Step >= 3; } }
        int stillKey, stillStep;
        bool keptFrame;

        public readonly NoirRig rig = new NoirRig();

        Camera scene, output, keyCam;
        RenderTexture sceneTex, shadowTex, filmTex;
        int requestedSamples, requestedWidth, requestedHeight;
        bool compact, lens, filmReady, directOnly;
        int textureLimit;
        Shader shadowShader;
        Material post, standard;
        readonly Material[] skins = new Material[7];
        Material ghostMat, puffMat, moteMat;
        Texture2D noise, relief, clear;
        Mesh motes;
        readonly Vector4[] ptPos = new Vector4[NoirRig.Points], ptCol = new Vector4[NoirRig.Points];
        readonly PicturePace pace = new PicturePace();
        bool unseen;            // 아무도 보지 않는 실행: 장면을 그리지 않는다

        static readonly Dictionary<string, int> Ids = new Dictionary<string, int>();
        static int Id(string name)
        {
            int id;
            if (!Ids.TryGetValue(name, out id)) Ids[name] = id = Shader.PropertyToID(name);
            return id;
        }

        public static NoirLook Create(Transform parent, Camera scene)
        {
            var go = new GameObject("Noir Output");
            go.transform.SetParent(parent, false);
            Camera cam = go.AddComponent<Camera>();
            cam.cullingMask = 0;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.depth = scene.depth + 10f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            var look = go.AddComponent<NoirLook>();
            look.scene = scene;
            look.output = cam;
            look.Build();
            return look;
        }

        void Build()
        {
            string device = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();
            SoftwareRenderer = device.Contains("llvmpipe") || device.Contains("softpipe") || device.Contains("swiftshader") || device.Contains("basic render");
            Step = SoftwareRenderer ? LowestStep : 0;
            compact = Application.isMobilePlatform || Application.platform == RuntimePlatform.WebGLPlayer ||
                (SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize < 1536 && !SoftwareRenderer);
            textureLimit = SystemInfo.maxTextureSize;

            Shader lit = Load("RsLit"), gem = Load("RsGem"), window = Load("RsWindow"), postShader = Load("RsPost");
            Shader patina = Load("RsPatina");
            shadowShader = Load("RsShadow");
            Supported = lit != null && postShader != null && shadowShader != null
                && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null
                && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf) && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat);
            if (!Supported)
            {
                Debug.Log("[화면] 느와르 셰이더를 쓸 수 없는 장치다 (" + SystemInfo.graphicsDeviceType + "). 기본 재질로 그린다");
                standard = Plain();
                output.enabled = false;
                return;
            }

            for (int i = 0; i < skins.Length; i++)
            {
                Skin skin = (Skin)i;
                Shader own = skin == Skin.Gem ? gem : skin == Skin.Window ? window : skin == Skin.Textured ? patina : lit;
                if (own == null) Debug.LogWarning("[화면] " + skin + " 셰이더를 쓸 수 없어 보통 재질로 그린다");
                skins[i] = new Material(own != null ? own : lit) { name = "rs " + skin };
                if (skin < Skin.Gem) skins[i].SetFloat("_Kind", i);
            }
            post = new Material(postShader);
            ghostMat = Optional("RsGhost");
            puffMat = Optional("RsPuff");
            moteMat = Optional("RsMote");

            noise = Tex(NoirTextures.NoiseTile(), NoirTextures.NoiseSize, TextureWrapMode.Repeat);
            relief = Tex(NoirTextures.CoinRelief(), NoirTextures.ReliefSize, TextureWrapMode.Clamp);
            clear = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
            clear.SetPixel(0, 0, new Color(0f, 0f, 0f, 0f));
            clear.Apply();
            Shader.SetGlobalTexture(Id("_RsNoise"), noise);
            Shader.SetGlobalTexture(Id("_RsRelief"), relief);

            var key = new GameObject("Key Shadow Camera");
            key.transform.SetParent(transform, false);
            keyCam = key.AddComponent<Camera>();
            keyCam.enabled = false;
            keyCam.cullingMask = 1 << CastLayer;
            keyCam.clearFlags = CameraClearFlags.SolidColor;
            keyCam.backgroundColor = new Color(100f, 100f, 100f, 100f);
            keyCam.allowHDR = false;
            keyCam.allowMSAA = false;
            keyCam.aspect = 1f;
            keyCam.nearClipPlane = 0.02f;
            keyCam.farClipPlane = 6f;
            keyCam.fieldOfView = NoirRig.ShadowFovDeg;

            scene.allowHDR = true;
            scene.allowMSAA = true;
            scene.clearFlags = CameraClearFlags.SolidColor;
            scene.backgroundColor = new Color(0.01f, 0.01f, 0.014f, 6f);        // 알파는 깊이다: 빈 곳은 멀다
            // 화면이 없는 실행(-batchmode의 테스트)에서도 유니티는 그림에 그리는 카메라를 프레임마다 돌린다. 그래픽 카드가 없는 CI에서는
            // 아무도 안 보는 그 한 장이 0.5초라, 3초 장면 하나가 테스트의 제한 시간을 넘긴다. 카메라는 켜 두고(자리와 시야각을 테스트가 본다) 물건만 안 그린다
            unseen = Application.isBatchMode;
            if (unseen) scene.cullingMask = 0;
            BuildMotes();
        }

        /// <summary>대체 재질: 정점 색을 그대로 칠하는 간단한 셰이더. 그것도 못 쓰면 Standard, 빌드에 그마저 없으면 유니티가 기본 도형에 쓰는 재질을 빌린다.</summary>
        static Material Plain()
        {
            Shader shader = Load("RsBasic");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader != null) return new Material(shader);
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var plain = new Material(cube.GetComponent<Renderer>().sharedMaterial);
            Destroy(cube);
            return plain;
        }

        static Shader Load(string name)
        {
            Shader s = Resources.Load<Shader>("Noir/" + name);
            return s != null && s.isSupported ? s : null;
        }

        static Material Optional(string name)
        {
            Shader s = Load(name);
            return s != null ? new Material(s) { name = "rs " + name } : null;
        }

        static Texture2D Tex(byte[] rgba, int size, TextureWrapMode wrap)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { wrapMode = wrap, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixelData(rgba, 0);
            t.Apply(true, true);
            return t;
        }

        void BuildMotes()
        {
            if (moteMat == null) return;
            const int count = 420;
            var rng = new XorShift32(20261222u);
            var pos = new Vector3[count * 4];
            var uv = new Vector2[count * 4];
            var pick = new Vector4[count * 4];
            var tri = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                var r = new Vector4(rng.NextFloat(), rng.NextFloat(), rng.NextFloat(), rng.NextFloat());
                for (int k = 0; k < 4; k++)
                {
                    uv[i * 4 + k] = new Vector2(k == 0 || k == 1 ? 0f : 1f, k == 1 || k == 2 ? 1f : 0f);
                    pick[i * 4 + k] = r;
                }
                int v = i * 4, t = i * 6;
                tri[t] = v; tri[t + 1] = v + 1; tri[t + 2] = v + 2; tri[t + 3] = v; tri[t + 4] = v + 2; tri[t + 5] = v + 3;
            }
            motes = new Mesh { name = "rs motes", vertices = pos, uv = uv, triangles = tri };
            motes.SetUVs(1, pick);
            motes.bounds = new Bounds(Vector3.zero, Vector3.one * 20f);        // 자리는 셰이더가 정한다
            var go = new GameObject("Motes") { layer = PlainLayer };
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = motes;
            Bare(go.AddComponent<MeshRenderer>()).sharedMaterial = moteMat;
        }

        // ───── 물건 만들기 ─────

        public Material Of(Skin skin) { return Supported ? skins[(int)skin] : standard; }
        /// <summary>반투명한 유령과 연기의 재질. 없으면 null.</summary>
        public Material Ghost { get { return ghostMat; } }
        public Material Puff { get { return puffMat; } }

        static MeshRenderer Bare(MeshRenderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return r;
        }

        /// <summary>메시 하나로 된 물건을 만든다. casts면 등의 그림자를 드리운다.</summary>
        public GameObject Make(string name, Transform parent, Mesh mesh, Material material, bool casts)
        {
            var go = new GameObject(name) { layer = casts ? CastLayer : PlainLayer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            Bare(go.AddComponent<MeshRenderer>()).sharedMaterial = material;
            return go;
        }

        public GameObject Make(string name, Transform parent, Mesh mesh, Skin skin, bool casts = true) { return Make(name, parent, mesh, Of(skin), casts); }

        // ───── 화면 크기 ─────

        /// <summary>재생 로그와 캡처 검사용 실제 MSAA 배수와 가로 렌더링 배율.</summary>
        public int SceneSamples { get { return sceneTex != null ? sceneTex.antiAliasing : 1; } }
        public float ScreenToScene { get { return sceneTex != null && Screen.width > 0 ? sceneTex.width / (float)Screen.width : 1f; } }

        /// <summary>화질을 정한다. 스크린샷은 0, 소프트웨어로 그리는 테스트는 가장 낮은 단계.</summary>
        public void SetStep(int step)
        {
            Step = Mathf.Clamp(step, 0, LowestStep);
            pace.Settle();
        }

        // Ask about the actual HDR/depth combination. A device that can
        // render one format with MSAA need not support all sample counts.
        static int SupportedSamples(int w, int h, int samples)
        {
            if (samples == 1) return 1;
            var desc = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGBHalf, 24)
                { msaaSamples = samples, sRGB = false };
            int supported = SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc);
            if (PicturePace.ProbeFourSamples(samples, supported, w, h))
            {
                desc.msaaSamples = 4;
                supported = SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc);
            }
            return Mathf.Max(1, supported);
        }

        bool CreateScene(int w, int h, int samples)
        {
            int supported = SupportedSamples(w, h, samples);
            if (samples == 4 && supported < 2) supported = SupportedSamples(w, h, 2);
            sceneTex = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "rs scene", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = false,
            };
            while (true)
            {
                sceneTex.antiAliasing = supported;
                if (sceneTex.Create()) return true;
                if (supported <= 1) { Drop(ref sceneTex); return false; }
                int half = supported == 4 ? SupportedSamples(w, h, 2) : 1;
                supported = half == 2 ? 2 : 1;
            }
        }

        bool Fit()
        {
            var q = SceneSampling.Plan(Screen.width, Screen.height, Step, AutoStep, PortraitStill, compact, textureLimit);
            lens = q.lens;
            int samples = PicturePace.SceneSamples(q.msaa, SoftwareRenderer, CaptureDirector.StillsOnly, Step == LowestStep);
            if (sceneTex == null || requestedWidth != q.width || requestedHeight != q.height ||
                requestedSamples != samples || !sceneTex.IsCreated())
            {
                scene.targetTexture = null;
                Drop(ref filmTex);
                Drop(ref sceneTex);
                directOnly = false;
                // Cache the request separately. Never reallocate every frame
                // just because a driver granted fewer samples or pixels.
                requestedWidth = q.width;
                requestedHeight = q.height;
                requestedSamples = samples;
                if (!CreateScene(q.width, q.height, samples) &&
                    !CreateScene(Mathf.Max(16, q.width / 2), Mathf.Max(16, q.height / 2), 1)) return false;
                scene.targetTexture = sceneTex;
                if (ObserveSampling)
                    Debug.Log("RS-AA|" + Time.frameCount + "|" + Screen.width + "x" + Screen.height + "|" +
                        sceneTex.width + "x" + sceneTex.height + "|" + sceneTex.antiAliasing + "|" +
                        Step + "|" + (PortraitStill ? "portrait" : "scene"));
            }
            if (shadowTex == null || shadowTex.width != q.shadow || !shadowTex.IsCreated())
            {
                keyCam.targetTexture = null;
                Drop(ref shadowTex);
                shadowTex = new RenderTexture(q.shadow, q.shadow, 24, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear)
                {
                    name = "rs shadow", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, useMipMap = false,
                };
                if (!shadowTex.Create()) return false;
                keyCam.targetTexture = shadowTex;
            }
            return true;
        }

        static void Drop(ref RenderTexture t)
        {
            if (t == null) return;
            t.Release();
            Destroy(t);
            t = null;
        }

        void Update()
        {
            float dt = PlayerTime.Current.ForQuality;
            if (!Supported || !AutoStep || SoftwareRenderer || keptFrame || Application.isEditor && !Application.isFocused) return;
            int next = pace.Next(Step, LowestStep - 1, dt);
            if (next == Step) return;
            Debug.Log("[화면] " + (next > Step ? "느려서 화질을 한 단계 내린다: " : "다시 빨라져 화질을 한 단계 올린다: ") + next);
            SetStep(next);
        }

        // ───── 한 프레임 ─────

        static Vector4 V(Vec4f v) { return new Vector4(v.x, v.y, v.z, v.w); }
        static void Send(string name, Vec4f v) { Shader.SetGlobalVector(Id(name), V(v)); }

        /// <summary>빛을 셰이더에 넘기고 그림자 지도를 그린다. PrototypeGame이 카메라와 빛을 정한 뒤 LateUpdate에서 돈다.</summary>
        void LateUpdate()
        {
            if (!Supported) return;
            var before = sceneTex;
            if (!Fit())
            {
                // The existing renderers still hold the instanced skin
                // materials. Switch those as well as new objects to the
                // self-lit fallback if even a smaller HDR target fails.
                Debug.LogWarning("[화면] HDR 그림을 할당할 수 없어 화면에 직접 그립니다.");
                scene.targetTexture = null;
                keyCam.targetTexture = null;
                scene.enabled = true;
                scene.allowHDR = false;
                standard = Plain();
                foreach (var skin in skins)
                    if (skin != null) skin.shader = standard.shader;
                Supported = false;
                enabled = output.enabled = false;
                Drop(ref sceneTex);
                Drop(ref shadowTex);
                Drop(ref filmTex);
                return;
            }
            int key = CachesStills ? Still : 0;
            keptFrame = key != 0 && key == stillKey && Step == stillStep && before == sceneTex && sceneTex.IsCreated();
            stillKey = key;
            stillStep = Step;
            if (scene.enabled == keptFrame) scene.enabled = !keptFrame;
            if (keptFrame) return;
            rig.ShadowInfo.x = 1f / shadowTex.width;
            Send("_RsKeyPos", rig.KeyPos); Send("_RsKeyDir", rig.KeyDir); Send("_RsKeyColor", rig.KeyColor); Send("_RsShadowInfo", rig.ShadowInfo);
            for (int i = 0; i < NoirRig.Points; i++) { ptPos[i] = V(rig.PtPos[i]); ptCol[i] = V(rig.PtCol[i]); }
            Shader.SetGlobalVectorArray(Id("_RsPtPos"), ptPos);
            Shader.SetGlobalVectorArray(Id("_RsPtCol"), ptCol);
            Send("_RsWinPos", rig.WinPos); Send("_RsWinHalf", rig.WinHalf); Send("_RsSky", rig.Sky); Send("_RsNeon", rig.Neon); Send("_RsCity", rig.City);
            Send("_RsAmbUp", rig.AmbUp); Send("_RsAmbDown", rig.AmbDown); Send("_RsTable", rig.Table); Send("_RsHaze", rig.Haze); Send("_RsFill", rig.Fill);
            Send("_RsClock", rig.Clock); Send("_RsLens", rig.Lens); Send("_RsBeam", rig.Beam); Send("_RsBloomInfo", rig.BloomInfo); Send("_RsGrade", rig.Grade);
            Send("_RsLift", rig.Lift); Send("_RsGain", rig.Gain); Send("_RsFx", rig.Fx); Send("_RsFlash", rig.Flash); Send("_RsMoteBox", rig.MoteBox); Send("_RsMoteAt", rig.MoteAt);

            var dir = new Vector3(rig.KeyDir.x, rig.KeyDir.y, rig.KeyDir.z);
            keyCam.transform.SetPositionAndRotation(new Vector3(rig.KeyPos.x, rig.KeyPos.y, rig.KeyPos.z),
                Quaternion.LookRotation(dir, Mathf.Abs(dir.normalized.y) > 0.9f ? Vector3.forward : Vector3.up));
            Matrix4x4 half = Matrix4x4.TRS(new Vector3(0.5f, 0.5f, 0.5f), Quaternion.identity, new Vector3(0.5f, 0.5f, 0.5f));
            Shader.SetGlobalMatrix(Id("_RsKeyVP"), half * keyCam.projectionMatrix * keyCam.worldToCameraMatrix);
            if (!unseen) keyCam.RenderWithShader(shadowShader, "RsCast");
            Shader.SetGlobalTexture(Id("_RsShadowMap"), shadowTex);

            Transform t = scene.transform;
            float tan = Mathf.Tan(scene.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Shader.SetGlobalVector(Id("_RsCamPos"), With(t.position, tan));
            float aspect = sceneTex.width / (float)sceneTex.height;
            Shader.SetGlobalVector(Id("_RsCamRight"), With(t.right, aspect));
            Shader.SetGlobalVector(Id("_RsCamUp"), With(t.up, 0f));
            // Keep the volumetric light rays aligned with an off-axis lens.
            var forward = t.forward + t.right * (scene.projectionMatrix.m02 * tan * aspect);
            Shader.SetGlobalVector(Id("_RsCamFwd"), With(forward, 0f));
        }

        static Vector4 With(Vector3 v, float w) { return new Vector4(v.x, v.y, v.z, w); }

        static RenderTexture Temp(int w, int h)
        {
            RenderTexture t = RenderTexture.GetTemporary(Mathf.Max(1, w), Mathf.Max(1, h), 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        const int BloomSteps = 6;
        readonly RenderTexture[] down = new RenderTexture[BloomSteps], up = new RenderTexture[BloomSteps];

        /// <summary>장면 그림에 렌즈와 필름을 입혀 화면에 그린다. 순서는 tools/NoirPreview/view.html과 같다.</summary>
        void OnPostRender()
        {
            if (!Supported || sceneTex == null || Screen.width <= 0 || Screen.height <= 0) return;
            RenderTexture screen = RenderTexture.active;
            int w = sceneTex.width, h = sceneTex.height;
            if (keptFrame && filmReady && filmTex != null && filmTex.IsCreated())
            {
                Present();
                return;
            }
            filmReady = false;
            RenderTexture half = Temp(w / 2, h / 2), bokeh = null, soft = null;
            Graphics.Blit(sceneTex, half, post, 0);
            // A held close-up only pays for depth of field once. Keep
            // the street behind the face soft even if beams were disabled.
            if (lens || (AutoStep && PortraitStill && stillKey != 0))
            {
                bokeh = Temp(w / 2, h / 2);
                Graphics.Blit(half, bokeh, post, 1);
            }
            if (lens)
            {
                RenderTexture beams = Temp(w / 2, h / 2);
                soft = Temp(w / 2, h / 2);
                Graphics.Blit(sceneTex, beams, post, 2);
                Graphics.Blit(beams, soft, post, 4);
                RenderTexture.ReleaseTemporary(beams);
            }
            down[0] = Temp(w / 2, h / 2);
            Graphics.Blit(half, down[0], post, 3);
            for (int i = 1; i < BloomSteps; i++)
            {
                down[i] = Temp((w / 2) >> i, (h / 2) >> i);
                Graphics.Blit(down[i - 1], down[i], post, 4);
            }
            RenderTexture low = down[BloomSteps - 1];
            for (int i = BloomSteps - 2; i >= 0; i--)
            {
                up[i] = Temp(down[i].width, down[i].height);
                post.SetTexture(Id("_RsBloom"), down[i]);
                Graphics.Blit(low, up[i], post, 5);
                low = up[i];
            }

            post.SetTexture(Id("_RsBokeh"), bokeh != null ? (Texture)bokeh : clear);
            post.SetTexture(Id("_RsBeams"), lens ? (Texture)soft : clear);
            post.SetTexture(Id("_RsBloom"), low);

            // Resolve after tonemapping: a single bright brass highlight
            // must not whiten an entire group of subpixels. The same target
            // lets a held scene skip all lens work during text input.
            bool resolve = !directOnly && (w > Screen.width || h > Screen.height || stillKey != 0);
            if (resolve && filmTex == null)
            {
                filmTex = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32)
                {
                    name = "rs film", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = false
                };
            }
            if (resolve && (filmTex.IsCreated() || filmTex.Create()))
            {
                Graphics.Blit(sceneTex, filmTex, post, 6);
                filmReady = true;
            }
            else if (resolve)
            {
                // Keep drawing straight to the panel until the next resize.
                directOnly = true;
                Drop(ref filmTex);
            }
            RenderTexture.active = screen;
            if (filmReady) Present();
            else DrawDirect();

            RenderTexture.ReleaseTemporary(half);
            if (bokeh != null) RenderTexture.ReleaseTemporary(bokeh);
            if (soft != null) RenderTexture.ReleaseTemporary(soft);
            for (int i = 0; i < BloomSteps; i++)
            {
                if (down[i] != null) RenderTexture.ReleaseTemporary(down[i]);
                if (up[i] != null) RenderTexture.ReleaseTemporary(up[i]);
                down[i] = up[i] = null;
            }
        }

        // Blit(null) may redirect into Camera.main.targetTexture. Explicitly
        // draw to the output camera, before the native-resolution HUD.
        void Present()
        {
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            Graphics.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), filmTex);
            GL.PopMatrix();
        }

        void DrawDirect()
        {
            post.SetTexture(Id("_MainTex"), sceneTex);
            post.SetPass(6);
            GL.PushMatrix();
            GL.LoadOrtho();
            GL.Begin(GL.QUADS);
            GL.TexCoord2(0f, 0f); GL.Vertex3(0f, 0f, 0f);
            GL.TexCoord2(0f, 1f); GL.Vertex3(0f, 1f, 0f);
            GL.TexCoord2(1f, 1f); GL.Vertex3(1f, 1f, 0f);
            GL.TexCoord2(1f, 0f); GL.Vertex3(1f, 0f, 0f);
            GL.End();
            GL.PopMatrix();
        }

        void OnDestroy()
        {
            // 빌려 쓴 장면 카메라는 화면에 바로 그리게 돌려놓는다
            if (scene != null)
            {
                scene.targetTexture = null;
                if (keptFrame) scene.enabled = true;
            }
            Drop(ref sceneTex);
            Drop(ref shadowTex);
            Drop(ref filmTex);
            foreach (Material m in skins) if (m != null) Destroy(m);
            foreach (Material m in new[] { post, standard, ghostMat, puffMat, moteMat }) if (m != null) Destroy(m);
            foreach (UnityEngine.Object o in new UnityEngine.Object[] { noise, relief, clear, motes }) if (o != null) Destroy(o);
        }
    }
}
