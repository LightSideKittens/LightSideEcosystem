Shader "Hidden/EvoBench/Burn"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Iterations ("Iterations", Float) = 32
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Iterations;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float v = i.uv.x * 0.37 + i.uv.y * 0.71;
                int n = (int)_Iterations;
                for (int k = 0; k < n; k++)
                    v = frac(sin(v * 12.9898 + k * 0.618) * 43758.5453);
                float c = 0.07 + v * 0.004;
                return float4(c, c, c + 0.01, 1.0);
            }
            ENDCG
        }
    }
}
