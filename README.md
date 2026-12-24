# ManimSharp

Mathematical animations in C#, modelled on 3Blue1Brown's ManimGL.

## Requirements

- .NET 11 SDK and a GPU with OpenGL 4.0
- FFmpeg on your PATH (for video)
- MiKTeX or TeX Live (for `Tex`)

## Run

```powershell
dotnet run --project src/ManimSharp.Cli -- --list
dotnet run --project src/ManimSharp.Cli -- Saddle
dotnet run --project src/ManimSharp.Cli -- Saddle --write          # 1080p video
dotnet run --project src/ManimSharp.Cli -- Saddle --write --low    # quick 480p draft
dotnet run --project src/ManimSharp.Cli -- Saddle --from 2         # skip to the third Play
dotnet run --project src/ManimSharp.Cli -- --live                  # type C# at a prompt
```

In the preview window, **left drag** orbits, **right drag** pans, the **wheel** zooms and **R** resets.

## Your first scene

Add a class to `samples/ManimSharp.Samples`:

```csharp
public class Hello : Scene
{
    public override void Construct()
    {
        var text = new PlainText("Hello");
        Play(new Write(text));
        Play(text.Animate(t => t.ToEdge(Dir.Up)));
        Wait();
    }
}
```

## Cheat sheet

| Task | Use |
|---|---|
| Shapes | `Square`, `Circle`, `Line`, `Polygon`, `Arc`, `Dot`, `Arrow`, `Brace` |
| Text and maths | `PlainText`, `Tex`, `TexGrids.Matrix`, `TexGrids.Table` |
| Files | `SvgMobject`, `Images.Load`, `AddSound` |
| Layout | `Shift`, `MoveTo`, `NextTo`, `ToEdge`, `Arrange`, `VGroup`, `FixInFrame` |
| Appear and leave | `ShowCreation`, `Write`, `FadeIn`, `FadeOut`, `GrowFromCenter` |
| Change | `Transform`, `TransformMatchingTex`, `Animate`, `ApplyMatrix`, `ApplyPointwise` |
| Timing | `LaggedStart`, `Succession`, `AnimationGroup`, `RunTime`, `Rate` |
| Values that drive drawings | `ValueTracker`, `ChangeValue`, `AlwaysRedraw`, `AddUpdater` |
| Graphs | `Axes`, `NumberPlane`, `ThreeDAxes`, `Surface` |
| Camera (`Frame`) | `Animate`, `Reorient`, `StartRotating` |

Videos are cached in `.manim-cache`, one clip per `Play` or `Wait`. Scenes must behave
the same on every run, so give any `Random` a fixed seed.

## Packaging

```powershell
dotnet pack -c Release -o nupkg
dotnet tool install --global --add-source ./nupkg ManimSharp.Cli
manimsharp --list
```

To render scenes from your own class library: `manimsharp MyScene --assembly path/to/My.dll`.

## Credits

Design follows [ManimGL](https://github.com/3b1b/manim) by Grant Sanderson (MIT).
The curve distance shader follows Inigo Quilez's quadratic Bezier function (MIT).
