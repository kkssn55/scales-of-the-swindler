using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>
    /// 셰이더의 글자만 보는 검사. 유니티의 HLSL에서는 pass, technique 같은 낱말이 예약어라 변수 이름으로 쓰면 그 셰이더만 조용히 실패한다.
    /// 유니티 없이 도는 테스트에서 먼저 잡는다.
    /// </summary>
    public class ShaderSourceTests
    {
        static readonly string[] Reserved =
        {
            "pass", "technique", "compile", "asm", "decl", "stateblock", "sampler_state", "packoffset", "register", "shared", "string", "vector", "matrix",
            "point", "line", "triangle", "lineadj", "triangleadj", "linear", "centroid", "nointerpolation", "noperspective", "sample", "precise",
            "pixelshader", "vertexshader", "texture", "export", "groupshared", "interface", "class", "namespace", "typename", "template", "this", "volatile",
        };

        static string Dir([CallerFilePath] string here = "") { return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "../Resources/Noir")); }

        [Test]
        public void NoShader_UsesAReservedWordAsAName()
        {
            string dir = Dir();
            if (!Directory.Exists(dir)) Assert.Ignore("셰이더 폴더가 없는 곳에서 돌고 있다: " + dir);
            var bad = new List<string>();
            int files = 0;
            foreach (string path in Directory.GetFiles(dir))
            {
                if (!path.EndsWith(".shader") && !path.EndsWith(".cginc")) continue;
                files++;
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string code = Regex.Replace(lines[i], "//.*$|\"[^\"]*\"", "");
                    foreach (string word in Reserved)
                        if (Regex.IsMatch(code, "\\b(float|half|fixed|int|uint|bool)[234]?(x[234])?\\b[^;(]*\\b" + word + "\\b(?!\\s*\\()"))
                            bad.Add(Path.GetFileName(path) + ":" + (i + 1) + " " + word);
                }
            }
            Assert.Greater(files, 8);
            Assert.IsEmpty(bad, string.Join(", ", bad));
        }

        /// <summary>저장소에 프로젝트 설정이 없어 감마일지 리니어일지 정해져 있지 않다. 화면의 두 색(칠, 테두리)도 장면처럼 리니어에서 바꿔 준다.</summary>
        [Test]
        public void Hud_TurnsItsColorsForALinearProject()
        {
            string path = Path.Combine(Dir(), "RsHud.shader");
            if (!File.Exists(path)) Assert.Ignore("셰이더 폴더가 없는 곳에서 돌고 있다: " + path);
            string text = File.ReadAllText(path);
            StringAssert.IsMatch("#ifndef UNITY_COLORSPACE_GAMMA\\s+c\\.rgb = GammaToLinearSpace\\(c\\.rgb\\);", text);
            StringAssert.Contains("o.color = Tone(v.color);", text);
            StringAssert.Contains("o.rim = Tone(v.rim);", text);
        }

        /// <summary>화면의 정점은 픽셀이다. 카메라의 자리를 곱하면, OnGUI 밖에서 그릴 때 마지막 카메라를 따라 기울어 잘려 나간다.</summary>
        [Test]
        public void Hud_DoesNotLookThroughTheCamera()
        {
            string path = Path.Combine(Dir(), "RsHud.shader");
            if (!File.Exists(path)) Assert.Ignore("셰이더 폴더가 없는 곳에서 돌고 있다: " + path);
            string text = Regex.Replace(File.ReadAllText(path), "//[^\n]*", "");
            StringAssert.Contains("mul(UNITY_MATRIX_P, float4(v.vertex.xyz, 1))", text);
            StringAssert.DoesNotMatch("UnityObjectToClipPos|UNITY_MATRIX_V\\b|UNITY_MATRIX_M?VP|unity_ObjectToWorld", text);
        }
    }
}
