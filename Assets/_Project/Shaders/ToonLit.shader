// CA2: cartoon (toon) shader for the Built-in Render Pipeline.
// - lighting is split into a lit and a shaded colour with a soft edge (cel shading)
// - a small hard specular highlight and a rim light around the edges
// - optional panel lines drawn in world space (floor tiles / wall panels) so flat surfaces get detail
// - a dark outline drawn by pushing the back faces out in screen space (constant pixel width)
Shader "CA2/ToonLit"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadeColor ("Shade Tint", Color) = (0.55,0.6,0.85,1)
        _RampThreshold ("Ramp Threshold", Range(0,1)) = 0.5
        _RampSmooth ("Ramp Softness", Range(0.001,0.5)) = 0.05
        _SpecColor2 ("Highlight Colour (A = strength)", Color) = (1,1,1,0.5)
        _Gloss ("Highlight Size", Range(2,256)) = 40
        _RimColor ("Rim Colour (A = strength)", Color) = (1,1,1,0.3)
        _RimPower ("Rim Width", Range(0.5,8)) = 3
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,0)
        _LineColor ("Panel Line Colour (A = strength)", Color) = (0,0,0,0)
        _LineSpacing ("Panel Line Spacing", Float) = 2
        _LineWidth ("Panel Line Width", Range(0.001,0.2)) = 0.03
        _OutlineColor ("Outline Colour", Color) = (0.07,0.07,0.12,1)
        _OutlineWidth ("Outline Width (pixels)", Range(0,8)) = 2.5
    }

    CGINCLUDE
    #include "UnityCG.cginc"
    #include "Lighting.cginc"
    #include "AutoLight.cginc"

    fixed4 _Color, _ShadeColor, _SpecColor2, _RimColor, _LineColor, _OutlineColor;
    half4 _EmissionColor;
    float _RampThreshold, _RampSmooth, _Gloss, _RimPower, _LineSpacing, _LineWidth, _OutlineWidth;

    // world-space panel lines on the three axes, anti-aliased with fwidth
    float PanelLines(float3 wPos, float3 n)
    {
        if (_LineColor.a <= 0) return 0;
        float3 p = wPos / _LineSpacing;
        float3 f = abs(frac(p + 0.5) - 0.5);
        float3 w = fwidth(p) + _LineWidth;
        float3 lines = 1 - smoothstep(_LineWidth, w, f);
        // only draw the two axes that lie along the surface
        float3 a = abs(n);
        lines *= 1 - step(0.7, a);
        return saturate(max(lines.x, max(lines.y, lines.z))) * _LineColor.a;
    }
    ENDCG

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        // main light (sun) + ambient
        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wNormal : TEXCOORD0;
                float3 wPos : TEXCOORD1;
                SHADOW_COORDS(2)
                UNITY_FOG_COORDS(3)
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wNormal = UnityObjectToWorldNormal(v.normal);
                o.wPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.wNormal);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float3 v = normalize(_WorldSpaceCameraPos - i.wPos);
                float shadow = SHADOW_ATTENUATION(i);

                float ndl = dot(n, l) * 0.5 + 0.5;
                float lit = smoothstep(_RampThreshold - _RampSmooth, _RampThreshold + _RampSmooth, ndl) * shadow;

                float3 baseCol = lerp(_Color.rgb, _LineColor.rgb, PanelLines(i.wPos, n));
                float3 ambient = ShadeSH9(float4(n, 1));
                float3 col = lerp(baseCol * _ShadeColor.rgb, baseCol, lit) * (_LightColor0.rgb * 0.8 + 0.2);
                col += baseCol * ambient * 0.45;

                float3 h = normalize(l + v);
                float spec = smoothstep(0.5, 0.55, pow(saturate(dot(n, h)), _Gloss)) * lit;
                col += _SpecColor2.rgb * _SpecColor2.a * spec * _LightColor0.rgb;

                float rim = smoothstep(0.5, 0.56, pow(1 - saturate(dot(n, v)), _RimPower));
                col += _RimColor.rgb * _RimColor.a * rim * (0.35 + 0.65 * lit);

                col += _EmissionColor.rgb;
                fixed4 c = fixed4(col, 1);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }

        // extra lights (point lights in the warehouse and reactor room)
        Pass
        {
            Name "FORWARD_ADD"
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_fog

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wNormal : TEXCOORD0;
                float3 wPos : TEXCOORD1;
                LIGHTING_COORDS(2, 3)
                UNITY_FOG_COORDS(4)
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wNormal = UnityObjectToWorldNormal(v.normal);
                o.wPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_VERTEX_TO_FRAGMENT(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.wNormal);
                float3 l = normalize(_WorldSpaceLightPos0.xyz - i.wPos * _WorldSpaceLightPos0.w);
                float atten = LIGHT_ATTENUATION(i);
                float ndl = dot(n, l) * 0.5 + 0.5;
                float lit = smoothstep(_RampThreshold - _RampSmooth, _RampThreshold + _RampSmooth, ndl);
                float3 col = _Color.rgb * _LightColor0.rgb * lit * smoothstep(0.0, 0.25, atten) * atten * 1.4;
                fixed4 c = fixed4(col, 1);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0,0,0,0));
                return c;
            }
            ENDCG
        }

        // cartoon outline: back faces pushed out along the normal, constant width on screen
        Pass
        {
            Name "OUTLINE"
            Tags { "LightMode"="Always" }
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            struct v2f
            {
                float4 pos : SV_POSITION;
                UNITY_FOG_COORDS(0)
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 wn = UnityObjectToWorldNormal(v.normal);
                float2 cn = mul((float3x3)UNITY_MATRIX_VP, wn).xy;
                float len = max(length(cn), 0.0001);
                o.pos.xy += (cn / len) * (_OutlineWidth * 2 / _ScreenParams.xy) * o.pos.w;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                if (_OutlineWidth <= 0.01) discard;
                fixed4 c = _OutlineColor;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }

        // shadows
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    Fallback "Diffuse"
}
