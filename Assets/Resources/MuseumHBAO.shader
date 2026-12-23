Shader "Hidden/MuseumHBAO"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;

    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
    sampler2D _CameraGBufferTexture2;
    sampler2D _AOTex;

    float4 _UVToView;       // (2*tanX, 2*tanY, -tanX, -tanY)
    float4 _AOTexelSize;    // (1/aoW, 1/aoH, aoW, aoH)
    float3 _CamRight;
    float3 _CamUp;
    float3 _CamForward;

    float _Radius;          // радиус в мировых метрах (в масштабе комнаты)
    float _Intensity;       // сила затенения HBAO
    float _Bias;            // угол отсечения самозатенения (0.12..0.22)
    float _MaxRadiusPixels; // макс. экранный радиус выборки в пикселях
    float _ProjScale;       // масштаб проекции (height / (2 * tanHalfFovY))
    float _BlurSharpness;   // резкость сохранения краёв по глубине
    float _UseGBuffer;      // 1 в Deferred Shading, 0 в Forward
    float4 _BlurDir;        // (dx, dy, 0, 0)
    float4 _AOTint;         // тёплый тон окклюзии (как отскок GI)

    struct v2f_ao
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
        float2 uvDepth : TEXCOORD1;
    };

    v2f_ao vertAO(appdata_img v)
    {
        v2f_ao o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord.xy;
        o.uvDepth = v.texcoord.xy;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0.0)
            o.uvDepth.y = 1.0 - o.uvDepth.y;
        #endif
        return o;
    }

    float SampleEyeDepth(float2 uv)
    {
        float raw = SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0));
        return LinearEyeDepth(raw);
    }

    float3 GetViewPos(float2 uv, float eyeDepth)
    {
        return float3((uv * _UVToView.xy + _UVToView.zw) * eyeDepth, eyeDepth);
    }

    float3 GetViewPosFromUV(float2 uv)
    {
        float d = SampleEyeDepth(uv);
        return GetViewPos(uv, d);
    }

    float3 ReconstructViewNormal(float2 uv, float3 P)
    {
        float2 dx = float2(_MainTex_TexelSize.x, 0.0);
        float2 dy = float2(0.0, abs(_MainTex_TexelSize.y));

        float3 Pr = GetViewPosFromUV(uv + dx);
        float3 Pl = GetViewPosFromUV(uv - dx);
        float3 Pu = GetViewPosFromUV(uv + dy);
        float3 Pd = GetViewPosFromUV(uv - dy);

        float3 dPdx = (abs(Pr.z - P.z) < abs(P.z - Pl.z)) ? (Pr - P) : (P - Pl);
        float3 dPdy = (abs(Pu.z - P.z) < abs(P.z - Pd.z)) ? (Pu - P) : (P - Pd);
        return normalize(cross(dPdy, dPdx));
    }

    float InterleavedGradientNoise(float2 pixelPos)
    {
        float3 magic = float3(0.06711056, 0.00583715, 52.9829189);
        return frac(magic.z * frac(dot(pixelPos, magic.xy)));
    }

    // Pass 0: Horizon-Based Ambient Occlusion (8 направлений x 4 шага) -> R = AO, G = EyeDepth
    float4 fragHBAO(v2f_ao i) : SV_Target
    {
        float2 uv = i.uvDepth;
        float rawDepth = SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0));
        float d01 = Linear01Depth(rawDepth);
        float eyeDepth = LinearEyeDepth(rawDepth);

        // Небо / дальний фон не затеняем
        if (d01 >= 0.998 || eyeDepth > 95.0)
            return float4(1.0, eyeDepth, 0.0, 1.0);

        float3 P = GetViewPos(uv, eyeDepth);

        float3 N;
        if (_UseGBuffer > 0.5)
        {
            float3 nWorld = tex2Dlod(_CameraGBufferTexture2, float4(uv, 0, 0)).rgb * 2.0 - 1.0;
            float len2 = dot(nWorld, nWorld);
            if (len2 < 0.05)
                return float4(1.0, eyeDepth, 0.0, 1.0);
            nWorld *= rsqrt(len2);
            N = normalize(float3(dot(nWorld, _CamRight), dot(nWorld, _CamUp), dot(nWorld, _CamForward)));
        }
        else
        {
            N = ReconstructViewNormal(uv, P);
        }

        // Экранный радиус в пикселях, пропорциональный мировому _Radius / eyeDepth
        float radiusPixels = (_Radius * _ProjScale) / max(eyeDepth, 0.25);
        radiusPixels = min(radiusPixels, _MaxRadiusPixels);
        if (radiusPixels < 1.5)
            return float4(1.0, eyeDepth, 0.0, 1.0);

        float2 invRes = _AOTexelSize.xy;
        float2 pixelPos = uv * _AOTexelSize.zw;
        float noise = InterleavedGradientNoise(pixelPos);
        float jitter = frac(noise * 7.319 + dot(pixelPos, float2(0.37, 0.71)));

        const int NUM_DIRS = 8;
        const int NUM_STEPS = 4;
        const float TWO_PI = 6.2831853;
        float stepPixels = radiusPixels / (float)NUM_STEPS;
        float invR2 = 1.0 / max(_Radius * _Radius, 0.0001);

        float totalOcc = 0.0;

        [unroll]
        for (int d = 0; d < NUM_DIRS; d++)
        {
            float angle = ((float)d + noise) * (TWO_PI / (float)NUM_DIRS);
            float2 dir = float2(cos(angle), sin(angle));
            float topSin = _Bias;

            [unroll]
            for (int s = 1; s <= NUM_STEPS; s++)
            {
                float distPx = max(1.2, ((float)s - 0.55 + jitter * 0.45) * stepPixels);
                float2 sampleUV = uv + dir * distPx * invRes;

                if (sampleUV.x > 0.001 && sampleUV.x < 0.999 && sampleUV.y > 0.001 && sampleUV.y < 0.999)
                {
                    float3 S = GetViewPosFromUV(sampleUV);
                    float3 V = S - P;
                    float dist2 = dot(V, V);
                    float falloff = saturate(1.0 - dist2 * invR2);

                    if (dist2 > 1e-5 && falloff > 0.0)
                    {
                        float sinH = dot(N, V) * rsqrt(dist2);
                        if (sinH > topSin)
                        {
                            // Вклад разницы горизонтов (классический интеграл HBAO)
                            float diff = saturate(sinH - topSin);
                            totalOcc += diff * falloff * falloff;
                            topSin = sinH;
                        }
                    }
                }
            }
        }

        float ao = 1.0 - saturate((totalOcc / (float)NUM_DIRS) * _Intensity);
        // Мягкое затухание HBAO вдали (>55 м)
        float distFade = saturate((eyeDepth - 55.0) / 35.0);
        ao = lerp(ao, 1.0, distFade);

        return float4(ao, eyeDepth, 0.0, 1.0);
    }

    // Pass 1 & 2: Раздельный bilateral depth-aware blur (убирает шум, сохраняет чёткие края объектов)
    float4 fragBlur(v2f_img i) : SV_Target
    {
        float2 center = tex2D(_MainTex, i.uv).rg;
        float centerAO = center.r;
        float centerDepth = center.g;

        float2 stepUV = _BlurDir.xy * float2(_MainTex_TexelSize.x, abs(_MainTex_TexelSize.y));

        const float weights[5] = { 0.227027, 0.1945946, 0.1216216, 0.054054, 0.016216 };
        float sumAO = centerAO * weights[0];
        float sumW = weights[0];
        float depthScale = _BlurSharpness / max(centerDepth, 0.35);

        [unroll]
        for (int k = 1; k <= 4; k++)
        {
            float2 off = stepUV * (float)k;

            float2 s1 = tex2D(_MainTex, i.uv + off).rg;
            float w1 = weights[k] * exp(-abs(s1.g - centerDepth) * depthScale);
            sumAO += s1.r * w1;
            sumW += w1;

            float2 s2 = tex2D(_MainTex, i.uv - off).rg;
            float w2 = weights[k] * exp(-abs(s2.g - centerDepth) * depthScale);
            sumAO += s2.r * w2;
            sumW += w2;
        }

        return float4(sumAO / max(sumW, 0.0001), centerDepth, 0.0, 1.0);
    }

    // Pass 3: Наложение мягкого HBAO на HDR-сцену без затемнения ярких ламп и светящихся окон
    float4 fragComposite(v2f_img i) : SV_Target
    {
        float4 col = tex2D(_MainTex, i.uv);
        float ao = tex2D(_AOTex, i.uv).r;

        // Защищаем яркие HDR-эмиссивы (лампы, LED-полосы, светлые окна за витражом) от затемнения
        float lum = max(col.r, max(col.g, col.b));
        float brightKeep = smoothstep(1.05, 2.25, lum);
        ao = lerp(ao, 1.0, brightKeep * 0.88);

        float3 occColor = lerp(_AOTint.rgb, float3(1.0, 1.0, 1.0), ao);
        return float4(col.rgb * occColor, col.a);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // Pass 0: HBAO
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vertAO
            #pragma fragment fragHBAO
            ENDCG
        }

        // Pass 1: Bilateral Blur
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment fragBlur
            ENDCG
        }

        // Pass 2: Composite
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment fragComposite
            ENDCG
        }
    }

    Fallback Off
}
