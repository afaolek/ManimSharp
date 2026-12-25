namespace ManimSharp.Core;

/// <summary>Receives finished frames: a preview window now, a video writer later.</summary>
public interface IFrameSink
{
    void Emit(IReadOnlyList<Mobject> mobjects);

    /// <summary>Sinks that draw use this to know where the camera is.</summary>
    void UseCamera(CameraFrame camera) { }

    /// <summary>Called at the start of every Play and Wait.</summary>
    void BeginSegment(int index) { }

    /// <summary>True when a person is watching and can type or click.</summary>
    bool IsLive => false;

    void PlaySound(string path) { }
}

public abstract class Scene
{
    /// <summary>What Embed runs. LiveSession.Install sets it.</summary>
    public static Action<Scene, object?>? Embedder { get; set; }

    /// <summary>The object last picked with Ctrl+click in the preview window.</summary>
    public Mobject? Selected { get; set; }

    /// <summary>
    /// Pauses a previewed scene and opens a C# prompt. Pass your variables to use them there:
    /// Embed(new { square, axes }). Does nothing when writing video.
    /// </summary>
    public void Embed(object? variables = null)
    {
        if (_sink.IsLive) Embedder?.Invoke(this, variables);
    }

    internal void ReplaceShown(IEnumerable<Mobject> mobjects)
    {
        _mobjects.Clear();
        _mobjects.AddRange(mobjects);
    }

    private readonly List<Mobject> _mobjects = [];
    private IFrameSink _sink = null!;
    private int _fps;
    private int _play = -1;
    private int _segment;
    private int _emitted;
    private readonly List<(string Path, double Seconds)> _sounds = [];

    /// <summary>Sounds with the moment in the video at which each starts.</summary>
    public IReadOnlyList<(string Path, double Seconds)> Sounds => _sounds;

    /// <summary>Starts a sound at this point. Heard in written videos, not in the preview.</summary>
    public void AddSound(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Sound not found.", path);
        if (StartAt == 0 || _play + 1 >= StartAt)
        {
            _sounds.Add((Path.GetFullPath(path), (double)_emitted / _fps));
            _sink.PlaySound(Path.GetFullPath(path));
        }
    }

    /// <summary>Skip straight to this Play call (counting from 0) when iterating on a scene.</summary>
    public int StartAt { get; set; }

    public IReadOnlyList<Mobject> Mobjects => _mobjects;

    /// <summary>The camera, as self.frame in ManimGL.</summary>
    public CameraFrame Frame { get; } = new();

    public abstract void Construct();

    public void Run(IFrameSink sink, int fps = 60)
    {
        (_sink, _fps) = (sink, fps);
        _mobjects.Clear();
        _play = -1;
        _segment = 0;
        _emitted = 0;
        _sounds.Clear();
        sink.UseCamera(Frame);
        Construct();
    }

    /// <summary>True if the object is on screen, by itself or inside a group.</summary>
    public bool IsShown(Mobject mobject) => _mobjects.Any(m => m.Family().Contains(mobject));

    public void Add(params ReadOnlySpan<Mobject> mobjects)
    {
        foreach (var m in mobjects)
        {
            // Never draw anything twice: skip it if it is already inside something shown,
            // and let a group take over from parts that were added one by one.
            if (IsShown(m)) continue;
            // Parts of something already on screen must not be drawn a second time.
            if (m is SubsetGroup && m.Submobjects.Count > 0 && m.Submobjects.All(IsShown)) continue;
            foreach (var part in m.Family().Skip(1)) _mobjects.Remove(part);
            _mobjects.Add(m);
        }
    }

    public void Remove(params ReadOnlySpan<Mobject> mobjects)
    {
        foreach (var m in mobjects) _mobjects.Remove(m);
    }

    public void Play(params ReadOnlySpan<Animation> animations)
    {
        if (animations.IsEmpty) return;
        var active = animations.ToArray();
        _play++;
        _sink.BeginSegment(_segment++);

        foreach (var a in active)
        {
            a.Begin();
            a.Interpolate(a.Rate(0));
            a.Setup(this);
            Add(a.Target);
        }

        var duration = active.Max(a => a.RunTime);
        var frames = Math.Max(1, (int)MathF.Round(duration * _fps));
        for (var frame = 1; frame <= frames; frame++)
        {
            var time = duration * frame / frames;
            foreach (var a in active)
                a.Interpolate(a.Rate(a.RunTime <= 0 ? 1 : Math.Min(time / a.RunTime, 1)));
            EmitFrame();
        }

        foreach (var a in active)
        {
            a.Finish();
            if (a.Removes) Remove(a.Target);
            a.CleanUp(this);
        }
    }

    public void Wait(float seconds = 1)
    {
        _sink.BeginSegment(_segment++);
        for (var i = (int)MathF.Round(seconds * _fps); i > 0; i--)
            EmitFrame();
    }

    /// <summary>Runs the updaters and draws a single frame.</summary>
    /// <summary>Advances one frame, running updaters.</summary>
    public void Tick() => EmitFrame();

    /// <summary>Runs the updaters without producing a frame.</summary>
    public void Update(float seconds)
    {
        foreach (var m in _mobjects.Append(Frame).Distinct().SelectMany(x => x.Family()).ToArray())
            foreach (var update in m.Updaters)
                update(m, seconds);
    }

    private void EmitFrame()
    {
        Update(1f / _fps);
        // Skipped frames still run the updaters, so the state stays correct.
        if (StartAt == 0 || _play >= StartAt)
        {
            _sink.Emit(_mobjects);
            _emitted++;
        }
    }
}
