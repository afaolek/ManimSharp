using System.Numerics;

namespace ManimSharp.Core;

/// <summary>Generic so that chaining keeps the concrete type.</summary>
public static class MobjectExtensions
{
    extension<T>(T m) where T : Mobject
    {
        public T Shift(Vector3 offset)
        {
            m.ApplyFunction(p => p + offset);
            return m;
        }

        public T MoveTo(Vector3 target) => m.Shift(target - m.Center);

        public T Scale(float factor, Vector3? about = null)
        {
            var c = about ?? m.Center;
            m.ApplyFunction(p => c + (p - c) * factor);
            return m;
        }

        public T Rotate(float radians, Vector3? axis = null, Vector3? about = null)
        {
            var c = about ?? m.Center;
            var q = Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis ?? Vector3.UnitZ), radians);
            m.ApplyFunction(p => c + Vector3.Transform(p - c, q));
            return m;
        }

        public T Copy() => (T)m.Clone();
    }
}
