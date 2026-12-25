using System.Diagnostics;
using System.Numerics;
using ManimSharp.Core;
using Xunit;

namespace ManimSharp.Tests;

public class AssetTests
{
    private static string Temp(string name, string text)
    {
        var path = Path.Combine(Path.GetTempPath(), name);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void ObjCubeKeepsHardEdgesAndColours()
    {
        Temp("ms-cube.mtl", "newmtl red\nKd 1 0 0\n");
        var obj = Temp("ms-cube.obj", """
            mtllib ms-cube.mtl
            v 0 0 0
            v 2 0 0
            v 2 2 0
            v 0 2 0
            v 0 0 2
            v 2 0 2
            v 2 2 2
            v 0 2 2
            usemtl red
            f 1 4 3 2
            f 5 6 7 8
            f 1 2 6 5
            f 2 3 7 6
            f 3 4 8 7
            f -5 -8 -4 -1
            """);
        var model = Model.Load(obj, size: 4);
        var mesh = model.Part("red")!;
        Assert.Equal(12, mesh.TriangleCount);
        Assert.Equal(24, mesh.Points.Count);
        Assert.Equal(new Rgba(1, 0, 0, 1), mesh.FillColor);
        Assert.InRange(model.Center.Length(), 0, 0.01f);
        Assert.InRange(mesh.Points.Max(p => p.X), 1.99f, 2.01f);
        mesh.BecomePartial(mesh, 0, 0.5f);
        Assert.Equal(6, mesh.Triangles().Count());
    }

    [Fact]
    public void ReadsTextStl()
    {
        var stl = Temp("ms-tri.stl", "solid t\nfacet normal 0 0 1\nouter loop\nvertex 0 0 0\nvertex 1 0 0\nvertex 0 1 0\nendloop\nendfacet\nendsolid t\n");
        var mesh = (MeshSurface)Model.Load(stl).Submobjects[0];
        Assert.Equal(3, mesh.Points.Count);
        Assert.InRange(mesh.Normals()[0].Z, 0.99f, 1.01f);
    }

    [Fact]
    public void SpriteSheetsStepThroughCells()
    {
        byte[] pixels = [255, 0, 0, 255, 0, 255, 0, 255]; // red cell, green cell
        var sprite = VideoMobject.FromSheet(new ImageMobject(pixels, 2, 1), 2, 1, fps: 10);
        Assert.Equal((byte)255, sprite.Pixels[0]);
        sprite.Time = 0.1f;
        Assert.Equal((byte)255, sprite.Pixels[1]);
        sprite.Time = 0.2f;
        Assert.Equal((byte)255, sprite.Pixels[0]);
    }

    [Fact]
    public void LoadsARealClip()
    {
        var path = Path.Combine(Path.GetTempPath(), "ms-clip.mp4");
        using (var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg",
            ["-y", "-loglevel", "error", "-f", "lavfi", "-i", "testsrc=size=64x48:rate=10:duration=1", path]))!)
            ffmpeg.WaitForExit();
        var video = VideoMobject.Load(path, fps: 10);
        Assert.Equal(64, video.PixelWidth);
        Assert.Equal(10, video.FrameCount);
        var first = video.Digest;
        video.Time = 0.5f;
        Assert.Equal(false, first.SequenceEqual(video.Digest));
    }
}
