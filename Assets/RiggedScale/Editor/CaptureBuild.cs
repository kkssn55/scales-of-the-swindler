using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RiggedScale.EditorTools
{
    /// <summary>
    /// 스크린샷용 플레이어 빌드. 저장소에 장면 파일이 없어서 빈 장면을 하나 만들어 빌드한다
    /// (PrototypeGame이 실행 때 장면을 코드로 만든다). 만든 장면은 Assets/_CaptureBuild에 있고 커밋하지 않는다.
    /// CI의 screenshots 워크플로가 부른다.
    /// </summary>
    public static class CaptureBuild
    {
        const string SceneFolder = "_CaptureBuild";
        internal enum Edition { Standard, Comon, Rehearsal }
        internal static Edition Building { get; private set; }

        [MenuItem("RiggedScale/스크린샷용 플레이어 빌드 (Linux)")]
        public static void BuildLinux()
        {
            // CI(GameCI)는 결과물 경로를 -customBuildPath로 넘긴다. 없으면 기본 경로에 만든다.
            string path = "build/StandaloneLinux64/RiggedScale.x86_64";
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-customBuildPath" && !string.IsNullOrEmpty(args[i + 1])) path = args[i + 1];
            Build(BuildTarget.StandaloneLinux64, path);
        }

        // Use the same boot scene and scripts for interactive builds and captures.
        // The dispatch workflow selects the installed module before opening Unity.
        public static void BuildPlayer() => BuildEdition(Edition.Standard);

        [MenuItem("RiggedScale/컴온/출품용 플레이어 빌드")]
        public static void BuildComon() => BuildEdition(Edition.Comon);

        [MenuItem("RiggedScale/컴온/오프라인 담판 연습용 빌드")]
        public static void BuildRehearsal() => BuildEdition(Edition.Rehearsal);

        static void BuildEdition(Edition edition)
        {
#if RIGGEDSCALE_COMON || RIGGEDSCALE_COMON_REHEARSAL
            throw new System.InvalidOperationException("Remove global contest defines. Choose the per-build menu instead.");
#endif
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            string path;
            switch (target)
            {
                case BuildTarget.StandaloneLinux64:
                    path = "build/StandaloneLinux64/RiggedScale.x86_64";
                    break;
                case BuildTarget.StandaloneWindows64:
                    path = "build/StandaloneWindows64/RiggedScale.exe";
                    break;
                case BuildTarget.WebGL:
                    // No server-specific compression headers are required to test a static build.
                    PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
                    path = "build/WebGL";
                    break;
                default:
                    throw new System.NotSupportedException("Unsupported player: " + target);
            }
            PlayerSettings.companyName = "RiggedScale";
            PlayerSettings.productName = "Scales of the Swindler";
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            if (edition != Edition.Standard) path = "build/" + edition + "/" + path.Substring("build/".Length);
            Building = edition;
            try { Build(target, path); }
            finally { Building = Edition.Standard; }
            if (target == BuildTarget.WebGL)
            {
                System.IO.File.Copy("tools/Web/index.html", path + "/index.html", true);
                System.IO.File.Copy("tools/Web/Counter.webp", path + "/Counter.webp", true);
            }
        }

        static void Build(BuildTarget target, string path)
        {
            if (!AssetDatabase.IsValidFolder("Assets/" + SceneFolder)) AssetDatabase.CreateFolder("Assets", SceneFolder);
            string resources = "Assets/" + SceneFolder + "/Resources";
            if (!AssetDatabase.IsValidFolder(resources)) AssetDatabase.CreateFolder("Assets/" + SceneFolder, "Resources");
            // Unity WebGL decodes imported clips asynchronously. The first
            // frame uses both ambience loops, so give the web player a small
            // bank of immediately usable PCM samples. Never move the masters.
            if (target == BuildTarget.WebGL)
            {
                string webBank = resources + "/WebCounter";
                if (!AssetDatabase.IsValidFolder(webBank)) AssetDatabase.CreateFolder(resources, "WebCounter");
                foreach (string wav in System.IO.Directory.GetFiles("Assets/RiggedScale/Resources/Counter", "*.wav"))
                {
                    string raw = webBank + "/" + System.IO.Path.GetFileNameWithoutExtension(wav) + ".bytes";
                    System.IO.File.Copy(wav, raw, true);
                    AssetDatabase.ImportAsset(raw, ImportAssetOptions.ForceSynchronousImport);
                }
            }
            string icons = resources + "/ScaleIcons.bytes";
            HudIcons.BakeAtlas(icons);
            AssetDatabase.ImportAsset(icons, ImportAssetOptions.ForceSynchronousImport);
            string scenePath = "Assets/" + SceneFolder + "/Boot.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // 게임은 도형을 실행 중에 CreatePrimitive로 만든다. 장면이 기본 재질을 한 번도 참조하지 않으면
            // 빌드에서 Standard 셰이더가 빠져 전부 분홍색으로 나온다. 꺼 둔 큐브 하나로 셰이더를 빌드에 넣는다.
            GameObject keeper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            keeper.name = "Shader Keeper (꺼 둠)";
            keeper.SetActive(false);
            EditorSceneManager.SaveScene(scene, scenePath);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = path,
                target = target,
                targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                extraScriptingDefines = Building == Edition.Comon ? new[] { "RIGGEDSCALE_COMON" } :
                    Building == Edition.Rehearsal ? new[] { "RIGGEDSCALE_COMON", "RIGGEDSCALE_COMON_REHEARSAL" } :
                    System.Array.Empty<string>(),
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[스크린샷 빌드] " + report.summary.result + ", " + report.summary.totalErrors + " errors, " + path);
            // 셰이더가 컴파일되지 않아도 유니티는 빌드를 성공으로 친다. 그대로 두면 화면 전체가 대체 재질로 바뀐 것을 아무도 모른다
            if (report.summary.result == BuildResult.Succeeded && report.summary.totalErrors == 0) return;
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else throw new System.Exception("플레이어 빌드 실패: " + report.summary.result + ", 오류 " + report.summary.totalErrors + "개");
        }
    }
}
