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

        static Paint Water => Paint.Clear(.33f,.79f,1f,.075f).Glow(.17f);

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
                    m.Append(TreasureParts.Gem(.041f,10,Paint.Clear(.06f,.76f,.94f,.09f).Glow(.19f)),
                        Mm(0,32,0)*Xform.Scale(1.15f,.95f,1f));
                    for (int i=0;i<6;i++) m.Append(Shapes.Tube(new[] {
                        V3.Of(0,.004f,.023f),V3.Of(0,.017f,.031f),V3.Of(0,.030f,.039f)
                    },.0022f,10,false,Paint.Gold),Xform.RotY(i*60+25));
                    m.Append(Shapes.Ball(.0046f,.0042f,.0032f,14,Water),Mm(7,39,-33));
                    m.Append(Shapes.Ball(.0022f,.0022f,.0022f,10,Paint.White.Glow(.4f)),Mm(14,38,-32));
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
            for (int k=0;k<7;k++)
                m.Append(Shapes.Ball(.002f,.0035f,.002f,10,Water),Mm(-36+k*12,32-k%3*5,-34));
            return m;
        }

        public static MeshData Probe(TrickKind kind)
        {
            switch (kind)
            {
                case TrickKind.Ice:
                    return Shapes.Ball(.032f,.0017f,.018f,22,Water);
                case TrickKind.Gem:
                    var lens=new MeshData();
                    lens.Append(Shapes.Torus(.039f,.004f,42,9,Paint.Gold));
                    lens.Append(Shapes.Torus(.035f,.0012f,42,6,Paint.Iron));
                    lens.Append(Slab(65,9,10,3,Paint.Wood),Mm(72,0,0));
                    lens.Append(Slab(18,11,12,3,Paint.OldBrass),Mm(49,0,0));
                    lens.Append(Shapes.Tube(new[] {V3.Of(-.029f,.002f,-.007f),V3.Of(-.025f,.003f,-.016f),
                        V3.Of(-.017f,.002f,-.023f)},.0014f,8,false,Water));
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
                    return Shapes.Ball(.005f,.009f,.005f,14,Water);
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        public static MeshData Safeguard(TrickKind kind)
        {
            switch (kind)
            {
                case TrickKind.Ice:
                    return Slab(91,5,69,2,Paint.Clear(.37f,.72f,.86f,.27f));
                case TrickKind.Gem:
                    return Shapes.Torus(.028f,.0034f,32,8,Paint.Brass);
                case TrickKind.Lead:
                    return Slab(13,45,69,3,Paint.Brass);
                case TrickKind.Hollow:
                    return Slab(16,19,34,2,Paint.Wood);
                case TrickKind.Magnet:
                    return Slab(7,48,61,3,Paint.Steel);
                case TrickKind.Cloth:
                    return Slab(104,8,18,3,Paint.Brass);
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
    }
}
