using System;

namespace RiggedScale.Core
{
    public static partial class ItemModels
    {
        // The five forged goods occupy the original ledger footprints.
        // One grid square is 60 mm. The -Z edge faces the player.
        static Xform Mm(float x, float y, float z) => Xform.Move(x*.001f,y*.001f,z*.001f);
        static MeshData Slab(float x, float y, float z, float bevel, Paint paint) =>
            Shapes.Box(x*.001f,y*.001f,z*.001f,bevel*.001f,paint,3);

        static MeshData CoinRoll()
        {
            var m = new MeshData();
            var edge = Shapes.Torus(.0143f,.00088f,32,6,Paint.OldBrass);
            var coin = TreasureParts.Coin();
            // A single stack on its side. Tarnished edges show through a
            // torn paper sleeve, with a wax seal in the player's sight line.
            for (int i=-14;i<=14;i++)
                m.Append(edge,Mm(i*1.48f,-2f,V3.Sin(i*2.4f)*.32f)*Xform.RotZ(90));
            for (int i=-1;i<=1;i+=2)
                m.Append(coin,Mm(22*i,-2,0)*Xform.RotZ(90*i)*Xform.Scale(1,.78f,1));
            var paper=Paint.Of(.77f,.50f,.22f,0,.83f);
            m.Append(Shapes.Tube(new[] { V3.Of(-.009f,-.002f,0), V3.Of(.009f,-.002f,0) },
                .01535f,32,false,paper));
            for (int s=-1;s<=1;s+=2)
                m.Append(Shapes.Torus(.0156f,.00085f,28,6,ClothWine),Mm(s*6,-2,0)*Xform.RotZ(90));
            m.Append(Shapes.Ball(.007f,.002f,.006f,16,ClothWine),Mm(0,13,-3));
            return m.Append(Shapes.Torus(.004f,.0007f,16,5,Paint.Gold),Mm(0,14.7f,-3)*Xform.RotX(-10));
        }

        static MeshData TinPlate()
        {
            var m=new MeshData();
            for (int layer=0;layer<3;layer++)
            {
                var pose=Mm(0,-14+8.2f*layer,0)*Xform.RotY(layer==1 ? -8 : 3);
                m.Append(Slab(44,8,44,2.4f,Paint.Steel.Shade(.78f+.09f*layer)),pose);
                m.Append(Slab(40,1,40,.46f,BarGold),pose*Mm(0,3.8f,0));
            }
            m.Append(Slab(6,26,45,1.2f,Paint.Iron),Mm(-9,-5,0));
            for (int x=-1;x<=1;x+=2)
                for (int z=-1;z<=1;z+=2)
                    m.Append(Shapes.Ball(.0026f,.0014f,.0026f,14,Paint.OldBrass),Mm(15*x,7,15*z));
            return m.Append(Crown(.009f,.0015f,Paint.OldBrass),Mm(5,7,0)*Xform.RotX(90));
        }

        static MeshData GiltLeaf()
        {
            var m=new MeshData();
            for (int i=0;i<6;i++)
            {
                float k=i;
                // Pressed sheets have different creases and a torn front corner.
                var leaf=Shapes.Sheet(22,22,(u,v) => {
                    float fold=V3.Sin(14*u+3*v+k)*V3.Sin(9*v+2*k);
                    float curl=V3.Step(.6f,1f,u)*V3.Step(.4f,1f,v);
                    return V3.Of((u-.5f)*.040f,.0026f*fold+.007f*curl,
                        (v-.5f)*.042f+.004f*V3.Step(.88f,1f,u)*(1-v));
                }, (u,v) => Paint.Gold.Shade(.76f+.035f*k+.14f*V3.Sin(18*u+3*v)),38,true);
                m.Append(leaf,Mm(0,-14+3.9f*k,0)*Xform.RotY(k*5-13));
            }
            m.Append(Slab(37,4,36,1,Paint.OldBrass),Mm(0,-16,0));
            return m.Append(Shapes.Torus(.011f,.0011f,36,7,Paint.Iron),Mm(-2,7,0)*Xform.RotX(8));
        }

        static MeshData StampDie()
        {
            var wood=Paint.Of(.32f,.078f,.043f,.05f,.35f);
            var m=new MeshData();
            m.Append(Slab(39,10,39,2.7f,Paint.Brass),Mm(0,-13,0));
            m.Append(Slab(40,2,40,.9f,ClothWine),Mm(0,-16.8f,0));
            m.Append(Slab(31,4,31,1.6f,Paint.Iron),Mm(0,-7,0));
            m.Append(Shapes.Ball(.010f,.014f,.010f,24,wood),Mm(0,1,0));
            m.Append(Shapes.Ball(.015f,.007f,.015f,24,wood.Shade(1.24f)),Mm(0,10,0));
            m.Append(Shapes.Torus(.010f,.0018f,24,8,Paint.Brass),Mm(0,-3,0));
            m.Append(Shapes.Torus(.014f,.0012f,32,8,Paint.Gold),Mm(0,12,0));
            return m.Append(Crown(.008f,.0013f,Paint.Gold),Mm(0,-12,-19.6f));
        }

        static MeshData FalseBase()
        {
            var m=new MeshData();
            m.Append(Slab(50,6,109,2,Paint.Iron),Mm(0,-15,0));
            for (int i=-1;i<=1;i+=2)
                m.Append(Slab(5,14,104,1,Paint.OldBrass),Mm(21*i,-6,0));
            m.Append(Slab(37,11,87,1,Paint.Black),Mm(0,-6,4));
            m.Append(Slab(49,7,105,2,Paint.Brass),Mm(0,4,3));
            m.Append(Slab(42,2,98,.9f,Paint.Wood),Mm(0,8,3));
            for (int i=-1;i<=1;i+=2)
            {
                m.Append(Slab(48,3,6,.7f,Paint.Gold),Mm(0,9,i*39));
                for (int j=-1;j<=1;j+=2)
                    m.Append(Shapes.Ball(.0019f,.0012f,.0019f,12,Paint.Iron),Mm(18*j,10,i*39));
            }
            return m.Append(Shapes.Torus(.005f,.001f,24,6,Paint.Gold),Mm(0,-3,-50)*Xform.RotX(76));
        }
    }
}
