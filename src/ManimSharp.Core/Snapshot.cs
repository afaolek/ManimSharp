using System.Collections;
using System.Reflection;

namespace ManimSharp.Core;

/// <summary>
/// Remembers the state of a scene and its objects. Restoring writes the old state back into the
/// same objects, so variables that refer to them stay valid.
/// </summary>
public sealed class SceneSnapshot
{
    private readonly Mobject[] _shown;
    private readonly (Mobject Object, Mobject State)[] _states;

    private SceneSnapshot(Scene scene, IEnumerable<Mobject> others)
    {
        _shown = [.. scene.Mobjects];
        _states = [.. _shown.Concat(others).Append(scene.Frame).SelectMany(m => m.Family())
            .Distinct().Select(m => { var copy = m.Shallow(); Copy(m, copy); return (m, copy); })];
    }

    /// <param name="others">Objects that are not on screen but should be remembered too.</param>
    public static SceneSnapshot Take(Scene scene, IEnumerable<Mobject>? others = null) => new(scene, others ?? []);

    public void Restore(Scene scene)
    {
        foreach (var (target, state) in _states) Copy(state, target);
        scene.ReplaceShown(_shown);
        scene.Selected = null;
    }

    // Every field, with lists duplicated so that later changes do not reach the copy.
    private static void Copy(Mobject from, Mobject to)
    {
        for (var type = from.GetType(); type is not null && type != typeof(object); type = type.BaseType)
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public |
                                                 BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                var value = field.GetValue(from);
                if (value is IList list && list.GetType() is { IsGenericType: true } kind &&
                    kind.GetGenericTypeDefinition() == typeof(List<>))
                    value = Activator.CreateInstance(kind, list);
                field.SetValue(to, value is Array array ? array.Clone() : value);
            }
    }
}
