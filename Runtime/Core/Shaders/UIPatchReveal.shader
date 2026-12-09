// Stencil mask for UIPatchReveal: writes the stencil only on revealed patches, so the children of the
// Mask appear piece by piece, driven by _Progress (0 = nothing shown, 1 = everything).
Shader "MyUnityPackage/UI/PatchReveal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Progress ("Progress", Range(0, 1)) = 1
        _PatchCount ("Patch Count (x, y)", Vector) = (6, 8, 0, 0)
        _Wobble ("Edge Wobble", Range(0, 1)) = 0.35
        _Seed ("Seed", Float) = 0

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
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float4 _ClipRect;
            float4 _PatchCount;
            float _Wobble;
            float _Seed;
            float _Progress;

            float2 hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p + _Seed) * 43758.5453);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash2(i).x;
                float b = hash2(i + float2(1, 0)).x;
                float c = hash2(i + float2(0, 1)).x;
                float d = hash2(i + float2(1, 1)).x;
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Reveal threshold of the irregular patch (Voronoi cell) containing p: each cell gets a random time.
            float patchThreshold(float2 p)
            {
                float2 cell = floor(p);
                float2 local = frac(p);
                float best = 8.0;
                float threshold = 0.0;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 neighbour = float2(x, y);
                    float2 h = hash2(cell + neighbour);
                    float2 diff = neighbour + h - local;
                    float dist = dot(diff, diff);
                    if (dist < best)
                    {
                        best = dist;
                        threshold = frac(h.x * 7.13 + h.y * 3.71);
                    }
                }
                return threshold;
            }

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                OUT.texcoord = v.texcoord;
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 p = IN.texcoord * _PatchCount.xy;
                // Bends the cell borders so patches look torn rather than polygonal.
                p += (float2(valueNoise(p * 2.0), valueNoise(p * 2.0 + 17.0)) - 0.5) * _Wobble * 2.0;

                // Threshold in [0, 0.999]: progress 0 shows nothing, progress 1 shows everything.
                clip(_Progress - patchThreshold(p) * 0.999 - 0.0005);

                #ifdef UNITY_UI_CLIP_RECT
                clip(UnityGet2DClipping(IN.worldPosition.xy, _ClipRect) - 0.001);
                #endif

                return fixed4(IN.color.rgb, 1);
            }
            ENDCG
        }
    }
}
