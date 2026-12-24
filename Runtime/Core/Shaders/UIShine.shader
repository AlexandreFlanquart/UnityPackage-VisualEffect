// Default UI look plus a band of light sweeping across the Image, driven by UIShine.
// The settings travel in the vertices: every shining button shares one material and still batches.
Shader "MyUnityPackage/UI/Shine"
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

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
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
        Blend One OneMinusSrcAlpha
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
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 uv1 : TEXCOORD1; // x: 0 to 1 along the sweep, y: band width, z: strength
                float4 uv2 : TEXCOORD2; // sweep duration, pause, time offset
                float4 uv3 : TEXCOORD3; // rgb: light color, in the project's color space
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float4 shine : TEXCOORD2; // position, band width, strength, head of the band
                float3 shineColor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Share of the band in front of its head: a crisp front and a long tail read as a moving light.
            #define FRONT_SHARE 0.18

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            int _UIVertexColorAlwaysGammaSpace;
            float _MUPUnscaledTime;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                OUT.texcoord = v.texcoord;
                if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace())
                    v.color.rgb = UIGammaToLinear(v.color.rgb);
                OUT.color = v.color * _Color;

                float width = v.uv1.y;
                float duration = max(v.uv2.x, 0.01);
                float cycle = duration + v.uv2.y;
                float t = saturate(frac((_MUPUnscaledTime + v.uv2.z) / cycle) * cycle / duration);
                t = t * t * (3.0 - 2.0 * t);
                // From just before the left edge to a full band after the right one: nothing shows during the pause.
                float head = lerp(-FRONT_SHARE * width, 1.0 + width, t);
                OUT.shine = float4(v.uv1.x, width, v.uv1.z, head);
                OUT.shineColor = v.uv3.rgb;
                return OUT;
            }

            float4 frag(v2f IN) : SV_Target
            {
                float4 color = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;

                float width = max(IN.shine.y, 0.001);
                float behind = IN.shine.w - IN.shine.x;
                float band = smoothstep(-FRONT_SHARE * width, 0.0, behind) * (1.0 - smoothstep(0.0, width, behind));
                color.rgb = lerp(color.rgb, IN.shineColor, saturate(band * IN.shine.z));

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                // Set when the image is also a Mask: its transparent corners must not write the stencil.
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                color.rgb *= color.a;
                return color;
            }
            ENDCG
        }
    }
}
