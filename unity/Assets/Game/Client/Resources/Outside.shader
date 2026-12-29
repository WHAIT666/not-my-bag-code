// Everything outside the windows, with no light of the game: what the moon, the lit windows of the train and the lamps of a station do is
// worked out here, so it can never reach a room. Scenery.cs draws it and says which part with _Kind. Outside.cs sets the numbers.
// X is along the train, which stays where it is while the land goes by. Every colour stays under the level where the picture starts to
// glow, or a lit house would spill over the frame of a window.
Shader "Hidden/NotMyBag/Outside"
{
    Properties { [HideInInspector] _DepthWrite ("Depth write", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        #define MODEL 0
        #define GROUND 1
        #define HILLS 2
        #define WATER 3
        #define SKY 4
        #define MIST 5
        #define HALO 6
        #define FALL 7
        #define PANE 8
        #define STONE 9
        #define SKIN 10
        // Even at its strongest the night stays darker than the rooms. Only the bolt itself is brighter.
        #define FLASH (_OutsideFlash.x * 0.4)

        StructuredBuffer<float4> _Places;
        TEXTURE2D(_OutsideNoise); SAMPLER(sampler_OutsideNoise);
        TEXTURE2D(_OutsideWindows); SAMPLER(sampler_OutsideWindows);
        float _Kind, _Shift, _Side;
        float4 _OutsideTrain;     // length, width, height of the ground, middle of the other track
        float4 _OutsideRiver;     // half its width, and of a bank
        float4 _OutsideGrid;      // where the ground starts, metres between its lines, steps of the hills, how far beyond the train there are things
        float4 _OutsideZenith;    // colour, stars
        float4 _OutsideHorizon;   // colour, clouds
        float4 _OutsideMoon;      // towards it, how much of it shines
        float4 _OutsideAir;       // haze, snow on the ground, rain, mist
        float4 _OutsideMove;      // metres along the line, speed, seconds, detail
        float4 _OutsideFlash;     // strength, where, which, whether the bolt shows
        float4 _OutsidePlaces;    // middle of the river, middle of the station
        float4 _OutsideFlat;      // only for the checks: one colour for everything, when the last number is 1
        float _OutsideRows[15];

        static const float3 MoonColour = float3(0.30, 0.40, 0.60), Warm = float3(1.0, 0.56, 0.22), Bolt = float3(0.62, 0.70, 1.0);
        static const float Brightest = 0.46, HillFar[4] = { 170, 310, 540, 880 }, HillHigh[4] = { 13, 36, 74, 128 };

        struct Corner { float3 position : POSITION; float3 normal : NORMAL; float4 extra : TEXCOORD0; uint id : SV_InstanceID; };
        struct Pixel { float4 clip : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float4 extra : TEXCOORD2; };

        float Hash(float a) { return frac(sin(a * 127.1 + 3.7) * 43758.5453); }
        float Hash(float2 a) { return frac(sin(dot(a, float2(127.1, 311.7))) * 43758.5453); }
        float4 Noise(float2 at) { return SAMPLE_TEXTURE2D(_OutsideNoise, sampler_OutsideNoise, at); }
        float4 NoiseFar(float2 at) { return SAMPLE_TEXTURE2D_LOD(_OutsideNoise, sampler_OutsideNoise, at, 0); }
        float Across(float z) { return z > _OutsideTrain.y * 0.5 ? z - _OutsideTrain.y : -z; }

        // ---- Sky ----
        float Clouds(float3 to)
        {
            float2 at = to.xz / (max(to.y, 0.0) + 0.16);
            float drift = _OutsideMove.z * 0.0016;
            float many = NoiseFar(at * 0.045 + drift).r * 0.62 + NoiseFar(at * 0.11 - drift * 0.7 + 0.37).g * 0.38;
            float cover = _OutsideHorizon.w;
            return smoothstep(0.86 - cover * 0.72, 1.12 - cover * 0.62, many);
        }

        float BoltNear(float3 to)
        {
            float side = to.z > 0 ? 1 : -1;
            float3 at = normalize(float3(sin(_OutsideFlash.y), 0.32, cos(_OutsideFlash.y) * side));
            return pow(saturate(dot(to, at)), 5);
        }

        // Without stars and moon. Haze takes this colour too, so the land goes into the sky.
        float3 Air(float3 to)
        {
            float up = saturate(to.y);
            float3 colour = lerp(_OutsideHorizon.rgb, _OutsideZenith.rgb, pow(up, 0.5));
            float near = saturate(dot(to, _OutsideMoon.xyz));
            colour += MoonColour * _OutsideMoon.w * (pow(near, 6) * 0.045 + pow(near, 40) * 0.07);
            return colour + Bolt * FLASH * (0.020 + 0.062 * BoltNear(to));
        }

        float3 Sky(float3 to)
        {
            float3 colour = Air(to);
            float cloud = Clouds(to);
            // Stars: one in some of the cells of a net over the sky, a little more than a pixel wide.
            float2 net = float2(atan2(to.x, to.z), asin(clamp(to.y, -1, 1))) * 62.0;
            float2 cell = floor(net);
            float pick = Hash(cell);
            float far = length(net - cell - 0.2 - 0.6 * float2(Hash(cell + 7.3), Hash(cell + 19.1))) / 62.0 / max(fwidth(asin(clamp(to.y, -1, 1))), 1e-5);
            float star = saturate(1.5 - far) * step(0.62, pick) * pow(Hash(cell + 41.7), 3.5);
            colour += lerp(float3(0.62, 0.74, 1), float3(1, 0.86, 0.7), Hash(cell + 3.3)) * star * 0.42 * _OutsideZenith.w * smoothstep(0.02, 0.22, to.y) * (1 - cloud);

            float3 moon = _OutsideMoon.xyz;
            float3 right = normalize(cross(float3(0, 1, 0), moon));
            float2 disc = float2(dot(to, right), dot(to, cross(moon, right))) / 0.030;
            float seen = saturate(dot(to, moon) * 1000);
            float round = seen * smoothstep(1.03, 0.97, length(disc));
            // Two days before it is full, and with its seas.
            float lit = smoothstep(-0.10, 0.22, 1.0 - length(disc - float2(0.42, 0.10)) * 0.86);
            float seas = 1.12 - 0.36 * smoothstep(0.45, 0.72, NoiseFar(disc * 0.11 + 0.31).r);
            float thin = saturate(_OutsideMoon.w * 1.4 - 0.4);
            colour = lerp(colour, float3(0.94, 0.90, 0.78) * 0.47 * seas * lit + colour * 0.6, round * thin * (1 - cloud * 0.8));

            // Clouds take light from the moon behind them, most at their thin edges.
            float glow = pow(saturate(dot(to, moon)), 10);
            float3 body = _OutsideHorizon.rgb * (0.62 + 0.5 * NoiseFar(to.xz / (max(to.y, 0) + 0.16) * 0.10).b);
            body += MoonColour * _OutsideMoon.w * (0.018 + glow * 0.16 * (1.15 - cloud));
            body += Bolt * FLASH * (0.028 + 0.15 * BoltNear(to)) * (0.45 + 0.9 * NoiseFar(to.xz / (max(to.y, 0) + 0.16) * 0.13 + 0.2).g);
            colour = lerp(colour, body, cloud * 0.9 * smoothstep(-0.02, 0.10, to.y));

            // The bolt itself, for as long as the flash is strong.
            float side = to.z > 0 ? 1 : -1, height = to.y / max(length(to.xz), 0.01);
            float along = atan2(to.x, to.z * side) - _OutsideFlash.y;
            float path = (NoiseFar(float2(height * 0.9, _OutsideFlash.z * 0.137)).r - 0.5) * 0.34 + (NoiseFar(float2(height * 2.6, _OutsideFlash.z * 0.071 + 0.4)).r - 0.5) * 0.09;
            float bolt = saturate(1.6 - abs(along - path) / 0.0032) + 0.12 * saturate(1 - abs(along - path) / 0.030);
            return colour + float3(0.88, 0.92, 1) * bolt * _OutsideFlash.w * smoothstep(0.35, 0.8, _OutsideFlash.x) * step(height, 0.55) * step(0, height);
        }

        // ---- Light on things ----
        // Warm light that falls out of the windows. It never flickers, so it says nothing about any room.
        float3 FromTrain(float3 at, float3 normal)
        {
            float away = max(Across(at.z) - 0.1, 0.0), side = at.z > _OutsideTrain.y * 0.5 ? 1 : -1;
            float4 row = SAMPLE_TEXTURE2D_LOD(_OutsideWindows, sampler_OutsideWindows, float2((at.x + 16) / (_OutsideTrain.x + 32), 0.5), 0);
            float2 both = side > 0 ? row.xy : row.zw;
            float shape = lerp(both.x, both.y, smoothstep(0.8, 6.5, away));
            // Under the sill it is dark next to the wall.
            float open = smoothstep(0.25, 1.9, away + (at.y + 1.2) * 1.4);
            float3 from = normalize(float3(0, 1.7 - at.y, -side * max(away, 0.3)));
            return Warm * shape * open * (0.25 + 0.75 * saturate(dot(normal, from))) * 1.9 / (1 + away * away * 0.06);
        }

        // Lamps in a row under the roofs of a station, and one at each end.
        float3 FromStation(float3 at, float3 normal)
        {
            float x = at.x - _OutsidePlaces.y;
            if (abs(x) > 40) return 0;
            float side = at.z > _OutsideTrain.y * 0.5 ? 1 : -1, end = side > 0 ? 9 : 3;
            float row = clamp(floor(x / 6) * 6 + 3, -end, end);
            float3 lamp = float3(row, 1.85, side > 0 ? _OutsideTrain.y + 3.12 : -8.0) - float3(x, at.y, at.z);
            float3 post = float3(x > 0 ? 24 : -24, 3.2, side > 0 ? _OutsideTrain.y + 4.92 : -9.8) - float3(x, at.y, at.z);
            float a = dot(lamp, lamp), b = dot(post, post);
            float lit = (0.35 + 0.65 * saturate(dot(normal, lamp * rsqrt(a)))) / (1 + a * 0.16) + 0.8 * (0.35 + 0.65 * saturate(dot(normal, post * rsqrt(b)))) / (1 + b * 0.10);
            return Warm * lit * 2.2;
        }

        float3 Lit(float3 colour, float3 at, float3 normal)
        {
            float3 to = normalize(at - _WorldSpaceCameraPos);
            float3 light = _OutsideHorizon.rgb * (1.15 + 0.75 * normal.y);
            light += MoonColour * _OutsideMoon.w * 0.62 * saturate(dot(normal, _OutsideMoon.xyz) * 0.8 + 0.2);
            // What stands before the moon has a thin bright edge.
            light += MoonColour * _OutsideMoon.w * 0.9 * pow(1 - saturate(dot(normal, -to)), 4) * pow(saturate(dot(to, _OutsideMoon.xyz)), 3);
            float3 bolt = normalize(float3(sin(_OutsideFlash.y), 0.5, cos(_OutsideFlash.y) * (at.z > 0 ? 1 : -1)));
            light += Bolt * FLASH * (0.075 + 0.27 * saturate(dot(normal, bolt)));
            return colour * (light + FromTrain(at, normal) + FromStation(at, normal));
        }

        float3 Hazy(float3 colour, float3 at, float keep)
        {
            float3 to = at - _WorldSpaceCameraPos;
            float far = length(to), density = _OutsideAir.x;
            // Fog lies on the ground.
            float seen = exp(-pow(far * density, 1.15) * (0.55 + 0.45 * exp(-max(at.y + 1.2, 0) * 0.10)));
            float3 way = to / max(far, 0.01);
            way.y = max(way.y, 0.03);
            return lerp(Air(normalize(way)) * 0.88, colour, lerp(seen, 1, keep * 0.35));
        }

        float3 Snowed(float3 colour, float3 at, float up, float patchy)
        {
            return lerp(colour, float3(0.36, 0.41, 0.49), smoothstep(0.30, 0.62, up * patchy) * smoothstep(0, 0.35, _OutsideAir.y));
        }

        // ---- Shapes ----
        float Bend(float z) { return 16 * sin((z - _OutsideTrain.y * 0.5) * 0.021); }
        float Dry(float x, float z)
        {
            float away = abs(x - _OutsidePlaces.x - Bend(z));
            return smoothstep(_OutsideRiver.x, _OutsideRiver.x + _OutsideRiver.y, away + (NoiseFar(float2(x + _OutsideMove.x, z) / 32).g - 0.5) * 4);
        }

        float3 Turned(float3 v, float angle)
        {
            float s, c; sincos(angle, s, c);
            return float3(c * v.x + s * v.z, v.y, c * v.z - s * v.x);
        }

        Pixel Vertex(Corner corner)
        {
            Pixel o = (Pixel)0;
            float3 eye = _WorldSpaceCameraPos;
            float3 at = 0;
            o.normal = float3(0, 1, 0);
            o.extra = corner.extra;
            float pixel = 2.0 / (_ScreenParams.y * abs(UNITY_MATRIX_P._m11));
            if (_Kind == MODEL)
            {
                float4 place = _Places[corner.id * 2], size = _Places[corner.id * 2 + 1];
                float middle = place.x - _Shift - _OutsideTrain.x * 0.5;
                // The farthest come out of the ground little by little, and nobody sees them appear. Rails have no end.
                float grown = _Shift > 0 ? smoothstep(0, 20, _OutsideTrain.x * 0.5 + _OutsideGrid.w - abs(middle)) : 1;
                at = Turned(corner.position * size.x * grown, place.w) + place.xyz - float3(_Shift, 0, 0);
                o.normal = Turned(corner.normal, place.w);
                // A wire that got thinner than a pixel would twinkle. It gets paler instead.
                float wide = max(length(at - eye) * pixel * 0.6, 0.012);
                at += o.normal * (wide - 0.012) * size.y;
                o.extra.a = corner.extra.a - size.y * (1 - 0.012 / wide);
            }
            else if (_Kind == GROUND)
            {
                float2 grid = corner.position.xy;
                float away = _OutsideRows[(int)grid.y];
                // The lines of the net go with the land, or its banks would swim.
                at = float3(_OutsideGrid.x + grid.x * _OutsideGrid.y - fmod(_OutsideMove.x, _OutsideGrid.y), _OutsideTrain.z, _Side > 0 ? _OutsideTrain.y + away : -away);
                at.y -= 7.5 * (1 - Dry(at.x, at.z));
            }
            else if (_Kind == HILLS)
            {
                // The farthest first.
                int layer = 3 - (int)corner.id;
                float far = HillFar[layer], wide = far * 2.6, gap = 2 * wide / _OutsideGrid.z, line_ = _OutsideMove.x + 4096 * 0;
                float x = corner.position.x * gap - wide - fmod(line_, gap), along = (x + line_) / 4096;
                float high = NoiseFar(float2(along * (layer < 1 ? 9 : 5 - layer), 0.13 + 0.21 * layer + (_Side > 0 ? 0 : 0.5))).r;
                high = HillHigh[layer] * (0.22 + 0.95 * smoothstep(0.18, 0.9, high));
                // The nearest are woods.
                if (layer == 0) high += 2.6 * NoiseFar(float2(along * 60, 0.7 + _Side * 0.1)).b;
                at = float3(x, _OutsideTrain.z + corner.position.y * high - (1 - corner.position.y) * 2, _Side > 0 ? _OutsideTrain.y + far : -far);
                o.normal = normalize(float3(0, 0.6, -_Side));
                o.extra = float4(corner.position.y * high, layer, x + line_, high);
            }
            else if (_Kind == WATER)
            {
                float away = corner.position.y > 0 ? 420 : 0.2;
                at = float3(_OutsidePlaces.x + corner.position.x * 60, _OutsideTrain.z - 5.6, _Side > 0 ? _OutsideTrain.y + away : -away);
            }
            else if (_Kind == MIST)
            {
                float layer = 2 - (float)corner.id, away = 6 + layer * layer * 9 + layer * 5;
                at = float3(_OutsideTrain.x * 0.5 + corner.position.x * (60 + away * 4), _OutsideTrain.z + (corner.position.y * 0.5 + 0.5) * (2.6 + away * 0.16), _Side > 0 ? _OutsideTrain.y + away : -away);
                o.extra = float4(corner.position.y * 0.5 + 0.5, layer, 0, 0);
            }
            else if (_Kind == HALO)
            {
                float4 place = _Places[corner.id * 2], size = _Places[corner.id * 2 + 1];
                float3 middle = place.xyz - float3(_Shift, 0, 0), to = normalize(middle - eye), right = normalize(cross(float3(0, 1, 0), to));
                float big = size.x * (1 + 1.9 * saturate(_OutsideAir.x * 30) + 0.5 * _OutsideAir.z);
                // Towards the eye, not to be cut by its own wall.
                at = middle - to * 0.5 + (right * corner.position.x + cross(to, right) * corner.position.y) * big;
                o.extra = float4(corner.position.xy, big / size.x, 0);
            }
            else if (_Kind == FALL)
            {
                // Rain or snow, in a box that goes with the eye. Each drop is as long as the way that it goes while an eye looks.
                float a = Hash(corner.id + 0.5), b = Hash(corner.id + 0.25), c = Hash(corner.id + 0.75), snow = step(0.001, _OutsideAir.y);
                float fall = lerp(8.5 + 2 * c, 0.9 + 0.7 * c, snow), t = _OutsideMove.z;
                float3 box = float3(32, 8, 13);
                float x = a * box.x * 7 - _OutsideMove.x + snow * 0.5 * sin(t * (0.7 + b) + a * 40);
                float y = b * box.y * 5 - t * fall, away = 0.35 + box.z * c * c;
                at.x = eye.x + (frac((x - eye.x) / box.x) - 0.5) * box.x;
                at.y = _OutsideTrain.z + frac(y / box.y) * box.y;
                at.z = _Side > 0 ? _OutsideTrain.y + away : -away;
                float3 speed = float3(-_OutsideMove.y, -fall, 0);
                float quick = length(speed), size = lerp(0.0045, 0.013 + 0.010 * b, snow), longer = quick * lerp(0.030, 0.013, snow);
                size = max(size, length(at - eye) * pixel * 0.7);
                float3 way = speed / quick, aside = normalize(cross(way, at - eye));
                at += way * corner.position.x * (longer * 0.5 + size) + aside * corner.position.y * size;
                o.extra = float4(corner.position.xy, size / (longer * 0.5 + size), saturate((0.5 - abs(frac((x - eye.x) / box.x) - 0.5)) * 6) * lerp(1, 0.55, c));
                o.normal = float3(snow, 0, 0);
            }
            else if (_Kind == PANE || _Kind == SKIN) at = corner.position;
            else if (_Kind == STONE)
            {
                at = float3(corner.position.x * (_OutsideTrain.x + 40) - 20, _OutsideTrain.z + corner.position.y * 7, _Side > 0 ? _OutsideTrain.y + 1.15 : -1.15);
                o.normal = float3(0, 0, -_Side);
            }
            if (_Kind == SKY)
            {
                o.clip = float4(corner.position.xy, UNITY_RAW_FAR_CLIP_VALUE, 1);
                float4 far = mul(UNITY_MATRIX_I_VP, float4(corner.position.xy, lerp(UNITY_NEAR_CLIP_VALUE, UNITY_RAW_FAR_CLIP_VALUE, 0.99), 1));
                o.world = far.xyz / far.w;
                return o;
            }
            o.world = at;
            o.clip = mul(UNITY_MATRIX_VP, float4(at, 1));
            return o;
        }

        // ---- What each part looks like ----
        // Something that repeats this often blurs when it goes by faster than an eye follows.
        float Sharp(float metres) { return 1 / (1 + pow(_OutsideMove.y * 0.035 / metres, 2)); }

        float4 Ground(Pixel i)
        {
            float x = i.world.x + _OutsideMove.x, z = i.world.z, away = Across(z);
            float wide = Noise(float2(x, z) / 64).r, middle = Noise(float2(x, z) / 16).g, fine = lerp(0.5, Noise(float2(x, z) / 4).a, Sharp(0.25));
            float3 grass = lerp(float3(0.075, 0.088, 0.050), float3(0.150, 0.130, 0.078), smoothstep(0.3, 0.75, wide)) * (0.55 + 0.9 * fine) * (0.6 + 0.8 * middle);

            // Fields, each with its own colour and its own furrows. They run away from the line and turn as it passes.
            float start = _Side > 0 ? 25 : 28, strip = away < 62 ? 0 : 1;
            float length_ = 64 + 64 * strip, plot = floor(x / length_ + strip * 0.37), kind = Hash(float2(fmod(plot, 64), strip + _Side * 3));
            float3 soil = kind < 0.35 ? float3(0.105, 0.080, 0.060) : kind < 0.7 ? float3(0.185, 0.155, 0.085) : float3(0.085, 0.105, 0.060);
            float furrow = x / 1.6, thin = fwidth(furrow);
            float line_ = lerp(0.5, 0.5 + 0.5 * cos(furrow * TWO_PI), saturate(1 - thin * 1.6) * Sharp(0.8) * step(kind, 0.7));
            float3 field = soil * (0.62 + 0.62 * line_) * (0.75 + 0.5 * middle);
            float edge = smoothstep(0, 2, min(frac(x / length_ + strip * 0.37) * length_, (1 - frac(x / length_ + strip * 0.37)) * length_)) * smoothstep(0, 2, abs(away - 62));
            float3 colour = lerp(grass, field, smoothstep(start, start + 2.5, away + (middle - 0.5) * 2) * edge);

            // The bed of the line, and of the other track.
            float bed = 1 - smoothstep(1.3, 1.9, away + (fine - 0.5) * 0.7);
            float3 gravel = float3(0.150, 0.142, 0.132) * (0.45 + 1.1 * lerp(0.5, Noise(float2(x, z) / 1.7).a, Sharp(0.12)));
            if (_Side < 0)
            {
                float over = abs(z + _OutsideTrain.w);
                bed = max(bed, 1 - smoothstep(1.7, 2.4, over + (fine - 0.5) * 0.7));
                float sleeper = smoothstep(0.30, 0.24, abs(frac(x / 0.65) - 0.5)) * step(over, 1.25);
                gravel = lerp(gravel, float3(0.060, 0.050, 0.042), lerp(step(over, 1.25) * 0.5, sleeper, Sharp(0.33)));
            }
            colour = lerp(colour, gravel, bed);
            float slope = saturate((_OutsideTrain.z - i.world.y) / 7.5);
            colour = lerp(colour, float3(0.105, 0.088, 0.066) * (0.6 + 0.8 * middle), smoothstep(0.02, 0.2, slope));
            clip(_OutsideTrain.z - i.world.y > 6.6 ? -1 : 1);

            float3 normal = normalize(float3((middle - 0.5) * 0.35, 1, (fine - 0.5) * 0.35));
            colour = Snowed(colour, i.world, 1 - slope * 0.5, 0.55 + 0.75 * middle - 0.45 * bed * (1 - fine));
            float3 lit = Lit(colour, i.world, normal);
            // Water stands in the hollows.
            float wet = _OutsideAir.z * smoothstep(0.66, 0.73, middle * 0.6 + wide * 0.4) * (1 - bed);
            float3 to = normalize(i.world - _WorldSpaceCameraPos);
            lit = lerp(lit, Air(reflect(to, normalize(float3((fine - 0.5) * 0.06, 1, 0)))) * 0.9, wet * 0.7);
            return float4(Hazy(lit, i.world, 0), 1);
        }

        float4 Hills(Pixel i)
        {
            float layer = i.extra.y, up = i.extra.x, x = i.extra.z;
            float3 colour = layer < 0.5 ? float3(0.040, 0.050, 0.040) : float3(0.070, 0.082, 0.070);
            float rough = Noise(float2(x, up * 2) / (24 + 70 * layer)).g;
            colour = Snowed(colour * (0.7 + 0.6 * rough), i.world, 0.9, layer < 0.5 ? rough * 0.9 : 0.35 + rough);
            float3 lit = Lit(colour, i.world, normalize(float3((rough - 0.5) * 0.9, 0.6, -_Side)));
            lit = Hazy(lit, i.world, 0);
            // Moonlight in the damp air between one line of hills and the next.
            lit = lerp(lit, Air(normalize(i.world - _WorldSpaceCameraPos)), 0.10 + 0.13 * layer + 0.24 * exp(-up / (5 + 9 * layer)));
            // Somebody lives up there.
            float2 cell = float2(floor(x / 26), layer);
            float2 spot = float2(frac(x / 26) * 26 - 4 - 18 * Hash(cell + 2.1), up - (0.18 + 0.4 * Hash(cell + 5.7)) * i.extra.w);
            float size = max(length(i.world - _WorldSpaceCameraPos) * fwidth(up) * 0 + fwidth(up) * 1.3, 0.35);
            float lamp = step(0.93 - 0.02 * layer, Hash(cell)) * smoothstep(size, size * 0.3, length(spot)) * step(layer, 2.5);
            return float4(lit + Warm * lamp * 0.36 * exp(-length(i.world - _WorldSpaceCameraPos) * _OutsideAir.x * 1.2), 1);
        }

        float4 Water(Pixel i)
        {
            clip(0.62 - Dry(i.world.x, i.world.z));
            float2 at = float2(i.world.x + _OutsideMove.x, i.world.z);
            float3 to = i.world - _WorldSpaceCameraPos;
            float far = length(to), t = _OutsideMove.z;
            to /= far;
            float2 wave = Noise(at / float2(9, 5) + float2(0.02, 0.05) * t).ga + Noise(at / float2(3.1, 2.3) - float2(0.04, 0.03) * t).ga - 1;
            float3 normal = normalize(float3(wave.x * 0.16, 1, wave.y * 0.16));
            float3 back = reflect(to, normal);
            back.y = abs(back.y);
            float3 colour = Air(back) * (0.35 + 0.6 * pow(1 - saturate(-to.y), 3));
            // The road of the moon.
            colour += float3(0.8, 0.82, 0.8) * _OutsideMoon.w * (pow(saturate(dot(back, _OutsideMoon.xyz)), 160) * 0.55 + pow(saturate(dot(back, _OutsideMoon.xyz)), 18) * 0.035);
            colour += FromTrain(float3(i.world.x, -1.2, i.world.z), float3(0, 1, 0)) * 0.05;
            return float4(Hazy(colour, i.world, 0), 1);
        }

        float4 Mist(Pixel i)
        {
            float up = i.extra.x, layer = i.extra.y, x = i.world.x + _OutsideMove.x;
            float many = Noise(float2(x / (34 + 16 * layer), up * 0.25 + layer * 0.3 + _OutsideMove.z * 0.004)).r;
            float alpha = _OutsideAir.w * smoothstep(0, 0.12, up) * pow(1 - up, 1.4) * smoothstep(0.25, 0.75, many) * 0.62;
            float3 colour = Air(normalize(float3(i.world.x - _WorldSpaceCameraPos.x, 1, i.world.z - _WorldSpaceCameraPos.z))) * 1.12 + FromTrain(i.world, float3(0, 0, -_Side)) * 0.10 + FromStation(i.world, float3(0, 1, 0)) * 0.12;
            return float4(colour, alpha);
        }

        float4 Halo(Pixel i)
        {
            float far = length(i.world - _WorldSpaceCameraPos), r = length(i.extra.xy);
            float shine = pow(saturate(1 - r), 2.4) * (0.15 + 0.11 * saturate(_OutsideAir.x * 40)) * exp(-far * _OutsideAir.x * 0.8);
            return float4(Warm * shine, 0);
        }

        float4 Fall(Pixel i)
        {
            float snow = i.normal.x;
            float2 at = i.extra.xy;
            float shape = saturate(1 - at.y * at.y) * smoothstep(1, 0.4, abs(at.x));
            // A drop that is drawn long has the same light, spread out.
            float alpha = shape * i.extra.w * lerp(0.26, saturate(0.42 + i.extra.z), snow);
            float3 light = _OutsideHorizon.rgb * lerp(2.6, 3.0, snow) + MoonColour * _OutsideMoon.w * 0.10 + Bolt * FLASH * 0.25;
            light += (FromTrain(i.world, float3(0, 0, -_Side)) + FromStation(i.world, float3(0, 1, 0))) * lerp(0.42, 0.62, snow);
            return float4(light, alpha);
        }

        float4 Pane(Pixel i)
        {
            float2 at = i.extra.xy;
            float which = i.extra.z, tall = 1.25, wide = 0.8;
            float3 to = normalize(i.world - _WorldSpaceCameraPos);
            float4 all = 0;
            float edge = min(min(at.y - 0.05, tall - at.y), wide - abs(at.x));
            if (_OutsideAir.z > 0)
            {
                // Down when it stands, and nearly flat when it runs. In the frame of each window, so that it turns without a jump.
                float2 way = normalize(float2(-_OutsideMove.y * 0.115 * (_OutsideMove.y > 0 ? 1 : 0), -1));
                float2 aside = float2(-way.y, way.x), from = at - float2(0, tall * 0.5);
                float2 p = float2(dot(from, way), dot(from, aside));
                float quick = lerp(0.10, 0.75, saturate(_OutsideMove.y / 16));
                float height = 0, trail = 0;
                for (int k = 0; k < (_OutsideMove.w > 0 ? 3 : 1); k++)
                {
                    float row = 0.030 + 0.017 * k, lane = floor(p.y / row + k * 0.4), pick = Hash(float2(lane, which * 7 + k));
                    float span = 0.55 + 0.7 * pick, wander = (Noise(float2(p.x * 0.35 + pick * 9, lane * 0.13)).b - 0.5) * row * 0.7;
                    float ahead = p.x / span - _OutsideMove.z * quick * (0.55 + 0.9 * pick) / span + pick * 13, step_ = floor(ahead);
                    float on = step(0.42, Hash(float2(lane + step_ * 3.7, which + k * 11)));
                    float f = frac(ahead), cross_ = abs((frac(p.y / row + k * 0.4) - 0.5) * row + wander), size = row * (0.10 + 0.13 * pick);
                    float head = length(float2((f - 0.9) * span * 0.62, cross_)) / size;
                    height += on * smoothstep(1, 0.35, head);
                    trail += on * smoothstep(0, 0.88, f) * step(f, 0.9) * smoothstep(size * 0.62, size * 0.15, cross_) * (0.45 + 0.55 * Noise(float2(p.x * 3, lane * 0.31)).a);
                }
                // Small ones that stay.
                float2 net = at / 0.017, cell = floor(net);
                float still = step(0.88, Hash(cell + which)) * smoothstep(0.24, 0.08, length(frac(net) - 0.35 - 0.3 * float2(Hash(cell + 1.7), Hash(cell + 9.2)))) * (0.4 + 0.6 * Hash(cell + 5.1));
                float3 bright = _OutsideHorizon.rgb * 3.0 + Warm * 0.035 + Bolt * FLASH * 0.22;
                float alpha = saturate(height * 0.30 + trail * 0.30 + still * 0.13);
                all = float4(bright * (0.7 + 0.6 * saturate(height)), alpha);
                // A thin film of water takes a little of everything.
                all.a = max(all.a, 0.05);
            }
            else if (_OutsideAir.y > 0)
            {
                // Snow on the sill, higher in the corner where the wind leaves it, and frost that grows from the frame.
                float heap = 0.075 + 0.085 * _OutsideAir.y * (0.35 + 0.65 * smoothstep(0.5, -0.8, at.x)) + 0.030 * (Noise(float2(at.x * 0.45 + which * 0.17, 0.3)).g - 0.5) * 2;
                float inside = smoothstep(0.006, -0.004, at.y - heap);
                float3 snow = float3(0.46, 0.52, 0.64) * (_OutsideHorizon.rgb * 2.2 + Warm * 0.105 * smoothstep(-0.02, heap, at.y) + MoonColour * _OutsideMoon.w * 0.12) * (0.82 + 0.36 * Noise(at * 2.2).a);
                float crystal = Noise(at * 1.6 + which * 0.37).a * 0.6 + Noise(at * 5.1 + which * 0.11).a * 0.4;
                float corner = length(max(float2(abs(at.x) - 0.50, abs(at.y - 0.66) - 0.30), 0)) + 0.10 * smoothstep(0.10, 0.0, edge);
                float frost = smoothstep(0.02, 0.36, corner + (crystal - 0.5) * 0.30) * (0.35 + 0.65 * crystal) * _OutsideAir.y;
                all = float4(_OutsideHorizon.rgb * 1.9 + Warm * 0.022, frost * 0.62);
                all = lerp(all, float4(snow, 1), inside);
            }
            else
            {
                // Breath of the fog on the cold edges of the glass.
                float damp = smoothstep(0.22, 0, edge + (Noise(at * 0.5 + which * 0.3).g - 0.5) * 0.18);
                all = float4(Air(to) * 1.25 + Warm * 0.006, damp * 0.42);
            }
            return all;
        }

        float4 Stone(Pixel i)
        {
            float x = i.world.x + _OutsideMove.x, y = i.world.y + 1.2;
            float row = floor(y / 0.42), across = x / 0.86 + 0.5 * fmod(row, 2) + 0.17 * Hash(row);
            float2 cell = float2(fmod(floor(across), 512), row);
            float joint = smoothstep(0.05, 0.015, min(frac(across), 1 - frac(across)) * 0.86) * Sharp(0.3);
            joint = max(joint, smoothstep(0.045, 0.012, min(frac(y / 0.42), 1 - frac(y / 0.42)) * 0.42));
            float rough = lerp(0.5, Noise(float2(x, y) / 2.3).a, Sharp(0.3)), damp = Noise(float2(x / 32, y / 9)).g;
            float tone = lerp(0.5, Hash(cell), Sharp(0.5));
            float3 colour = float3(0.30, 0.29, 0.27) * (0.62 + 0.45 * tone) * (0.65 + 0.7 * rough) * (1 - 0.45 * smoothstep(0.5, 0.8, damp)) * (1 - 0.75 * joint);
            // Two cables, and a niche for whoever works there.
            colour *= 1 - 0.8 * smoothstep(0.035, 0.02, abs(y - 2.55 - 0.04 * sin(x * 0.7))) - 0.7 * smoothstep(0.03, 0.015, abs(y - 2.75 - 0.05 * sin(x * 0.7 + 0.6)));
            float niche = abs(frac(x / 32) - 0.5) * 32;
            colour *= lerp(1, 0.12, smoothstep(0.62, 0.55, niche) * step(y, 2.3 - 0.35 * niche * niche));
            return float4(colour * 0.036, 1);
        }

        float4 Fragment(Pixel i) : SV_Target
        {
            if (_Kind == SKIN) return float4(0, 0, 0, 1);
            float4 colour = float4(0, 0, 0, 1);
            if (_Kind == MODEL)
            {
                float3 normal = normalize(i.normal);
                float3 to = i.world - _WorldSpaceCameraPos;
                if (dot(normal, to) > 0) normal = -normal;
                float2 grain = float2(i.world.x + _OutsideMove.x, i.world.z + i.world.y);
                float patchy = Noise(grain / 5).g;
                float3 base = Snowed(i.extra.rgb * (0.78 + 0.44 * patchy), i.world, i.normal.y, 0.6 + 0.8 * patchy);
                float shine = saturate(i.extra.a), pale = saturate(-i.extra.a);
                float3 lit = lerp(Lit(base, i.world, normal), i.extra.rgb * 0.46, shine);
                lit = Hazy(lit, i.world, shine);
                colour.rgb = lerp(lit, Air(normalize(to)), pale * 0.85);
            }
            else if (_Kind == GROUND) colour = Ground(i);
            else if (_Kind == HILLS) colour = Hills(i);
            else if (_Kind == WATER) colour = Water(i);
            else if (_Kind == SKY) colour.rgb = Sky(normalize(i.world - _WorldSpaceCameraPos));
            else if (_Kind == MIST) colour = Mist(i);
            else if (_Kind == HALO) colour = Halo(i);
            else if (_Kind == FALL) colour = Fall(i);
            else if (_Kind == PANE) colour = Pane(i);
            else colour = Stone(i);

            // A little grain, or the few steps between dark colours would show as bands.
            colour.rgb *= 0.97 + 0.06 * Hash(floor(i.clip.xy));
            float most = max(colour.r, max(colour.g, colour.b));
            colour.rgb *= min(1, Brightest / max(most, 0.0001));
            if (_OutsideFlat.a > 0) { colour.rgb = _OutsideFlat.rgb; most = _Kind == HALO ? 0 : 1; }
            if (_Kind == HALO)
            {
                clip(most - 0.0004);
                return colour;
            }
            clip(colour.a - 0.004);
            return float4(colour.rgb * colour.a, colour.a);
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite [_DepthWrite]

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            ENDHLSL
        }

        // Only in a tunnel, when the stone is drawn with the solid things: its black reads how far they are.
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Normals
            half4 Normals(Pixel i) : SV_Target { return half4(normalize(i.normal), 0); }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Depth
            half4 Depth(Pixel i) : SV_Target { return i.clip.z; }
            ENDHLSL
        }
    }
}
