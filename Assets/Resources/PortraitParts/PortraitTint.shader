Shader "BaseballDynasty/PortraitPart"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _EyeMode ("Eye mode", Float) = 0
        _CropRect ("Eye crop", Vector) = (0,0,1,1)
        _IrisCenters ("Iris centers", Vector) = (0,0,0,0)
        _IrisRadii ("Iris radii", Vector) = (0.01,0.01,0,0)
        _IrisTint ("Iris tint", Color) = (0.4,0.3,0.2,1)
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
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"
               "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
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
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 localPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _ClipRect;
            float _EyeMode;
            float4 _CropRect;
            float4 _IrisCenters;
            float4 _IrisRadii;
            fixed4 _IrisTint;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.localPosition=v.vertex;
                o.vertex=UnityObjectToClipPos(v.vertex);
                o.uv=v.uv;
                o.color=v.color*_Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 source=tex2D(_MainTex,i.uv);
                // Original monochrome artwork preserves its lighting when multiplied
                // by player skin/hair color. Ignore low-alpha colored edge pixels.
                half luminance=dot(source.rgb,half3(0.299,0.587,0.114));
                half3 rgb=saturate(i.color.rgb*(luminance*1.22h));
                half alpha=source.a*i.color.a*smoothstep(0.025h,0.15h,source.a);
                if(_EyeMode>0.5)
                {
                    float2 local=(i.uv-_CropRect.xy)/max(_CropRect.zw,float2(0.0001,0.0001));
                    // Remove the sharp upper boundary left by excluding the atlas's own eyebrows.
                    alpha*=smoothstep(0.0,0.13,1.0-local.y);
                    // Restore the whites without washing out the surrounding skin.
                    rgb=lerp(rgb,half3(saturate(luminance*1.13h),saturate(luminance*1.13h),saturate(luminance*1.13h)),smoothstep(.72h,.93h,luminance)*.65h);
                    float2 radii=max(_IrisRadii.xy,float2(0.0001,0.0001));
                    float2 a=(i.uv-_IrisCenters.xy)/radii;
                    float2 b=(i.uv-_IrisCenters.zw)/radii;
                    float mask=1.0-smoothstep(0.62,1.0,min(dot(a,a),dot(b,b)));
                    // Keep the dark pupil and specular highlights from the original texture.
                    half3 iris=saturate(_IrisTint.rgb*(luminance*2.0h));
                    half preserve=smoothstep(0.68h,0.93h,luminance);
                    rgb=lerp(rgb,lerp(iris,rgb,preserve),mask*0.82h);
                }
                #ifdef UNITY_UI_CLIP_RECT
                alpha*=UnityGet2DClipping(i.localPosition.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha-0.001h);
                #endif
                return fixed4(rgb,alpha);
            }
            ENDCG
        }
    }
}
