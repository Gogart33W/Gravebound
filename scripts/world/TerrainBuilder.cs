using System;
using System.Collections.Generic;
using Godot;

namespace Gravebound.World;

[GlobalClass]
public partial class TerrainBuilder : Node3D
{
    public const float WorldWidth = 520.0f;
    public const float WorldDepth = 360.0f;
    public const float HalfWidth = WorldWidth * 0.5f;   // 260
    public const float HalfDepth = WorldDepth * 0.5f;   // 180
    public const float GridStep = 1.25f;
    public const int QuadsX = 416;
    public const int QuadsZ = 288;

    public float GetHeightAt(float x, float z) => SampleHeight(x, z);
    public ArrayMesh CreateTerrainMesh() => BuildTerrainMesh();
    public ConcavePolygonShape3D CreateTerrainShape(ArrayMesh mesh) => mesh.CreateTrimeshShape();
    public ArrayMesh CreateWaterMesh() => BuildWaterMesh();

    private readonly struct PlateauSpec
    {
        public readonly float X;
        public readonly float Z;
        public readonly float InnerRadius;
        public readonly float OuterRadius;
        public readonly float Height;

        public PlateauSpec(float x, float z, float innerRadius, float outerRadius, float height)
        {
            X = x;
            Z = z;
            InnerRadius = innerRadius;
            OuterRadius = outerRadius;
            Height = height;
        }
    }

    private readonly struct BridgeheadSpec
    {
        public readonly float X;
        public readonly float Z;
        public readonly float InnerRadius;
        public readonly float OuterRadius;
        public readonly float Height;

        public BridgeheadSpec(float x, float z, float innerRadius, float outerRadius, float height)
        {
            X = x;
            Z = z;
            InnerRadius = innerRadius;
            OuterRadius = outerRadius;
            Height = height;
        }
    }

    // Stabilize all 6 bridge approach banks after river/creek carving so full bridge width
    // meets flat, continuous terrain with zero riverbank collapse or approach troughs.
    private static readonly BridgeheadSpec[] Bridgeheads =
    {
        // StoneBridge_West (center (10,22), rot_y=+90deg: W=(-7.5,22.0), E=(27.5,22.0))
        new(-7.5f, 22.0f, 5.6f, 9.0f, 0.56f),
        new(27.5f, 22.0f, 5.6f, 9.0f, 0.56f),
        // StoneBridge_South (center (52,58), rot_y=-24deg: N=(58.7,42.9), S=(45.3,73.1))
        new(58.7f, 42.9f, 5.6f, 9.0f, 0.68f),
        new(45.3f, 73.1f, 5.6f, 9.0f, 0.68f),
        // StoneBridge_AshgravesFord (center (-92,92): W=(-101.7,88.1), E=(-82.3,95.9))
        new(-101.7f, 88.1f, 4.4f, 7.8f, 0.32f),
        new(-82.3f, 95.9f, 4.4f, 7.8f, 0.32f),
    };

    private static readonly Vector2[] MainRiverPoints =
    {
        new(-62.0f, -180.0f),
        new(-60.0f, -175.0f),
        new(-42.0f, -110.0f),
        new(-20.0f, -45.0f),
        new(10.0f, 22.0f),
        new(52.0f, 58.0f),
        new(108.0f, 66.0f),
        new(145.0f, 145.0f),
        new(152.0f, 180.0f)
    };

    private static readonly Vector2[] CreekPoints =
    {
        new(-102.0f, 48.0f),
        new(-92.0f, 92.0f),
        new(-78.0f, 145.0f),
        new(-72.0f, 180.0f)
    };

