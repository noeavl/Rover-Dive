// OutlineOnly.sh — Dibuja solo el contorno del mesh (cell shading outline).
// Cull Front: renderiza solo las caras traseras, expandidas en espacio de vista,
// de modo que queden visibles como borde alrededor del objeto original.
Shader "RoverDive/OutlineOnly"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (0.6, 2.0, 2.8, 1)
        _OutlineWidth ("Outline Width", Float) = 0.05
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+1" }
        LOD 100

        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _OutlineColor;
            float _OutlineWidth;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 viewNormal = normalize(UnityObjectToViewPos(v.normal));
                float3 viewPos = UnityObjectToViewPos(v.vertex.xyz);
                viewPos += viewNormal * _OutlineWidth;
                o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return _OutlineColor;
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}