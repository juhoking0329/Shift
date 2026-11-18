Shader "Shift/Factory Selection Beam"
{
    Properties
    {
        _Color ("Light Color", Color) = (1, 0.87, 0.58, 0.24)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct BeamVertex
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            BeamVertex vert(appdata_base input)
            {
                BeamVertex output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord.xy;
                return output;
            }

            fixed4 frag(BeamVertex input) : SV_Target
            {
                float width = lerp(0.5, 0.07, input.uv.y);
                float horizontal = 1.0 - smoothstep(width * 0.28, width, abs(input.uv.x - 0.5));
                float vertical = smoothstep(0.0, 0.13, input.uv.y) * (1.0 - smoothstep(0.56, 1.0, input.uv.y));
                return fixed4(_Color.rgb, _Color.a * horizontal * vertical);
            }
            ENDCG
        }
    }
}
