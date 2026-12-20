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

        [MenuItem("RiggedScale/스크린샷용 플레이어 빌드 (Linux)")]
        public static void BuildLinux()
        {
            Build(BuildTarget.StandaloneLinux64, "build/StandaloneLinux64/RiggedScale");
        }

        static void Build(BuildTarget target, string path)
        {
            if (!AssetDatabase.IsValidFolder("Assets/" + SceneFolder)) AssetDatabase.CreateFolder("Assets", SceneFolder);
            string scenePath = "Assets/" + SceneFolder + "/Boot.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, scenePath);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = path,
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[스크린샷 빌드] " + report.summary.result + ", " + report.summary.totalErrors + " errors, " + path);
            if (report.summary.result == BuildResult.Succeeded) return;
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else throw new System.Exception("플레이어 빌드 실패: " + report.summary.result);
        }
    }
}
