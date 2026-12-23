Shader "Hidden/FilmAccumulate"
{
    Properties
    {
        _MainTex ("Sample", 2D) = "white" {}
        _Weight ("Weight", Float) = 1
    }

    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Weight;

            float4 frag(v2f_img i) : SV_Target
            {
                return float4(tex2D(_MainTex, i.uv).rgb, _Weight);
            }
            ENDCG
        }
    }
}
