using System.Reflection;
using ManimSharp.Core;

namespace ManimSharp.Interactive;

/// <summary>An empty scene with a C# prompt (manimsharp --live).</summary>
public sealed class InteractiveScene(IEnumerable<Assembly> extraAssemblies, TextReader? input = null) : Scene
{
    public void Clear() => Remove([.. Mobjects]);

    public override void Construct() => LiveSession.Run(this, extraAssemblies, input: input);
}
