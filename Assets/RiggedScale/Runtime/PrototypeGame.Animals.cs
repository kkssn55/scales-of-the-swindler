using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        const string TrayMesh = "smuggler tray", LidMesh = "smuggler lid", WingMesh = "kingfisher wing";
        static readonly string[] AnimalMeshes = { "", "pond frog", "wharf rat", "kingfisher" };
        static readonly System.Func<MeshData>[] AnimalShapes = { null, CounterAnimals.Frog, CounterAnimals.Rat, CounterAnimals.Bird };
        Transform tray, grille;
        readonly Transform[] passengers = new Transform[Trick.Count+1], wings = new Transform[2];
        float escapeAge = -1;
        int lastSound;
        bool lastWarning, flew;

        static void BakeAnimals()
        {
            MeshBank.Bake(TrayMesh,CounterAnimals.Tray);
            MeshBank.Bake(LidMesh,CounterAnimals.Lid);
            for (int i=1;i<=Trick.Count;i++) MeshBank.Bake(AnimalMeshes[i],AnimalShapes[i]);
            MeshBank.Bake(WingMesh,CounterAnimals.Wing);
        }

        Transform AnimalPart(string name, Transform parent, System.Func<MeshData> build)
        {
            var go=look.Make(name,parent,MeshBank.Get(name,build),Skin.Painted);
            BoxTint.Set(go.GetComponent<Renderer>(),Color.white);
            return go.transform;
        }

        void HideAnimal()
        {
            if (tray!=null && tray.gameObject.activeSelf) tray.gameObject.SetActive(false);
            escapeAge=-1;
        }

        Transform LoadAnimal(Animal kind)
        {
            if (tray==null)
            {
                tray=AnimalPart(TrayMesh,panR,CounterAnimals.Tray);
                grille=AnimalPart(LidMesh,tray,CounterAnimals.Lid);
                grille.localPosition=new Vector3(0,.071f,.044f);
            }
            int who=(int)kind;
            if (passengers[who]==null)
            {
                var body=AnimalPart(AnimalMeshes[who],tray,AnimalShapes[who]);
                passengers[who]=body;
                if (kind==Animal.Bird)
                    for (int i=0;i<2;i++)
                    {
                        int s=i==0 ? -1 : 1;
                        var wing=wings[i]=AnimalPart(WingMesh,body,CounterAnimals.Wing);
                        wing.localPosition=new Vector3(s*.012f,.035f,0);
                        wing.localScale=new Vector3(s,1,1);
                    }
            }
            if (!tray.gameObject.activeSelf) tray.gameObject.SetActive(true);
            for (int i=1;i<passengers.Length;i++)
                if (passengers[i]!=null && i!=who && passengers[i].gameObject.activeSelf)
                    passengers[i].gameObject.SetActive(false);
            return passengers[who];
        }

        void SyncAnimal(bool judge, float dt)
        {
            var t=rc.Table;
            if (t==null || view.atDoor || rc.State==DealState.Placement && (view.editOffer || view.panZoom)
                || !(judge || rc.State==DealState.Placement || rc.State==DealState.Countdown))
            {
                HideAnimal();
                return;
            }
            int step=rc.Phase==CountdownPhase.RewindPlayback && !judge ? rc.PlaybackStep : rc.StepIndex;
            if (t.CardStep>=0 && step<t.CardStep) { HideAnimal(); return; }
            var n=t.Noise;
            if (!n.Escaped || !judge && rc.Phase==CountdownPhase.RewindPlayback) escapeAge=-1;
            else
            {
                // The escaped animal can clear the pan while the scale waits
                // for an excuse. The physics clock itself stays frozen.
                float fx=t.Held && !pause.IsPaused && !HoldTime ? Mathf.Min(FrameSec(),.05f) : dt;
                escapeAge=escapeAge<0 ? 0 : escapeAge+fx;
            }
            var kind=t.Card.Kind;
            if (kind==Animal.None)
            {
                // Loose stock animates with the same clock, without a tray.
                if (tray!=null && tray.gameObject.activeSelf) tray.gameObject.SetActive(false);
                return;
            }
            var body=LoadAnimal(kind);
            // The mounting stays on the pan. Only the animal shifts inside the case.
            tray.localPosition=new Vector3(ScaleGeometry.PanCenterX,-ScaleGeometry.PanDrop+.028f,-.168f);
            var pose=new AnimalPose(kind,n,step,stageClock,escapeAge,view.reduceMotion);
            grille.gameObject.SetActive(pose.Lid>.001f);
            // The grille extends only as far as the plinth. A swinging
            // full-height cage used to cut through the head at mid-close.
            grille.localPosition=new Vector3(0,.071f+.04f*(1f-pose.Lid),.044f);
            grille.localScale=new Vector3(1,Mathf.Max(.001f,pose.Lid),1);
            body.gameObject.SetActive(pose.Visible);
            if (!pose.Visible) return;
            float sway=t.CardStep<0 && rc.State==DealState.Placement ? 0 :
                Trick.Sway(kind,step-Mathf.Max(0,t.CardStep),n.Covered);
            body.localPosition=V(pose.Foot)+Vector3.right*(view.reduceMotion ? 0 : sway*.78f);
            body.localScale=new Vector3(1,pose.Height,1);
            body.localRotation=Quaternion.Euler(pose.Pitch,pose.Yaw,pose.Roll);
            if (kind==Animal.Bird)
                for (int i=0;i<2;i++) wings[i].localRotation=Quaternion.Euler(0,0,i==0 ? -pose.Flap : pose.Flap);
        }

        void CounterInputFx(HudAct action, int choice, Animal card, Mask response)
        {
            var t=rc.Table;
            if (t==null) return;
            if (action==HudAct.Testimony && choice!=t.Choice)
                PlayFx(!t.Claim.Spoken ? FxSound.Remove : t.Claim.Persuaded ? FxSound.Coin : FxSound.Knock);
            if (action==HudAct.TrickCard && card!=t.Card.Kind) PlayFx(FxSound.WeightDown,true);
            if (action==HudAct.Muffle && response!=t.Noise.Response)
                PlayFx(t.Noise.Response==Mask.Lid ? FxSound.Latch :
                    t.Noise.Response==Mask.Cough ? FxSound.Cough : FxSound.Bell,true);
        }

        void SyncAnimalSound()
        {
            var n=rc.Table?.Noise;
            if (n==null || !n.Active)
            {
                lastSound=0;
                lastWarning=flew=false;
                return;
            }
            if (!lastWarning && n.Warned) PlayFx(FxSound.Warning,true);
            if (lastSound<n.Sounds || n.Escaped && !flew)
            {
                var kind=n.Voice.Kind;
                PlayFx(kind==Animal.Frog ? FxSound.Croak : kind==Animal.Rat ? FxSound.Gnaw :
                    kind==Animal.Bird ? FxSound.Wings : FxSound.ClothSwish,true,n.Escaped ? 1.19f : n.Sounds==2 ? 1.08f : 1f);
            }
            lastWarning=n.Warned;
            lastSound=n.Sounds;
            flew=n.Escaped;
        }
    }
}
