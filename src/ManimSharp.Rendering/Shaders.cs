namespace ManimSharp.Rendering;

internal static class Shaders
{
    public const string FillVertex = """
        #version 400 core
        layout (location = 0) in vec3 position;
        layout (location = 1) in vec2 curve;
        uniform vec2 halfFrame;
        sample out vec2 uv;
        out vec2 place;
        void main() {
            uv = curve;
            place = position.xy;
            gl_Position = vec4(position.xy / halfFrame, -position.z / 100.0, 1.0);
        }
        """;

    // Loop-Blinn: inside a curve triangle, the curve itself is u*u = v.
    public const string FillFragment = """
        #version 400 core
        sample in vec2 uv;
        in vec2 place;
        uniform vec4 stops[16];
        uniform int count;
        uniform vec2 axis;      // direction of the gradient
        uniform vec2 extent;    // where it starts and ends along that direction
        out vec4 result;
        void main() {
            if (uv.x * uv.x > uv.y) discard;
            result = stops[0];
            if (count > 1) {
                float t = clamp((dot(place, axis) - extent.x) / max(extent.y - extent.x, 1e-6), 0.0, 1.0);
                float x = t * float(count - 1);
                int i = min(int(x), count - 2);
                result = mix(stops[i], stops[i + 1], x - float(i));
            }
        }
        """;

    public const string StrokeVertex = """
        #version 400 core
        layout (location = 0) in vec2 position;
        layout (location = 1) in vec2 start;
        layout (location = 2) in vec2 handle;
        layout (location = 3) in vec2 end;
        layout (location = 4) in vec3 depths;
        layout (location = 5) in vec2 radii;
        layout (location = 6) in vec4 startColor;
        layout (location = 7) in vec4 endColor;
        uniform vec2 halfFrame;
        sample out vec2 point;
        flat out vec2 A, B, C;
        flat out vec3 Z;
        flat out vec2 R;
        flat out vec4 C0, C1;
        void main() {
            R = radii; C0 = startColor; C1 = endColor;
            point = position;
            A = start; B = handle; C = end; Z = depths;
            gl_Position = vec4(position / halfFrame, 0.0, 1.0);
        }
        """;

    // Keeps the pixels within 'radius' of the curve, which also rounds joins and caps.
    // The cubic solver follows Inigo Quilez's quadratic Bezier distance function.
    public const string StrokeFragment = """
        #version 400 core
        sample in vec2 point;
        flat in vec2 A, B, C;
        flat in vec3 Z;
        flat in vec2 R;
        flat in vec4 C0, C1;
        out vec4 result;

        float dot2(vec2 v) { return dot(v, v); }

        // Returns (squared distance, parameter of the nearest point).
        vec2 segment(vec2 p) {
            vec2 line = C - A;
            float t = clamp(dot(p - A, line) / max(dot2(line), 1e-12), 0.0, 1.0);
            return vec2(dot2(p - A - line * t), t);
        }

        vec2 nearest(vec2 p) {
            vec2 chord = C - A;
            vec2 a = B - A;
            float bend = chord.x * a.y - chord.y * a.x;
            float along = dot(a, chord);
            // Straight pieces would make the cubic degenerate.
            if (bend * bend <= 1e-6 * dot2(chord) * dot2(chord) && along >= 0.0 && along <= dot2(chord))
                return segment(p);

            vec2 b = A - 2.0 * B + C;
            if (dot2(b) < 1e-10) return segment(p);
            vec2 c = a * 2.0;
            vec2 d = A - p;
            float kk = 1.0 / dot2(b);
            float kx = kk * dot(a, b);
            float ky = kk * (2.0 * dot2(a) + dot(d, b)) / 3.0;
            float kz = kk * dot(d, a);
            float q1 = ky - kx * kx;
            float q = kx * (2.0 * kx * kx - 3.0 * ky) + kz;
            float h = q * q + 4.0 * q1 * q1 * q1;

            if (h >= 0.0) {
                vec2 x = (vec2(sqrt(h), -sqrt(h)) - q) / 2.0;
                vec2 r = sign(x) * pow(abs(x), vec2(1.0 / 3.0));
                float t = clamp(r.x + r.y - kx, 0.0, 1.0);
                return vec2(dot2(d + (c + b * t) * t), t);
            }
            float z = sqrt(-q1);
            float v = acos(clamp(q / (q1 * z * 2.0), -1.0, 1.0)) / 3.0;
            float m = cos(v);
            float n = sin(v) * 1.732050808;
            vec2 t = clamp(vec2(m + m, -n - m) * z - kx, 0.0, 1.0);
            float first = dot2(d + (c + b * t.x) * t.x);
            float second = dot2(d + (c + b * t.y) * t.y);
            return first < second ? vec2(first, t.x) : vec2(second, t.y);
        }

        void main() {
            vec2 found = nearest(point);
            float t = found.y;
            float radius = mix(R.x, R.y, t);
            if (found.x > radius * radius) discard;
            float depth = mix(mix(Z.x, Z.y, t), mix(Z.y, Z.z, t), t);
            gl_FragDepth = 0.5 - depth / 200.0;
            result = mix(C0, C1, t);
        }
        """;

