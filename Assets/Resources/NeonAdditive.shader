// COLOR SHIFT 네온 라인용 UI 셰이더 (가산 합성)
// 텍스처 알파 = 발광 세기(가로 단면), 텍스처 R = 중심선이 흰색으로 타는 정도
// 가산 합성이라 빛이 겹쳐도 불투명한 덩어리가 되지 않고 더 밝아질 뿐임
// 반드시 Assets/Resources 폴더에 둘 것 (웹 빌드에 포함되도록)
Shader "UI/NeonAdditive"
{
    Properties
    {
        [PerRendererData] _MainTex ("Profile", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                fixed3 rgb = lerp(i.color.rgb, fixed3(1, 1, 1), t.r);   // 중심선은 하얗게
                return fixed4(rgb, t.a * i.color.a);
            }
            ENDCG
        }
    }
}
