using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace ManimSharp.Core;

/// <summary>
/// A moving picture: a video clip, a GIF, a sprite sheet or a list of pictures. It plays while
/// it is on screen. It moves and scales like any picture and can be the Texture of a surface.
/// </summary>
public class VideoMobject : ImageMobject
{
    private readonly Func<int, byte[]> _read;
    private readonly byte[] _id;
    private float _time;
    private int _index;

    public int FrameCount { get; }
    public float FramesPerSecond { get; }
    public float Duration => FrameCount / FramesPerSecond;

    public bool Playing { get; set; } = true;
    public bool Loop { get; set; } = true;
    public float Speed { get; set; } = 1;

    /// <summary>Seconds into the clip. Set it to jump.</summary>
    public float Time
    {
        get => _time;
        set
        {
            _time = Loop ? (value % Duration + Duration) % Duration : Math.Clamp(value, 0, Duration);
            Show(Math.Min((int)(_time * FramesPerSecond + 1e-3f), FrameCount - 1));
        }
    }

    public override object TextureKey => this;

    private VideoMobject(Func<int, byte[]> read, int count, float fps, int width, int height,
                         byte[] id, float displayHeight) : base(read(0), width, height, displayHeight)
    {
        (_read, FrameCount, FramesPerSecond, _id) = (read, count, fps, id);
        Digest = Stamp(0);
        Updaters.Add((m, seconds) =>
        {
            var video = (VideoMobject)m;
            if (video.Playing) video.Time += seconds * video.Speed;
        });
    }

    private byte[] Stamp(int index) => SHA256.HashData([.. _id, .. BitConverter.GetBytes(index)]);

    private void Show(int index)
    {
        if (index == _index) return;
        _index = index;
        Pixels = _read(index);
        Digest = Stamp(index);
        Version = index;
    }

    /// <summary>Frames given as pictures of the same size.</summary>
    public static VideoMobject FromImages(IReadOnlyList<ImageMobject> frames, float fps = 12, float height = 4)
    {
        var (w, h) = (frames[0].PixelWidth, frames[0].PixelHeight);
        if (frames.Any(f => f.PixelWidth != w || f.PixelHeight != h))
            throw new ArgumentException("All frames must be the same size.", nameof(frames));
        var id = SHA256.HashData([.. frames.SelectMany(f => f.Digest)]);
        byte[][] pixels = [.. frames.Select(f => f.Pixels)];
        return new(i => pixels[i], pixels.Length, fps, w, h, id, height);
    }

    /// <summary>A sprite sheet: equal cells read left to right, then top to bottom.</summary>
    public static VideoMobject FromSheet(ImageMobject sheet, int columns, int rows, float fps = 12,
                                         int? count = null, float height = 2)
    {
        var (w, h) = (sheet.PixelWidth / columns, sheet.PixelHeight / rows);
        var frames = Enumerable.Range(0, count ?? columns * rows).Select(i =>
        {
            var cell = new byte[w * h * 4];
            for (var y = 0; y < h; y++)
                Array.Copy(sheet.Pixels, ((i / columns * h + y) * sheet.PixelWidth + i % columns * w) * 4,
                           cell, y * w * 4, w * 4);
            return new ImageMobject(cell, w, h);
        }).ToList();
        return FromImages(frames, fps, height);
    }

    /// <summary>
    /// A video file or GIF, decoded by FFmpeg. The sound is not included: use AddSound with the
    /// same path. Decoded frames are kept in the temporary folder, so keep clips short.
    /// </summary>
    /// <param name="maxWidth">Larger clips are scaled down to this many pixels across.</param>
    public static VideoMobject Load(string path, float height = 4, float fps = 30, int maxWidth = 960)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("No such video.", path);
        var info = new FileInfo(path);
        var (width, tall) = Size(info.FullName);
        if (width > maxWidth) (width, tall) = (maxWidth, Math.Max(1, (int)Math.Round((double)tall * maxWidth / width)));

        var key = $"{info.FullName}|{info.Length}|{info.LastWriteTimeUtc.Ticks}|{fps}|{width}x{tall}";
        var id = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        var folder = Path.Combine(Path.GetTempPath(), "manimsharp-video");
        Directory.CreateDirectory(folder);
        var raw = Path.Combine(folder, Convert.ToHexString(id)[..24] + ".rgba");
        if (!File.Exists(raw))
        {
            Run("ffmpeg", "-y", "-loglevel", "error", "-i", info.FullName, "-an",
                "-vf", FormattableString.Invariant($"fps={fps},scale={width}:{tall}"),
                "-pix_fmt", "rgba", "-f", "rawvideo", raw + ".part");
            File.Move(raw + ".part", raw, overwrite: true);
        }

        var size = width * tall * 4;
        var count = (int)(new FileInfo(raw).Length / size);
        if (count == 0) throw new InvalidDataException($"No frames in '{path}'.");
        byte[] Read(int index)
        {
            using var stream = File.OpenRead(raw);
            stream.Position = (long)index * size;
            var pixels = new byte[size];
            stream.ReadExactly(pixels);
            return pixels;
        }
        return new(Read, count, fps, width, tall, id, height);
    }

    private static (int Width, int Height) Size(string path)
    {
        var values = Run("ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries",
                         "stream=width,height:stream_side_data=rotation", "-of", "default=nw=1", path)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(l => l.Split('=', 2)).Where(p => p.Length == 2)
            .GroupBy(p => p[0]).ToDictionary(g => g.Key, g => int.Parse(g.First()[1]));
        if (!values.TryGetValue("width", out var w) || !values.TryGetValue("height", out var h))
            throw new InvalidDataException($"'{path}' has no picture.");
        // Phone videos are often stored sideways.
        return Math.Abs(values.GetValueOrDefault("rotation")) % 180 == 90 ? (h, w) : (w, h);
    }

    private static string Run(string program, params string[] arguments)
    {
        var start = new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, UseShellExecute = false };
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {program}.");
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 ? output
            : throw new InvalidOperationException($"{program} failed with exit code {process.ExitCode}.");
    }
}
