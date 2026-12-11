// Chroma key for a WPF ShaderEffect (ps_2_0).
// A pixel is background when its green channel clearly exceeds red and blue.

sampler2D Input : register(s0);
float Threshold : register(c0); // how green a pixel must be to start fading out
float Softness  : register(c1); // width of the soft edge

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float4 c = tex2D(Input, uv);
    float other = max(c.r, c.b);
    float green = c.g - other;

    float alpha = 1.0 - smoothstep(Threshold, Threshold + Softness, green);

    // Remove green fringe on the edges (despill)
    c.g = min(c.g, other + 0.03);

    // WPF expects premultiplied alpha
    return float4(c.rgb * alpha, alpha) * c.a;
}