    private static readonly Vector2[][] RoadPolylines =
    {
        // Primary West-to-East route: Awakening -> Abbey -> Ford -> Watchtower -> West Bridge -> Oakhaven
        new[]
        {
            new Vector2(-198.0f, 118.0f),
            new Vector2(-172.0f, 98.0f),
            new Vector2(-136.0f, 82.0f),
            new Vector2(-112.0f, 98.0f),
            new Vector2(-92.0f, 92.0f),
            new Vector2(-81.0f, 96.4f),
            new Vector2(-72.0f, 54.0f),
            new Vector2(-42.0f, 22.0f),
            new Vector2(10.0f, 22.0f),
            new Vector2(26.8f, 22.0f),
            new Vector2(40.0f, 12.0f),
            new Vector2(64.0f, 0.0f)
        },
        // Abbey to NW Forgotten Crypts
        new[]
        {
            new Vector2(-136.0f, 82.0f),
            new Vector2(-162.0f, 68.0f),
            new Vector2(-185.0f, 52.0f)
        },
        // Awakening to SE Cemetery Grove to Abbey
        new[]
        {
            new Vector2(-198.0f, 118.0f),
            new Vector2(-168.0f, 130.0f),
            new Vector2(-132.0f, 132.0f),
            new Vector2(-128.0f, 104.0f),
            new Vector2(-136.0f, 82.0f)
        },
        // Oakhaven South Postern -> South Bridge -> Standing Stones -> Catacombs Entrance
        new[]
        {
            new Vector2(72.0f, 4.0f),
            new Vector2(68.0f, 30.0f),
            new Vector2(52.0f, 58.0f),
            new Vector2(36.0f, 88.0f),
            new Vector2(10.0f, 106.0f),
            new Vector2(28.0f, 136.0f)
        },
        // Oakhaven NE Gate -> Camp Huts -> Ravine -> Watch-Post -> Switchback -> Necropolis Citadel
        new[]
        {
            new Vector2(82.0f, -14.0f),
            new Vector2(104.0f, -34.0f),
            new Vector2(126.0f, -52.0f),
            new Vector2(148.0f, -74.0f),
            new Vector2(172.0f, -92.0f),
            new Vector2(192.0f, -112.0f),
            new Vector2(210.0f, -136.0f)
        },
        // Deadwood Watchtower -> Deadwood Hunter Camp / Ruined Glade (off-road exploration route)
        new[]
        {
            new Vector2(-42.0f, 22.0f),
            new Vector2(-64.0f, 6.0f),
            new Vector2(-86.0f, -12.0f)
        }
    };

