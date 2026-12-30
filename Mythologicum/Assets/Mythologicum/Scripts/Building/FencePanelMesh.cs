using UnityEngine;
using static Mythologicum.Finish;

namespace Mythologicum
{
    // One bay in local space. The end posts stay upright as the rails follow the terrain.
    internal sealed class FencePanelMesh
    {
        private readonly IronworkMesh mesh = new();
        private readonly float height, end;
        private readonly Vector3 left, right;
        private readonly Finish frame;

        public FencePanelMesh(FenceKind kind, Vector3 left, Vector3 right)
        {
            this.left = left;
            this.right = right;
            float half = (right.x - left.x) * .5f;
            height = FenceConstruction.HeightFor(kind);
            end = 1 - Mathf.Min((kind == FenceKind.Heavy ? .09f : .07f) / half, .22f);
            frame = kind switch
            {
                FenceKind.Wooden => Oak, FenceKind.Sanctified => Ivory,
                FenceKind.Aviary or FenceKind.Aquarium => Teal, _ => Iron
            };
        }

        // X is a fraction of half the bay. Heights and trim sizes are in metres.
        private Vector3 At(float x, float y) => Vector3.Lerp(left, right, (x + 1) * .5f) + Vector3.up * y;
        private void Bar(float x, float y, float u, float v, float width, float depth, Finish color)
            => mesh.Beam(At(x, y), At(u, v), width, depth, color);
        private void Rail(float y, float thickness, float depth, Finish color)
            => Bar(-end, y, end, y, depth, thickness, color);
        private void Upright(float x, float lo, float hi, float width, float depth, Finish color)
            => Bar(x, lo, x, hi, width, depth, color);

        private void Post(float x, FenceKind kind)
        {
            float size = kind == FenceKind.Heavy ? .18f : .14f;
            Upright(x, 0, height - .08f, size, size, frame);
            Upright(x, 0, .24f, size + .035f, size + .035f, Graphite);
            Upright(x, .205f, .265f, size + .047f, size + .047f, Brass);
            Upright(x, height - .22f, height - .14f, size + .032f, size + .032f, Brass);
            mesh.Lathe(At(x, height - .14f), .08f, size * .72f, size * .72f, frame, 8);
            mesh.Lathe(At(x, height - .06f), .095f, size * .73f, .025f, Gold, 8);
        }

        private void Arch(float centre, float radius, float spring, float rise, float size, Finish color)
        {
            var a = At(centre + radius, spring);
            for (int i = 1; i <= 8; i++)
            {
                float angle = Mathf.PI * i / 8;
                var b = At(centre + radius * Mathf.Cos(angle), spring + rise * Mathf.Sin(angle));
                mesh.Beam(a,b,size,size,color);
                a = b;
            }
        }

        private void Badge(float y, float r, float depth, Finish face)
        {
            // Escutcheon, visible from both sides of the fence.
            Upright(0, y - r, y + r, r * 1.65f, depth, Brass);
            Upright(0, y - r * .8f, y + r * .8f, r * 1.32f, depth + .018f, face);
            Upright(0, y - r * .31f, y + r * .31f, r * .48f, depth + .04f, Gold);
        }

        private void Flywheel(float y, float radius)
        {
            // The gear stands proud of the armour on both faces.
            var centre = At(0,y);
            var radial = Vector3.right * radius;
            for (int i=1;i<=12;i++)
            {
                float angle = Mathf.PI*i/6;
                var next = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*radius;
                mesh.Beam(centre+radial, centre+next,.172f,.053f,Brass);
                if (i%2==0) mesh.Beam(centre,centre+next*1.25f,.18f,.049f,Gold);
                radial = next;
            }
            Upright(0,y-.078f,y+.078f,.156f,.207f,Iron);
            Upright(0,y-.04f,y+.04f,.08f,.22f,Brass);
        }

