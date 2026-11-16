Shader "Shift/Pixel Curtain"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite texture", 2D) = "white" {}
        _Coverage ("Coverage", Range(0, 1)) = 0
        _Columns ("Columns", Float) = 26
        _Rows ("Rows", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct InputData
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct FragmentData
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            float _Coverage;
            float _Columns;
            float _Rows;

            FragmentData vert(InputData input)
            {
                FragmentData output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 frag(FragmentData input) : SV_Target
            {
                float2 cell = floor(input.uv * max(float2(1, 1), float2(_Columns, _Rows)));
                float order = frac(sin(dot(cell + 1, float2(12.9898, 78.233))) * 43758.5453);
                input.color.a *= step(0.015 + order * 0.97, _Coverage);
                return input.color;
            }
            ENDCG
        }
    }
}