    private static readonly PlateauSpec[] Plateaus =
    {
        // Ashgraves landmarks
        new(-198.0f, 118.0f, 14.0f, 26.0f, 0.30f),  // HeroSpawn Clearing
        new(-210.0f, 102.0f, 8.0f, 16.0f, 0.40f),   // LorePedestal_1
        new(-172.0f, 98.0f, 10.0f, 18.0f, 0.40f),   // obelisk_ashgraves
        new(-136.0f, 82.0f, 13.0f, 23.0f, 0.50f),   // Ruined Abbey
        new(-185.0f, 52.0f, 12.0f, 22.0f, 0.80f),   // NW Forgotten Crypts
        new(-132.0f, 132.0f, 12.0f, 22.0f, 0.40f),  // SE Old Cemetery Grove
        // Deadwood Road & Ruined Glade
        new(-72.0f, 54.0f, 8.0f, 16.0f, 0.50f),     // Roadside Shrine
        new(-42.0f, 18.0f, 12.0f, 22.0f, 0.60f),    // Roadside Watchtower
        new(-86.0f, -12.0f, 13.0f, 23.0f, 0.50f),   // Deadwood Hunter Camp / Ruined Glade
        // Oakhaven Bastion (large raised plateau)
        new(74.0f, -6.0f, 34.0f, 48.0f, 1.00f),
        // Catacombs Foothills
        new(36.0f, 88.0f, 10.0f, 20.0f, 1.20f),     // Standing Stones Wayshrine
        new(10.0f, 106.0f, 9.0f, 19.0f, 1.60f),     // Foothill Switchback
        new(28.0f, 131.0f, 12.0f, 24.0f, 2.20f),    // Catacombs Entrance + SpawnFromCatacombs
        // Obsidian Ridge
        new(126.0f, -52.0f, 10.0f, 20.0f, 1.40f),   // Camp Huts
        new(148.0f, -74.0f, 9.0f, 19.0f, 2.40f),    // Ravine Pass
        new(172.0f, -92.0f, 10.0f, 20.0f, 4.00f),   // Ruined Watch-Post
        new(192.0f, -112.0f, 10.0f, 20.0f, 5.50f),  // Volcanic Switchback
        new(207.0f, -132.0f, 13.0f, 26.0f, 6.50f),  // Necropolis Citadel Gate + SpawnFromNecropolis
        // Future-act distant watchtower / bridge framing
        new(-72.0f, -108.0f, 8.0f, 16.0f, 1.00f),
        new(-145.0f, -115.0f, 9.0f, 18.0f, 5.00f)
    };

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / (edge1 - edge0), 0.0f, 1.0f);
        return t * t * (3.0f - 2.0f * t);
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b, out float segT)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 0.0001f)
        {
            segT = 0.0f;
            return p.DistanceTo(a);
        }
        segT = Mathf.Clamp((p - a).Dot(ab) / lenSq, 0.0f, 1.0f);
        Vector2 proj = a + ab * segT;
        return p.DistanceTo(proj);
    }

    private static float DistanceToPolyline(Vector2 p, Vector2[] poly)
    {
        float minD = float.MaxValue;
        for (int i = 0; i < poly.Length - 1; i++)
        {
            float d = DistanceToSegment(p, poly[i], poly[i + 1], out _);
            if (d < minD) minD = d;
        }
        return minD;
    }

    private static float NearestRoadDistanceAndHeight(Vector2 p, out float roadHeight)
    {
        float minD = float.MaxValue;
        roadHeight = 0.5f;

        // Height profiles along road vertices matching plateaus
        for (int r = 0; r < RoadPolylines.Length; r++)
        {
            Vector2[] poly = RoadPolylines[r];
            for (int i = 0; i < poly.Length - 1; i++)
            {
                float d = DistanceToSegment(p, poly[i], poly[i + 1], out float t);
                if (d < minD)
                {
                    minD = d;
                    float hA = GetEndpointBaseHeight(poly[i]);
                    float hB = GetEndpointBaseHeight(poly[i + 1]);
                    roadHeight = Mathf.Lerp(hA, hB, t);
                }
            }
        }

        return minD;
    }

    private static float GetEndpointBaseHeight(Vector2 pt)
    {
        // Match key elevation milestones along the road network
        if (pt.X > 198.0f && pt.Y < -120.0f) return 6.5f;
        if (pt.X > 185.0f && pt.Y < -100.0f) return 5.5f;
        if (pt.X > 165.0f && pt.Y < -82.0f) return 4.0f;
        if (pt.X > 140.0f && pt.Y < -64.0f) return 2.4f;
        if (pt.X > 118.0f && pt.Y < -44.0f) return 1.4f;
        if (pt.X > 95.0f && pt.Y < -25.0f) return 1.0f;
        if (pt.X > 32.0f && pt.X < 105.0f && pt.Y > -38.0f && pt.Y < 35.0f) return 1.0f;
        if (pt.X > 45.0f && pt.X < 60.0f && pt.Y > 50.0f && pt.Y < 68.0f) return 0.65f; // South bridge approach
        if (pt.X > 28.0f && pt.X < 44.0f && pt.Y > 80.0f && pt.Y < 96.0f) return 1.2f;
        if (pt.X > 0.0f && pt.X < 20.0f && pt.Y > 98.0f && pt.Y < 114.0f) return 1.6f;
        if (pt.X > 18.0f && pt.X < 38.0f && pt.Y > 125.0f) return 2.2f;
        if (pt.X > 2.0f && pt.X < 30.0f && pt.Y > 14.0f && pt.Y < 30.0f) return 0.60f;  // West bridge approach
        if (pt.X < -30.0f && pt.X > -55.0f && pt.Y > 10.0f && pt.Y < 35.0f) return 0.60f;
        if (pt.X < -55.0f && pt.X > -98.0f && pt.Y > -22.0f && pt.Y < 18.0f) return 0.50f; // Deadwood Glade side road
        if (pt.X < -60.0f && pt.X > -85.0f && pt.Y > 42.0f && pt.Y < 66.0f) return 0.50f;
        if (pt.X < -78.0f && pt.X > -102.0f && pt.Y > 82.0f && pt.Y < 102.0f) return 0.30f; // Ford approach
        if (pt.X < -175.0f && pt.Y < 65.0f) return 0.80f;
        if (pt.X < -125.0f && pt.Y < 95.0f) return 0.50f;
        return 0.35f;
    }

    public static float SampleHeight(float x, float z)
    {
        Vector2 p = new(x, z);

        // 1. Subtle rolling macro landscape
        float hill = Mathf.Sin(x * 0.022f) * Mathf.Cos(z * 0.026f) * 0.95f
                   + Mathf.Sin((x + z) * 0.045f) * 0.38f;
        float h = 0.45f + hill;

        // 2. Broad biome elevation trends matching Game_map.jpg
        float nwMask = 0.0f;
        if (x < -45.0f && z < -35.0f)
        {
            nwMask = SmoothStep(-45.0f, -120.0f, x) * SmoothStep(-35.0f, -110.0f, z);
            float crags = (Mathf.Sin(x * 0.06f) * Mathf.Cos(z * 0.06f) + 1.0f) * 2.4f;
            h += nwMask * (3.2f + crags);
        }

        float neMask = 0.0f;
        if (x > 95.0f && z < -15.0f)
        {
            neMask = SmoothStep(95.0f, 225.0f, x) * SmoothStep(-15.0f, -150.0f, z);
            h += neMask * 6.4f;
        }

        float shMask = 0.0f;
        if (x > -60.0f && x < 105.0f && z > 70.0f)
        {
            shMask = SmoothStep(70.0f, 150.0f, z) * (1.0f - SmoothStep(70.0f, 120.0f, Mathf.Abs(x - 25.0f)));
            h += shMask * 2.1f;
        }

        float rotMask = 0.0f;
        if (x > 92.0f && z > 54.0f)
        {
            rotMask = SmoothStep(92.0f, 130.0f, x) * SmoothStep(54.0f, 92.0f, z);
            h = Mathf.Lerp(h, -0.78f + Mathf.Sin(x * 0.08f) * 0.14f, rotMask);
        }

        float roadDist = NearestRoadDistanceAndHeight(p, out float roadH);
        float riverDist = DistanceToPolyline(p, MainRiverPoints);
        float creekDist = DistanceToPolyline(p, CreekPoints);

        float plateauMask = 0.0f;
        float plateauCoreMask = 0.0f;
        for (int i = 0; i < Plateaus.Length; i++)
        {
            ref readonly PlateauSpec pl = ref Plateaus[i];
            float d = p.DistanceTo(new Vector2(pl.X, pl.Z));
            if (d < pl.OuterRadius + 2.0f)
            {
                plateauMask = Mathf.Max(plateauMask, 1.0f - SmoothStep(pl.InnerRadius, pl.OuterRadius + 2.0f, d));
                plateauCoreMask = Mathf.Max(plateauCoreMask, 1.0f - SmoothStep(pl.InnerRadius * 0.55f, pl.InnerRadius, d));
            }
        }

        float bridgeSuppress = 0.0f;
        for (int i = 0; i < Bridgeheads.Length; i++)
        {
            ref readonly BridgeheadSpec bh = ref Bridgeheads[i];
            float d = p.DistanceTo(new Vector2(bh.X, bh.Z));
            if (d < bh.OuterRadius + 4.0f)
            {
                bridgeSuppress = Mathf.Max(bridgeSuppress, 1.0f - SmoothStep(bh.InnerRadius, bh.OuterRadius + 4.0f, d));
            }
        }

        float hubSuppress = 1.0f - SmoothStep(30.0f, 36.0f, p.DistanceTo(new Vector2(74.0f, -6.0f)));

        // 2b. Terraced rocky escarpments outside roads, plateaus, bridgeheads, and Rotmire
        float offRoadMask = SmoothStep(6.0f, 13.0f, roadDist);
        float offRiverMask = SmoothStep(8.5f, 13.5f, riverDist) * SmoothStep(5.0f, 8.5f, creekDist);
        float escMask = offRoadMask * (1.0f - plateauMask) * (1.0f - bridgeSuppress) * (1.0f - rotMask) * (1.0f - hubSuppress) * offRiverMask;
        if (escMask > 0.001f)
        {
            float ridgeWave = Mathf.Sin(x * 0.052f + Mathf.Cos(z * 0.046f) * 1.3f);
            float ridge = 1.0f - Mathf.Abs(ridgeWave);
            float scaled = ridge * 3.0f;
            float frac = scaled - Mathf.Floor(scaled);
            float terrace = (Mathf.Floor(scaled) + SmoothStep(0.15f, 0.55f, frac)) / 3.0f;
            float escAmp = 1.45f + nwMask * 2.4f + neMask * 2.8f + shMask * 1.4f;
            h += terrace * escAmp * escMask;
        }

        // 3. Smooth road corridors with 0.12m road rut & 0.10m grassy verge shoulders
        if (roadDist < 12.0f)
        {
            float roadBlend = 1.0f - SmoothStep(3.2f, 12.0f, roadDist);
            h = Mathf.Lerp(h, roadH, roadBlend * 0.92f);

            float rutMask = 1.0f - SmoothStep(1.4f, 3.2f, roadDist);
            float vergeShoulder = 0.0f;
            if (roadDist >= 3.0f && roadDist <= 5.8f)
            {
                float vergeT = Mathf.Clamp((roadDist - 3.0f) / 2.8f, 0.0f, 1.0f);
                vergeShoulder = Mathf.Sin(vergeT * Mathf.Pi) * 0.10f;
            }
            float roadDetailSuppress = (1.0f - hubSuppress) * (1.0f - bridgeSuppress) * (1.0f - plateauCoreMask * 0.85f) * (1.0f - rotMask);
            h += (vergeShoulder - 0.12f * rutMask) * roadDetailSuppress;
        }

        // 4. Flat landmark & combat plateaus
        for (int i = 0; i < Plateaus.Length; i++)
        {
            ref readonly PlateauSpec pl = ref Plateaus[i];
            float d = p.DistanceTo(new Vector2(pl.X, pl.Z));
            if (d < pl.OuterRadius)
            {
                float w = 1.0f - SmoothStep(pl.InnerRadius, pl.OuterRadius, d);
                h = Mathf.Lerp(h, pl.Height, w);
            }
        }

        // 5. Carve Main River & Ashgraves Creek channels with sharper 25-35 deg rocky embankments
        if (riverDist < 10.2f)
        {
            float carve = 1.0f - SmoothStep(5.8f, 9.6f, riverDist);
            float bedY = -1.42f + Mathf.Sin(x * 0.18f + z * 0.14f) * 0.08f;
            h = Mathf.Lerp(h, bedY, carve);
        }

        if (creekDist < 6.0f)
        {
            float carve = 1.0f - SmoothStep(2.6f, 5.4f, creekDist);
            float bedY = -0.85f;
            h = Mathf.Lerp(h, bedY, carve);
        }

        // 5b. Stabilize bridgehead banks so full bridge width meets level approach terrain
        for (int i = 0; i < Bridgeheads.Length; i++)
        {
            ref readonly BridgeheadSpec bh = ref Bridgeheads[i];
            float d = p.DistanceTo(new Vector2(bh.X, bh.Z));
            if (d < bh.OuterRadius)
            {
                float w = 1.0f - SmoothStep(bh.InnerRadius, bh.OuterRadius, d);
                h = Mathf.Lerp(h, bh.Height, w);
            }
        }

        // 6. Outer world cliff rim (X near +-260, Z near +-180)
        float edgeX = Mathf.Max(0.0f, Mathf.Abs(x) - (HalfWidth - 18.0f)) / 18.0f;
        float edgeZ = Mathf.Max(0.0f, Mathf.Abs(z) - (HalfDepth - 16.0f)) / 16.0f;
        float rimT = Mathf.Clamp(Mathf.Max(edgeX, edgeZ), 0.0f, 1.0f);
        if (rimT > 0.0f)
        {
            float rimSmooth = rimT * rimT * (3.0f - 2.0f * rimT);
            float rimNoise = 1.2f * Mathf.Sin(x * 0.11f) * Mathf.Cos(z * 0.11f);
            // Keep river outlet/inlet notched lower so river flows cleanly under the rim
            float waterMask = Mathf.Min(riverDist, creekDist) < 10.0f ? 0.25f : 1.0f;
            h += rimSmooth * (15.5f + rimNoise) * waterMask;
        }

        return h;
    }

    public static Color SampleSplat(float x, float z, float y)
    {
        Vector2 p = new(x, z);

        // R = road/cobble (roads max 0.85 for cobble+mud ruts, Oakhaven courtyard 1.0 for full cobble paving)
        float roadDist = NearestRoadDistanceAndHeight(p, out _);
        float roadW = (1.0f - SmoothStep(2.4f, 5.2f, roadDist)) * 0.85f;

        // Oakhaven courtyard cobble boost
        float hubDist = p.DistanceTo(new Vector2(74.0f, -6.0f));
        float hubCobble = 1.0f - SmoothStep(25.0f, 33.0f, hubDist);
        roadW = Mathf.Max(roadW, hubCobble);

        // Moss/forest floor: Deadwood Forest, Whispering Woods, Rotmire, Oakhaven grassy verge
        float deadwoodW = 1.0f - SmoothStep(38.0f, 68.0f, p.DistanceTo(new Vector2(-78.0f, -4.0f)));
        float nwForestW = SmoothStep(-45.0f, -95.0f, x) * SmoothStep(-30.0f, -75.0f, z);
        float rotmireW = SmoothStep(96.0f, 130.0f, x) * SmoothStep(56.0f, 92.0f, z);
        float groveW = (1.0f - SmoothStep(18.0f, 38.0f, p.DistanceTo(new Vector2(-132.0f, 132.0f)))) * 0.45f;
        float mossW = Mathf.Clamp(Mathf.Max(Mathf.Max(deadwoodW, nwForestW), Mathf.Max(rotmireW, groveW)), 0.0f, 1.0f);

        // Volcanic ash/obsidian: Obsidian Ridge NE (starts transitioning before ObsidianPassGate at x=116, z=-43)
        float volcMask = SmoothStep(98.0f, 148.0f, x) * SmoothStep(-18.0f, -72.0f, z);
        float volcW = Mathf.Clamp(volcMask, 0.0f, 1.0f);
        mossW *= (1.0f - volcW);

        // Riverbank gravel/sand near water
        float waterDist = Mathf.Min(DistanceToPolyline(p, MainRiverPoints), DistanceToPolyline(p, CreekPoints));
        float bankW = 1.0f - SmoothStep(6.0f, 12.5f, waterDist);
        if (y < 0.05f)
        {
            bankW = Mathf.Max(bankW, 0.75f);
        }

        // Suppress moss/ash directly on roads
        mossW *= (1.0f - roadW * 0.85f);
        volcW *= (1.0f - roadW * 0.65f);

        return new Color(
            Mathf.Clamp(roadW, 0.0f, 1.0f),
            Mathf.Clamp(mossW, 0.0f, 1.0f),
            Mathf.Clamp(volcW, 0.0f, 1.0f),
            Mathf.Clamp(bankW, 0.0f, 1.0f));
    }

    public static ArrayMesh BuildTerrainMesh()
    {
        int vertsX = QuadsX + 1;
        int vertsZ = QuadsZ + 1;
        int vertCount = vertsX * vertsZ;

        var positions = new Vector3[vertCount];
        var normals = new Vector3[vertCount];
        var colors = new Color[vertCount];
        var uvs = new Vector2[vertCount];

        for (int gz = 0; gz < vertsZ; gz++)
        {
            float z = -HalfDepth + gz * GridStep;
            for (int gx = 0; gx < vertsX; gx++)
            {
                float x = -HalfWidth + gx * GridStep;
                float y = SampleHeight(x, z);
                int idx = gz * vertsX + gx;

                positions[idx] = new Vector3(x, y, z);
                colors[idx] = SampleSplat(x, z, y);
                uvs[idx] = new Vector2(gx / (float)QuadsX, gz / (float)QuadsZ);
            }
        }

        // Central finite-difference smooth vertex normals
        for (int gz = 0; gz < vertsZ; gz++)
        {
            int gzPrev = Mathf.Max(0, gz - 1);
            int gzNext = Mathf.Min(vertsZ - 1, gz + 1);
            for (int gx = 0; gx < vertsX; gx++)
            {
                int gxPrev = Mathf.Max(0, gx - 1);
                int gxNext = Mathf.Min(vertsX - 1, gx + 1);
                int idx = gz * vertsX + gx;

                float hL = positions[gz * vertsX + gxPrev].Y;
                float hR = positions[gz * vertsX + gxNext].Y;
                float hD = positions[gzPrev * vertsX + gx].Y;
                float hU = positions[gzNext * vertsX + gx].Y;

                float dx = (gxNext - gxPrev) * GridStep;
                float dz = (gzNext - gzPrev) * GridStep;
                Vector3 n = new Vector3((hL - hR) / Mathf.Max(0.01f, dx), 1.0f, (hD - hU) / Mathf.Max(0.01f, dz)).Normalized();
                normals[idx] = n;
            }
        }

        var indices = new int[QuadsX * QuadsZ * 6];
        int k = 0;
        for (int gz = 0; gz < QuadsZ; gz++)
        {
            for (int gx = 0; gx < QuadsX; gx++)
            {
                int v00 = gz * vertsX + gx;
                int v10 = v00 + 1;
                int v01 = (gz + 1) * vertsX + gx;
                int v11 = v01 + 1;

                // Counter-clockwise upward-facing winding in Godot (+Y up)
                indices[k++] = v00;
                indices[k++] = v10;
                indices[k++] = v01;

                indices[k++] = v10;
                indices[k++] = v11;
                indices[k++] = v01;
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = positions;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    public static ArrayMesh BuildWaterMesh()
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var indices = new List<int>();

        AppendRibbon(MainRiverPoints, halfWidth: 9.2f, waterY: -0.45f, subdivideStep: 4.0f, taperStart: false, verts, normals, uvs, indices);
        AppendRibbon(CreekPoints, halfWidth: 5.2f, waterY: -0.35f, subdivideStep: 4.0f, taperStart: true, verts, normals, uvs, indices);

        // Shallow Rotmire marsh water sheet in SE corner (2.0m subdivided grid)
        int baseIdx = verts.Count;
        const float rotMinX = 108.0f;
        const float rotMaxX = 242.0f;
        const float rotMinZ = 76.0f;
        const float rotMaxZ = 166.0f;
        const float rotY = -0.52f;
        const int rotCols = 67;
        const int rotRows = 45;
        for (int rz = 0; rz <= rotRows; rz++)
        {
            float tz = rz / (float)rotRows;
            float wz = Mathf.Lerp(rotMinZ, rotMaxZ, tz);
            for (int rx = 0; rx <= rotCols; rx++)
            {
                float tx = rx / (float)rotCols;
                float wx = Mathf.Lerp(rotMinX, rotMaxX, tx);
                verts.Add(new Vector3(wx, rotY, wz));
                normals.Add(Vector3.Up);
                uvs.Add(new Vector2(tx, tz));
            }
        }
        int rotStride = rotCols + 1;
        for (int rz = 0; rz < rotRows; rz++)
        {
            for (int rx = 0; rx < rotCols; rx++)
            {
                int v00 = baseIdx + rz * rotStride + rx;
                int v10 = v00 + 1;
                int v01 = v00 + rotStride;
                int v11 = v01 + 1;
                indices.Add(v00);
                indices.Add(v10);
                indices.Add(v01);
                indices.Add(v10);
                indices.Add(v11);
                indices.Add(v01);
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static void AppendRibbon(
        Vector2[] polyline,
        float halfWidth,
        float waterY,
        float subdivideStep,
        bool taperStart,
        List<Vector3> verts,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<int> indices)
    {
        var samples = new List<Vector2>();
        for (int i = 0; i < polyline.Length - 1; i++)
        {
            Vector2 a = polyline[i];
            Vector2 b = polyline[i + 1];
            float segLen = a.DistanceTo(b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(segLen / subdivideStep));
            for (int s = 0; s < steps; s++)
            {
                samples.Add(a.Lerp(b, s / (float)steps));
            }
        }
        samples.Add(polyline[^1]);

        int startIndex = verts.Count;
        float accumLen = 0.0f;
        for (int i = 0; i < samples.Count; i++)
        {
            if (i > 0)
            {
                accumLen += samples[i].DistanceTo(samples[i - 1]);
            }

            Vector2 prev = samples[Mathf.Max(0, i - 1)];
            Vector2 next = samples[Mathf.Min(samples.Count - 1, i + 1)];
            Vector2 tangent = (next - prev).Normalized();
            Vector2 right = new(-tangent.Y, tangent.X);

            float effectiveHalfWidth = halfWidth;
            float sampleY = waterY;
            if (taperStart && accumLen < 12.0f)
            {
                float wT = SmoothStep(0.0f, 12.0f, accumLen);
                effectiveHalfWidth = halfWidth * Mathf.Lerp(0.14f, 1.0f, wT);
                float yT = SmoothStep(0.0f, 7.5f, accumLen);
                sampleY = Mathf.Lerp(waterY - 0.65f, waterY, yT);
            }

            Vector2 pL = samples[i] - right * effectiveHalfWidth;
            Vector2 pR = samples[i] + right * effectiveHalfWidth;

            verts.Add(new Vector3(pL.X, sampleY, pL.Y));
            verts.Add(new Vector3(pR.X, sampleY, pR.Y));
            normals.Add(Vector3.Up);
            normals.Add(Vector3.Up);
            uvs.Add(new Vector2(0.0f, accumLen * 0.05f));
            uvs.Add(new Vector2(1.0f, accumLen * 0.05f));
        }

        for (int i = 0; i < samples.Count - 1; i++)
        {
            int l0 = startIndex + i * 2;
            int r0 = l0 + 1;
            int l1 = l0 + 2;
            int r1 = l0 + 3;

            indices.Add(l0);
            indices.Add(r0);
            indices.Add(l1);

            indices.Add(r0);
            indices.Add(r1);
            indices.Add(l1);
        }
    }
}
