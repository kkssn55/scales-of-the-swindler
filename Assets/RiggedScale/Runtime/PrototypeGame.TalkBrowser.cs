#if RIGGEDSCALE_COMON && UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
using UnityEngine;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        [DllImport("__Internal")] static extern int RiggedScale_ShowClaim(float x, float y, float w, float h, float size, int limit);
        [DllImport("__Internal")] static extern int RiggedScale_ClaimState();
        [DllImport("__Internal")] static extern string RiggedScale_ReadClaim();
        [DllImport("__Internal")] static extern void RiggedScale_ClearClaim();

        // The editor is a native, single-use overlay. A real page blur cancels the
        // exchange. Moving focus between the canvas and this editor stays in-game.
        bool EditingBrowserClaim => talk.Visible && BrowserEditing(RiggedScale_ClaimState());
        static bool BrowserEditing(int state) => state == 2 || state == 3;

        int BrowserClaim(Event e)
        {
            if (e.type == EventType.Repaint && Screen.width > 0 && Screen.height > 0)
            {
                var box = Slip(36,291,462,75);
                RiggedScale_ShowClaim(box.x/Screen.width, box.y/Screen.height, box.width/Screen.width,
                    box.height/Screen.height,18f*talkScale/Screen.height, Core.BossTalk.Limit);
            }
            int state = RiggedScale_ClaimState();
            if (state == 1 || state == 2)
            {
                string update = RiggedScale_ReadClaim();
                if (update != null && update != draft) { draft = update; talkError = null; }
            }
            return state;
        }
    }
}
#endif
