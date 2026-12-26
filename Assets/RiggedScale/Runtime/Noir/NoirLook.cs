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

        /// <summary>화질 한 단계. 장치가 느리면 아래 단계로 내려간다.</summary>
        public struct Quality
        {
            public float scale;         // 화면 크기에 대한 장면의 크기
            public int msaa, shadow;
            public bool lens;           // 초점 흐림과 빛줄기
            public Quality(float scale, int msaa, int shadow, bool lens) { this.scale = scale; this.msaa = msaa; this.shadow = shadow; this.lens = lens; }
        }

        static readonly Quality[] Steps =
        {
            new Quality(1.00f, 4, 2048, true), new Quality(0.80f, 4, 2048, true), new Quality(0.66f, 2, 1024, true),
            // Keep the chain links, pointer and pan rim continuous on a slow
            // renderer. HUD text is always rasterised at the full panel size.
            new Quality(0.58f, 2, 1024, false), new Quality(0.46f, 2, 768, false),
        };
        public const int LowestStep = 4;
        const float MaxHeight = 1440f;          // 4K 화면에서도 장면은 이 높이까지만 그린다

        /// <summary>0이 가장 좋다. 느린 장치에서는 저절로 올라간다 (PicturePace).</summary>
        public int Step { get; private set; }
        /// <summary>그래픽 카드 없이 CPU로 그리는 장치인가 (CI의 가상 화면).</summary>
        public static bool SoftwareRenderer { get; private set; }
        /// <summary>느와르 셰이더를 쓸 수 있는가.</summary>
        public bool Supported { get; private set; }
        /// <summary>끄면 저절로 화질을 낮추지 않는다 (스크린샷).</summary>
        public bool AutoStep = true;
        public int Still { get; set; }
        int stillKey, stillStep;
        bool keptFrame;

        public readonly NoirRig rig = new NoirRig();

        Camera scene, output, keyCam;
        RenderTexture sceneTex, shadowTex;
        int requestedSamples;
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

        /// <summary>화면의 픽셀이 장면 그림에서 몇 배인가 (마우스 좌표를 옮길 때).</summary>
        public int SceneSamples { get { return sceneTex != null ? sceneTex.antiAliasing : 1; } }
        public float ScreenToScene { get { return sceneTex != null && Screen.width > 0 ? sceneTex.width / (float)Screen.width : 1f; } }

        /// <summary>화질을 정한다. 스크린샷은 0, 소프트웨어로 그리는 테스트는 가장 낮은 단계.</summary>
        public void SetStep(int step)
        {
            Step = Mathf.Clamp(step, 0, LowestStep);
            pace.Settle();
        }

        void Fit()
        {
            Quality q = Steps[Step];
            // Step 0 writes every still and every film frame. ExportReplay
            // uses step 3 or 0. Neither path ever uses the transition target.
            q.msaa = PicturePace.SceneSamples(q.msaa, SoftwareRenderer, CaptureDirector.StillsOnly, Step == LowestStep);
            float scale = Mathf.Min(q.scale, MaxHeight / Mathf.Max(1f, Screen.height));
            int w = Mathf.Max(16, Mathf.RoundToInt(Screen.width * scale)), h = Mathf.Max(16, Mathf.RoundToInt(Screen.height * scale));
            if (sceneTex == null || sceneTex.width != w || sceneTex.height != h || requestedSamples != q.msaa || !sceneTex.IsCreated())
            {
                scene.targetTexture = null;
                Drop(ref sceneTex);
                // Some drivers expose HDR but not every MSAA sample
                // count. Negotiate once per resize instead of reallocating
                // every frame if the driver only supports a lower count.
                requestedSamples = q.msaa;
                var desc = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGBHalf, 24)
                { msaaSamples = requestedSamples, sRGB = false };
                int supported = Mathf.Max(1, SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc));
                // 4x-only HDR targets are also possible on desktop (e.g.
                // D3D11 over OpenGL). Keep the pointer and chain links
                // continuous when switching to a small power-saving target.
                if (PicturePace.ProbeFourSamples(requestedSamples, supported, w, h))
                {
                    desc.msaaSamples = 4;
                    supported = Mathf.Max(supported, SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc));
                }
                sceneTex = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "rs scene", antiAliasing = supported, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = false,
                };
                if (!sceneTex.Create() && supported > 1)
                {
                    sceneTex.antiAliasing = 1;
                    sceneTex.Create();
                }
                scene.targetTexture = sceneTex;
            }
            if (shadowTex == null || shadowTex.width != q.shadow || !shadowTex.IsCreated())
            {
                Drop(ref shadowTex);
                shadowTex = new RenderTexture(q.shadow, q.shadow, 24, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear)
                {
                    name = "rs shadow", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, useMipMap = false,
                };
                shadowTex.Create();
                keyCam.targetTexture = shadowTex;
            }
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
            Fit();
            int key = SoftwareRenderer || Step >= 3 ? Still : 0;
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
            Shader.SetGlobalVector(Id("_RsCamRight"), With(t.right, sceneTex.width / (float)sceneTex.height));
            Shader.SetGlobalVector(Id("_RsCamUp"), With(t.up, 0f));
            Shader.SetGlobalVector(Id("_RsCamFwd"), With(t.forward, 0f));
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
            if (!Supported || sceneTex == null) return;
            RenderTexture screen = RenderTexture.active;
            int w = sceneTex.width, h = sceneTex.height;
            bool lens = Steps[Step].lens;
            RenderTexture half = Temp(w / 2, h / 2), bokeh = null, soft = null;
            Graphics.Blit(sceneTex, half, post, 0);
            if (lens)
            {
                bokeh = Temp(w / 2, h / 2);
                Graphics.Blit(half, bokeh, post, 1);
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

            RenderTexture.active = screen;
            post.SetTexture(Id("_MainTex"), sceneTex);
            post.SetTexture(Id("_RsBokeh"), lens ? (Texture)bokeh : clear);
            post.SetTexture(Id("_RsBeams"), lens ? (Texture)soft : clear);
            post.SetTexture(Id("_RsBloom"), low);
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
            foreach (Material m in skins) if (m != null) Destroy(m);
            foreach (Material m in new[] { post, standard, ghostMat, puffMat, moteMat }) if (m != null) Destroy(m);
            foreach (UnityEngine.Object o in new UnityEngine.Object[] { noise, relief, clear, motes }) if (o != null) Destroy(o);
        }
    }
}
