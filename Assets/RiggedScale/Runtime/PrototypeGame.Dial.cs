using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    // 저울을 읽는 것: 3초 뒤를 비추는 예측 빔, 바늘과 눈금판, 무게중심 자.
    // 각도와 구역은 Core의 PreviewBeam, ScaleDial, ComRuler가 정하고 여기는 그 자리에 놓기만 한다.
    public sealed partial class PrototypeGame
    {
        Transform previewBeam;          // θ*(3.0) 자세의 반투명 빔 (배치 중에만)
        readonly Transform[] previewPans = new Transform[2];
        Material previewMaterial;
        Transform dialRoot, rulerRoot, peakMin, peakMax, swingTickL, swingTickR, comDot;
        readonly Transform[] dialSegs = new Transform[5];
        readonly Color[] dialSegColors = new Color[5];
        Transform dialVerdict;          // 판정 화면에서 판정이 본 마지막 각도에 서는 흰 표시
        GameObject needle;              // 빔에 붙은 바늘 (리플레이의 돈·로고 구간에서는 눈금판과 같이 숨긴다)
        bool dialDimmed;
        float dialTolDeg = -1f, dialCollapseDeg = -1f;
        SwingTrack swing;

        /// <summary>
        /// 반투명 예측 저울: 3초 뒤의 빔과 바늘, 두 접시를 유리처럼 비춘다. 빔은 실제 빔과 같은 축(원점)에서 돌고, 접시는 그 빔의 고리에 가만히 매달린다.
        /// </summary>
        void BuildPreviewBeam()
        {
            previewBeam = Group("PreviewBeam", root);
            PreviewBeamTranslucent = look.Ghost != null;
            if (PreviewBeamTranslucent) previewMaterial = new Material(look.Ghost);
            else
            {
                // 셰이더가 안 되는 환경: 기본으로 들어 있는 스프라이트 셰이더(알파 섞기)로 대신한다
                Shader shader = Shader.Find("Sprites/Default");
                PreviewBeamTranslucent = shader != null && shader.isSupported;
                previewMaterial = PreviewBeamTranslucent ? new Material(shader) : new Material(look.Of(Skin.Painted));
                Debug.Log("[프리뷰] 예측 빔 셰이더를 쓸 수 없어 " + (PreviewBeamTranslucent ? "스프라이트 셰이더로 그린다" : "불투명하게 그린다"));
            }
            look.Make("Preview Beam", previewBeam, MeshBank.Get("beam", BalanceParts.Beam), previewMaterial, false);
            // 바늘도 같이: 3초 뒤 바늘이 눈금판의 어디를 가리킬지 보인다
            look.Make("Preview Needle", previewBeam, MeshBank.Get("needle", BalanceParts.Needle), previewMaterial, false)
                .transform.localPosition = new Vector3(0f, 0f, NeedleZ - 0.001f);
            for (int i = 0; i < 2; i++)
                previewPans[i] = look.Make("Preview Pan", previewBeam, MeshBank.Get("pan", BalanceParts.Pan), previewMaterial, false).transform;
            previewBeam.gameObject.SetActive(false);
        }

        /// <summary>예측 빔이 지금 보이는가, 몇 도로 그렸는가, 반투명으로 그리는가 (테스트와 스크린샷 확인용).</summary>
        public bool PreviewBeamVisible { get { return previewBeam != null && previewBeam.gameObject.activeSelf; } }
        public float PreviewBeamDeg { get; private set; }
        public bool PreviewBeamTranslucent { get; private set; }

        void SyncPreviewBeam()
        {
            bool show = PreviewBeam.Visible(rc.State) && (rc.Table == null || view.editOffer || view.panZoom || drag.Active);
            if (previewBeam.gameObject.activeSelf != show) previewBeam.gameObject.SetActive(show);
            if (!show) return;
            PreviewResult p = rc.PreviewNow;
            PreviewBeamDeg = PreviewBeam.AngleDeg(p);
            previewBeam.localRotation = Quaternion.Euler(0f, 0f, PreviewBeamDeg);
            for (int i = 0; i < 2; i++)
                previewPans[i].SetPositionAndRotation(root.TransformPoint(V(StagePose.PreviewPan(i * 2 - 1, PreviewBeamDeg).t)), root.rotation);
            bool inBand = PreviewBeam.InBand(p, rc.ToleranceDeg);
            previewMaterial.color = inBand ? new Color(0.55f, 1f, 0.6f, PreviewBeam.Alpha) : new Color(1f, 0.4f, 0.35f, PreviewBeam.Alpha);
        }

        const float NeedleZ = -0.0165f;         // 팔의 소용돌이 장식 앞

        /// <summary>
        /// 바늘, 눈금판, 무게중심 자. 바늘은 빔에 붙어 같이 돌고(기운 쪽이 무거운 쪽), 눈금판은 기둥 위의 틀 안에 있다.
        /// 눈금판의 구역은 판정 값 그대로다: 허용 띠(초록), 붕괴 각도 밖(빨강), 그 사이. 자는 테이블 위에 빔과 나란히 누워 있다.
        /// </summary>
        void BuildScaleDial()
        {
            const float lit = 0.55f;            // 눈금은 어두운 방에서도 읽히게 스스로 조금 빛난다
            var ivory = new Color(0.95f, 0.9f, 0.72f);
            needle = look.Make("Needle", beamView, MeshBank.Get("needle", BalanceParts.Needle), Skin.Painted);
            needle.transform.localPosition = new Vector3(0f, 0f, NeedleZ);

            dialRoot = Group("ScaleDial", root);
            float top = ScaleDial.DialRadius + ScaleDial.BandThickness;
            string[] names = { "Dial Collapse L", "Dial Between L", "Dial Band", "Dial Between R", "Dial Collapse R" };
            Color[] colors = { new Color(0.8f, 0.14f, 0.1f), new Color(0.34f, 0.32f, 0.27f), new Color(0.22f, 0.8f, 0.3f),
                new Color(0.34f, 0.32f, 0.27f), new Color(0.8f, 0.14f, 0.1f) };
            for (int i = 0; i < dialSegs.Length; i++)
            {
                dialSegColors[i] = colors[i];
                dialSegs[i] = Box(names[i], dialRoot, Vector3.zero, Vector3.one * 0.01f, colors[i], lit).transform;
            }
            for (int i = 0; i < ScaleDial.TickCount; i++)
            {
                float deg = ScaleDial.TickDeg(i);
                float length = Mathf.Abs(deg) < 0.01f ? ScaleDial.MajorTickLength : ScaleDial.MinorTickLength;
                Vec3f at = ScaleDial.Point(deg, top + length * 0.5f);
                Transform tick = Box("Dial Tick", dialRoot, new Vector3(at.x, at.y, ScaleDial.DialZ), new Vector3(0.0022f, length, 0.003f), ivory, lit).transform;
                tick.localRotation = Quaternion.Euler(0f, 0f, deg);
            }
            // 3초 동안 가장 멀리 간 양쪽 각도 (흔들린 정도)
            var mark = new Color(1f, 0.9f, 0.15f);
            peakMin = Box("Dial Peak", dialRoot, Vector3.zero, new Vector3(0.004f, ScaleDial.BandThickness + 0.012f, 0.006f), mark, lit).transform;
            peakMax = Box("Dial Peak", dialRoot, Vector3.zero, new Vector3(0.004f, ScaleDial.BandThickness + 0.012f, 0.006f), mark, lit).transform;
            // 흔들림 한도가 있는 보스(밀수선장 6°)의 한도 눈금
            var amber = new Color(1f, 0.5f, 0.1f);
            swingTickL = Box("Dial Swing Limit", dialRoot, Vector3.zero, new Vector3(0.004f, ScaleDial.BandThickness, 0.005f), amber, lit).transform;
            swingTickR = Box("Dial Swing Limit", dialRoot, Vector3.zero, new Vector3(0.004f, ScaleDial.BandThickness, 0.005f), amber, lit).transform;
            peakMin.gameObject.SetActive(false);
            peakMax.gameObject.SetActive(false);
            // 판정 표시: 흔들림 표시보다 길고 굵은 흰 막대. 띠 안쪽에서 바깥쪽 눈금 끝까지 선다
            dialVerdict = Box("Dial Verdict", dialRoot, Vector3.zero, new Vector3(0.006f, ScaleDial.BandThickness + 0.02f, 0.007f), Color.white, 1f).transform;
            dialVerdict.gameObject.SetActive(false);

            // 무게중심 자 (1단계 명세 3.5): 테이블 위, 저울 바로 앞에 빔과 나란히 놓인 놋쇠 자와 그 위의 점
            rulerRoot = Group("Com Ruler Set", root);
            const float z = PropPose.RulerZ;
            float y = StageGeometry.TableY + 0.003f;
            look.Make("Com Ruler", rulerRoot, MeshBank.Cube(0f, 0.9f, 0.4f), Skin.Painted);
            Transform ruler = rulerRoot.Find("Com Ruler");
            ruler.localPosition = new Vector3(0f, y, z);
            ruler.localScale = new Vector3(ComRuler.HalfLength * 2f, 0.003f, 0.022f);
            BoxTint.Set(ruler.GetComponent<Renderer>(), new Color(0.72f, 0.52f, 0.22f));
            for (int i = 0; i < ComRuler.TickCount; i++)
            {
                float x = ComRuler.TickX(i);
                bool center = Mathf.Abs(x) < 0.001f;
                Box("Com Ruler Tick", rulerRoot, new Vector3(x, y + 0.0017f, z + (center ? 0f : 0.005f)), new Vector3(center ? 0.003f : 0.0016f, 0.0008f, center ? 0.022f : 0.011f),
                    center ? ivory : new Color(0.12f, 0.08f, 0.04f), center ? lit : 0f);
            }
            comDot = Box("Com Dot", rulerRoot, new Vector3(0f, y + 0.006f, z), new Vector3(0.011f, 0.007f, 0.026f), new Color(1f, 0.78f, 0.2f), 1.2f).transform;
            comDot.gameObject.SetActive(false);
        }

        /// <summary>지금 바늘이 가리키는 각도, 3초 동안 양쪽으로 가장 멀리 간 각도, 무게중심 점이 보이는가와 그 x (테스트와 스크린샷 확인용).</summary>
        public float NeedleDeg { get; private set; }
        /// <summary>
        /// 화면 아래 게이지가 가리키는 각도. 3초 도중에는 바늘과 같고, 판정 화면에서는 판정이 본 마지막 각도다
        /// (바늘은 붕괴 연출을 따라 끝까지 넘어가지만 게이지는 넘어가지 않는다).
        /// </summary>
        public float GaugeDeg { get { return rc != null ? rc.CurrentThetaDeg : 0f; } }
        public SwingTrack Swing { get { return swing; } }
        public bool SwingMarksVisible { get { return peakMin != null && peakMin.gameObject.activeSelf; } }
        public bool ComDotVisible { get { return comDot != null && comDot.gameObject.activeSelf; } }
        public float ComDotX { get { return comDot != null ? comDot.localPosition.x : 0f; } }

        void PlaceDialSegment(Transform seg, float fromDeg, float toDeg)
        {
            bool show = toDeg - fromDeg > 0.01f;
            if (seg.gameObject.activeSelf != show) seg.gameObject.SetActive(show);
            if (!show) return;
            Vec3f c = ScaleDial.SegmentCenter(fromDeg, toDeg);
            seg.localPosition = new Vector3(c.x, c.y, ScaleDial.DialZ);
            seg.localRotation = Quaternion.Euler(0f, 0f, (fromDeg + toDeg) * 0.5f);
            seg.localScale = new Vector3(ScaleDial.SegmentLength(fromDeg, toDeg), ScaleDial.BandThickness, 0.004f);
        }

        static void PlaceDialMark(Transform mark, float deg)
        {
            deg = ScaleDial.Clamp(deg);
            Vec3f c = ScaleDial.Point(deg, ScaleDial.DialRadius + ScaleDial.BandThickness * 0.5f);
            mark.localPosition = new Vector3(c.x, c.y, ScaleDial.DialZ - 0.004f);
            mark.localRotation = Quaternion.Euler(0f, 0f, deg);
        }

        /// <summary>
        /// 눈금판의 구역과 흔들림 한도 눈금. 실제 플레이는 지금 거래의 값으로, 리플레이는 그 거래를 기록한 값으로 부른다
        /// (액트가 바뀐 뒤에 앞 액트의 거래를 다시 봐도 그 거래의 띠가 보인다).
        /// </summary>
        void SyncDialZones(float tol, float collapseDeg, float swingLimitDeg)
        {
            // 구역: 허용 띠와 붕괴 각도가 바뀔 때만 다시 놓는다
            float collapse = Mathf.Min(collapseDeg, ScaleDial.RangeDeg);
            if (tol != dialTolDeg || collapse != dialCollapseDeg)
            {
                dialTolDeg = tol;
                dialCollapseDeg = collapse;
                // 빔과 같은 방향이라 양수 각도가 왼쪽이다
                PlaceDialSegment(dialSegs[0], collapse, ScaleDial.RangeDeg);
                PlaceDialSegment(dialSegs[1], tol, collapse);
                PlaceDialSegment(dialSegs[2], -tol, tol);
                PlaceDialSegment(dialSegs[3], -collapse, -tol);
                PlaceDialSegment(dialSegs[4], -ScaleDial.RangeDeg, -collapse);
            }

            bool limit = swingLimitDeg > 0f;
            if (swingTickL.gameObject.activeSelf != limit)
            {
                swingTickL.gameObject.SetActive(limit);
                swingTickR.gameObject.SetActive(limit);
            }
            if (limit)
            {
                PlaceDialMark(swingTickL, swingLimitDeg);
                PlaceDialMark(swingTickR, -swingLimitDeg);
            }
        }

        /// <summary>판정 표시를 켜고 끈다. 켤 때는 구역 색을 흐리게 하고 verdictDeg 자리에 흰 표시를 세운다.</summary>
        void SetDialVerdict(bool on, float verdictDeg)
        {
            if (dialVerdict.gameObject.activeSelf != on) dialVerdict.gameObject.SetActive(on);
            if (on)
            {
                PlaceDialMark(dialVerdict, verdictDeg);
                Vector3 at = dialVerdict.localPosition;
                at.z = ScaleDial.DialZ - 0.006f;        // 흔들림 표시보다 앞
                dialVerdict.localPosition = at;
            }
            if (dialDimmed == on) return;
            dialDimmed = on;
            var grey = new Color(0.16f, 0.15f, 0.14f);
            for (int i = 0; i < dialSegs.Length; i++)
                BoxTint.Set(dialSegs[i].GetComponent<Renderer>(), on ? Color.Lerp(dialSegColors[i], grey, ScaleDial.VerdictDim) : dialSegColors[i]);
        }

        /// <summary>눈금판과 바늘을 보이거나 숨긴다. 실제 플레이에서는 늘 보이고, 리플레이의 돈·로고 구간에서만 숨긴다.</summary>
        void SetDialShown(bool on)
        {
            if (dialRoot == null || dialRoot.gameObject.activeSelf == on) return;
            dialRoot.gameObject.SetActive(on);
            needle.SetActive(on);
        }

        /// <summary>눈금판이 보이는가 (테스트와 스크린샷 확인용).</summary>
        public bool DialShown { get { return dialRoot != null && dialRoot.gameObject.activeSelf; } }

        /// <summary>판정 표시가 보이는가와 그 각도 (테스트와 스크린샷 확인용).</summary>
        public bool DialVerdictVisible { get { return dialVerdict != null && dialVerdict.gameObject.activeSelf; } }
        public bool DialZonesDimmed { get { return dialDimmed; } }

        /// <summary>프레임마다: 눈금판의 구역(보스와 직군에 따라 달라진다), 흔들림 표시, 무게중심 점. theta는 지금 빔을 그린 각도.</summary>
        void SyncScaleDial(float theta)
        {
            NeedleDeg = theta;
            SyncDialZones(rc.ToleranceDeg, rc.boss.collapseDeg, rc.boss.swingAdd > 0 ? rc.boss.swingLimitDeg : 0f);

            // 흔들림: 3초의 기록에서 양쪽 끝을 다시 센다 (많아야 300스텝). 3초 도중과 그 판정 화면에서만 보인다
            bool ran = (rc.State == DealState.Countdown && rc.Phase != CountdownPhase.Inspection)
                || (rc.State == DealState.CollapseJudge && rc.Result != null && rc.Result.countdownRan);
            swing.Reset();
            if (ran)
                for (int s = 0; s < rc.recorder.Count; s++) swing.Add(rc.recorder.ThetaAt(s));
            bool marks = ran && swing.any;
            if (peakMin.gameObject.activeSelf != marks)
            {
                peakMin.gameObject.SetActive(marks);
                peakMax.gameObject.SetActive(marks);
            }
            if (marks)
            {
                PlaceDialMark(peakMin, swing.minDeg);
                PlaceDialMark(peakMax, swing.maxDeg);
            }

            // 판정 화면: 붕괴 연출로 넘어가는 바늘이 판정처럼 읽히지 않게 구역을 흐리게 하고, 판정이 본 각도에 흰 표시를 세운다
            bool verdict = ScaleDial.ShowsVerdict(rc.State, rc.Result != null && rc.Result.countdownRan);
            SetDialVerdict(verdict, GaugeDeg);

            // 무게중심 자는 배치할 때만 나와 있고(종이 울리면 그 자리에 계약서가 온다), 점은 프리뷰가 있을 때만 보인다
            bool ruler = StagePose.RulerShown(rc);
            if (rulerRoot.gameObject.activeSelf != ruler) rulerRoot.gameObject.SetActive(ruler);
            bool dot = PreviewBeam.Visible(rc.State);
            if (comDot.gameObject.activeSelf != dot) comDot.gameObject.SetActive(dot);
            if (dot)
            {
                Vector3 at = comDot.localPosition;
                at.x = ComRuler.DotX(rc.PreviewNow);
                comDot.localPosition = at;
            }
        }
    }
}