        public Mesh Build(FenceKind kind, bool gate, bool window)
        {
            Post(-end,kind); Post(end,kind);
            if (window)
            {
                foreach (float y in new[] { height * .15f, height * .85f })
                {
                    Rail(y, .14f, .115f, frame);
                    Rail(y, .036f, .13f, Brass);
                }
                Rail(.095f, .18f, .12f, frame);
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = s * (end - .11f);
                    Bar(x, height * .61f, s * .54f, height * .85f, .06f, .055f, Brass);
                    Upright(x, .15f * height, .85f * height, .046f, .058f, Copper);
                }
                if (kind == FenceKind.Aquarium)
                {
                    // Copper sill and central mullion like a ship's observation gallery.
                    Upright(0, .23f, 1.36f, .053f, .072f, Teal);
                    Rail(.235f, .055f, .15f, Copper);
                }
            }
            else
            {
                switch (kind)
                {
                    case FenceKind.Wooden:
                        Rail(.37f,.14f,.092f,Oak);
                        Rail(1.16f,.18f,.092f,Cedar);
                        Rail(1.28f,.06f,.12f,Oak);
                        for (int i = -2; i <= 2; i++)
                        {
                            Upright(i * end / 3, .37f, 1.18f, .067f, .07f, Cedar);
                            Upright(i * end / 3, .94f, 1.025f, .105f, .095f, Oak);
                        }
                        Rail(1.18f,.033f,.104f,Brass);
                        break;
                    case FenceKind.Spiked:
                        Rail(.18f,.23f,.135f,Graphite);
                        Rail(.45f,.09f,.11f,Brass);
                        Rail(1.56f,.117f,.12f,Iron);
                        Rail(1.72f,.06f,.102f,Brass);
                        break;
                    case FenceKind.Heavy:
                        // Recessed armour plates, crossed straps and brass rivet heads.
                        Rail(1.25f,2.4f,.085f,Graphite);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Bar(0,1.3f,s*end,1.3f,.103f,1.96f,Slate);
                            Upright(s*.72f*end,.16f,2.49f,.12f,.134f,Iron);
                            for(int i=0;i<5;i++)
                                Upright(s*.72f*end,.43f+i*.41f,.49f+i*.41f,.063f,.157f,Brass);
                            if (!gate) Bar(-.58f*end,1.3f+s*.85f,.58f*end,1.3f-s*.85f,.128f,.09f,Graphite);
                        }
                        Rail(.18f,.28f,.155f,Iron);
                        Rail(2.42f,.21f,.164f,Iron);
                        Rail(2.54f,.06f,.17f,Copper);
                        if (!gate) Flywheel(1.3f,.27f);
                        break;
                    case FenceKind.Sanctified:
                        Rail(.235f,.29f,.126f,Ivory);
                        Rail(.42f,.065f,.14f,Brass);
                        Rail(1.78f,.09f,.132f,Ivory);
                        for (int i = -1; i <= 1; i++)
                        {
                            float x = i * (2 * end / 3);
                            Arch(x, end / 3, 1.19f, .55f,.064f,Ivory);
                            Upright(x, .45f, 1.43f,.045f,.055f,Brass);
                            if(i<1) Upright(x+end/3,.38f,1.79f,.072f,.083f,Ivory);
                        }
                        break;
                    case FenceKind.Deep:
                        Rail(.42f,.46f,.165f,Graphite);
                        Rail(.68f,.09f,.19f,Brass);
                        Rail(1.32f,.11f,.14f,Iron);
                        Rail(1.395f,.047f,.155f,Copper);
                        for (int i=-2; i<=2; i++)
                        {
                            float x = i * end / 3;
                            mesh.Lathe(At(x,.17f),1.2f,.052f,.052f,Copper);
                            Upright(x,.21f,.39f,.139f,.18f,Iron);
                            Upright(x,1.15f,1.24f,.128f,.128f,Brass);
                        }
                        break;
                    case FenceKind.Aviary:
                        Rail(.225f,.39f,.145f,Teal);
                        Rail(.45f,.055f,.16f,Brass);
                        Rail(1.385f,.1f,.14f,Teal);
                        Rail(1.455f,.045f,.158f,Gold);
                        for(int i=-3;i<=3;i++)
                            Upright(i*end/4,.44f,1.38f,.037f,.04f,Iron);
                        for(int s=-1;s<=1;s+=2)
                            Arch(s*end/2,end/2,.88f,.47f,.046f,Brass);
                        break;
                }
            }
            if (kind == FenceKind.Spiked)
                for(int i=-3;i<=3;i++)
                {
                    float x = i*end/4;
                    float h = (i & 1)==0 ? 2.15f : 2.02f;
                    Upright(x, window ? height*.85f : .2f,h-.2f,.052f,.067f,Iron);
                    mesh.Lathe(At(x,h-.245f),.078f,.043f,.092f,Brass,4);
                    mesh.Lathe(At(x,h-.167f),.17f,.092f,.006f,Gold,4);
                }
            if (kind == FenceKind.Sanctified)
            {
                for (int s=-1;s<=1;s+=2)
                {
                    Upright(s * .53f,1.8f,2.23f,.083f,.093f,Gold);
                    Bar(s*.53f-.16f,2.07f,s*.53f+.16f,2.07f,.082f,.074f,Gold);
                }
                if(!gate) Badge(1.78f,.135f,.16f,Patina);
            }
            if (gate)
            {
                // A double-leaf gate with a central red lock plate, hinges and two rising braces.
                float lo = .23f, hi = height * .82f;
                for(int s=-1;s<=1;s+=2)
                {
                    Upright(s*.05f,lo,hi,.074f,.178f,Iron);
                    Bar(s*end,lo,s*.05f,hi,.18f,.071f,Brass);
                    Upright(s*end,lo+.09f,lo+.23f,.201f,.205f,Copper);
                    Upright(s*end,hi-.22f,hi-.08f,.201f,.205f,Copper);
                }
                Badge((hi+lo)/2,.195f,.208f,Enamel);
            }
            return mesh.Build("Terrain-following fence");
        }
    }
}
