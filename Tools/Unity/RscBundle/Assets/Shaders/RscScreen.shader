// The picture on a monitor: flat colours that need no light, drawn over the glass of the block.
Shader "RSC/Screen"
{
    Properties
    {
        _MainTex ("Image", 2D) = "white" {}
        // Below 1, so that the game's bloom does not blur small letters.
        _Brightness ("Brightness", Range(0, 2)) = 0.8
        // A font's image holds the letters' shape in alpha and no colour.
        [Toggle] _Letters ("Use alpha only", Float) = 0
        // A camera's picture has no meaning in alpha.
        [Toggle] _Opaque ("Ignore alpha", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Letters, _Opaque, _Brightness;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; UNITY_FOG_COORDS(1) };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                // Mesh colours are written as seen; the game renders in linear light.
                o.color = fixed4(GammaToLinearSpace(v.color.rgb) * _Brightness, v.color.a);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                c.rgb = lerp(c.rgb, fixed3(1, 1, 1), _Letters);
                c.a = max(c.a, _Opaque);
                c *= i.color;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
