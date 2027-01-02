using System;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        // The geometry is shared by all bosses. Poses derive from the solver's
        // sample number, including during a frozen plea and rewind playback.
        const string SlideMesh = "counter slide";
        readonly Transform[] swaps = new Transform[Trick.Count+1];
        readonly Transform[] checks = new Transform[Trick.Count+1];
        readonly Transform[] shields = new Transform[Trick.Count+1];
        Transform slide, rest;
        int visibleTrick, lastSample, lastStrikes;
        bool wasWarned;

        static void BakeMaterials()
        {
            MeshBank.Bake(SlideMesh,ItemModels.Slide);
            MeshBank.Bake("pan rest",ItemModels.Rest);
            for (int i=1;i<=Trick.Count;i++)
            {
                var kind=(TrickKind)i;
                MeshBank.Bake("trick "+kind,() => ItemModels.Swap(kind));
                MeshBank.Bake("test "+kind,() => ItemModels.Probe(kind));
                MeshBank.Bake("stop "+kind,() => ItemModels.Safeguard(kind));
            }
        }

        Transform MaterialPart(string name,Transform parent,Func<MeshData> build)
        {
            var part=look.Make(name,parent,MeshBank.Get(name,build),Skin.Painted);
            BoxTint.Set(part.GetComponent<Renderer>(),Color.white);
            return part.transform;
        }

        void HideMaterial()
        {
            if (rest!=null && rest.gameObject.activeSelf) rest.gameObject.SetActive(false);
            if (slide!=null && slide.gameObject.activeSelf) slide.gameObject.SetActive(false);
        }

        void LoadMaterial(TrickKind kind)
        {
            if (slide==null)
            {
                slide=MaterialPart(SlideMesh,panR,ItemModels.Slide);
                slide.localPosition=new Vector3(ScaleGeometry.PanCenterX,-ScaleGeometry.PanDrop+.021f,-.158f);
            }
            int k=(int)kind;
            if (k!=visibleTrick)
            {
                if (visibleTrick>0)
                {
                    swaps[visibleTrick].gameObject.SetActive(false);
                    checks[visibleTrick].gameObject.SetActive(false);
                    shields[visibleTrick].gameObject.SetActive(false);
                }
                if (swaps[k]==null)
                {
                    swaps[k]=MaterialPart("trick "+kind,slide,()=>ItemModels.Swap(kind));
                    checks[k]=MaterialPart("test "+kind,slide,()=>ItemModels.Probe(kind));
                    shields[k]=MaterialPart("stop "+kind,slide,()=>ItemModels.Safeguard(kind));
                }
                swaps[k].gameObject.SetActive(true);
                visibleTrick=k;
            }
            if (!slide.gameObject.activeSelf) slide.gameObject.SetActive(true);
        }

        void SyncMaterial(bool judge)
        {
            var t=rc.Table;
            if (t==null || view.atDoor ||
                rc.State==DealState.Placement && (view.editOffer || view.panZoom) ||
                !(judge || rc.State==DealState.Placement || rc.State==DealState.Countdown))
            {
                HideMaterial();
                return;
            }
            bool reverse=rc.Phase==CountdownPhase.RewindPlayback && !judge;
            var c=t.Checkup;
            var plan=c.Plan;
            int step=reverse ? rc.PlaybackStep : c.Sample;
            if (!c.Active || step<plan.Start)
            {
                bool support=reverse ? rc.CountdownModel.OnStop(step) : t.Choice>=0 && t.OpeningSupport;
                if (slide!=null && slide.gameObject.activeSelf) slide.gameObject.SetActive(false);
                if (support && rest==null)
                {
                    rest=MaterialPart("pan rest",panR,ItemModels.Rest);
                    rest.localPosition=new Vector3(ScaleGeometry.PanCenterX,-ScaleGeometry.PanDrop-.004f,-.096f);
                }
                if (rest!=null && rest.gameObject.activeSelf!=support) rest.gameObject.SetActive(support);
                return;
            }
            if (rest!=null && rest.gameObject.activeSelf) rest.gameObject.SetActive(false);
            LoadMaterial(c.Kind);
            int age=plan.Age(step);
            int due=age-c.Card.TestAt;
            bool fixedNow=plan.Protected(step);
            bool quiet=view.reduceMotion;
            float move=quiet ? 0f : 1f;
            float approach=V3.Step(-MaterialCheck.LeadTime,0,due);
            bool show=due>=-MaterialCheck.LeadTime && due<=30 && !fixedNow;
            bool showShield=fixedNow;
            var body=swaps[visibleTrick];
            var probe=checks[visibleTrick];
            var shield=shields[visibleTrick];
            body.localPosition=Vector3.zero;
            body.localRotation=Quaternion.identity;
            body.localScale=Vector3.one;
            probe.localRotation=Quaternion.identity;
            probe.localScale=Vector3.one;
            switch (c.Kind)
            {
                case TrickKind.Ice:
                    float ratio=plan.Grams(step,rc.MeltRateMul)/690f;
                    body.localScale=new Vector3(1,ratio,1);
                    show=ratio<.995f;
                    probe.localPosition=new Vector3(.01f,.0004f,-.023f);
                    probe.localScale=Vector3.one*Mathf.Clamp01((1-ratio)*4.4f);
                    shield.localPosition=new Vector3(0,.047f*ratio,0);
                    showShield=plan.ColdLeft(step)>0;
                    break;
                case TrickKind.Gem:
                    float flip=fixedNow ? quiet ? 1 : V3.Step(0,13,step-plan.ProtectedAt) : 0;
                    body.localRotation=Quaternion.Euler(0,180*flip,0);
                    // Keep the rim clear of the crown, sighted on the inclusion.
                    probe.localRotation=Quaternion.Euler(-54,8,0);
                    probe.localPosition=new Vector3(-.010f+.083f*(1-approach)*move,.063f+.028f*(1-approach)*move,-.081f);
                    shield.localPosition=new Vector3(0,.015f,0);
                    break;
                case TrickKind.Lead:
                    // The hammer still hits a braced plug, with a smaller impulse.
                    show=due>=-MaterialCheck.LeadTime && due<=22;
                    float raise=due<0 ? .6f+.4f*V3.Step(-90,-33,due)-V3.Step(-24,0,due) : V3.Step(0,20,due);
                    probe.localPosition=new Vector3(0,.045f+move*.068f*raise,0);
                    probe.localRotation=Quaternion.Euler(0,0,-move*raise*16);
                    shield.localPosition=new Vector3(0,.022f,0);
                    break;
                case TrickKind.Hollow:
                    // Offset is the loose core inside the bar. Rock the case on
                    // its left edge and keep both ends inside the brass lip.
                    float internalShift=plan.Offset(step)*move;
                    float tilt=-internalShift*163f;
                    body.localPosition=new Vector3(internalShift*.12f,.0568f*Mathf.Sin(tilt*Mathf.Deg2Rad),0);
                    body.localRotation=Quaternion.Euler(0,0,tilt);
                    show=c.LastHit>=0 && step>=c.LastHit;
                    probe.localPosition=body.localPosition+body.localRotation*new Vector3(0,.015f,-.0265f);
                    probe.localRotation=body.localRotation;
                    shield.localPosition=new Vector3(-.063f,.01f,0);
                    break;
                case TrickKind.Magnet:
                    // The pin comes in from the right. Its rounded tip stops
                    // against the screen, or at the curved face of the magnet.
                    show=due>=(quiet ? 0 : -28) && due<48;
                    float draw=quiet ? 1 : V3.Step(-29,0,due);
                    float contact=fixedNow ? .0475f : .0314f;
                    probe.localPosition=new Vector3(Mathf.Lerp(.091f,contact,draw),.023f,-.011f);
                    probe.localRotation=Quaternion.Euler(0,0,move*19*(1-draw));
                    shield.localPosition=new Vector3(.043f,.025f,0);
                    break;
                case TrickKind.Cloth:
                    int lost=plan.DropsLost(step);
                    int until=due-lost*TrickPlan.DripEvery;
                    show=!fixedNow && lost<TrickPlan.Drops && until>=-62;
                    body.localScale=new Vector3(1,1-lost*.065f,1);
                    probe.localPosition=new Vector3(.024f,.031f-.026f*move*V3.Step(-22,0,until),-.038f);
                    probe.localScale=Vector3.one*V3.Step(-62,-22,until);
                    shield.localPosition=new Vector3(0,.005f,-.039f);
                    break;
            }
            if (probe.gameObject.activeSelf!=show) probe.gameObject.SetActive(show);
            if (shield.gameObject.activeSelf!=showShield) shield.gameObject.SetActive(showShield);
        }

        void CounterInputFx(HudAct action,int choice,TrickKind card,bool defended)
        {
            var t=rc.Table;
            if (t==null) return;
            if (action==HudAct.Testimony && choice!=t.Choice)
                PlayFx(!t.Claim.Spoken ? FxSound.Remove : t.Claim.Persuaded ? FxSound.Coin : FxSound.Knock);
            if (action==HudAct.TrickCard && card!=t.Card.Kind) PlayFx(FxSound.WeightDown,true);
            if (action==HudAct.Protect && !defended && t.Checkup.Protected)
                PlayFx(t.Card.Kind==TrickKind.Ice ? FxSound.ClothSwish : FxSound.Wedge,true);
        }

        void SyncMaterialSound()
        {
            var t=rc.Table;
            if (t==null || !t.Checkup.Active || !t.Running)
            {
                lastSample=lastStrikes=0;
                wasWarned=false;
                return;
            }
            var c=t.Checkup;
            if (!wasWarned && c.Warning)
                PlayFx(c.Kind==TrickKind.Ice ? FxSound.IceCrack : FxSound.Warning,true);
            if (c.Kind==TrickKind.Lead && lastSample<c.Card.TestAt && c.Age>=c.Card.TestAt)
                PlayFx(FxSound.CoreTap,true,c.Protected ? .81f : 1f);
            if (lastStrikes<c.Strikes && c.Kind!=TrickKind.Lead)
                PlayFx(c.Kind==TrickKind.Gem ? FxSound.Lens : c.Kind==TrickKind.Magnet ? FxSound.Pin :
                    c.Kind==TrickKind.Hollow ? FxSound.ThinWall : FxSound.Drip,true);
            wasWarned=c.Warning;
            lastSample=c.Age;
            lastStrikes=c.Strikes;
        }
    }
}
