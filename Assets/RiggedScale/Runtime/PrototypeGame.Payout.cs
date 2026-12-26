using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        // The foreground burst uses the same engraved coins as the pile.
        // Only a winning hand draws them. Spin and gravity use deal time,
        // so pausing cannot advance the shower or leave coins on the next desk.
        readonly Transform[] payoutArc = new Transform[24];
        int onArc;

        void SyncPayoutArc()
        {
            RushRun q = rc.Rush;
            float t = rc.StateTime;
            int count = q != null && q.Settled && !q.Lost && !view.reduceMotion && t < 1.95f
                ? q.Cleared ? 24 : q.Multiplier >= 2 ? 20 : 14 : 0;
            if (count == 0 && onArc == 0) return;
            for (int i = count; i < onArc; i++) if (payoutArc[i] != null) payoutArc[i].gameObject.SetActive(false);
            onArc = count;
            if (count == 0) return;
            float size = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f);
            for (int i = 0; i < count; i++)
            {
                float elapsed = t - .04f - (i * 89 % 47) * .012f;
                float z = .56f + .007f * (i * 29 % 27);
                float half = size * z;
                float side = (i & 1) == 0 ? -1f : 1f;
                float dx = .46f + .026f * (i * 13 % 8) + elapsed * (.24f + .055f * (i * 17 % 9));
                float initial = .89f + .053f * (i * 31 % 14);
                float rise = -.58f * half + elapsed * (initial - 1.40f * elapsed);
                Transform piece = payoutArc[i];
                if (elapsed < 0f || rise < -half * 1.24f || dx > 1.17f)
                {
                    if (piece != null) piece.gameObject.SetActive(false);
                    continue;
                }
                if (piece == null)
                {
                    piece = look.Make("Wager coin " + i, root, MeshBank.Get("coin", TreasureParts.Coin), Skin.Coin, false).transform;
                    payoutArc[i] = piece;
                }
                if (!piece.gameObject.activeSelf) piece.gameObject.SetActive(true);
                float angle = elapsed * (352f + i * 19f);
                Vector3 local = new Vector3(side * dx * half * cam.aspect, rise, z - .076f * elapsed);
                piece.SetPositionAndRotation(cam.transform.TransformPoint(local), cam.transform.rotation *
                    Quaternion.Euler(angle + i * 69f, side * angle * .44f, i * 43f + angle * .29f));
                piece.localScale = Vector3.one * (.88f + .09f * (i * 13 % 7));
            }
        }
    }
}
