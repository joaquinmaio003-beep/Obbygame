Shader "Obby/SpriteAdditive"
{
    // Mezcla ADITIVA: el sprite suma luz sobre lo que hay detras (no lo tapa).
    // Para rayos de sol, destellos y brillos.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _FadeBottom ("Fade abajo", Range(0,1)) = 0
        _FadeSides ("Fade costados", Range(0,1)) = 0
        _Vida ("Haces que se mueven", Range(0,1)) = 0
        _Semilla ("Desfase", Float) = 0
        _Largo ("Cuanto mas largo que el dibujo", Float) = 1
        _Corte ("Solo hasta esta altura (0 = entero)", Float) = 0
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One One   // aditivo (premultiplicado en el fragment)

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float _FadeBottom;   // 0 = sin fade; 1 = se apaga a lo largo de todo el sprite
            float _FadeSides;
            float _Vida;         // 0 = quieto; 1 = haces y sombras de hojas bien marcados
            float _Semilla;
            float _Largo;        // el rayo sigue para arriba: 2 = el doble del dibujo
            float _Corte;        // la parte que va adelante de los personajes: se apaga antes de llegar a las hojas

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            // La luz de adentro del rayo: haces finitos que se corren despacio de costado y sombras de hojas que bajan.
            // En promedio da 1: el rayo no queda ni mas fuerte ni mas flojo que antes.
            float Haces(float2 uv)
            {
                float t = _Time.y + _Semilla * 7.0;
                float x = (uv.x - 0.5) / lerp(1.0, 0.72, saturate(uv.y)) + 0.5;   // se abren hacia abajo
                float h = 0.50 * sin(x * 8.0  + t * 0.32 + 1.7 * sin(t * 0.11))
                        + 0.30 * sin(x * 17.0 - t * 0.47 + 1.3)
                        + 0.20 * sin(x * 34.0 + t * 0.71);
                float hoja = sin(uv.y * 5.0 + t * 0.55 + x * 4.0) * sin(uv.y * 2.7 + t * 0.34 - x * 6.0);
                return max(0.0, 1.0 + _Vida * (h * 1.25 + hoja * 0.45));
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // la parte de abajo queda igual que el dibujo; de ahi para arriba sigue la ultima fila
                float2 uv = float2(IN.texcoord.x, IN.texcoord.y * _Largo);
                fixed4 c = tex2D(_MainTex, float2(uv.x, min(uv.y, 0.98))) * IN.color;
                // se desvanece hacia la punta de abajo y hacia los costados (0 = no cambia nada)
                if (_FadeBottom > 0) c.a *= smoothstep(0, _FadeBottom, uv.y);
                if (_FadeSides > 0)  c.a *= smoothstep(0, _FadeSides, 1 - abs(IN.texcoord.x * 2 - 1));
                if (_Vida > 0) c.a *= Haces(uv);
                if (_Corte > 0) c.a *= 1 - smoothstep(_Corte * 0.5, _Corte, uv.y);
                c.rgb *= c.a;   // premultiplicado: bordes suaves sin halo
                return c;
            }
            ENDCG
        }
    }
}
