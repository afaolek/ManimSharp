namespace ManimSharp.Core;

/// <summary>
/// Runs animations with staggered starts. Lag 0 is all together, 1 is one after
/// another. Each one begins only when its turn comes.
/// </summary>
public class AnimationGroup : Animation
{
    private sealed class Item(Animation animation, float start)
    {
        public readonly Animation Animation = animation;
        public readonly float Start = start;
        public bool Begun, Done;
    }

    private readonly Item[] _items;
    private Scene? _scene;
    private readonly float _length;

    public AnimationGroup(float lag, params ReadOnlySpan<Animation> animations) : base(new VGroup())
    {
        _items = new Item[animations.Length];
        float start = 0, end = 0;
        for (var i = 0; i < animations.Length; i++)
        {
            _items[i] = new Item(animations[i], start);
            end = Math.Max(end, start + animations[i].RunTime);
            start += lag * animations[i].RunTime;
        }
        RunTime = _length = end;
        Rate = Rates.Linear;
    }

    public override void Begin()
    {
        foreach (var item in _items) item.Begun = item.Done = false;
        _scene = null;
    }

    public override void Setup(Scene scene) => _scene = scene;

    public override void Interpolate(float alpha)
    {
        if (_scene is null) return;
        var time = alpha * _length;

        foreach (var item in _items)
        {
            if (item.Done || time < item.Start) continue;
            var a = item.Animation;
            if (!item.Begun)
            {
                a.Begin();
                a.Interpolate(a.Rate(0));
                a.Setup(_scene);
                _scene.Add(a.Target);
                item.Begun = true;
            }

            var local = a.RunTime <= 0 ? 1 : (time - item.Start) / a.RunTime;
            if (local < 0.999f) a.Interpolate(a.Rate(local));
            else
            {
                a.Finish();
                if (a.Removes) _scene.Remove(a.Target);
                a.CleanUp(_scene);
                item.Done = true;
            }
        }
    }

    public override void Finish() => Interpolate(1);
    public override void CleanUp(Scene scene) => scene.Remove(Target);
}

public class Succession(params ReadOnlySpan<Animation> animations) : AnimationGroup(1, animations);

public class LaggedStart(params ReadOnlySpan<Animation> animations) : AnimationGroup(0.15f, animations);
