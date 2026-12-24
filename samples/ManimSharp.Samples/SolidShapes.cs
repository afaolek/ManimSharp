using System.Numerics;
using ManimSharp.Core;
using Range = ManimSharp.Core.Range;

namespace ManimSharp.Samples;

public class SolidShapes : Scene
{
    public override void Construct()
    {
        Frame.Phi = 70;
        Frame.Theta = 30;

        var solids = new VGroup(new Sphere(0.9f), new Cube(1.5f), new Torus(0.8f, 0.3f), new Dodecahedron(1));
        solids.Arrange(Dir.Right, 0.8f);
        Play(new LaggedStartMap(s => new FadeIn(s), solids, 0.3f) { RunTime = 2 });
        Play(new Reorient(Frame, 70, 60) { RunTime = 2 });
        Play(new FadeOut(solids));

        // A chequered globe: the picture is made in code, but Images.Load works too.
        var pixels = new byte[64 * 32 * 4];
        for (var i = 0; i < 64 * 32; i++)
        {
            var light = (i % 64 / 8 + i / 64 / 8) % 2 == 0;
            (pixels[4 * i], pixels[4 * i + 1], pixels[4 * i + 2], pixels[4 * i + 3]) =
                light ? ((byte)88, (byte)196, (byte)221, (byte)255) : ((byte)40, (byte)70, (byte)120, (byte)255);
        }
        var globe = new Sphere(2) { Texture = new ImageMobject(pixels, 64, 32), Material = Material.Glossy };
        var mesh = new SurfaceMesh(new Sphere(2.01f), 24, 9);
        Play(new ShowCreation(globe) { RunTime = 2 });
        Play(new ShowCreation(mesh));
        Play(new Rotate(new Group(globe, mesh), MathF.PI / 2) { RunTime = 2 });
        Play(new FadeOut(globe), new FadeOut(mesh));

        var hills = Surface.Graph((x, y) => MathF.Sin(x) * MathF.Cos(y), new Range(-3, 3), new Range(-3, 3));
        hills.ColorBy(p => Rgba.Lerp(Rgba.Blue, Rgba.Red, (p.Z + 1) / 2));
        var glass = new Square3D(6) { FillColor = Rgba.White, FillOpacity = 0.3f };
        Play(new FadeIn(hills));
        Play(new FadeIn(glass), new ShowCreation(new Arrow3D(Vector3.Zero, new(0, 0, 3))));

        var random = new Random(1);
        float Next() => random.NextSingle() * 6 - 3;
        var stars = new GlowDots(Enumerable.Range(0, 2000).Select(_ => new Vector3(Next(), Next(), Next())).ToList(), 0.08f);
        Play(new ShowCreation(stars) { RunTime = 2 });
        Frame.StartRotating(20);
        Wait(4);
    }
}