    public const string ImageVertex = """
        #version 400 core
        layout (location = 0) in vec3 position;
        layout (location = 1) in vec2 texel;
        uniform vec2 halfFrame;
        out vec2 uv;
        void main() {
            uv = texel;
            gl_Position = vec4(position.xy / halfFrame, -position.z / 100.0, 1.0);
        }
        """;

    public const string ImageFragment = """
        #version 400 core
        in vec2 uv;
        uniform sampler2D picture;
        uniform float opacity;
        out vec4 result;
        void main() {
            vec4 c = texture(picture, uv);
            result = vec4(c.rgb, c.a * opacity);
        }
        """;

    public const string MeshVertex = """
        #version 400 core
        layout (location = 0) in vec3 position;
        layout (location = 1) in vec4 vertexColor;
        layout (location = 2) in vec2 vertexLight;
        layout (location = 3) in vec2 texel;
        uniform vec2 halfFrame;
        out vec4 base;
        out vec2 light;
        out vec2 uv;
        void main() {
            base = vertexColor; light = vertexLight; uv = texel;
            gl_Position = vec4(position.xy / halfFrame, -position.z / 100.0, 1.0);
        }
        """;

    public const string MeshFragment = """
        #version 400 core
        in vec4 base;
        in vec2 light;
        in vec2 uv;
        uniform int textured;
        uniform sampler2D picture;
        out vec4 result;
        void main() {
            vec4 c = base;
            if (textured == 1) {
                vec4 t = texture(picture, uv);
                c = vec4(t.rgb, t.a * base.a);
            }
            result = vec4(clamp(c.rgb * light.x + light.y, 0.0, 1.0), c.a);
        }
        """;

    public const string DotVertex = """
        #version 400 core
        layout (location = 0) in vec3 position;
        layout (location = 1) in vec2 corner;
        layout (location = 2) in vec4 vertexColor;
        layout (location = 3) in float vertexGlow;
        uniform vec2 halfFrame;
        sample out vec2 at;
        out vec4 tint;
        out float glow;
        void main() {
            at = corner; tint = vertexColor; glow = vertexGlow;
            gl_Position = vec4(position.xy / halfFrame, -position.z / 100.0, 1.0);
        }
        """;

    public const string DotFragment = """
        #version 400 core
        sample in vec2 at;
        in vec4 tint;
        in float glow;
        out vec4 result;
        void main() {
            float d = length(at);
            if (d > 1.0) discard;
            float alpha = glow > 0.0 ? tint.a * pow(1.0 - d, glow) : tint.a;
            result = vec4(tint.rgb, alpha);
        }
        """;
}
