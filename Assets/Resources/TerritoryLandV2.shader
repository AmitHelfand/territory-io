// Territory.io land shader of VERSION 2: strong plain lands that look like raised slabs.
// Same key texture as TerritoryLand.shader (version 1): one texel per grid cell, R = owner
// (0 = empty floor, 1..253 = player id, 254 = wall edge, 255 = outside). Made from it on 2027-01-01 (Amit: sharper, more
// colour, crops much less visible). What is different:
//  - borders are smoothed over 5x5 cells instead of 3x3, so slanted borders are clean lines without the grid's steps
//    (still anti-aliased to exactly one screen pixel). Only pixels next to a border pay for it;
//  - every land has a light lip on its top edge, a darker side below it and a thin dark line around it;
//  - the map's wooden edge is a line along the smoothed coast, with a side of its own;
//  - the crop pictures are only a faint pattern in the land's own colour.
// _Palette rows: land (alpha = crop), trail (not used here), edge (dark), lip (light).
// Colours and strengths: Theme.LandStyle, values in the back office (theme.land...).
// This file must stay inside a folder named "Resources" (the game loads it by name).
Shader "Hidden/TerritoryIO/LandV2"
{
    Properties
    {
        [PerRendererData] _MainTex ("Cell keys (set by code)", 2D) = "black" {}
        _Palette ("Palette (set by code)", 2D) = "black" {}
        _GridSize ("Grid size (w, h, 1/w, 1/h)", Vector) = (1, 1, 1, 1)
        _FloorA ("Floor A", Color) = (0.086, 0.11, 0.188, 1)
        _FloorB ("Floor B", Color) = (0.102, 0.129, 0.22, 1)
        _Checker ("Checker size in cells", Float) = 16
        _Crops ("Crop pictures (set by code)", 2D) = "black" {}
        _CropCount ("Number of crops in _Crops", Float) = 0
        _CropTile ("Size of one crop picture, in cells", Float) = 24
        _CropAlpha ("How strongly the crop pictures show", Float) = 0.1
        _Depth ("Height of the land's side, in cells (0 = flat, at most 1)", Float) = 0.8
        _EdgeLine ("Width of the dark line around a land, in cells (0 = none)", Float) = 0.3
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    TEXTURE2D(_MainTex);
    SAMPLER(sampler_MainTex);
    TEXTURE2D(_Palette);
    SAMPLER(sampler_Palette);
    TEXTURE2D(_Crops);
    SAMPLER(sampler_Crops);

    CBUFFER_START(UnityPerMaterial)
        float4 _GridSize;
        float4 _FloorA;
        float4 _FloorB;
        float _Checker;
        float _CropCount;
        float _CropTile;
        float _CropAlpha;
        float _Depth;
        float _EdgeLine;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float2 uv : TEXCOORD0;
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float2 cell : TEXCOORD0; // position in grid cells: cell (x, y) covers [x, x+1] x [y, y+1]
    };

    Varyings vert(Attributes v)
    {
        Varyings o;
        o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
        o.cell = v.uv * _GridSize.xy;
        return o;
    }

    // Owner key of one cell. Cells outside the texture repeat the edge.
    int KeyAt(float2 cellIndex)
    {
        float2 uv = (cellIndex + 0.5) * _GridSize.zw;
        return (int)(SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).r * 255.0 + 0.5);
    }

    #define OUTSIDE 255
    #define WALL 254
    #define ROW_LAND 0.125
    #define ROW_EDGE 0.625
    #define ROW_LIP 0.875
    #define WALL_WIDTH 0.8

    float4 PaletteAt(int key, float row)
    {
        return SAMPLE_TEXTURE2D_LOD(_Palette, sampler_Palette, float2((key + 0.5) / 256.0, row), 0);
    }

    // cdx, cdy = how much "cell" changes per screen pixel (ddx/ddy, taken outside any branch).
    float3 LandColor(int key, float2 cell, float2 cdx, float2 cdy)
    {
        if (key == 0)
        {
            float2 q = floor(cell / _Checker);
            return frac((q.x + q.y) * 0.5) < 0.25 ? _FloorA.rgb : _FloorB.rgb;
        }
        float4 pal = PaletteAt(key, ROW_LAND);
        float3 col = pal.rgb;
        int crop = (int)(pal.a * 255.0 + 0.5);
        if (_CropCount > 0.5 && crop < 255 && _CropAlpha > 0.0)
        {
            // Rows of crop pictures; every other row shifted half a picture, like planted rows.
            float2 f = cell / _CropTile;
            f.x += 0.5 * fmod(floor(f.y), 2.0);
            f = frac(f);
            float2 uv = float2((crop + f.x) / _CropCount, f.y);
            float2 scale = float2(1.0 / (_CropTile * _CropCount), 1.0 / _CropTile);
            float4 icon = SAMPLE_TEXTURE2D_GRAD(_Crops, sampler_Crops, uv, cdx * scale, cdy * scale);
            // the picture's dark parts in the land's dark colour, its bright parts in the land's light colour
            float bright = smoothstep(0.03, 0.45, dot(icon.rgb, float3(0.2126, 0.7152, 0.0722)));
            float3 picture = lerp(PaletteAt(key, ROW_EDGE).rgb, PaletteAt(key, ROW_LIP).rgb, bright);
            col = lerp(col, picture, icon.a * _CropAlpha);
        }
        return col;
    }

    // Who owns point p: every cell in the 5x5 around it votes, nearer cells count more ((1 - (distance / 2.5)^2)^2).
    // best / second = the two strongest of (at most) three owners nearby; t = how much of the pixel belongs to best
    // (0.5 exactly on the border); dist = about how far the border is, in cells.
    void Owners(float2 p, float pixel, out int best, out int second, out float t, out float dist)
    {
        float2 n = floor(p);
        float2 u = p - n - 0.5;
        int ka = KeyAt(n);
        if (ka == WALL) ka = OUTSIDE;       // the wall is drawn as a line along the coast
        int kb = -1;
        int kc = -1;
        float3 va = 0.0;                    // votes (x) and how they change along x and y (yz)
        float3 vb = 0.0;
        float3 vc = 0.0;
        for (int j = -2; j <= 2; j++)
        {
            for (int i = -2; i <= 2; i++)
            {
                int k = KeyAt(n + float2(i, j));
                if (k == WALL) k = OUTSIDE;
                float2 e = (float2(i, j) - u) / 2.5;
                float2 h = max(1.0 - e * e, 0.0);
                float3 v = float3(h.x * h.x * h.y * h.y,
                                  1.6 * e.x * h.x * h.y * h.y,   // 4 / 2.5
                                  1.6 * e.y * h.y * h.x * h.x);
                if (k == ka) va += v;
                else if (kb < 0 || k == kb) { kb = k; vb += v; }
                else if (kc < 0 || k == kc) { kc = k; vc += v; }
            }
        }
        // sort the three by votes
        best = ka; second = kb;
        float3 first = va;
        float3 next = vb;
        if (kb >= 0 && vb.x > va.x) { best = kb; second = ka; first = vb; next = va; }
        if (kc >= 0)
        {
            if (vc.x > first.x) { second = best; next = first; best = kc; first = vc; }
            else if (vc.x > next.x) { second = kc; next = vc; }
        }
        if (second < 0) { second = best; t = 1.0; dist = 9.0; return; }
        float3 d = first - next;
        dist = d.x / max(length(d.yz), 1e-3);
        t = saturate(0.5 + dist / max(pixel, 1e-5));
    }

    // What a pixel of "key" looks like when the point a little above it belongs to "above": lip, side or shadow.
    float3 Slab(float3 col, int key, int above)
    {
        if (key == above) return col;
        if (key == 0) return above == OUTSIDE ? lerp(col, PaletteAt(WALL, ROW_EDGE).rgb, 0.3) : PaletteAt(above, ROW_EDGE).rgb;
        if (key == OUTSIDE) return PaletteAt(WALL, ROW_EDGE).rgb;
        return PaletteAt(key, ROW_LIP).rgb;
    }

    // The dark line on a land's side of a border, the wooden edge on the outside of the coast; none on grass.
    float3 EdgeLine(float3 col, int key, float dist, float pixel)
    {
        if (key == 0) return col;
        float wide = key == OUTSIDE ? WALL_WIDTH : _EdgeLine;
        if (wide <= 0.0) return col;
        float3 ink = key == OUTSIDE ? PaletteAt(WALL, ROW_LAND).rgb : PaletteAt(key, ROW_EDGE).rgb;
        return lerp(ink, col, saturate((dist - wide) / max(pixel, 1e-5) + 0.5));
    }

    half4 frag(Varyings i) : SV_Target
    {
        float2 cell = i.cell;
        float2 size = fwidth(cell);
        float pixel = max(size.x, size.y);  // size of one screen pixel, in cells
        float2 cdx = ddx(cell);
        float2 cdy = ddy(cell);
        float2 n = floor(cell);

        // Far from any border (the 3x3 cells around, and one more row above, all have one owner): nothing to blend.
        int own = KeyAt(n);
        bool same = true;
        [unroll] for (int y = -1; y <= 2; y++)
        {
            [unroll] for (int x = -1; x <= 1; x++) same = same && KeyAt(n + float2(x, y)) == own;
        }
        if (same) return half4(LandColor(own, cell, cdx, cdy), 1.0);

        int best, second;
        float t, dist;
        Owners(cell, pixel, best, second, t, dist);
        float3 a = LandColor(best, cell, cdx, cdy);
        float3 b = LandColor(second, cell, cdx, cdy);
        if (_Depth > 0.0)
        {
            int above, above2;
            float ta, unused;
            Owners(cell + float2(0.0, _Depth), pixel, above, above2, ta, unused);
            a = lerp(Slab(a, best, above2), Slab(a, best, above), ta);
            b = lerp(Slab(b, second, above2), Slab(b, second, above), ta);
        }
        a = EdgeLine(a, best, dist, pixel);
        b = EdgeLine(b, second, 0.0, pixel);
        return half4(lerp(b, a, t), 1.0);
    }
    ENDHLSL

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        // 2D Renderer (the one this project uses).
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }

        // Normal URP renderer (in case the project is ever switched to it).
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
    Fallback Off
}
