Shader "Hidden/JU TPS/Icon Generator"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _CaptureScale("Capture Scale", Float) = 4
        _DistanceTex("Distance Texture", 2D) = "black" {}
        _OutlineColor("Outline Color", Color) = (1,1,1,1)
        _OutlineThickness("Outline Thickness", Float) = 3
    }

    CGINCLUDE
    #pragma target 3.0
    #include "UnityCG.cginc"

    #define EMPTY_DISTANCE 10000

    sampler2D _MainTex;
    sampler2D _DistanceTex;
    float4 _MainTex_TexelSize;
    float _CaptureScale;
    float4 _OutlineColor;
    float _OutlineThickness;

    float4 SamplePixel(float2 uv, float2 pixelOffset)
    {
        return tex2Dlod(_MainTex, float4(uv + pixelOffset * _MainTex_TexelSize.xy, 0, 0));
    }

    // The capture color is already multiplied by the alpha, PNG files need it divided.
    float4 SmoothFragment(v2f_img input) : SV_Target
    {
        int captureScale = (int)_CaptureScale;
        float4 colorSum = 0;

        for (int x = 0; x < captureScale; x++)
        {
            for (int y = 0; y < captureScale; y++)
            {
                colorSum += SamplePixel(input.uv, float2(x, y) - (captureScale - 1) * 0.5);
            }
        }

        if (colorSum.a <= 0) return 0;

        return float4(saturate(colorSum.rgb / colorSum.a), saturate(colorSum.a / (captureScale * captureScale)));
    }

    // X is the distance to the nearest pixel of the object in the same line, Y is how much of that pixel is empty.
    float4 LineDistanceFragment(v2f_img input) : SV_Target
    {
        int searchRadius = (int)ceil(_OutlineThickness) + 1;
        float2 nearest = float2(EMPTY_DISTANCE, 0);

        for (int x = -searchRadius; x <= searchRadius; x++)
        {
            float alpha = SamplePixel(input.uv, float2(x, 0)).a;
            float2 current = float2(abs(x), 1 - alpha);

            if (alpha > 0 && current.x + current.y < nearest.x + nearest.y)
            {
                nearest = current;
            }
        }

        return float4(nearest, 0, 1);
    }

    float4 OutlineFragment(v2f_img input) : SV_Target
    {
        int searchRadius = (int)ceil(_OutlineThickness) + 1;
        float4 icon = SamplePixel(input.uv, 0);
        float nearestDistance = EMPTY_DISTANCE;
        float lowestNearAlpha = 1;

        for (int lineOffset = -searchRadius; lineOffset <= searchRadius; lineOffset++)
        {
            float2 lineDistance = tex2Dlod(_DistanceTex, float4(input.uv + float2(0, lineOffset * _MainTex_TexelSize.y), 0, 0)).xy;
            nearestDistance = min(nearestDistance, length(float2(lineDistance.x, lineOffset)) + lineDistance.y);
        }

        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                lowestNearAlpha = min(lowestNearAlpha, SamplePixel(input.uv, float2(x, y)).a);
            }
        }

        float outline = saturate(_OutlineThickness + 1 - nearestDistance);

        // Transparent parts inside the object, like glass, are not filled by the outline.
        outline *= lowestNearAlpha > 0 ? 0 : _OutlineColor.a;
        outline *= 1 - icon.a;

        float finalAlpha = icon.a + outline;
        if (finalAlpha <= 0) return 0;

        return float4((icon.rgb * icon.a + _OutlineColor.rgb * outline) / finalAlpha, finalAlpha);
    }
    ENDCG

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment SmoothFragment
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment LineDistanceFragment
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment OutlineFragment
            ENDCG
        }
    }
}
