// Liquid Glass material for WPF (ps_3_0). A small port of the TahoeShell glass model:
//   * shape: rounded rectangle SDF with continuous (superellipse) corners;
//   * lens: convex bezel that samples the backdrop INWARD, Snell-like falloff (polynomial fit of the
//     profile measured on the Mac Dock, max error 0.3 % of the maximum shift);
//   * slight saturation, optional very subtle chromatic dispersion;
//   * directional rim light, brightest top-left / bottom-right, plus a soft glow inside the bezel.
// The input is the already blurred and tinted backdrop (LiquidGlass.cs composes it, and draws the
// outline and the shadow outside the shape). All lengths are in DIPs of the glass element.
// Compiled by tools/compile_shaders.ps1. Keep this file ASCII.

sampler2D Input : register(s0);

float4 Surface : register(c0); // xy: size of the input surface, z: margin around the shape
float4 Shape   : register(c1); // xy: half size of the shape, z: corner size, w: corner exponent
float4 Lens    : register(c2); // x: bezel width, y: max displacement, z: dispersion, w: saturation
float4 Light   : register(c3); // xy: direction to the light, z: rim strength, w: rim width
float4 Glow    : register(c4); // x: rim base (facing away), y: facing power, z: inner glow, w: glow width

float2 toUv(float2 p)
{
    return (p + Shape.xy + Surface.z) / Surface.xy;
}

// Outward direction of a rounded box in the positive quadrant (q = |p| - half + radius)
float2 boxNormal(float2 q, float power)
{
    float2 qp = max(q, 0.0);
    if (qp.x + qp.y <= 0.0)
        return q.x > q.y ? float2(1.0, 0.0) : float2(0.0, 1.0);
    float2 g = float2(pow(max(qp.x, 0.00001), power), pow(max(qp.y, 0.00001), power));
    return g / max(length(g), 0.000001);
}

float4 main(float2 uv : TEXCOORD0) : COLOR
{
    float2 p = uv * Surface.xy - Surface.z - Shape.xy; // relative to the shape centre
    float2 side = float2(p.x < 0.0 ? -1.0 : 1.0, p.y < 0.0 ? -1.0 : 1.0);
    float2 a = abs(p);

    // signed distance to the continuous-corner rounded rectangle
    float2 q = a - Shape.xy + Shape.z;
    float2 qp = max(q, 0.00001);
    float len = pow(pow(qp.x, Shape.w) + pow(qp.y, Shape.w), 1.0 / Shape.w);
    float d = len + min(max(q.x, q.y), 0.0) - Shape.z;
    float inside = max(-d, 0.0);

    // true outline normal (for the light)
    float2 n = boxNormal(q, Shape.w - 1.0) * side;

    // The lens direction comes from a box whose corner is never smaller than the bezel: the true SDF of a
    // tight corner has a diagonal seam there and the squeezed stripes would break into a sharp inner angle.
    float soft = min(max(Shape.z, Lens.x * 1.4), min(Shape.x, Shape.y));
    float2 nl = boxNormal(a - Shape.xy + soft, 1.0) * side;

    // inward shift of the sample: largest at the edge, zero past the bezel
    float x = saturate(inside / max(Lens.x, 0.001));
    float u = 1.0 - x;
    float u2 = u * u, u4 = u2 * u2, u8 = u4 * u4, u16 = u8 * u8;
    float profile = 0.7146 * u2 + 0.1879 * u4 * u2 + 0.6360 * u16 * u8 - 0.5382 * u16 * u16;
    float shift = Lens.y * profile;
    // Never sample the outermost ring: it carries the vector rim that is meant to be seen only when WPF
    // renders without this shader (software rendering, RenderTargetBitmap).
    shift = max(shift, 2.25 - inside);
    float2 offset = -nl * shift;

    float4 c = tex2D(Input, toUv(p + offset));
    // dispersion: red bends a little more, blue a little less
    float2 spread = offset * (Lens.z * profile);
    c.r = tex2D(Input, toUv(p + offset + spread)).r;
    c.b = tex2D(Input, toUv(p + offset - spread)).b;

    float3 color = c.rgb / max(c.a, 0.001);
    float luma = dot(color, float3(0.2126, 0.7152, 0.0722));
    color = saturate(lerp(luma.xxx, color, Lens.w));

    // antialiasing width: DIPs per device pixel
    float px = max(length(float2(ddx(d), ddy(d))), 0.01);

    // light: both the corner facing the light and the opposite one catch it
    float facing = abs(dot(n, Light.xy));
    float lit = Glow.x + (1.0 - Glow.x) * pow(max(facing, 0.00001), Glow.y);

    float glowFall = 1.0 - saturate(inside / max(Glow.w, 0.001));
    float glow = saturate(Glow.z * lit * glowFall * glowFall);
    color += (1.0 - color) * glow;

    float band = saturate((Light.w - inside) / px + 0.5);
    float rim = saturate(Light.z * lit * band);
    color += (1.0 - color) * rim;

    float coverage = saturate(0.5 - d / px);
    float alpha = coverage * saturate(c.a + rim);
    return float4(saturate(color) * alpha, alpha);
}
