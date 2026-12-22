// SPDX-License-Identifier: AGPL-3.0-only
Shader "Suimu/Soft Lyrics"
{
    Properties
    {
        [PerRendererData] _MainTex ("Font", 2D) = "white" {}
        _Radius ("Radius", Range(0,2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct InputVertex {
                float4 pos : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Radius;
            Varyings vert(InputVertex v) {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.pos);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            fixed4 frag(Varyings i) : SV_Target {
                // Filter just the font atlas, never the camera or the cover.
                float2 r = _MainTex_TexelSize.xy * _Radius;
                float2 s = float2(r.x,-r.y);
                half a = tex2D(_MainTex,i.uv).a * 4;
                a += 2 * (tex2D(_MainTex,i.uv+r.x*float2(1,0)).a + tex2D(_MainTex,i.uv-r.x*float2(1,0)).a
                        + tex2D(_MainTex,i.uv+r.y*float2(0,1)).a + tex2D(_MainTex,i.uv-r.y*float2(0,1)).a);
                a += tex2D(_MainTex,i.uv+r).a + tex2D(_MainTex,i.uv-r).a
                   + tex2D(_MainTex,i.uv+s).a + tex2D(_MainTex,i.uv-s).a;
                return fixed4(i.color.rgb, i.color.a * a / 16);
            }
            ENDCG
        }
    }
    Fallback "UI/Default"
}
