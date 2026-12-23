// Light shapes for UIGlow, drawn without any texture: frame, halo, rays, ring, aura, streaks.
// Every setting travels in the vertices, so all the glows of a canvas share one material and still batch.
// Shape 0 draws the sprite of a plain Image as light: that is what additive particles use.
Shader "MyUnityPackage/UI/Glow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        // Premultiplied: alpha 0 adds light, alpha 1 paints over. One blend mode covers dark and light screens.
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            // Same order as UIGlowShape.
            #define SHAPE_FRAME 1
            #define SHAPE_HALO 2
            #define SHAPE_RAYS 3
            #define SHAPE_RING 4
            #define SHAPE_AURA 5
            #define SHAPE_STREAKS 6

            #define TAU 6.2831853

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0; // xy: pixels from the center (sprite uv for shape 0), zw: half size
                float4 uv1 : TEXCOORD1; // shape, corner radius, thickness, softness
                float4 uv2 : TEXCOORD2; // intensity, turbulence, speed, seed
                float4 uv3 : TEXCOORD3; // count, solid, hot core, progress
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                nointerpolation float4 uv1 : TEXCOORD1;
                nointerpolation float4 uv2 : TEXCOORD2;
                nointerpolation float4 uv3 : TEXCOORD3;
                float4 worldPosition : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            int _UIVertexColorAlwaysGammaSpace;
            float _MUPUnscaledTime;

            // Hashes without sin(): the result is the same on every GPU, mobile included.
            float hash21(float2 p)
            {
                float3 p3 = frac(p.xyx * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // The second octave is rotated: aligned with the first, the noise would show its square grid.
            float noise2(float2 p)
            {
                float2 turned = float2(0.8 * p.x + 0.6 * p.y, 0.8 * p.y - 0.6 * p.x);
                return valueNoise(p) * 0.65 + valueNoise(turned * 2.17 + 19.3) * 0.35;
            }

            // Noise drifting along a direction that changes with the position. Two copies half a cycle apart hide each
            // other's restart: scrolling a single one would stretch it a little more every second.
            float flowNoise(float2 p, float2 direction, float time)
            {
                float a = frac(time);
                float b = frac(time + 0.5);
                float first = noise2(p - direction * a + floor(time) * 17.3);
                float second = noise2(p - direction * b + floor(time + 0.5) * 17.3 + 41.7);
                return lerp(first, second, abs(a * 2.0 - 1.0));
            }

            // Each function returns (amount of light, share of it that turns white).
            float2 frameGlow(float2 p, float2 halfSize, float radius, float thickness, float softness,
                             float turbulence, float time, float seed)
            {
                float2 q = abs(p) - halfSize + radius;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;

                // Sampled around the outline: flames licking outwards, and bright spots running along the line.
                float2 dir = normalize(p / max(halfSize, 1.0) + 1e-4);
                float flames = flowNoise(p / max(softness * 0.8, 4.0) + seed, dir * 1.6, time * 0.8);
                float spots = noise2(dir * 1.7 + float2(time * 0.9, seed - time * 0.6));

                float reach = softness * lerp(1.0, 0.35 + 1.1 * smoothstep(0.2, 0.8, flames), turbulence);
                float outer = exp(-max(d, 0.0) / max(reach * 0.4, 0.01)) * step(0.0, d);
                float inner = exp(min(d, 0.0) / max(softness * 0.22, 0.01)) * step(d, 0.0);
                // The quad stops at twice the softness: fade out before its border.
                outer *= saturate(2.0 - d / max(softness, 0.01));

                float core = 1.0 - smoothstep(thickness * 0.35, thickness * 0.5 + 1.0, abs(d));
                float live = lerp(1.0, 0.55 + 1.1 * smoothstep(0.35, 0.75, spots), turbulence);
                return float2(core * live + (outer * 0.7 + inner * 0.5) * lerp(1.0, live, 0.5), core * live);
            }

            float2 haloGlow(float2 n, float thickness, float turbulence, float time, float seed)
            {
                float r = length(n);
                float wobble = (noise2(n * 2.0 + float2(seed + time * 0.3, time * 0.2)) - 0.5) * turbulence * 0.4;
                float body = saturate((1.0 - r - wobble * r) / max(1.0 - thickness, 0.05));
                body *= body;
                return float2(body, saturate(body * 1.6 - 0.7));
            }

            float raysLayer(float turn, float r, float count, float thickness, float soft, float seed, float time)
            {
                float a = frac(turn) * count;
                float id = floor(a);
                float f = abs(frac(a) - 0.5);
                float rnd = hash21(float2(id, seed));
                float rnd2 = hash21(float2(id + 7.7, seed + 3.1));
                float width = 0.5 * thickness * lerp(0.35, 1.0, rnd);
                float beam = 1.0 - smoothstep(width * (1.0 - soft), width, f);
                float reach = lerp(0.55, 1.0, rnd2);
                float fade = saturate(1.0 - r / reach);
                float flicker = 0.75 + 0.25 * sin(time * (1.0 + 2.0 * rnd) + rnd2 * TAU);
                return beam * fade * fade * flicker;
            }

            // Two fans turning against each other: the overlaps make the light shimmer.
            float2 raysGlow(float2 n, float count, float thickness, float soft, float time, float seed)
            {
                float r = length(n);
                float turn = atan2(n.y, n.x) / TAU + 0.5;
                float spin = time * 0.05;
                count = max(2.0, round(count));
                float light = raysLayer(turn + spin, r, count, thickness, soft, seed, time)
                            + raysLayer(turn - spin * 0.6 + 0.37, r, max(2.0, round(count * 0.6)), thickness * 0.8, soft, seed + 5.0, time) * 0.7;
                return float2(light * smoothstep(0.0, 0.12, r) * 1.4, saturate(light - 0.6));
            }

            float2 ringGlow(float2 p, float2 halfSize, float thickness, float softness, float progress,
                            float turbulence, float time, float seed)
            {
                float r = length(p);
                float ring = progress * min(halfSize.x, halfSize.y);
                float d = r - ring;
                float wobble = lerp(1.0, 0.4 + 1.2 * noise2(p / max(r, 1.0) * 2.0 + seed + time), turbulence);
                float core = 1.0 - smoothstep(thickness * 0.25, thickness * 0.5 + 1.0, abs(d));
                float glow = exp(-abs(d) / max(softness * 0.3, 0.01)) * saturate(2.0 - abs(d) / max(softness, 0.01));
                return float2(core * wobble + glow * 0.55, core * 0.8);
            }

            // Rising wisps, brighter where two noise layers cross (the look of light through water).
            float2 auraGlow(float2 p, float2 halfSize, float scale, float thickness, float time, float seed)
            {
                float2 n = p / max(halfSize, 1.0);
                float2 q = p / max(min(halfSize.x, halfSize.y), 1.0) * max(scale, 0.1) * 0.5;
                // Stretched upwards: flames, not cracks.
                float a = noise2(float2(q.x * 1.5 + seed, q.y * 0.55 - time));
                float b = noise2(float2(q.x * 1.9 - seed, q.y * 0.7 - time * 1.5) + 7.3);
                float wisps = pow(saturate(1.0 - abs(a - b) * 2.4), lerp(9.0, 2.0, saturate(thickness)));
                // Squared, so the light dies out before the border of the ellipse instead of drawing it.
                float mask = saturate(1.0 - dot(n, n));
                mask *= mask;
                // Denser at the bottom, frayed at the top.
                mask *= saturate(1.2 - (n.y * 0.5 + 0.5) * (0.4 + a));
                return float2((wisps * (0.35 + a) + 0.1) * mask * 1.9, wisps * wisps * mask);
            }

            // Needles shot from the center: the head leads, the tail catches up when progress reaches 1.
            float2 streaksGlow(float2 p, float2 halfSize, float count, float thickness, float progress, float seed)
            {
                float r = length(p);
                float size = min(halfSize.x, halfSize.y);
                count = max(3.0, round(count));
                float a = (atan2(p.y, p.x) / TAU + 0.5) * count;
                float id = floor(a);
                float rnd = hash21(float2(id, seed));
                float rnd2 = hash21(float2(id + 11.3, seed + 1.7));
                float center = id + 0.5 + (rnd - 0.5) * 0.5;
                float across = abs(sin((a - center) / count * TAU)) * r;

                float reach = size * lerp(0.5, 1.0, rnd2);
                float head = reach * progress;
                float tail = reach * progress * progress * 0.96;
                float s = saturate((r - tail) / max(head - tail, 1.0));
                float width = thickness * sin(s * 3.14159) * lerp(0.5, 1.0, rnd);
                float needle = (1.0 - smoothstep(width * 0.3, width + 0.5, across)) * step(0.001, s) * step(s, 0.999);
                return float2(needle * 1.2, needle * 0.8);
            }

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                OUT.uv0 = v.uv0;
                OUT.uv1 = v.uv1;
                OUT.uv2 = v.uv2;
                OUT.uv3 = v.uv3;
                if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace())
                    v.color.rgb = UIGammaToLinear(v.color.rgb);
                OUT.color = v.color * _Color;
                return OUT;
            }

            float4 frag(v2f IN) : SV_Target
            {
                int shape = (int)(IN.uv1.x + 0.5);
                float3 rgb = IN.color.rgb;
                float alpha;
                float solid = 0.0;

                if (shape == 0)
                {
                    float4 tex = tex2D(_MainTex, IN.uv0.xy) + _TextureSampleAdd;
                    rgb *= tex.rgb;
                    alpha = tex.a * IN.color.a;
                }
                else
                {
                    float2 p = IN.uv0.xy;
                    float2 halfSize = max(IN.uv0.zw, 1.0);
                    float2 n = p / halfSize;
                    float thickness = IN.uv1.z;
                    float softness = IN.uv1.w;
                    float turbulence = IN.uv2.y;
                    float seed = IN.uv2.w;
                    float time = _MUPUnscaledTime * IN.uv2.z + seed;
                    float count = IN.uv3.x;
                    float progress = IN.uv3.w;

                    float2 light;
                    if (shape == SHAPE_FRAME)
                        light = frameGlow(p, halfSize, min(IN.uv1.y, min(halfSize.x, halfSize.y)), thickness, softness, turbulence, time, seed);
                    else if (shape == SHAPE_HALO)
                        light = haloGlow(n, saturate(thickness), turbulence, time, seed);
                    else if (shape == SHAPE_RAYS)
                        light = raysGlow(n, count, saturate(thickness), saturate(softness), time, seed);
                    else if (shape == SHAPE_RING)
                        light = ringGlow(p, halfSize, thickness, softness, progress, turbulence, time, seed);
                    else if (shape == SHAPE_AURA)
                        light = auraGlow(p, halfSize, count, thickness, time, seed);
                    else
                        light = streaksGlow(p, halfSize, count, thickness, progress, seed);

                    // The screen cannot show more than 1: what goes beyond turns white, as an overexposed photo does.
                    float amount = light.x * IN.uv2.x;
                    float white = light.y * IN.uv3.z + max(0.0, amount - 1.0) * 0.4 * IN.uv3.z;
                    rgb = lerp(rgb, 1.0, saturate(white));
                    alpha = saturate(amount) * IN.color.a;
                    solid = IN.uv3.y;
                }

                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                return float4(rgb * alpha, alpha * solid);
            }
            ENDCG
        }
    }
}
