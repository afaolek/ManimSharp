# ManimSharp

Mathematical animations in C#, modelled on 3Blue1Brown's ManimGL.

## Requirements

- .NET 11 SDK
- A GPU with OpenGL 4.0
- FFmpeg on your PATH (`ffmpeg`, `ffprobe`, `ffplay`): video and sound
- MiKTeX or TeX Live (`latex`, `dvisvgm`): for `Tex`

On Windows:

```powershell
winget install Microsoft.DotNet.SDK.11
winget install Gyan.FFmpeg
winget install MiKTeX.MiKTeX
```

## Install

From the solution folder:

```powershell
powershell -ExecutionPolicy Bypass -File install.ps1
```

Open a new terminal and type `manimsharp --help`. Run the script again after changing the library.
To remove it: `dotnet tool uninstall --global ManimSharp.Cli`.

## Your first scene

No project is needed. In any folder:

```powershell
manimsharp --new Lesson        # creates Lesson.cs
manimsharp Lesson.cs           # preview
manimsharp Lesson.cs --write   # Lesson.mp4
```

A file may hold several scenes; name the one you want: `manimsharp Lesson.cs Second`.
File names used inside a scene are relative to the folder you run from.

A single file gets no code completion in the editor. For that, work in a project that references
ManimSharp, build it, and run `manimsharp MyScene --assembly path/to/My.dll`.

## Command

```
manimsharp <Scene | file.cs [Scene]> [options]
```

| Option | Meaning |
|---|---|
| `-w`, `--write` | Write a 1080p, 30 fps MP4 |
| `-l`, `--low` | With `--write`: 854x480 draft |
| `-o`, `--output <file>` | With `--write`: name of the video |
| `--from <n>` | Skip to `Play` number n, counting from 0 |
| `-a`, `--assembly <dll>` | Take scenes from your own library |
| `--list` | List scenes (the samples, a file's or a library's) |
| `--live` | Type C# at a prompt |
| `--new <Name>` | Create a starter file |
| `--help`, `--version` | Help and version |

Without installing, replace `manimsharp` with `dotnet run --project src/ManimSharp.Cli --`.

## Preview window

Left drag orbits, right drag pans, the wheel zooms, **R** resets. **Ctrl+click** and drag moves an
object, **Delete** removes it, **Escape** deselects and **P** prints the pointer position.

## Features

| Subject | Main types |
|---|---|
| Shapes and paths | `Square`, `Circle`, `Polygon`, `Arrow`, `Brace`, `Union`, `Difference` |
| Text and maths | `Tex`, `TexText`, `PlainText`, `Code`, `DecimalNumber`, `TexGrids` |
| Animation | `ShowCreation`, `Write`, `Transform`, `TransformMatchingTex`, `Animate`, `LaggedStart` |
| Graphs | `Axes`, `NumberPlane`, `ComplexPlane`, `BarChart` |
| Three dimensions | `ThreeDAxes`, `Surface`, `Sphere`, `DotCloud`, `Frame` (the camera) |
| Advanced | `VectorField`, `StreamLines`, `MandelbrotFractal`, `ShaderMobject` |
| Media | `SvgMobject`, `Images`, `VideoMobject`, `Model`, `AddSound` |
| Interaction | `Embed`, `Slider`, `Checkbox`, `Button`, `ValueTracker`, `AddUpdater` |

The full guide is the ManimSharp textbook.

Videos are cached in `.manim-cache`, one clip per `Play` or `Wait`. Scenes must behave the same on
every run, so give any `Random` a fixed seed.

## Credits and licence

MIT licensed. Design follows [ManimGL](https://github.com/3b1b/manim) by Grant Sanderson (MIT).
The curve distance shader follows Inigo Quilez's quadratic Bezier function (MIT).
