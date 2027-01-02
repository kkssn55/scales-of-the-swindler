using System;
using System.Text;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        // Opt-in black-box playtest trace. The harness can only observe controls
        // already on screen. It still has to click or tap them through the OS.
        bool observe, observedRelativeTime;
        readonly StringBuilder observation = new StringBuilder(2400);
        float reportAt;

        void EnableObserver()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            observe = (Application.absoluteURL ?? "").Contains("rs-observe=1");
#else
            observe = Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-observe") >= 0;
#endif
        }

        void ObservePress(string phase, HudAct action)
        {
            if (!observe || rc?.Table == null || rc.State != DealState.Countdown || rc.Table.Held) return;
            if (action != HudAct.Protect && action != HudAct.StopScale &&
                action != HudAct.TrickCard && action != HudAct.Distract) return;
            Debug.Log("RS-PRESS|" + Time.frameCount + "|" + phase + "|" + action +
                "|" + rc.StepIndex + "|" + rc.Table.Value + "|" + rc.Table.Now);
        }

        void ObservePaint()
        {
            if (!observe || Time.realtimeSinceStartup < reportAt) return;
            if (reportAt == 0f || observedRelativeTime != PlayerTime.Current.UsingRelativeTime)
            {
                observedRelativeTime = PlayerTime.Current.UsingRelativeTime;
                Debug.Log("[시계] 화면 " + Time.unscaledTime + " · 경과 " + view.clock + " · 상대 시각 " + observedRelativeTime);
            }
            reportAt = Time.realtimeSinceStartup + 0.12f;
            var s = observation;
            s.Length = 0;
            string scene = view.atDoor ? "Cover" : replaying ? "Replay" : pause.IsPaused ? "Pause" : rc.State.ToString();
            s.Append("RS|").Append(scene).Append(',').Append(Time.frameCount).Append(',').Append(Screen.width).Append(',').Append(Screen.height)
                .Append(',').Append(rc.Cycle).Append(',').Append(rc.DealNumber).Append(',').Append(rc.MaintPhase)
                .Append(',').Append(rc.Result == null ? DealOutcome.None : rc.Result.outcome).Append(',').Append(rc.FinalFate)
                .Append(',').Append(rc.bag.cashG).Append(',').Append(rc.Suspicion).Append(',').Append(rc.VisibleBars)
                .Append(',').Append(rc.Phase).Append(',').Append((int)(rc.StateTime * 1000f)).Append(',').Append(rc.RewindLeft)
                .Append(',').Append(rc.InspectorPasses).Append(',').Append(meta.HighestCycle).Append(',').Append(HudMissingGlyphs)
                .Append(',').Append(view.selected).Append(',').Append(view.tab).Append(',').Append(view.page)
                .Append(',').Append(drag.Active ? drag.Uid : 0).Append(',').Append(drag.Carried ? 1 : 0)
                .Append(',').Append(drag.Rotated ? 1 : 0).Append(',').Append(view.muted ? 1 : 0).Append(',').Append(rc.Ending)
                .Append(',').Append(view.picture).Append(',').Append(look.Step).Append(',').Append(look.Supported ? 1 : 0)
                .Append(',').Append((int)view.focusFate).Append(',').Append(view.route ? 1 : 0).Append(',').Append(view.nextCycle)
                .Append(',').Append(view.reduceMotion ? 1 : 0).Append(',').Append(view.captions ? 1 : 0)
                .Append(',').Append(Mathf.RoundToInt(look.ScreenToScene * 1000f)).Append(',').Append(look.SceneSamples)
                .Append(',').Append(view.meta.seenFates)
                .Append(',').Append(Mathf.RoundToInt(Time.unscaledDeltaTime * 1000f))
                .Append(',').Append(Mathf.RoundToInt(PlayerTime.Current.Correction * 1000f))
                .Append(',').Append(view.touch ? 1 : 0)
                .Append(',').Append(view.panZoom ? 1 : 0).Append(',').Append(Mathf.RoundToInt(editBlend * 1000f))
                .Append(',').Append(rc.MissingNextBars).Append(',').Append(rc.WaitingForStock ? 1 : 0)
                .Append(',').Append(rc.StepIndex).Append(',').Append(rc.Hand).Append(',').Append(rc.InGold ? 1 : 0)
                .Append(',').Append(rc.Result == null ? 0 : rc.Result.sleightG)
                .Append(',').Append(view.meta.bossCoins).Append(',').Append(view.coinBook ? view.coinFocus : -1)
                .Append(',').Append(rc.Threat).Append(',').Append(rc.Guard).Append(',').Append(rc.CounterNow ? 1 : 0)
                .Append(',').Append(rc.StrikeStep).Append(',').Append(rc.ClothStripped ? 1 : 0)
                .Append(',').Append(rc.Rush == null ? 0 : rc.Rush.Stage + 1)
                .Append(',').Append(rc.Rush == null ? 0 : rc.Rush.Bank).Append(',').Append(rc.Rush == null ? 0 : rc.Rush.Pot)
                .Append(',').Append(rc.Rush == null ? 0 : rc.Rush.Multiplier)
                .Append(',').Append(rc.InFall ? rc.LossKind : Fall.None).Append(',').Append(view.rushBest)
                .Append(',').Append(Mathf.RoundToInt(rc.CurrentThetaDeg * 1000f));
            // Numeric evidence for the visible inspection HUD. Append only,
            // preserving existing observer offsets. No chat or answer text.
            var table=rc.Table;
            if (table!=null)
            {
                var check=table.Checkup;
                s.Append(",offer,").Append(check.Kind).Append(',').Append(table.Goal).Append(',').Append(table.Value)
                    .Append(',').Append(table.Now).Append(',').Append(table.Line).Append(',').Append(table.WeightG)
                    .Append(',').Append(table.PullG).Append(',').Append(check.Warning ? 1 : 0).Append(',').Append(check.Until)
                    .Append(',').Append(check.Plan.ProtectedAt).Append(',').Append(check.Strikes).Append(',').Append(check.Added)
                    .Append(',').Append(table.Left).Append(',').Append(table.Asking ? 1 : 0).Append(',').Append(table.Reason)
                    .Append(',').Append(rc.Result == null ? 0 : rc.Result.payoutG);
            }
            s.Append('|');
            foreach (var hit in hud.g.hits)
            {
                if (hit.act == HudAct.None) continue;
                float x = hit.x + hit.w * .5f, y = hit.y + hit.h * .5f;
                if (!hud.g.At(x, y).Same(hit)) continue;
                s.Append(hit.act).Append(',').Append(hit.a).Append(',').Append(hit.b).Append(',').Append(hit.id)
                    .Append(',').Append(hit.on ? 1 : 0).Append(',').Append(Mathf.RoundToInt(x * hudScale))
                    .Append(',').Append(Mathf.RoundToInt(y * hudScale)).Append(';');
            }
            s.Append('|');
            foreach (var p in rc.layout.placed)
                s.Append(p.uid).Append(',').Append(p.cell.x).Append(',').Append(p.cell.y).Append(',').Append(p.cell.z)
                    .Append(',').Append(p.rotated ? 1 : 0).Append(';');
            s.Append('|');
            foreach (var it in rc.bag.items) s.Append(it.uid).Append(',').Append(it.data.id).Append(',').Append(it.CoreCount).Append(';');
            s.Append('|');
            if (rc.State == DealState.Placement)
                for (int y = 0; y < 3; y++)
                    for (int x = 0; x < 3; x++)
                    {
                        Vector3 p = PanScreenPoint(x, y);
                        // Drag to the floor, but pick a raised bar on its visible face.
                        Vector3 face = PanScreenPoint(x, y, ItemModels.ItemHeight);
                        s.Append(Mathf.RoundToInt(p.x)).Append(',').Append(Mathf.RoundToInt(Screen.height - p.y)).Append(',')
                            .Append(Mathf.RoundToInt(face.x)).Append(',').Append(Mathf.RoundToInt(Screen.height - face.y)).Append(';');
                    }
            s.Append('|').Append(view.clock - view.noteAt <= view.noteSec ? view.note : "");
            Debug.Log(s.ToString());
        }
    }
}
