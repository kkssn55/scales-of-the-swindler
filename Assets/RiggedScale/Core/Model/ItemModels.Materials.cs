using System;

namespace RiggedScale.Core
{
    public static partial class ItemModels
    {
        // The front slide is attached to the rim. Its lip is low enough to read
        // the stone, seam and water level without hiding the two offered bars.
        public static MeshData Slide()
        {
            var m = new MeshData();
            m.Append(Slab(158,7,89,3,Paint.OldBrass),Mm(0,-5,0));
            m.Append(Slab(152,3,84,1.4f,Paint.Fuzzy(.14f,.052f,.042f)),Mm(0,-1.5f,0));
            for (int s=-1;s<=1;s+=2)
            {
                m.Append(Slab(8,10,86,2,Paint.Brass),Mm(76*s,-1,0));
                m.Append(Slab(8,8,62,2,Paint.Iron),Mm(51*s,-12,42));
                m.Append(Slab(8,20,8,2,Paint.Iron),Mm(51*s,-18,69));
                for (int j=-1;j<=1;j+=2)
                    m.Append(Shapes.Ball(.0034f,.0016f,.0034f,10,Paint.Gold),Mm(76*s,4,35*j));
            }
            m.Append(Slab(158,3,2,.7f,Paint.Gold),Mm(0,-4,-44));
            return m;
        }

        public static MeshData Rest()
        {
            var m=new MeshData();
            m.Append(Slab(54,12,34,3,Paint.Brass),Mm(0,-6,0));
            m.Append(Slab(22,40,20,3,Paint.Iron),Mm(0,-29,0));
            m.Append(Slab(62,9,47,2,Paint.OldBrass),Mm(0,-52,0));
            m.Append(Shapes.Torus(.012f,.0032f,24,8,Paint.Gold),Mm(0,-28,-14)*Xform.RotX(90));
            m.Append(Shapes.Ball(.006f,.006f,.005f,12,ClothWine),Mm(0,-28,-14));
            return m;
        }

        static Paint Water => Paint.Clear(.13f,.40f,.52f,.07f).Glow(.025f);

        static MeshData Bead(float size)
        {
            var drop=Shapes.Ball(size,size*1.64f,size,14,Water);
            drop.Warp(p=>
            {
                var taper=.90f-.32f*p.y/(size*1.64f);
                return V3.Of(p.x*taper,p.y,p.z*taper);
            }).Smooth(72);
            drop.Append(Shapes.Ball(.18f*size,.32f*size,.12f*size,8,Paint.Clear(.63f,.88f,1f,.12f)),
                Xform.Move(-.32f*size,.42f*size,-.72f*size));
            return drop;
        }

