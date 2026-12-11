Shader "UI/Legacy FPS C4 Composite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Explosion on black", 2D) = "black" {}
        _WhiteTex ("Explosion on white", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #include "UnityCG.cginc"
            #pragma vertex vert_img
            #pragma fragment frag

            sampler2D _MainTex;
            sampler2D _WhiteTex;

            half4 frag(v2f_img input) : SV_Target
            {
                half3 light = tex2D(_MainTex, input.uv).rgb;
                half3 transmission = tex2D(_WhiteTex, input.uv).rgb - light;
                half coverage = saturate(1 - dot(transmission, half3(.3333h, .3333h, .3333h)));
                return half4(light, coverage);
            }
            ENDCG
        }
    }
}
