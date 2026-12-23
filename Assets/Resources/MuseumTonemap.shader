Shader "Hidden/MuseumTonemap"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _Exposure ("Exposure", Float) = 1.12
        _GlowStrength ("Glow Strength", Float) = 0.16
        _GlowThreshold ("Glow Threshold", Float) = 1.15
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Exposure;
            float _GlowStrength;
            float _GlowThreshold;

            float3 ExtractBright(float3 c)
            {
                float lum = max(c.r, max(c.g, c.b));
                float soft = saturate((lum - _GlowThreshold) / max(_GlowThreshold, 0.25));
                return c * (soft * soft);
            }

            float3 ACESFilm(float3 x)
            {
                const float a = 2.51;
                const float b = 0.03;
                const float c = 2.43;
                const float d = 0.59;
                const float e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float4 col = tex2D(_MainTex, uv);
                float3 hdr = max(col.rgb, 0.0);

                // Лёгкое мягкое свечение (bloom) только для ярких HDR-источников света (люстры, LED, окна)
                if (_GlowStrength > 0.001)
                {
                    float2 t = _MainTex_TexelSize.xy;
                    float3 glow = 0.0;
                    glow += ExtractBright(tex2D(_MainTex, uv + float2( 3.0,  0.0) * t).rgb);
                    glow += ExtractBright(tex2D(_MainTex, uv + float2(-3.0,  0.0) * t).rgb);
                    glow += ExtractBright(tex2D(_MainTex, uv + float2( 0.0,  3.0) * t).rgb);
                    glow += ExtractBright(tex2D(_MainTex, uv + float2( 0.0, -3.0) * t).rgb);
                    glow += ExtractBright(tex2D(_MainTex, uv + float2( 5.5,  5.5) * t).rgb) * 0.7;
                    glow += ExtractBright(tex2D(_MainTex, uv + float2(-5.5,  5.5) * t).rgb) * 0.7;
                    glow += ExtractBright(tex2D(_MainTex, uv + float2( 5.5, -5.5) * t).rgb) * 0.7;
                    glow += ExtractBright(tex2D(_MainTex, uv + float2(-5.5, -5.5) * t).rgb) * 0.7;
                    glow *= (1.0 / 6.8);
                    hdr += glow * _GlowStrength;
                }

                float3 mapped = ACESFilm(hdr * _Exposure);
                return fixed4(mapped, col.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