        public static MeshData Swap(TrickKind kind)
        {
            switch (kind)
            {
                case TrickKind.Ice:
                    return new MeshData().Append(Ice(),Mm(0,22,0)*Xform.Scale(1.46f,1.25f,1.25f));
                case TrickKind.Gem:
                    // A brilliant in a claw setting. The white inclusion faces the lens.
                    var m=new MeshData();
                    m.Append(Shapes.Torus(.024f,.003f,36,9,Paint.Brass),Mm(0,4,0));
                    m.Append(Shapes.Torus(.031f,.0019f,36,7,Paint.Gold),Mm(0,19,0));
                    var stone=TreasureParts.Gem(.041f,10,Paint.Clear(.025f,.42f,.61f,.085f).Glow(.04f));
                    stone.Repaint((p,n,c)=>c.Shade(.75f+.20f*V3.Sin(n.x*8+n.z*5)+.10f*n.y));
                    m.Append(stone,Mm(0,32,0)*Xform.Scale(1.15f,.95f,1f));
                    for (int i=0;i<6;i++) m.Append(Shapes.Tube(new[] {
                        V3.Of(0,.004f,.023f),V3.Of(0,.017f,.031f),V3.Of(0,.030f,.039f)
                    },.0022f,10,false,Paint.Gold),Xform.RotY(i*60+25));
                    m.Append(Shapes.Ball(.0041f,.0032f,.0032f,14,Paint.Clear(.32f,.73f,.85f,.09f)),Mm(7,35,-37));
                    m.Append(Shapes.Ball(.0021f,.0019f,.0019f,10,Paint.White.Glow(.12f)),Mm(14,35,-36));
                    return m;
                case TrickKind.Lead:
                    // A dark plug in a filed brass sleeve, with a bright cut end.
                    var lead=new MeshData().Append(Lead(),Mm(0,22,0)*Xform.Scale(1.33f,1.22f,1.2f));
                    for (int j=-1;j<=1;j+=2)
                        lead.Append(Slab(8,44,65,3.5f,Paint.OldBrass),Mm(21*j,22,0));
                    lead.Append(Shapes.Torus(.012f,.0022f,30,7,BarGold),Mm(0,21,-31)*Xform.RotX(90));
                    lead.Append(Shapes.Ball(.011f,.011f,.0035f,14,Paint.LeadGrey),Mm(0,21,-31));
                    return lead;
                case TrickKind.Hollow:
                    // The scoring on the front edge is continuous with the side seam.
                    var bar = new MeshData().Append(FakeGold(),Mm(0,18,0)*Xform.RotY(90));
                    bar.Append(Slab(102,2.5f,2,.65f,Paint.Black),Mm(0,15,-24));
                    for (int i=-1;i<=1;i+=2)
                        bar.Append(Shapes.Torus(.0045f,.0013f,18,6,Paint.OldBrass),Mm(i*43,15,-25)*Xform.RotX(90));
                    return bar;
                case TrickKind.Magnet:
                    return new MeshData().Append(Magnet(),Mm(0,24,0)*Xform.RotY(-12)*Xform.Scale(1.38f));
                case TrickKind.Cloth:
                    return SoakedCloth();
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        static MeshData SoakedCloth()
        {
            var m=new MeshData();
            var wool=Paint.Fuzzy(.40f,.07f,.087f);
            var wet=Paint.Of(.15f,.025f,.049f,.04f,.22f);
            for (int k=0;k<3;k++)
            {
                int layer=k;
                // A rolled front selvage, darker where the cloth still holds water.
                var fold=Slab(102,14,64,6,wool);
                fold.Repaint((p,n,c) => Paint.Lerp(wet,c,V3.Step(-.027f,.021f,p.z+.009f*V3.Sin(p.x*165+layer))));
                var pose=Mm((k-1)*2,7+13*k,0)*Xform.RotY((k-1)*6);
                m.Append(fold,pose);
                m.Append(Shapes.Sheet(36,22,(u,v) =>
                    V3.Of((u-.5f)*.098f,.006f+.003f*V3.Sin(21*u+layer+4*v)*V3.Sin(3.14f*v),(v-.5f)*.06f),
                    (u,v) => u<.055f || u>.945f ? Paint.OldBrass : Paint.Lerp(wet,wool,v),60,true),pose);
                m.Append(Slab(95,1.8f,1.5f,.65f,Paint.OldBrass),pose*Mm(0,0,-32));
            }
            // Each bead follows the angle of the fold it clings to.
            for (int k=0;k<6;k++)
            {
                int layer=k%2;
                var pose=Mm(layer*2,20+13*layer,0)*Xform.RotY(layer*6);
                m.Append(Bead(.00135f+.00043f*(k%3)),pose*Mm(-39+15*k,-2-k%3,-32));
            }
            return m;
        }

        public static MeshData Probe(TrickKind kind)
        {
            switch (kind)
            {
                case TrickKind.Ice:
                    var pool=new MeshData();
                    IcePool(pool,0,0,.020f,.0012f,38,13f);
                    return new MeshData().Append(pool,Xform.Move(0,-ChemFloor,0)*Xform.Scale(1.55f,1,.78f));
                case TrickKind.Gem:
                    var lens=new MeshData();
                    lens.Append(Shapes.Torus(.039f,.004f,42,9,Paint.Gold));
                    lens.Append(Shapes.Torus(.035f,.0012f,42,6,Paint.Iron));
                    lens.Append(Slab(65,9,10,3,Paint.Wood),Mm(72,0,0));
                    lens.Append(Slab(18,11,12,3,Paint.OldBrass),Mm(49,0,0));
                    var reflection=new Vec3f[13];
                    for (int j=0;j<reflection.Length;j++)
                    {
                        float a=.28f+.05f*j;
                        reflection[j]=V3.Of(-.031f*V3.Cos(a),.001f,-.031f*V3.Sin(a));
                    }
                    lens.Append(Shapes.Tube(reflection,.00065f,8,false,Paint.Clear(.44f,.58f,.61f,.2f)));
                    return lens;
                case TrickKind.Lead:
                    return new MeshData().Append(Slab(36,40,28,5,Paint.Steel),Mm(0,20,0))
                        .Append(Slab(99,11,10,3,Paint.Wood),Mm(64,21,0))
                        .Append(Slab(7,15,13,2,Paint.Brass),Mm(23,21,0));
                case TrickKind.Hollow:
                    return Slab(89,5,3,.8f,Paint.Black);
                case TrickKind.Magnet:
                    return new MeshData().Append(Slab(54,4,4,1.8f,Paint.Steel),Mm(26,0,0))
                        .Append(Shapes.Ball(.003f,.009f,.009f,16,Paint.Steel),Mm(52,0,0));
                case TrickKind.Cloth:
                    return Bead(.005f);
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        public static MeshData Safeguard(TrickKind kind)
        {
            switch (kind)
            {
                case TrickKind.Ice: return FrostWrap();
                case TrickKind.Gem: return StoneCollar();
                case TrickKind.Lead: return CoreClamp();
                case TrickKind.Hollow: return BarChock();
                case TrickKind.Magnet: return FluxScreen();
                case TrickKind.Cloth: return DripChannel();
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        // A damp, double-hemmed cloth folded over the ice. The mesh rides
        // down with the melting top, leaving the front face and puddle open.
        static MeshData FrostWrap()
        {
            var indigo=Paint.Fuzzy(.075f,.26f,.37f);
            var linen=Paint.Fuzzy(.60f,.84f,.83f);
            Vec3f Fold(float u,float v)
            {
                float x=u*2-1, z=v*2-1;
                float edge=x*x*x*x;
                float crease=V3.Sin(u*22+z*.64f);
                return V3.Of(.050f*V3.Sin(x*1.42f),
                    -.001f-.021f*edge-.003f*z*z+.0017f*crease,
                    .031f*z+.002f*V3.Sin(13*u));
            }
            var m=Shapes.Sheet(40,12,Fold,(u,v) =>
            {
                float d=Math.Min(u,1-u);
                return d<.042f || Math.Abs(d-.20f)<.02f ? linen : indigo;
            },65,true);
            foreach (float v in new[] {0f,1f})
            {
                var hem=new Vec3f[37];
                for (int i=0;i<hem.Length;i++) hem[i]=Fold(i/36f,v);
                m.Append(Shapes.Tube(hem,.002f,8,false,linen));
            }
            return m;
        }

        // On the reverse the blind half of the setting hides the inclusion.
        // Leave the crown exposed so the player can still identify the stone.
        static MeshData StoneCollar()
        {
            var m=new MeshData();
            Vec3f Arc(float u,float v)
            {
                float a=2.58f*(u-.5f);
                return V3.Of(.046f*V3.Sin(a),-.008f+.031f*v,-.0435f*V3.Cos(a));
            }
            m.Append(Shapes.Sheet(28,3,Arc,(u,v)=>Paint.OldBrass.Shade(.65f+.3f*v),65,true));
            foreach (float v in new[] {0f,1f})
            {
                var rim=new Vec3f[29];
                for (int j=0;j<rim.Length;j++) rim[j]=Arc(j/28f,v);
                m.Append(Shapes.Tube(rim,.002f,8,false,Paint.Gold));
            }
            for (int i=-2;i<=2;i++)
                m.Append(Shapes.Ball(.003f,.003f,.003f,10,Paint.Brass),Xform.Move(Arc(.5f+.20f*i,.5f)));
            m.Append(Shapes.Torus(.009f,.0018f,24,7,Paint.Gold),Mm(0,7,-44)*Xform.RotX(90));
            m.Append(Shapes.Ball(.008f,.008f,.003f,14,ClothWine),Mm(0,7,-45));
            return m;
        }

        static MeshData CoreClamp()
        {
            // Two jaws leave the centre clear for the face of the hammer.
            var m=new MeshData();
            for (int side=-1;side<=1;side+=2)
            {
                m.Append(Slab(8,46,26,2.5f,Paint.Iron),Mm(35*side,1,0));
                m.Append(Slab(78,7,8,2.5f,Paint.Brass),Mm(0,23,22*side));
                m.Append(Slab(8,44,8,2,Paint.Brass),Mm(31*side,1,-32));
                m.Append(Slab(13,6,62,2,Paint.OldBrass),Mm(31*side,22,-3));
                m.Append(Shapes.Ball(.005f,.003f,.005f,12,Paint.Steel),Mm(31*side,26,-22));
            }
            m.Append(Slab(72,9,6,2,Paint.Steel),Mm(0,0,-36));
            m.Append(Slab(20,17,7,3,Paint.Brass),Mm(0,0,-39));
            m.Append(Slab(12,4,3,1,Paint.Black),Mm(0,0,-43)*Xform.RotZ(28));
            return m;
        }

        static MeshData BarChock()
        {
            var oak=Paint.Wood;
            // The sole stays on the tray. Only the upper face tapers inwards.
            MeshData Ramp(float depth,Paint wood) => Slab(17,23,depth,1.6f,wood)
                .Warp(p=>V3.Of(p.x,(p.y+.0115f)*(.57f-48*p.x)-.009f,p.z)).Smooth(50);
            var m=Ramp(52,oak);
            m.Append(Ramp(4,Paint.Brass),Mm(0,0,-27));
            m.Append(Ramp(4,Paint.Brass),Mm(0,0,27));
            m.Append(Shapes.Ball(.0032f,.0032f,.0018f,10,Paint.Iron),Mm(-5,0,-29));
            return m;
        }

        static MeshData FluxScreen()
        {
            var steel=Paint.Of(.17f,.25f,.29f,.78f,.35f);
            var m=new MeshData().Append(Slab(7,47,61,3,steel));
            for (int end=-1;end<=1;end+=2)
            {
                m.Append(Slab(12,46,7,2.4f,Paint.Brass),Mm(0,0,29*end));
                m.Append(Slab(15,6,67,2,Paint.Iron),Mm(0,21*end,0));
            }
            var grip=new[] {V3.Of(0,.023f,-.014f),V3.Of(0,.033f,-.010f),
                V3.Of(0,.033f,.010f),V3.Of(0,.023f,.014f)};
            m.Append(Shapes.Tube(grip,.003f,9,false,Paint.Brass));
            m.Append(Shapes.Ball(.004f,.004f,.002f,10,Paint.Steel),Mm(0,13,-32));
            return m;
        }

        static MeshData DripChannel()
        {
            var m=new MeshData();
            m.Append(Slab(110,5,21,2,Paint.OldBrass),Mm(0,-2,0));
            m.Append(Slab(102,2,16,.9f,Paint.Of(.04f,.21f,.23f,.6f,.22f)),Mm(0,1,0));
            for (int end=-1;end<=1;end+=2)
            {
                m.Append(Slab(5,12,22,2,Paint.Brass),Mm(53*end,2,0));
                m.Append(Slab(109,8,4,1.8f,Paint.Gold),Mm(0,2,9*end));
                m.Append(Shapes.Ball(.0026f,.0026f,.0017f,10,Paint.Iron),Mm(44*end,2,-11));
            }
            m.Append(Shapes.Ball(.025f,.0013f,.0058f,26,Water),Mm(18,2,0));
            m.Append(Shapes.Torus(.0044f,.00058f,20,6,Water),Mm(24,3,0)*Xform.Scale(1.35f,1,.8f));
            return m;
        }
    }
}
