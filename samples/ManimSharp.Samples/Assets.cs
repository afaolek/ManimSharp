using System.Diagnostics;
using System.Numerics;
using ManimSharp.Core;

namespace ManimSharp.Samples;

public class Assets : Scene
{
    public override void Construct()
    {
        // This sample makes its own files, so there is nothing to download.
        var folder = Path.GetTempPath();
        var obj = Path.Combine(folder, "pyramid.obj");
        File.WriteAllText(Path.Combine(folder, "pyramid.mtl"), "newmtl base\nKd 0.9 0.7 0.2\nnewmtl side\nKd 0.2 0.6 0.9\n");
        File.WriteAllText(obj, """
            mtllib pyramid.mtl
            v -1 0 -1
            v 1 0 -1
            v 1 0 1
            v -1 0 1
            v 0 1.6 0
            usemtl base
            f 1 2 3 4
            usemtl side
            f 2 1 5
            f 3 2 5
            f 4 3 5
            f 1 4 5
            """);
        var clip = Path.Combine(folder, "testclip.mp4");
        using (var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg",
            ["-y", "-loglevel", "error", "-f", "lavfi", "-i", "testsrc=size=320x240:rate=30:duration=2", clip]))!)
            ffmpeg.WaitForExit();

        var pyramid = Model.Load(obj, size: 3);
        pyramid.Shift(new Vector3(-3, 0, 0)).Rotate(0.4f, Vector3.UnitX);
        var video = VideoMobject.Load(clip, height: 3);
        video.Shift(new Vector3(3, 0, 0));

        Play(new ShowCreation(pyramid), new FadeIn(video));
        pyramid.AddUpdater((m, seconds) => m.Rotate(seconds, Vector3.UnitY));
        Wait(4);
    }
}
