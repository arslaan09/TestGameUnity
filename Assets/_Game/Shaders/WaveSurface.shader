Shader "StandingWave/WaveSurface"
{
    Properties
    {
        _Trough ("Trough", Color) = (0.106, 0.165, 0.42, 1)
        _Mid ("Mid", Color) = (0.227, 0.482, 1, 1)
        _Crest ("Crest", Color) = (1, 0.31, 0.847, 1)
        _White ("White Hot", Color) = (1, 0.953, 1, 1)
        _GridColor ("Grid Color", Color) = (0.55, 0.75, 1, 1)
        _GridSize ("Grid Size (m)", Float) = 2
        _GridWidth ("Grid Width", Float) = 0.04
        _GridGlow ("Grid Glow", Float) = 1.2
        _HeightScale ("Height Scale (1/m)", Float) = 0.285
        _RimPower ("Rim Power", Float) = 3
        _SkyTint ("Sky Reflection", Color) = (0.35, 0.3, 0.7, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Trough, _Mid, _Crest, _White, _GridColor, _SkyTint;
                float _GridSize, _GridWidth, _GridGlow, _HeightScale, _RimPower;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR; // r = height (0.5 = flat), g = velocity (0.5 = still), b = local energy
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 wave : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS);
                OUT.positionCS = p.positionCS;
                OUT.positionWS = p.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.wave = IN.color;
                OUT.fogFactor = ComputeFogFactor(p.positionCS.z);
                return OUT;
            }

            half3 Ramp(half t)
            {
                // t: 0 deep trough .. 0.5 flat floor .. 1 high crest. The idle floor stays deep indigo;
                // colour only blooms where the field is displaced.
                half3 c = _Trough.rgb * lerp(0.28, 0.7, saturate(t * 2.0));
                half up = saturate((t - 0.5) * 2.0);
                c = lerp(c, _Mid.rgb, saturate(up * 2.2));
                c = lerp(c, _Crest.rgb, saturate((up - 0.35) * 2.2));
                c = lerp(c, _White.rgb, saturate((up - 0.75) * 4.0));
                return c;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half t = IN.wave.r;
                half energy = IN.wave.b;
                half3 n = normalize(IN.normalWS);
                half3 v = normalize(GetCameraPositionWS() - IN.positionWS);

                half3 col = Ramp(t);

                // glowing lattice lines, brighter with local energy
                float2 g = IN.positionWS.xz / _GridSize;
                float2 d = abs(frac(g - 0.5) - 0.5) / fwidth(g);
                float line1 = 1.0 - saturate(min(d.x, d.y) / (_GridWidth * 40.0));
                col += _GridColor.rgb * line1 * (0.10 + energy * _GridGlow * 3.0);

                // crest rim + faint sky reflection
                half fres = pow(1.0 - saturate(dot(n, v)), _RimPower);
                col += _SkyTint.rgb * fres * 0.6;
                col += _Crest.rgb * fres * saturate(t - 0.5) * 2.0;

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float3 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS); return o; }
            half frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
