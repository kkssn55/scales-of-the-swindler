namespace RiggedScale.Core
{
    /// <summary>오른쪽 접시 앞에 거는 놋쇠 추. 모델의 원점은 발밑, 얼굴은 -Z. 세부 치수는 mm.</summary>
    public static class CounterAnimals
    {
        static readonly Paint Brass = Paint.Of(.94f,.65f,.27f,.78f,.31f);
        static readonly Paint Bronze = Paint.Of(.41f,.21f,.09f,.67f,.34f);
        static readonly Paint Lining = Paint.Of(.15f,.078f,.05f,0f,.8f);
        static readonly Paint Teal = Paint.Of(.07f,.54f,.56f,.08f,.41f).Glow(.055f);
        static readonly Paint Blue = Paint.Of(.08f,.19f,.29f,.06f,.39f);
        static readonly Paint Rust = Paint.Of(1f,.36f,.085f,0f,.51f).Glow(.075f);
        static readonly Paint Cream = Paint.Of(1f,.82f,.49f,0f,.51f);
        static readonly Paint Amber = Paint.Of(.99f,.55f,.055f,0f,.31f);
        static readonly Paint Ink = Paint.Of(.023f,.012f,.018f,0f,.14f);
        static MeshData Metres(MeshData mm) => new MeshData().Append(mm,Xform.Scale(.001f));

        public static MeshData Tray()
        {
            var m = new MeshData();
            m.Append(Shapes.Box(165f,12f,101f,5f,Bronze),Xform.Move(0,-7,0));
            m.Append(Shapes.Box(163f,5f,99f,2f,Brass),Xform.Move(0,-3,0));
            m.Append(Shapes.Box(155f,4f,92f,1.8f,Lining),Xform.Move(0,-2,0));
            m.Append(Shapes.Box(25,12,4,2,Brass),Xform.Move(0,-6,-51));
            for (int s=-1;s<=1;s+=2)
            {
                m.Append(Shapes.Rod(V3.Of(s*54,-6,31),V3.Of(s*51,-14,57),4,10,Brass));
                m.Append(Shapes.Torus(7,2,14,7,Brass),Xform.Move(s*51,-12,55)*Xform.RotZ(90));
                for (int i=1;i<=4;i++)
                    m.Append(Shapes.Ball(2,2,1.6f,8,Brass),Xform.Move(s*i*18,-8,-50));
                m.Append(Shapes.Rod(V3.Of(s*76,-2,44),V3.Of(s*76,71,44),2,10,Brass));
                m.Append(Shapes.Ball(4,4,4,10,Brass),Xform.Move(s*76,71,44));
            }
            m.Append(Shapes.Rod(V3.Of(-77,71,44),V3.Of(77,71,44),3,10,Bronze));
            return Metres(m);
        }

        // 칸막이를 통해서 닫은 뒤에도 얼굴과 부리, 소리를 내는 동작이 보인다.
        public static MeshData Lid()
        {
            var m = new MeshData();
            m.Append(Shapes.Box(160,5,94,2,Bronze),Xform.Move(0,0,-46));
            m.Append(Shapes.Box(161,3,95,1.4f,Brass),Xform.Move(0,1.5f,-46));
            for (int i=-3;i<=3;i++) m.Append(Shapes.Box(9,1,63,.45f,Lining),Xform.Move(19*i,3,-46));
            for (int s=-1;s<=1;s+=2)
            {
                for (int i=0;i<3;i++)
                    m.Append(Shapes.Rod(V3.Of(s*(32+i*22),-69,-92),V3.Of(s*(32+i*22),0,-92),1.65f,9,Brass));
                m.Append(Shapes.Rod(V3.Of(s*77,-69,-4),V3.Of(s*77,-69,-91),2,9,Brass));
            }
            m.Append(Shapes.Rod(V3.Of(-77,-69,-92),V3.Of(77,-69,-92),2.3f,10,Brass));
            m.Append(Shapes.Box(22,10,4,2,Brass),Xform.Move(0,-69,-95));
            return Metres(m);
        }

        public static MeshData Frog()
        {
            var mesh=ItemModels.Build(Stage2Items.Toad);
            mesh.Repaint((p,n,c) => {
                if (c.g > c.r*.72f && c.b < c.g*.64f && c.r < .59f)
                {
                    c.r *= .84f;
                    c.g = System.Math.Min(1f,c.g*1.92f);
                    c.b *= 1.37f;
                    c.glow += .075f;
                }
                return c;
            });
            return new MeshData().Append(mesh,Xform.Scale(1.91f)*Xform.Move(0,ItemModels.ItemHeight*.5f,0));
        }

        public static MeshData Rat() => new MeshData().Append(ItemModels.Build(PrototypeContent.Rat),
            Xform.Scale(1.68f)*Xform.RotY(-15f)*Xform.Move(0,ItemModels.ItemHeight*.5f,0));

        // 가슴의 주황빛과 흰 눈썹이 두 날개 사이에서 보이는 작은 물총새.
        public static MeshData Bird()
        {
            var m = new MeshData();
            for (int i=-2;i<=2;i++)
                m.Append(Shapes.Ball(4.5f,2.5f,21,10,i%2==0 ? Blue : Teal),
                    Xform.Move(i*3.5f,22,26)*Xform.RotY(i*6)*Xform.RotX(-8));
            for (int s=-1;s<=1;s+=2)
            {
                m.Append(Shapes.Rod(V3.Of(6*s,17,3),V3.Of(8*s,2,-2),1.6f,9,Amber));
                for (int j=-1;j<=1;j++) m.Append(Shapes.Rod(V3.Of(8*s,2,-2),V3.Of(8*s+j*4,1,-11),1.1f,7,Amber));
            }
            m.Append(Shapes.Ball(17,20,24,20,Teal),Xform.Move(0,28,3)*Xform.RotX(29));
            m.Append(Shapes.Ball(15,16,16,20,Rust),Xform.Move(0,26,-7));
            m.Append(Shapes.Ball(17,16,17,24,Teal),Xform.Move(0,48,-10));
            m.Append(Shapes.Ball(13,7,10,16,Cream),Xform.Move(0,39,-17));
            m.Append(Shapes.Tube(new[]{V3.Of(0,46,-24),V3.Of(0,46,-31),V3.Of(0,45,-44)},
                u => 5.5f-5.1f*u,12,false,Amber));
            for (int s=-1;s<=1;s+=2)
            {
                m.Append(Shapes.Ball(7,6,10,14,Blue),Xform.Move(10*s,48,-17)*Xform.RotY(-25*s));
                m.Append(Shapes.Ball(5,2,10,14,Cream),Xform.Move(s*11,54,-15)*Xform.RotY(-30*s));
                m.Append(Shapes.Ball(4.5f,4.5f,4.5f,16,Ink),Xform.Move(s*12,49,-22));
                m.Append(Shapes.Ball(1.5f,1.5f,1.5f,10,Paint.White.Glow(.28f)),Xform.Move(s*13,51,-25.6f));
            }
            return Metres(m);
        }

        public static MeshData Wing()
        {
            var m=new MeshData();
            for (int j=0;j<7;j++)
            {
                var rot=Xform.RotY(12-j*8);
                m.Append(Shapes.Ball(20-j*.5f,1.65f,3.7f,12,j%2==0 ? Blue : Teal),
                    Xform.Move(13,0,-3+j*2)*rot*Xform.Move(13,0,0));
                m.Append(Shapes.Ball(3,1.8f,3.1f,10,Cream),Xform.Move(13,0,-3+j*2)*rot*Xform.Move(28-j*.5f,0,0));
            }
            m.Append(Shapes.Ball(14.5f,4.8f,11.5f,16,Teal),Xform.Move(11,0,2));
            return Metres(m);
        }
    }
}
