// SPDX-License-Identifier: AGPL-3.0-only
Shader "Suimu/Album Atmosphere"
{
    Properties { [PerRendererData] _MainTex("Album",2D)="white"{} }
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
            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _MainTex;
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.uv;
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float2 uv=i.uv;
                float2 a=uv-float2(.18+.08*sin(_Time.y*.18),.74);
                float2 b=uv-float2(.88,.24+.09*cos(_Time.y*.21));
                half3 warm=tex2D(_MainTex,float2(.36,.42)).rgb * half3(1,.56,.25);
                half3 cool=tex2D(_MainTex,float2(.73,.68)).rgb * half3(.22,.48,1);
                half3 rgb=half3(.005,.007,.011)+(.008+warm*.042)*exp2(-6*dot(a,a))
                            +(.003+cool*.018)*exp2(-6*dot(b,b));
                #ifdef UNITY_COLORSPACE_GAMMA
                rgb=LinearToGammaSpace(rgb);
                #endif
                return half4(rgb,1);
            }
            ENDCG
        }
    }
}
