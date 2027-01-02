using System;
using System.Collections.Generic;
using Godot;

namespace Gravebound.World;

[GlobalClass]
public partial class TerrainBuilder : Node3D
{
    public const float WorldWidth = 1080.0f;
    public const float WorldDepth = 720.0f;
    public const float HalfWidth = WorldWidth * 0.5f;   // 540.0
    public const float HalfDepth = WorldDepth * 0.5f;   // 360.0
    public const float GridStep = 1.5f;
    public const int QuadsX = 720;
    public const int QuadsZ = 480;

    public const float TileSize = 180.0f;
    public const int TileQuads = 120;
    public const int MeshTilesX = 6;
    public const int MeshTilesZ = 4;

    public const float ChunkSize = 360.0f;
    public const int ChunkQuads = 240;
    public const int CollisionChunksX = 3;
    public const int CollisionChunksZ = 2;
    public const float NavBorderSize = 4.0f; // 8 * CellSize (0.5f)

    public enum RoadTier
    {
        MainRoad = 1,       // 3.8 m core (half 1.90 m), 5.4 m skirt, v_splat.r in [0.62, 0.76]
        SecondaryTrail = 2, // 2.4 m core (half 1.20 m), 3.4 m skirt, v_splat.r in [0.40, 0.58]
        Footpath = 3        // 1.4 m core (half 0.70 m), 1.95 m skirt, v_splat.r in [0.18, 0.34]
    }

    public readonly struct RoadPolylineSpec
    {
        public readonly string Id;
        public readonly RoadTier Tier;
        public readonly Vector2[] Points;

        public RoadPolylineSpec(string id, RoadTier tier, Vector2[] points)
        {
            Id = id;
            Tier = tier;
            Points = points;
        }
    }

    public float GetHeightAt(float x, float z) => SampleHeight(x, z);
    public float GetRoadDistance(float x, float z) => EvaluateRoads(new Vector2(x, z), out _, out _, out _, out _);

    // 100% Backward-Compatible for scene_validator_lib.gd
    public Godot.Collections.Array GetRoadPolylines()
    {
        var result = new Godot.Collections.Array();
        for (int i = 0; i < RoadPolylineSpecs.Length; i++)
        {
            var pts = new Godot.Collections.Array();
            Vector2[] src = RoadPolylineSpecs[i].Points;
            for (int j = 0; j < src.Length; j++)
            {
                pts.Add(src[j]);
            }
            result.Add(pts);
        }
        return result;
    }

    public Godot.Collections.Array GetRoadPolylineSpecs()
    {
        var result = new Godot.Collections.Array();
        for (int i = 0; i < RoadPolylineSpecs.Length; i++)
        {
            ref readonly RoadPolylineSpec spec = ref RoadPolylineSpecs[i];
            var pts = new Godot.Collections.Array();
            for (int j = 0; j < spec.Points.Length; j++)
            {
                pts.Add(spec.Points[j]);
            }
            result.Add(new Godot.Collections.Dictionary
            {
                ["id"] = spec.Id,
                ["tier"] = (int)spec.Tier,
                ["points"] = pts
            });
        }
        return result;
    }

    public ArrayMesh CreateTerrainMesh() => BuildTerrainMesh();
    public ArrayMesh[] CreateTerrainTileMeshes() => BuildTerrainTileMeshes();
    public ConcavePolygonShape3D CreateTerrainShape(ArrayMesh mesh) => mesh.CreateTrimeshShape();
    public ConcavePolygonShape3D[] CreateTerrainCollisionChunks() => BuildTerrainCollisionChunks();
    public ArrayMesh CreateWaterMesh() => BuildWaterMesh();

    public static Aabb GetNavChunkBakingAabb(int cx, int cz)
    {
        float x0 = -HalfWidth + cx * ChunkSize;
        float z0 = -HalfDepth + cz * ChunkSize;
        return new Aabb(
            new Vector3(x0 - NavBorderSize, -32.0f, z0 - NavBorderSize),
            new Vector3(ChunkSize + 2.0f * NavBorderSize, 128.0f, ChunkSize + 2.0f * NavBorderSize)
        );
    }

    private readonly struct TerraceShelfSpec
    {
        public readonly Vector2 Center;
        public readonly Vector2 FrontDir;    // Normalized: points downhill / toward approach trail
        public readonly float HalfWidth;     // Cross-slope flat half-width
        public readonly float FrontLength;   // Downhill flat reach
        public readonly float BackLength;    // Uphill flat reach
        public readonly float SkirtFront;    // Gentle downhill blend (12..22 m, <= 15 deg)
        public readonly float SkirtSide;     // Side blend (9..14 m)
        public readonly float SkirtBack;     // Steep uphill scarp (5.5..9 m, 35..55 deg)
        public readonly float Elevation;

        public TerraceShelfSpec(
            Vector2 center,
            Vector2 frontDir,
            float halfW,
            float frontL,
            float backL,
            float skirtFront,
            float skirtSide,
            float skirtBack,
            float elevation)
        {
            Center = center;
            FrontDir = frontDir.LengthSquared() > 0.0001f ? frontDir.Normalized() : Vector2.Down;
            HalfWidth = halfW;
            FrontLength = frontL;
            BackLength = backL;
            SkirtFront = skirtFront;
            SkirtSide = skirtSide;
            SkirtBack = skirtBack;
            Elevation = elevation;
        }
    }

    private readonly struct CompoundPadSpec
    {
        public readonly Vector2 Center;
        public readonly Vector2 AxisX;
        public readonly float HalfExtentX;
        public readonly float HalfExtentZ;
        public readonly float Skirt;
        public readonly float Elevation;

        public CompoundPadSpec(
            Vector2 center,
            Vector2 axisX,
            float halfExtentX,
            float halfExtentZ,
            float skirt,
            float elevation)
        {
            Center = center;
            AxisX = axisX.LengthSquared() > 0.0001f ? axisX.Normalized() : Vector2.Right;
            HalfExtentX = halfExtentX;
            HalfExtentZ = halfExtentZ;
            Skirt = skirt;
            Elevation = elevation;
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

    // Stabilize all 10 bridge approach banks across the 5 river/creek crossings
    private static readonly BridgeheadSpec[] Bridgeheads =
    {
        // 1. Creek Bridge (WoodenStoneBridge14 at (-100, 106), crossing dir = (0.9734, -0.2290))
        new(-110.2f, 108.4f, 4.5f, 8.0f, 0.40f),
        new(-89.8f, 103.6f, 4.5f, 8.0f, 0.40f),
        // 2. Main River Stone Bridge (WoodenStoneBridge24 at (102, 34), E-W along Z=34)
        new(84.5f, 34.0f, 5.6f, 9.0f, 0.65f),
        new(119.5f, 34.0f, 5.6f, 9.0f, 0.65f),
        // 3. Oakhaven SE Stone Bridge (WoodenStoneBridge14 at (228, 62) over EastRiverPoints)
        new(221.2f, 54.0f, 4.6f, 8.0f, 0.75f),
        new(234.8f, 70.0f, 4.6f, 8.0f, 0.75f),
        // 4. SW Foothills Crossing (WoodenStoneBridge24 centered at (138, 78) over MainRiverPoints)
        new(152.4f, 68.0f, 5.6f, 9.0f, 0.65f),
        new(123.6f, 88.0f, 5.6f, 9.0f, 0.65f),
        // 5. Highland Gorge Bridge (WoodenStoneBridge24 at (54, -46), E-W along Z=-46, south of CragpassWardGate)
        new(36.5f, -46.0f, 5.6f, 9.0f, 1.20f),
        new(71.5f, -46.0f, 5.6f, 9.0f, 1.20f),
    };

    private static readonly Vector2 HighlandTarnCenter = new(-120.0f, -210.0f);
    private const float HighlandTarnRadius = 24.0f;
    private const float HighlandTarnWaterY = 11.20f;
    private static readonly Vector2 TimberFordCenter = new(-138.0f, -118.0f);

    private static readonly Vector2[] MainRiverPoints =
    {
        new(-44.0f, -360.0f),
        new(-36.0f, -305.0f),
        new(-28.0f, -250.0f),
        new(-8.0f, -205.0f),
        new(-22.0f, -162.0f),
        new(18.0f, -124.0f),
        new(44.0f, -96.0f),
        new(50.0f, -64.0f),
        new(54.0f, -46.0f),   // HighlandGorgeBridge (E-W bridge -> N-S river tangent)
        new(56.0f, -30.0f),
        new(76.0f, -24.0f),
        new(100.0f, 12.0f),
        new(102.0f, 34.0f),   // MainRiverBridge_West
        new(108.0f, 48.0f),
        new(124.0f, 58.0f),
        new(138.0f, 78.0f),   // SWFoothillsCrossing_South
        new(154.0f, 98.0f),
        new(184.0f, 106.0f),
        new(212.0f, 108.0f),  // Confluence with EastRiver
        new(236.0f, 138.0f),
        new(224.0f, 178.0f),
        new(268.0f, 214.0f),
        new(310.0f, 250.0f),
        new(342.0f, 295.0f),
        new(370.0f, 360.0f)
    };

    private static readonly Vector2[] CreekPoints =
    {
        new(-120.0f, -210.0f), // Highland Tarn outlet (WaterY = 11.20f)
        new(-132.0f, -182.0f),
        new(-140.0f, -150.0f),
        new(-138.0f, -118.0f), // Timber Highland Ford (WaterY = 5.15f)
        new(-132.0f, -82.0f),
        new(-128.0f, -42.0f),
        new(-124.0f, -10.0f),
        new(-124.0f, 12.0f),
        new(-118.0f, 36.0f),
        new(-126.0f, 62.0f),
        new(-108.0f, 86.0f),
        new(-100.0f, 106.0f),  // CreekBridge_AshgravesFord
        new(-94.0f, 132.0f),
        new(-106.0f, 162.0f),
        new(-84.0f, 194.0f),
        new(-72.0f, 224.0f),
        new(-76.0f, 250.0f),
        new(-78.0f, 305.0f),
        new(-82.0f, 360.0f)
    };

    private static readonly Vector2[] EastRiverPoints =
    {
        new(540.0f, -28.0f),   // Eastern mountain spring canyon
        new(485.0f, -20.0f),
        new(430.0f, -8.0f),
        new(376.0f, -10.0f),
        new(340.0f, 2.0f),
        new(308.0f, 22.0f),
        new(274.0f, 24.0f),
        new(248.0f, 46.0f),
        new(228.0f, 62.0f),    // OakhavenSEBridge_East
        new(214.0f, 82.0f),
        new(212.0f, 108.0f)
    };

    private enum ChannelKind
    {
        Main = 0,
        Creek = 1,
        East = 2
    }

    private readonly struct RiverSample
    {
        public readonly Vector2 Pos;
        public readonly Vector2 Tangent;
        public readonly float HalfWidth;
        public readonly float AccumLen;
        public readonly float WaterY;

        public RiverSample(Vector2 pos, Vector2 tangent, float halfWidth, float accumLen, float waterY)
        {
            Pos = pos;
            Tangent = tangent;
            HalfWidth = halfWidth;
            AccumLen = accumLen;
            WaterY = waterY;
        }
    }

    private static readonly Vector2[] BridgeCenters =
    {
        new(-100.0f, 106.0f),
        new(102.0f, 34.0f),
        new(138.0f, 78.0f),
        new(228.0f, 62.0f),
        new(54.0f, -46.0f),
    };

    private static readonly RiverSample[] SampledMainRiver = BuildCatmullRomRiver(MainRiverPoints, 9.2f, 3.5f, ChannelKind.Main);
    private static readonly RiverSample[] SampledCreek = BuildCatmullRomRiver(CreekPoints, 4.8f, 3.5f, ChannelKind.Creek);
    private static readonly RiverSample[] SampledEastRiver = BuildCatmullRomRiver(EastRiverPoints, 6.4f, 3.5f, ChannelKind.East);

    public Godot.Collections.Array GetWaterwaySamples(string channelName)
    {
        RiverSample[] src = channelName switch
        {
            "main" => SampledMainRiver,
            "creek" => SampledCreek,
            "east" => SampledEastRiver,
            _ => Array.Empty<RiverSample>()
        };
        var arr = new Godot.Collections.Array();
        for (int i = 0; i < src.Length; i++)
        {
            var d = new Godot.Collections.Dictionary
            {
                ["pos"] = src[i].Pos,
                ["tangent"] = src[i].Tangent,
                ["half_width"] = src[i].HalfWidth,
                ["accum_len"] = src[i].AccumLen,
                ["water_y"] = src[i].WaterY
            };
            arr.Add(d);
        }
        return arr;
    }

    private static float EvalChannelWaterY(ChannelKind kind, Vector2 p)
    {
        switch (kind)
        {
            case ChannelKind.Creek:
                if (p.Y <= -182.0f) return HighlandTarnWaterY;
                if (p.Y <= -152.0f) return Mathf.Lerp(HighlandTarnWaterY, 5.15f, SmoothStep(-182.0f, -152.0f, p.Y));
                if (p.Y <= -90.0f) return 5.15f;
                if (p.Y <= -25.0f) return Mathf.Lerp(5.15f, -0.35f, SmoothStep(-90.0f, -25.0f, p.Y));
                return -0.35f;
            case ChannelKind.East:
                if (p.X >= 480.0f) return 1.60f;
                if (p.X >= 340.0f) return Mathf.Lerp(-0.45f, 1.60f, SmoothStep(340.0f, 480.0f, p.X));
                return -0.45f;
            default:
                return -0.45f;
        }
    }

    private static Vector2 EvalCatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (
            (2.0f * p1) +
            (-p0 + p2) * t +
            (2.0f * p0 - 5.0f * p1 + 4.0f * p2 - p3) * t2 +
            (-p0 + 3.0f * p1 - 3.0f * p2 + p3) * t3
        );
    }

    private static RiverSample[] BuildCatmullRomRiver(Vector2[] ctrl, float baseHalfWidth, float stepMeters, ChannelKind kind)
    {
        var raw = new List<Vector2>();
        for (int i = 0; i < ctrl.Length - 1; i++)
        {
            Vector2 p0 = ctrl[Mathf.Max(0, i - 1)];
            Vector2 p1 = ctrl[i];
            Vector2 p2 = ctrl[i + 1];
            Vector2 p3 = ctrl[Mathf.Min(ctrl.Length - 1, i + 2)];
            float chord = p1.DistanceTo(p2);
            int sub = Mathf.Max(3, Mathf.CeilToInt(chord / stepMeters));
            for (int s = 0; s < sub; s++)
            {
                raw.Add(EvalCatmullRom(p0, p1, p2, p3, s / (float)sub));
            }
        }
        raw.Add(ctrl[^1]);

        var result = new RiverSample[raw.Count];
        float accum = 0.0f;
        for (int i = 0; i < raw.Count; i++)
        {
            if (i > 0) accum += raw[i].DistanceTo(raw[i - 1]);
            Vector2 prev = raw[Mathf.Max(0, i - 1)];
            Vector2 next = raw[Mathf.Min(raw.Count - 1, i + 1)];
            Vector2 tangent = (next - prev).Normalized();

            float bridgeSuppress = 0.0f;
            for (int b = 0; b < BridgeCenters.Length; b++)
            {
                float bd = raw[i].DistanceTo(BridgeCenters[b]);
                bridgeSuppress = Mathf.Max(bridgeSuppress, 1.0f - SmoothStep(8.0f, 22.0f, bd));
            }

            float widthVar = 1.0f
                + 0.24f * Mathf.Sin(accum * 0.037f)
                + 0.14f * FbmSigned(raw[i].X * 0.025f, raw[i].Y * 0.025f, 2);
            float hw = baseHalfWidth * Mathf.Lerp(Mathf.Clamp(widthVar, 0.72f, 1.38f), 1.0f, bridgeSuppress);
            if (kind == ChannelKind.Creek && accum < 20.0f)
            {
                // Narrow highland outlet leaving Highland Tarn
                hw *= Mathf.Lerp(0.58f, 1.0f, SmoothStep(0.0f, 20.0f, accum));
            }
            float wy = EvalChannelWaterY(kind, raw[i]);
            result[i] = new RiverSample(raw[i], tangent, hw, accum, wy);
        }
        return result;
    }

    private static readonly RoadPolylineSpec[] RoadPolylineSpecs =
    {
        // --- TIER 1: MAIN ROADS (3.8 m core, cobble wheel-tracks + packed dirt shoulders) ---
        new("R1_MainSpine", RoadTier.MainRoad, new[]
        {
            new Vector2(-340.0f, 170.0f),
            new Vector2(-300.0f, 152.0f),
            new Vector2(-260.0f, 130.0f),
            new Vector2(-226.0f, 148.0f),
            new Vector2(-214.0f, 154.0f),
            new Vector2(-208.0f, 154.0f),
            new Vector2(-192.0f, 154.0f),
            new Vector2(-186.0f, 152.0f),
            new Vector2(-184.0f, 147.5f),
            new Vector2(-184.0f, 144.0f),
            new Vector2(-184.0f, 126.0f),
            new Vector2(-179.0f, 108.0f),
            new Vector2(-172.0f, 96.0f),
            new Vector2(-166.0f, 96.0f),
            new Vector2(-156.0f, 96.0f),
            new Vector2(-146.0f, 96.0f),
            new Vector2(-128.0f, 102.0f),
            new Vector2(-111.0f, 108.6f),
            new Vector2(-100.0f, 106.0f),
            new Vector2(-89.0f, 103.4f),
            new Vector2(-81.0f, 105.5f),
            new Vector2(-72.0f, 101.5f),
            new Vector2(-62.0f, 92.0f),
            new Vector2(-52.0f, 78.0f),
            new Vector2(-26.0f, 70.0f),
            new Vector2(4.0f, 52.0f),
            new Vector2(22.0f, 40.0f),
            new Vector2(32.0f, 32.0f),
            new Vector2(44.0f, 36.0f),
            new Vector2(54.0f, 64.0f),
            new Vector2(64.0f, 86.0f),
            new Vector2(78.0f, 80.0f),
            new Vector2(82.0f, 56.0f),
            new Vector2(81.0f, 43.0f),
            new Vector2(84.0f, 38.2f),  // Curves clear of obelisk_deadwood (82, 34) & BridgeWestLantern_S (88.5, 39.5)
            new Vector2(89.5f, 34.0f),
            new Vector2(102.0f, 34.0f),
            new Vector2(122.0f, 34.0f),
            new Vector2(130.0f, 26.0f),
            new Vector2(134.0f, 14.0f),
            new Vector2(137.0f, 2.0f),
            new Vector2(141.0f, -4.0f),
            new Vector2(146.0f, -6.0f),
            new Vector2(153.0f, -6.0f)
        }),
        new("R5_CatacombsFoothills", RoadTier.MainRoad, new[]
        {
            new Vector2(176.0f, 26.0f),
            new Vector2(176.0f, 38.0f),
            new Vector2(170.0f, 50.0f),
            new Vector2(152.4f, 68.0f),
            new Vector2(138.0f, 78.0f),
            new Vector2(123.6f, 88.0f),
            new Vector2(96.0f, 108.0f),
            new Vector2(84.0f, 115.4f),
            new Vector2(72.0f, 122.5f),
            new Vector2(60.0f, 130.0f),
            new Vector2(55.0f, 140.0f),
            new Vector2(59.0f, 152.0f),
            new Vector2(67.0f, 165.0f),
            new Vector2(72.0f, 174.0f)
        }),
        new("R6_RotmireStub", RoadTier.MainRoad, new[]
        {
            new Vector2(209.0f, 18.0f),
            new Vector2(215.0f, 24.0f),
            new Vector2(221.2f, 54.0f),
            new Vector2(228.0f, 62.0f),
            new Vector2(234.8f, 70.0f),
            new Vector2(242.0f, 74.0f)
        }),
        new("R7_ObsidianRidge", RoadTier.MainRoad, new[]
        {
            new Vector2(209.0f, -30.0f),
            new Vector2(226.0f, -42.0f),
            new Vector2(254.0f, -64.0f),
            new Vector2(284.0f, -92.0f),
            new Vector2(314.0f, -122.0f),
            new Vector2(344.0f, -158.0f)
        }),

        // --- TIER 2: SECONDARY TRAILS (2.4 m packed dirt/gravel, closed loops & Highlands) ---
        new("R2_CryptLoop", RoadTier.SecondaryTrail, new[]
        {
            new Vector2(-260.0f, 130.0f),
            new Vector2(-270.0f, 112.0f),
            new Vector2(-274.0f, 94.0f),
            new Vector2(-265.0f, 78.0f),
            new Vector2(-248.0f, 68.0f),
            new Vector2(-202.0f, 68.0f),
            new Vector2(-174.0f, 96.0f),
            new Vector2(-166.0f, 96.0f)
        }),
        new("R3_StalkerSpur", RoadTier.SecondaryTrail, new[]
        {
            new Vector2(-26.0f, 70.0f),
            new Vector2(-42.0f, 34.0f),
            new Vector2(-60.0f, -6.0f)
        }),
        new("R4_CragpassSpur", RoadTier.SecondaryTrail, new[]
        {
            new Vector2(32.0f, 32.0f),
            new Vector2(20.0f, 18.0f),
            new Vector2(16.0f, -22.0f),
            new Vector2(14.0f, -74.0f),
            new Vector2(14.0f, -90.0f)
        }),
        new("T2_WatchtowerSwitchback", RoadTier.SecondaryTrail, new[]
        {
            new Vector2(32.0f, 32.0f),
            new Vector2(32.0f, 26.0f),
            new Vector2(34.5f, 24.5f)
        }),
        new("T2_HighlandWestLoop", RoadTier.SecondaryTrail, new[]
        {
            new Vector2(-265.0f, 78.0f),
            new Vector2(-274.0f, 60.0f),
            new Vector2(-272.0f, 20.0f),
            new Vector2(-265.0f, -35.0f),
            new Vector2(-238.0f, -72.0f),
            new Vector2(-205.0f, -105.0f),
            new Vector2(-168.0f, -112.0f),
            new Vector2(-138.0f, -118.0f), // Timber Highland Ford
            new Vector2(-124.0f, -140.0f),
            new Vector2(-118.0f, -162.0f),
            new Vector2(-86.0f, -192.0f),  // Skirts east & north of Highland Tarn (-120, -210, R=24m)
            new Vector2(-84.0f, -222.0f),
            new Vector2(-110.0f, -242.0f),
            new Vector2(-148.0f, -238.0f), // H4 Highland Barrow Forecourt
            new Vector2(-182.0f, -210.0f),
            new Vector2(-210.0f, -172.0f),
            new Vector2(-248.0f, -115.0f),
            new Vector2(-265.0f, -35.0f)
        }),
        new("T2_HighlandStalkerLink", RoadTier.SecondaryTrail, new[]
        {
            new Vector2(-138.0f, -118.0f), // East bank of Timber Highland Ford (0 extra water crossings)
            new Vector2(-122.0f, -92.0f),
            new Vector2(-96.0f, -56.0f),
            new Vector2(-42.0f, -32.0f),
            new Vector2(-36.0f, -6.0f),
            new Vector2(-42.0f, 34.0f)
        }),
        new("T2_HighlandEastLoop", RoadTier.SecondaryTrail, new[]
        {
            new Vector2(16.0f, -32.0f),
            new Vector2(36.5f, -46.0f),
            new Vector2(54.0f, -46.0f),   // Highland Gorge Bridge
            new Vector2(71.5f, -46.0f),
            new Vector2(98.0f, -75.0f),
            new Vector2(135.0f, -125.0f),
            new Vector2(172.0f, -175.0f),
            new Vector2(145.0f, -198.0f),
            new Vector2(112.0f, -192.0f),
            new Vector2(82.0f, -130.0f),
            new Vector2(72.0f, -76.0f),
            new Vector2(71.5f, -46.0f)
        }),
        new("T2_FoothillsEastSpur", RoadTier.SecondaryTrail, new[]
        {
            new Vector2(124.0f, 88.0f),
            new Vector2(126.0f, 114.0f),
            new Vector2(115.0f, 112.0f)
        }),
        new("T2_FoothillsEastLoop", RoadTier.SecondaryTrail, new[]
        {
            new Vector2(126.0f, 114.0f),
            new Vector2(127.0f, 138.0f),
            new Vector2(134.0f, 158.0f),
            new Vector2(102.0f, 166.0f),
            new Vector2(86.0f, 163.0f),
            new Vector2(74.0f, 162.5f),
            new Vector2(67.0f, 165.0f)
        }),
        new("T2_FoothillsWestLoop", RoadTier.SecondaryTrail, new[]
        {
            new Vector2(60.0f, 130.0f),
            new Vector2(58.0f, 114.0f),
            new Vector2(34.0f, 116.0f),
            new Vector2(22.0f, 138.0f),
            new Vector2(20.0f, 156.0f),
            new Vector2(22.0f, 164.0f),
            new Vector2(45.0f, 165.0f),
            new Vector2(60.0f, 169.0f),
            new Vector2(67.0f, 165.0f)
        }),

        // --- TIER 3: WORN FOOTPATHS (1.4 m cobble-free trampled earth, V1-safe clearances) ---
        new("R8_CryptGateSpur", RoadTier.Footpath, new[]
        {
            new Vector2(-248.0f, 68.0f),
            new Vector2(-248.0f, 62.0f)
        }),
        new("T3_Lore1Spur", RoadTier.Footpath, new[]
        {
            new Vector2(-260.0f, 130.0f),
            new Vector2(-270.0f, 132.0f),
            new Vector2(-273.0f, 141.0f)
        }),
        new("T3_Ashbloom_1", RoadTier.Footpath, new[]
        {
            new Vector2(-260.0f, 130.0f),
            new Vector2(-244.0f, 135.0f),
            new Vector2(-244.0f, 146.0f),
            new Vector2(-247.0f, 152.0f)
        }),
        new("T3_Ashbloom_2", RoadTier.Footpath, new[]
        {
            new Vector2(-184.0f, 156.0f),
            new Vector2(-184.0f, 159.5f)
        }),
        new("T3_Ashbloom_3", RoadTier.Footpath, new[]
        {
            new Vector2(-138.0f, 96.0f),
            new Vector2(-138.5f, 90.0f)
        }),
        new("T3_Ashbloom_4", RoadTier.Footpath, new[]
        {
            new Vector2(-265.0f, 78.0f),
            new Vector2(-266.0f, 65.5f)
        }),
        new("T3_Ashbloom_5", RoadTier.Footpath, new[]
        {
            new Vector2(-172.0f, 96.0f),
            new Vector2(-172.5f, 101.0f),
            new Vector2(-171.5f, 104.5f)
        }),
        new("T3_POI01_CharredCart", RoadTier.Footpath, new[]
        {
            new Vector2(-296.0f, 150.0f),
            new Vector2(-301.0f, 136.0f),
            new Vector2(-301.5f, 131.0f)
        }),
        new("T3_POI02_ShatteredCairn", RoadTier.Footpath, new[]
        {
            new Vector2(-270.0f, 112.0f),
            new Vector2(-277.0f, 114.0f),
            new Vector2(-283.0f, 116.0f)
        }),
        new("T3_POI04_Bonewarden", RoadTier.Footpath, new[]
        {
            new Vector2(-222.0f, 68.0f),
            new Vector2(-219.0f, 88.0f),
            new Vector2(-218.5f, 103.5f)
        }),
        new("T3_POI05_DrownedMill", RoadTier.Footpath, new[]
        {
            new Vector2(-100.0f, 106.0f),
            new Vector2(-103.0f, 126.0f),
            new Vector2(-104.0f, 158.0f)
        }),
        new("T3_POI06_Gallows", RoadTier.Footpath, new[]
        {
            new Vector2(-128.0f, 102.0f),
            new Vector2(-130.0f, 116.0f),
            new Vector2(-132.0f, 127.0f)
        }),
        new("T3_MartinsCabin", RoadTier.Footpath, new[]
        {
            new Vector2(-42.0f, 34.0f),
            new Vector2(-72.0f, 38.0f),
            new Vector2(-92.0f, 42.0f),
            new Vector2(-88.0f, 72.0f),
            new Vector2(-76.0f, 103.0f)
        }),
        new("T3_Foo3_FoothillCrypt", RoadTier.Footpath, new[]
        {
            new Vector2(60.0f, 130.0f),
            new Vector2(53.0f, 132.0f),
            new Vector2(49.5f, 132.5f)
        }),
        new("T3_POI13_Riverbank", RoadTier.Footpath, new[]
        {
            new Vector2(170.0f, 50.0f),
            new Vector2(178.0f, 66.0f),
            new Vector2(186.0f, 82.0f)
        }),
        new("T3_Rid3_AshShrine", RoadTier.Footpath, new[]
        {
            new Vector2(314.0f, -122.0f),
            new Vector2(314.5f, -123.5f)
        }),
        new("T3_RotmireVistaBoardwalk", RoadTier.Footpath, new[]
        {
            new Vector2(242.0f, 74.0f),
            new Vector2(260.0f, 77.0f),
            new Vector2(280.0f, 80.0f)
        }),
        // Keep Obsidian Ritual Spur LAST so SampleHeight can carve its asymmetric volcanic promontory independently
        new("R10_ObsidianRitualSpur", RoadTier.Footpath, new[]
        {
            new Vector2(292.0f, -100.0f),
            new Vector2(284.0f, -110.0f),
            new Vector2(273.0f, -119.0f),
            new Vector2(262.0f, -125.0f)
        }),
    };

    // Open-fronted hillside shelves (replacing all 29 circular crater PlateauSpecs)
    private static readonly TerraceShelfSpec[] TerraceShelves =
    {
        // Ashgraves
        new(new(-340.0f, 170.0f), new(1.0f, -0.35f), 15.0f, 16.0f, 14.0f, 14.0f, 12.0f, 7.0f, 0.20f),
        new(new(-260.0f, 130.0f), new(0.8f, 0.6f),   18.0f, 18.0f, 16.0f, 14.0f, 12.0f, 8.0f, 0.40f),
        new(new(-248.0f, 54.0f),  new(0.0f, 1.0f),   18.0f, 16.0f, 14.0f, 16.0f, 13.0f, 7.0f, 0.80f),
        new(new(-288.0f, 118.0f), new(0.9f, -0.3f),  11.0f, 11.0f, 10.0f, 12.0f, 10.0f, 6.5f, 0.95f),
        new(new(-132.0f, 132.0f), new(0.15f, -0.98f),12.0f, 12.0f, 11.0f, 14.0f, 11.0f, 7.0f, 1.80f),
        new(new(-82.0f, 110.0f),  new(-0.9f, -0.2f), 12.0f, 12.0f, 11.0f, 12.0f, 10.0f, 7.0f, 0.45f),

        // Deadwood & Oakhaven approaches
        new(new(-26.0f, 70.0f),   new(-0.8f, 0.6f),  18.0f, 18.0f, 16.0f, 14.0f, 12.0f, 8.0f, 0.50f),
        new(new(-92.0f, 42.0f),   new(0.95f, -0.2f), 13.0f, 13.0f, 12.0f, 14.0f, 11.0f, 7.0f, 0.65f),
        new(new(-60.0f, -6.0f),   new(0.4f, 0.9f),   15.0f, 15.0f, 13.0f, 14.0f, 12.0f, 7.0f, 0.55f),
        new(new(43.0f, 18.0f),    new(-0.7f, 0.7f),   6.0f,  6.0f,  6.0f, 10.0f,  9.0f, 6.0f, 1.60f),
        new(new(32.0f, 32.0f),    new(-0.6f, 0.8f),   6.0f,  6.0f,  6.0f,  9.0f,  8.0f, 6.0f, 0.70f),
        new(new(16.0f, -24.0f),   new(0.1f, 0.99f),  13.0f, 14.0f, 12.0f, 14.0f, 12.0f, 7.0f, 0.95f),
        new(new(14.0f, -74.0f),   new(0.0f, 1.0f),    6.5f,  8.0f,  8.0f, 10.0f,  7.0f, 6.0f, 1.20f),
        new(new(14.0f, -90.0f),   new(0.0f, 1.0f),    7.0f,  7.0f,  7.0f, 10.0f,  8.0f, 6.0f, 1.20f),
        new(new(64.0f, 78.0f),    new(0.6f, -0.8f),  13.0f, 13.0f, 12.0f, 13.0f, 11.0f, 7.0f, 0.65f),
        new(new(83.0f, 34.0f),    new(-1.0f, 0.0f),   8.5f,  8.5f,  7.5f, 12.0f, 10.0f, 7.0f, 0.65f), // DeadwoodObeliskPlaza
        new(new(126.0f, 20.0f),   new(-0.9f, 0.4f),  11.0f, 12.0f, 11.0f, 12.0f, 10.0f, 7.0f, 0.78f),

        // Catacombs Foothills
        new(new(157.0f, 62.0f),   new(0.6f, -0.8f),  11.0f, 11.0f, 10.0f, 12.0f, 10.0f, 7.0f, 0.68f),
        new(new(126.0f, 114.0f),  new(-0.2f, -0.98f),15.0f, 15.0f, 13.0f, 14.0f, 12.0f, 8.0f, 0.85f),
        new(new(96.0f, 108.0f),   new(0.8f, -0.6f),  14.0f, 14.0f, 13.0f, 14.0f, 12.0f, 8.0f, 1.20f),
        new(new(11.0f, 163.0f),   new(0.9f, -0.4f),  13.0f, 13.0f, 12.0f, 14.0f, 11.0f, 7.0f, 1.40f),
        new(new(116.0f, 138.0f),  new(-0.6f, -0.8f), 13.0f, 13.0f, 12.0f, 13.0f, 11.0f, 7.0f, 1.55f),
        new(new(142.0f, 164.0f),  new(-0.7f, -0.7f), 14.0f, 14.0f, 12.0f, 14.0f, 12.0f, 7.0f, 2.10f),
        new(new(45.8f, 127.0f),   new(0.7f, 0.7f),   11.0f, 11.0f, 10.0f, 12.0f, 10.0f, 7.0f, 1.70f),
        new(new(58.0f, 150.0f),   new(0.0f, -1.0f),  14.0f, 14.0f, 12.0f, 14.0f, 11.0f, 7.0f, 1.88f),
        new(new(72.0f, 173.0f),   new(-0.3f, -0.95f),12.0f, 13.0f, 10.0f, 12.0f, 10.0f, 6.0f, 2.30f),

        // Obsidian Ridge
        new(new(226.0f, -42.0f),  new(-0.7f, 0.7f),   6.5f,  7.0f,  7.0f,  9.0f,  7.0f, 6.0f, 1.40f),
        new(new(254.0f, -64.0f),  new(-0.7f, 0.7f),  15.0f, 15.0f, 14.0f, 14.0f, 12.0f, 7.0f, 2.30f),
        new(new(284.0f, -92.0f),  new(-0.7f, 0.7f),  14.0f, 14.0f, 13.0f, 14.0f, 11.0f, 7.0f, 3.80f),
        new(new(314.0f, -122.0f), new(-0.7f, 0.7f),  11.0f, 11.0f, 10.0f, 12.0f, 10.0f, 6.5f, 5.20f),
        new(new(307.0f, -128.0f), new(0.7f, 0.7f),   10.0f, 10.0f,  9.0f, 11.0f,  9.0f, 6.0f, 5.35f),
        new(new(344.0f, -158.0f), new(-0.7f, 0.7f),  13.0f, 14.0f, 10.0f, 12.0f, 10.0f, 6.0f, 6.80f),

        // 3-Tier Valgard Highlands (H1..H6 + Ford + Stead)
        new(new(-265.0f, -35.0f), new(0.25f, 0.97f), 14.0f, 14.0f, 13.0f, 16.0f, 12.0f, 7.0f, 5.50f), // H1 Hermit Chapel
        new(new(-205.0f, -105.0f),new(0.55f, 0.83f), 16.0f, 16.0f, 14.0f, 16.0f, 12.0f, 7.0f, 5.50f), // H2 Logging Camp
        new(new(-138.0f, -118.0f),new(0.95f, 0.30f), 10.0f, 10.0f, 10.0f, 12.0f, 10.0f, 8.0f, 5.50f), // Timber Ford Banks
        new(new(-118.0f, -162.0f),new(0.65f, 0.76f), 16.0f, 16.0f, 14.0f, 18.0f, 14.0f, 7.0f, 12.00f), // H3 Upper Watch
        new(new(-148.0f, -238.0f),new(0.45f, 0.89f), 14.0f, 16.0f, 11.0f, 16.0f, 12.0f, 6.0f, 12.00f), // H4 Highland Barrow Forecourt
        new(new(98.0f, -75.0f),   new(-0.82f, 0.57f),14.0f, 14.0f, 13.0f, 16.0f, 12.0f, 7.0f, 5.50f), // Shepherd's Stead
        new(new(135.0f, -125.0f), new(-0.55f, 0.83f),17.0f, 16.0f, 14.0f, 16.0f, 13.0f, 7.0f, 10.50f), // H5 Imperial Quarry
        new(new(172.0f, -175.0f), new(-0.70f, 0.71f),14.0f, 15.0f, 13.0f, 16.0f, 12.0f, 7.0f, 12.00f), // H6 Beacon Vista & Ash Shrine
        new(new(112.0f, -192.0f), new(-0.25f, 0.97f),14.0f, 14.0f, 13.0f, 15.0f, 12.0f, 7.0f, 10.00f), // Northern Timber Camp
    };

    private static readonly CompoundPadSpec[] CompoundPads =
    {
        new(new(-190.0f, 160.0f), Vector2.Right, 19.5f, 17.5f, 12.0f, 0.40f), // Ashgraves Cemetery
        new(new(-156.0f, 96.0f),  Vector2.Right, 16.5f, 15.5f, 13.0f, 0.50f), // Ruined Abbey
        new(new(185.0f, -6.0f),   Vector2.Right, 40.5f, 40.5f, 14.0f, 1.10f), // Oakhaven Bastion Courtyard
        new(new(185.0f, -26.5f),  Vector2.Right,  8.0f,  7.5f,  5.0f, 2.40f), // Oakhaven Keep Citadel Terrace
    };

    private static void EvalTerraceShelf(
        Vector2 p, in TerraceShelfSpec s, float edgeWarp,
        out float blendW, out float suppressW, out float coreW)
    {
        Vector2 rel = p - s.Center;
        Vector2 fwd = s.FrontDir;
        Vector2 right = new(-fwd.Y, fwd.X);
        float uFwd = rel.Dot(fwd);
        float uSide = Mathf.Abs(rel.Dot(right));

        float fwdSlack = uFwd >= 0.0f ? s.FrontLength : s.BackLength;
        float dFwd = Mathf.Max(0.0f, Mathf.Abs(uFwd) - fwdSlack);
        float dSide = Mathf.Max(0.0f, uSide - s.HalfWidth);
        float skirtFwd = uFwd >= 0.0f ? s.SkirtFront : s.SkirtBack;

        float qFwd = dFwd / Mathf.Max(1.0f, skirtFwd);
        float qSide = dSide / Mathf.Max(1.0f, s.SkirtSide);
        float normD = Mathf.Sqrt(qFwd * qFwd + qSide * qSide);

        if (normD <= 0.0001f)
        {
            blendW = 1.0f;
            suppressW = 1.0f;
            coreW = 1.0f;
            return;
        }

        float warpNorm = edgeWarp * SmoothStep(0.0f, 0.30f, normD) / Mathf.Max(1.0f, skirtFwd);
        blendW = 1.0f - SmoothStep(0.0f, 1.0f, normD + warpNorm * 0.60f);
        suppressW = 1.0f - SmoothStep(0.0f, 1.20f, normD);
        coreW = 1.0f - SmoothStep(0.0f, 0.25f, normD);
    }

    private static void EvalCompoundPad(
        Vector2 p, in CompoundPadSpec c, float edgeWarp,
        out float blendW, out float suppressW)
    {
        Vector2 d = p - c.Center;
        Vector2 axisZ = new(-c.AxisX.Y, c.AxisX.X);
        float dx = Mathf.Abs(d.Dot(c.AxisX)) - c.HalfExtentX;
        float dz = Mathf.Abs(d.Dot(axisZ)) - c.HalfExtentZ;
        float boxDist = new Vector2(Mathf.Max(dx, 0.0f), Mathf.Max(dz, 0.0f)).Length() + Mathf.Min(Mathf.Max(dx, dz), 0.0f);
        if (boxDist <= 0.0001f)
        {
            blendW = 1.0f;
            suppressW = 1.0f;
            return;
        }
        float warped = boxDist + edgeWarp * SmoothStep(0.0f, 3.0f, boxDist);
        blendW = 1.0f - SmoothStep(0.0f, c.Skirt, warped);
        suppressW = 1.0f - SmoothStep(0.0f, c.Skirt + 3.0f, boxDist);
    }

    private static float Hash01(int ix, int iz)
    {
        unchecked
        {
            uint h = (uint)(ix * 374761393 + iz * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0x00FFFFFFu) / 16777215.0f;
        }
    }

    private static float Fade(float t) => t * t * t * (t * (t * 6.0f - 15.0f) + 10.0f);

    private static float ValueNoise(float x, float z)
    {
        int ix = (int)MathF.Floor(x);
        int iz = (int)MathF.Floor(z);
        float fx = x - ix;
        float fz = z - iz;
        float ux = Fade(fx);
        float uz = Fade(fz);
        float a = Hash01(ix, iz);
        float b = Hash01(ix + 1, iz);
        float c = Hash01(ix, iz + 1);
        float d = Hash01(ix + 1, iz + 1);
        return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uz);
    }

    public static float Fbm01(float x, float z, int octaves = 4)
    {
        float sum = 0.0f;
        float amp = 0.5f;
        float norm = 0.0f;
        float px = x;
        float pz = z;
        for (int i = 0; i < octaves; i++)
        {
            sum += ValueNoise(px, pz) * amp;
            norm += amp;
            float nx = (px * 1.6f - pz * 1.2f) + 17.3f;
            float nz = (px * 1.2f + pz * 1.6f) + 31.7f;
            px = nx;
            pz = nz;
            amp *= 0.5f;
        }
        return sum / Mathf.Max(norm, 0.0001f);
    }

    public static float FbmSigned(float x, float z, int octaves = 4)
        => Fbm01(x, z, octaves) * 2.0f - 1.0f;

    public static float RidgedFbm(float x, float z, int octaves = 4)
    {
        float sum = 0.0f;
        float amp = 0.5f;
        float norm = 0.0f;
        float weight = 1.0f;
        float px = x;
        float pz = z;
        for (int i = 0; i < octaves; i++)
        {
            float n = ValueNoise(px, pz) * 2.0f - 1.0f;
            float signal = 1.0f - Mathf.Abs(n);
            signal *= signal * weight;
            weight = Mathf.Clamp(signal * 1.6f, 0.25f, 1.0f);
            sum += signal * amp;
            norm += amp;
            float nx = (px * 1.65f - pz * 1.15f) + 23.1f;
            float nz = (px * 1.15f + pz * 1.65f) + 11.9f;
            px = nx;
            pz = nz;
            amp *= 0.5f;
        }
        return sum / Mathf.Max(norm, 0.0001f);
    }

    public static Vector2 DomainWarp(float x, float z, float freq = 0.008f, float amp = 34.0f)
    {
        float wx = FbmSigned(x * freq + 5.2f, z * freq + 1.3f, 3) * amp;
        float wz = FbmSigned(x * freq + 19.7f, z * freq + 28.4f, 3) * amp;
        return new Vector2(x + wx, z + wz);
    }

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

    private static float PolylineDistanceAndHeight(Vector2 p, Vector2[] poly, out float roadHeight)
    {
        float minD = float.MaxValue;
        roadHeight = 0.5f;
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
        return minD;
    }

    private static float EvaluateRoads(
        Vector2 p,
        out float roadHeight,
        out RoadTier nearestTier,
        out float nonSpurDist,
        out float nonSpurHeight)
    {
        float minAll = float.MaxValue;
        roadHeight = 0.5f;
        nearestTier = RoadTier.MainRoad;
        nonSpurDist = float.MaxValue;
        nonSpurHeight = 0.5f;

        int lastIdx = RoadPolylineSpecs.Length - 1;
        for (int r = 0; r < RoadPolylineSpecs.Length; r++)
        {
            Vector2[] poly = RoadPolylineSpecs[r].Points;
            for (int i = 0; i < poly.Length - 1; i++)
            {
                float d = DistanceToSegment(p, poly[i], poly[i + 1], out float t);
                float hA = GetEndpointBaseHeight(poly[i]);
                float hB = GetEndpointBaseHeight(poly[i + 1]);
                float segH = Mathf.Lerp(hA, hB, t);

                if (r < lastIdx && d < nonSpurDist)
                {
                    nonSpurDist = d;
                    nonSpurHeight = segH;
                }
                if (d < minAll)
                {
                    minAll = d;
                    roadHeight = segH;
                    nearestTier = RoadPolylineSpecs[r].Tier;
                }
            }
        }
        return minAll;
    }

    private static float EvaluateRoadSplat(Vector2 p, float roadPerturb)
    {
        float best = 0.0f;
        for (int r = 0; r < RoadPolylineSpecs.Length; r++)
        {
            ref readonly RoadPolylineSpec spec = ref RoadPolylineSpecs[r];
            float d = PolylineDistanceAndHeight(p, spec.Points, out _);
            float innerW;
            float outerW;
            float peak;
            float perturbScale;
            switch (spec.Tier)
            {
                case RoadTier.MainRoad:
                    innerW = 1.90f;
                    outerW = 5.40f;
                    peak = 0.72f;
                    perturbScale = 0.85f;
                    break;
                case RoadTier.SecondaryTrail:
                    innerW = 1.20f;
                    outerW = 3.40f;
                    peak = 0.50f;
                    perturbScale = 0.60f;
                    break;
                default: // Footpath (cobble-free)
                    innerW = 0.70f;
                    outerW = 1.95f;
                    peak = 0.28f;
                    perturbScale = 0.35f;
                    break;
            }
            if (d < outerW + 1.5f)
            {
                float w = (1.0f - SmoothStep(innerW, outerW, d + roadPerturb * perturbScale)) * peak;
                if (w > best) best = w;
            }
        }
        return best;
    }

    private static float GetEndpointBaseHeight(Vector2 pt)
    {
        // Obsidian Ritual Circle spur (292, -100) -> (284, -110) -> (273, -119) -> (262, -125)
        if (pt.X >= 256.0f && pt.X <= 268.0f && pt.Y <= -118.0f && pt.Y >= -135.0f) return 11.88f;
        if (pt.X >= 268.0f && pt.X <= 278.0f && pt.Y <= -112.0f && pt.Y >= -126.0f) return 9.80f;
        if (pt.X >= 278.0f && pt.X <= 288.0f && pt.Y <= -105.0f && pt.Y >= -116.0f) return 7.10f;
        if (pt.X >= 288.0f && pt.X <= 296.0f && pt.Y <= -96.0f && pt.Y >= -104.0f) return 4.17f;

        // 3-Tier Valgard Highlands (West & East)
        if (pt.X >= -160.0f && pt.X <= -78.0f && pt.Y <= -155.0f) return 12.00f; // H3, Tarn loop, H4
        if (pt.X >= -195.0f && pt.X < -160.0f && pt.Y <= -195.0f) return 12.00f; // West return high ridge
        if (pt.X >= -225.0f && pt.X < -195.0f && pt.Y <= -155.0f) return 10.20f;
        if (pt.X >= -260.0f && pt.X <= -225.0f && pt.Y <= -105.0f) return 7.80f;
        if (pt.X >= -132.0f && pt.X <= -116.0f && pt.Y <= -132.0f && pt.Y >= -150.0f) return 8.20f; // Ford -> H3 climb
        if (pt.X >= -150.0f && pt.X <= -128.0f && pt.Y <= -110.0f && pt.Y >= -126.0f) return 5.50f; // Timber Ford
        if (pt.X >= -180.0f && pt.X <= -155.0f && pt.Y <= -104.0f && pt.Y >= -122.0f) return 5.50f;
        if (pt.X >= -250.0f && pt.X <= -195.0f && pt.Y <= -65.0f && pt.Y >= -115.0f) return 5.50f; // H2
        if (pt.X >= -278.0f && pt.X <= -250.0f && pt.Y <= -25.0f && pt.Y >= -50.0f) return 5.50f;  // H1
        if (pt.X >= -272.0f && pt.X <= -252.0f && pt.Y > -25.0f && pt.Y <= 25.0f) return 3.15f;   // NW Crypts climb

        // Highland Stalker Link (-138,-118) -> (-122,-92) -> (-105,-58) -> (-60,-6)
        if (pt.X >= -130.0f && pt.X <= -112.0f && pt.Y <= -82.0f && pt.Y >= -102.0f) return 3.80f;
        if (pt.X >= -115.0f && pt.X <= -95.0f && pt.Y <= -48.0f && pt.Y >= -68.0f) return 2.20f;
        if (pt.X >= -175.0f && pt.X <= -155.0f && pt.Y <= -65.0f && pt.Y >= -85.0f) return 3.80f;

        // East Highlands Circuit & Highland Gorge Bridge (54, -46)
        if (pt.X >= 158.0f && pt.X <= 185.0f && pt.Y <= -162.0f) return 12.00f; // H6 Ash Shrine
        if (pt.X >= 132.0f && pt.X < 158.0f && pt.Y <= -180.0f) return 11.00f;
        if (pt.X >= 100.0f && pt.X < 132.0f && pt.Y <= -175.0f) return 10.00f;  // Northern Timber Camp
        if (pt.X >= 122.0f && pt.X <= 150.0f && pt.Y <= -112.0f && pt.Y >= -140.0f) return 10.50f; // H5 Quarry
        if (pt.X >= 74.0f && pt.X <= 92.0f && pt.Y <= -118.0f && pt.Y >= -142.0f) return 7.20f;
        if (pt.X >= 86.0f && pt.X <= 112.0f && pt.Y <= -64.0f && pt.Y >= -88.0f) return 5.50f;   // Shepherd's Stead
        if (pt.X >= 64.0f && pt.X <= 82.0f && pt.Y <= -64.0f && pt.Y >= -88.0f) return 3.60f;
        if (pt.X >= 32.0f && pt.X <= 76.0f && pt.Y <= -38.0f && pt.Y >= -54.0f) return 1.20f;   // Highland Gorge Bridge

        // Obsidian Ridge ascent (NE)
        if (pt.X > 330.0f && pt.Y < -140.0f) return 6.80f;
        if (pt.X > 300.0f && pt.Y < -105.0f) return 5.20f;
        if (pt.X > 270.0f && pt.Y < -78.0f) return 3.80f;
        if (pt.X > 240.0f && pt.Y < -52.0f) return 2.30f;
        if (pt.X > 215.0f && pt.Y < -30.0f) return 1.40f;

        // SE Bridge Stub & Rotmire Gate
        if (pt.X > 215.0f && pt.Y > 45.0f) return 0.75f;

        // Oakhaven Bastion plateau & courtyard approaches
        if (pt.X >= 145.0f && pt.X <= 215.0f && pt.Y >= -34.0f && pt.Y <= 30.0f) return 1.10f;
        if (pt.X > 165.0f && pt.Y > 40.0f && pt.Y < 58.0f) return 0.90f;

        // Stage 2 Foothills & SW Crossing
        if (pt.X >= 118.0f && pt.X <= 156.0f && pt.Y >= 64.0f && pt.Y <= 92.0f) return 0.65f;
        if (pt.X >= 120.0f && pt.X <= 134.0f && pt.Y >= 104.0f && pt.Y <= 124.0f) return 0.85f;
        if (pt.X >= 108.0f && pt.X <= 136.0f && pt.Y > 124.0f && pt.Y <= 148.0f) return 1.55f;
        if (pt.X >= 100.0f && pt.X <= 150.0f && pt.Y > 148.0f && pt.Y <= 172.0f) return 2.00f;
        if (pt.X > 85.0f && pt.X < 114.0f && pt.Y > 98.0f && pt.Y < 118.0f) return 1.20f;
        if (pt.X > 76.0f && pt.X <= 85.0f && pt.Y >= 114.0f && pt.Y <= 122.0f) return 1.38f;
        if (pt.X > 62.0f && pt.X <= 76.0f && pt.Y >= 122.0f && pt.Y <= 130.0f) return 1.56f;
        if (pt.X > 55.0f && pt.X <= 62.0f && pt.Y > 128.0f && pt.Y <= 136.0f) return 1.65f;
        if (pt.X > 44.0f && pt.X < 64.0f && pt.Y > 136.0f && pt.Y <= 146.0f) return 1.70f;
        if (pt.X >= 8.0f && pt.X <= 44.0f && pt.Y >= 140.0f && pt.Y <= 172.0f) return 1.50f;
        if (pt.X > 55.0f && pt.X < 65.0f && pt.Y > 146.0f && pt.Y < 160.0f) return 1.92f;
        if (pt.X > 64.0f && pt.X < 74.0f && pt.Y >= 160.0f && pt.Y <= 169.0f) return 2.16f;
        if (pt.X > 62.0f && pt.X < 84.0f && pt.Y > 169.0f) return 2.30f;

        // Main River Bridge, Oakhaven West approach ramp, & West-Bank Obelisk Plaza
        if (pt.X > 139.0f && pt.X < 145.0f && pt.Y >= -6.5f && pt.Y <= 0.0f) return 1.06f;
        if (pt.X > 135.0f && pt.X <= 139.0f && pt.Y > 0.0f && pt.Y <= 8.0f) return 0.98f;
        if (pt.X > 132.0f && pt.X <= 136.0f && pt.Y > 8.0f && pt.Y <= 20.0f) return 0.88f;
        if (pt.X > 126.0f && pt.X <= 132.0f && pt.Y > 20.0f && pt.Y <= 30.0f) return 0.75f;
        if (pt.X >= 42.0f && pt.X <= 126.0f && pt.Y >= 26.0f && pt.Y <= 88.0f) return 0.65f;

        // Cragpass Spur & Watchtower
        if (pt.Y < -65.0f && pt.X > 0.0f && pt.X < 30.0f) return 1.20f;
        if (pt.Y < -10.0f && pt.X > 10.0f && pt.X < 35.0f) return 0.95f;
        if (pt.X >= 40.0f && pt.X <= 46.0f && pt.Y >= 14.0f && pt.Y <= 24.0f) return 1.60f;
        if (pt.X >= 14.0f && pt.X < 42.0f && pt.Y > 12.0f && pt.Y <= 43.0f) return 0.70f;

        // Deadwood Road, Martin's Cabin & Stalker Glade
        if (pt.X >= -98.0f && pt.X <= -70.0f && pt.Y >= 32.0f && pt.Y <= 50.0f) return 0.65f;
        if (pt.X > -4.0f && pt.X < 12.0f && pt.Y > 44.0f && pt.Y < 60.0f) return 0.60f;
        if (pt.X >= -70.0f && pt.X <= -18.0f && pt.Y >= -16.0f && pt.Y <= 80.0f) return 0.50f;
        if (pt.X >= -74.0f && pt.X <= -54.0f && pt.Y > 78.0f && pt.Y < 98.0f) return 0.45f;

        // Creek Bridge & Gallows / Drowned Mill
        if (pt.X >= -142.0f && pt.X <= -122.0f && pt.Y >= 115.0f && pt.Y <= 140.0f) return 1.60f;
        if (pt.X >= -116.0f && pt.X <= -84.0f && pt.Y >= 98.0f && pt.Y <= 116.0f) return 0.40f;

        // NW Forgotten Crypts Loop & Ruined Abbey
        if (pt.X < -230.0f && pt.Y < 75.0f) return 0.80f;
        if (pt.X <= -258.0f && pt.Y >= 75.0f && pt.Y <= 85.0f) return 0.72f;
        if (pt.X < -265.0f && pt.Y < 105.0f) return 0.60f;
        if (pt.X < -265.0f && pt.Y >= 105.0f && pt.Y < 122.0f) return 0.80f;
        if (pt.X < -190.0f && pt.Y < 80.0f) return 0.65f;
        if (pt.X < -140.0f && pt.Y < 106.0f) return 0.50f;
        if (pt.X < -120.0f && pt.Y < 142.0f) return 0.45f;

        // Ashgraves West (Awakening Barrow shelf at 0.20m)
        if (pt.X < -320.0f) return 0.20f;
        if (pt.X < -285.0f) return 0.35f;
        return 0.40f;
    }

    private static float DistanceToRiverSpline(Vector2 p, RiverSample[] samples, out float localHalfWidth, out float localWaterY)
    {
        float minD = float.MaxValue;
        localHalfWidth = samples.Length > 0 ? samples[0].HalfWidth : 6.0f;
        localWaterY = samples.Length > 0 ? samples[0].WaterY : -0.45f;
        for (int i = 0; i < samples.Length - 1; i++)
        {
            float d = DistanceToSegment(p, samples[i].Pos, samples[i + 1].Pos, out float t);
            if (d < minD)
            {
                minD = d;
                localHalfWidth = Mathf.Lerp(samples[i].HalfWidth, samples[i + 1].HalfWidth, t);
                localWaterY = Mathf.Lerp(samples[i].WaterY, samples[i + 1].WaterY, t);
            }
        }
        return minD;
    }

    public static float SampleHeight(float x, float z)
    {
        Vector2 p = new(x, z);
        Vector2 w = DomainWarp(x, z, 0.0065f, 34.0f);

        // 1. Domain-warped FBM rolling valleys & foothills
        float macroFbm = Fbm01(w.X * 0.0095f, w.Y * 0.0095f, 5);
        float detailFbm = FbmSigned(x * 0.024f, z * 0.024f, 3);
        float ridgedMid = RidgedFbm(w.X * 0.014f + 7.1f, w.Y * 0.014f - 3.4f, 4);
        float h = 0.35f + macroFbm * 4.4f + detailFbm * 0.85f;

        // 2. 3-Tier Valgard Highlands (West & East) + Biome Elevation Trends
        float hwWest1 = SmoothStep(-15.0f, -65.0f, w.Y) * SmoothStep(20.0f, -45.0f, w.X) * (1.0f - SmoothStep(-275.0f, -345.0f, w.X));
        float hwWest2 = SmoothStep(-125.0f, -178.0f, w.Y) * SmoothStep(-15.0f, -75.0f, w.X) * (1.0f - SmoothStep(-235.0f, -295.0f, w.X));
        float highlandLift = hwWest1 * 4.8f + hwWest2 * 6.2f;

        float hwEast1 = SmoothStep(-45.0f, -85.0f, w.Y) * SmoothStep(48.0f, 82.0f, w.X) * (1.0f - SmoothStep(190.0f, 222.0f, w.X));
        float hwEast2 = SmoothStep(-115.0f, -165.0f, w.Y) * SmoothStep(75.0f, 115.0f, w.X) * (1.0f - SmoothStep(185.0f, 216.0f, w.X));
        highlandLift = Mathf.Max(highlandLift, hwEast1 * 4.8f + hwEast2 * 6.0f);
        h += highlandLift;

        float nwHillW = SmoothStep(20.0f, -95.0f, w.X) * SmoothStep(-30.0f, -135.0f, w.Y);
        float neRidgeW = SmoothStep(-10.0f, 120.0f, (w.X - 205.0f) * 0.70f + (-w.Y - 25.0f) * 0.71f);
        float southHillW = SmoothStep(85.0f, 185.0f, w.Y) * (1.0f - SmoothStep(55.0f, 145.0f, Mathf.Abs(w.X - 85.0f)));
        float centralDivideW = (1.0f - SmoothStep(25.0f, 85.0f, p.DistanceTo(new Vector2(-95.0f, 15.0f))))
                             + (1.0f - SmoothStep(35.0f, 95.0f, p.DistanceTo(new Vector2(-95.0f, 195.0f))));
        centralDivideW = Mathf.Clamp(centralDivideW, 0.0f, 1.0f);

        // Taper NE outer ridge monotonically down toward the SE switchback valley around (262, -125)
        Vector2 promCenter = new(262.0f, -125.0f);
        Vector2 relProm = p - promCenter;
        Vector2 seValleyDir = new Vector2(1.0f, 0.8f).Normalized();
        Vector2 sePerpDir = new(-seValleyDir.Y, seValleyDir.X);
        float promD = relProm.Length() + FbmSigned(x * 0.04f, z * 0.04f, 2) * 3.5f;
        float signedSE = relProm.Dot(seValleyDir);
        float perpSE = Mathf.Abs(relProm.Dot(sePerpDir));
        float seValleyTaper = SmoothStep(-4.0f, 8.0f, signedSE)
                            * (1.0f - SmoothStep(22.0f, 40.0f, perpSE))
                            * (1.0f - SmoothStep(34.0f, 52.0f, promD));
        neRidgeW *= (1.0f - seValleyTaper);

        float roadDist = EvaluateRoads(p, out float allRoadH, out RoadTier nearestTier, out float nonSpurRoadDist, out float nonSpurH);
        float spurDist = PolylineDistanceAndHeight(p, RoadPolylineSpecs[RoadPolylineSpecs.Length - 1].Points, out float spurH);
        float riverDist = DistanceToRiverSpline(p, SampledMainRiver, out float mainHw, out float mainWaterY);
        float creekDist = DistanceToRiverSpline(p, SampledCreek, out float creekHw, out float creekWaterY);
        float eastRiverDist = DistanceToRiverSpline(p, SampledEastRiver, out float eastHw, out float eastWaterY);
        float tarnDist = p.DistanceTo(HighlandTarnCenter);

        float edgeWarp = FbmSigned(x * 0.045f, z * 0.045f, 2) * 2.5f;
        float shelfSuppress = 0.0f;
        float shelfCoreMask = 0.0f;
        for (int i = 0; i < TerraceShelves.Length; i++)
        {
            EvalTerraceShelf(p, in TerraceShelves[i], edgeWarp, out _, out float supW, out float corW);
            if (supW > shelfSuppress) shelfSuppress = supW;
            if (corW > shelfCoreMask) shelfCoreMask = corW;
        }

        float compoundSuppress = 0.0f;
        for (int i = 0; i < CompoundPads.Length; i++)
        {
            EvalCompoundPad(p, in CompoundPads[i], edgeWarp * 0.72f, out _, out float supW);
            if (supW > compoundSuppress) compoundSuppress = supW;
        }

        float bridgeSuppress = 0.0f;
        for (int i = 0; i < Bridgeheads.Length; i++)
        {
            ref readonly BridgeheadSpec bh = ref Bridgeheads[i];
            float d = p.DistanceTo(new Vector2(bh.X, bh.Z));
            if (d < bh.OuterRadius + 4.5f)
            {
                bridgeSuppress = Mathf.Max(bridgeSuppress, 1.0f - SmoothStep(bh.InnerRadius, bh.OuterRadius + 4.5f, d));
            }
        }

        float hubSuppress = 1.0f - SmoothStep(40.0f, 46.0f, p.DistanceTo(new Vector2(185.0f, -6.0f)));
        float cemSuppress = 1.0f - SmoothStep(0.0f, 8.0f, Mathf.Max(Mathf.Abs(x + 190.0f) - 18.5f, Mathf.Abs(z - 160.0f) - 16.5f));
        float poiSuppress = Mathf.Max(Mathf.Max(shelfSuppress, bridgeSuppress), Mathf.Max(compoundSuppress, Mathf.Max(hubSuppress, cemSuppress)));

        // 2b. Off-road rolling hills, C^infinity soft terracing (zero floor quantization!)
        float offRoadMask = SmoothStep(5.5f, 16.0f, nonSpurRoadDist);
        float offRiverMask = SmoothStep(mainHw * 0.95f, mainHw + 6.5f, riverDist)
                           * SmoothStep(creekHw * 0.95f, creekHw + 5.0f, creekDist)
                           * SmoothStep(eastHw * 0.95f, eastHw + 5.5f, eastRiverDist)
                           * SmoothStep(HighlandTarnRadius * 0.95f, HighlandTarnRadius + 6.0f, tarnDist);
        float valleyMask = offRoadMask * (1.0f - poiSuppress) * offRiverMask;
        if (valleyMask > 0.001f)
        {
            float highlandSuppress = 1.0f - SmoothStep(2.0f, 8.0f, highlandLift);
            float ridgeLift = ridgedMid * (3.8f + nwHillW * 6.5f * highlandSuppress + neRidgeW * 19.0f + southHillW * 8.5f + centralDivideW * 8.0f);
            float biomeLift = nwHillW * 2.5f * highlandSuppress + neRidgeW * 6.5f + southHillW * 2.8f + centralDivideW * 3.2f;
            h += (ridgeLift + biomeLift) * valleyMask;

            // C^infinity smooth sine terracing on off-road slopes
            const float stepH = 4.5f;
            float sharp = 0.56f * valleyMask;
            h = h - sharp * (stepH / Mathf.Tau) * Mathf.Sin(Mathf.Tau * h / stepH);
        }

        // 3. Tier-graded road corridors (MainRoad 96% + -0.08m rut, SecondaryTrail 65% + -0.04m rut, Footpath 35% + 0m rut)
        float roadAffectLimit = nearestTier == RoadTier.MainRoad ? 15.0f : (nearestTier == RoadTier.SecondaryTrail ? 10.5f : 6.5f);
        if (nonSpurRoadDist < roadAffectLimit)
        {
            float roadBlend = nearestTier switch
            {
                RoadTier.MainRoad => (1.0f - SmoothStep(3.4f, 15.0f, nonSpurRoadDist)) * 0.96f,
                RoadTier.SecondaryTrail => (1.0f - SmoothStep(2.2f, 10.5f, nonSpurRoadDist)) * 0.65f,
                _ => (1.0f - SmoothStep(1.2f, 6.5f, nonSpurRoadDist)) * 0.35f
            };
            h = Mathf.Lerp(h, nonSpurH, roadBlend);

            float roadDetailSuppress = (1.0f - hubSuppress) * (1.0f - bridgeSuppress) * (1.0f - shelfCoreMask * 0.90f);
            if (nearestTier == RoadTier.MainRoad)
            {
                float rutMask = 1.0f - SmoothStep(1.4f, 3.2f, nonSpurRoadDist);
                float vergeShoulder = 0.0f;
                if (nonSpurRoadDist >= 3.0f && nonSpurRoadDist <= 5.8f)
                {
                    float vergeT = Mathf.Clamp((nonSpurRoadDist - 3.0f) / 2.8f, 0.0f, 1.0f);
                    vergeShoulder = Mathf.Sin(vergeT * Mathf.Pi) * 0.06f;
                }
                h += (vergeShoulder - 0.08f * rutMask) * roadDetailSuppress;
            }
            else if (nearestTier == RoadTier.SecondaryTrail)
            {
                float rutMask = 1.0f - SmoothStep(0.9f, 2.2f, nonSpurRoadDist);
                float vergeShoulder = 0.0f;
                if (nonSpurRoadDist >= 2.1f && nonSpurRoadDist <= 4.0f)
                {
                    float vergeT = Mathf.Clamp((nonSpurRoadDist - 2.1f) / 1.9f, 0.0f, 1.0f);
                    vergeShoulder = Mathf.Sin(vergeT * Mathf.Pi) * 0.03f;
                }
                h += (vergeShoulder - 0.04f * rutMask) * roadDetailSuppress;
            }
        }

        // 4. Open-fronted TerraceShelves (zero circular craters)
        for (int i = 0; i < TerraceShelves.Length; i++)
        {
            ref readonly TerraceShelfSpec shelf = ref TerraceShelves[i];
            EvalTerraceShelf(p, in shelf, edgeWarp, out float blendW, out _, out _);
            if (blendW > 0.0005f)
            {
                h = Mathf.Lerp(h, shelf.Elevation, blendW);
            }
        }

        // 4b. NE Obsidian Ritual Circle Volcanic Promontory & Spur Spine
        Vector2 nwPromDir = new Vector2(-0.62f, -0.78f).Normalized();
        float dotNW = relProm.LengthSquared() > 0.0001f ? relProm.Normalized().Dot(nwPromDir) : 0.0f;
        float promNorthDist = relProm.Dot(nwPromDir);
        float rProm = relProm.Length();
        float outsideCombatRing = SmoothStep(7.5f, 9.8f, rProm);
        if (spurDist < 22.0f && promNorthDist < 4.5f && rProm > 7.5f)
        {
            float spurBlend = (1.0f - SmoothStep(4.2f, 20.0f, spurDist))
                            * (1.0f - SmoothStep(-1.0f, 4.5f, promNorthDist))
                            * outsideCombatRing;
            float spurShoulderNoise = FbmSigned(x * 0.05f, z * 0.05f, 2) * 0.65f * SmoothStep(4.2f, 14.0f, spurDist);
            h = Mathf.Lerp(h, spurH + spurShoulderNoise, spurBlend);
        }
        if (rProm < 30.0f)
        {
            float fbmProm = FbmSigned(x * 0.05f, z * 0.05f, 2);
            float seFacing = 1.0f - SmoothStep(-0.15f, 0.35f, dotNW);
            float effR = rProm <= 7.5f
                ? rProm
                : 7.5f + (rProm - 7.5f) / Mathf.Clamp(1.0f - 0.25f * dotNW + 0.18f * fbmProm, 0.65f, 1.45f);
            float valleySlopeT = SmoothStep(7.5f, 26.0f, effR);
            float valleyFloorH = Mathf.Max(h, 4.20f);
            float valleyTarget = Mathf.Lerp(11.88f, valleyFloorH, valleySlopeT);
            if (spurDist < 8.0f && promNorthDist < 3.0f && rProm > 7.5f)
            {
                float onSpurW = (1.0f - SmoothStep(3.2f, 8.0f, spurDist))
                              * (1.0f - SmoothStep(-1.0f, 3.0f, promNorthDist))
                              * outsideCombatRing;
                valleyTarget = Mathf.Lerp(valleyTarget, spurH, onSpurW);
            }
            float mtnRiseT = SmoothStep(7.5f, 19.0f, rProm);
            float northTarget = Mathf.Lerp(11.88f, Mathf.Max(h, 13.8f + ridgedMid * 4.5f), mtnRiseT);
            float promH = Mathf.Lerp(northTarget, valleyTarget, seFacing);
            float promOuterW = 1.0f - SmoothStep(24.0f, 30.0f, rProm);
            h = Mathf.Lerp(h, promH, promOuterW);
        }

        // 4c. Architectural OBB CompoundPads (Cemetery, Ruined Abbey, Oakhaven Bastion & Keep)
        for (int i = 0; i < CompoundPads.Length; i++)
        {
            ref readonly CompoundPadSpec pad = ref CompoundPads[i];
            EvalCompoundPad(p, in pad, edgeWarp * 0.72f, out float blendW, out _);
            if (blendW > 0.0005f)
            {
                h = Mathf.Lerp(h, pad.Elevation, blendW);
            }
        }

        // Keep inland non-riverbed terrain safely above the -0.20m water plane
        if (offRiverMask > 0.001f)
        {
            h = Mathf.Lerp(h, Mathf.Max(h, 0.12f), offRiverMask);
        }

        // 5. Anti-Bypass Gate Mountain Divides & Camera-Safe Interior Framing (broad 12..18 m shoulders)
        float hubWallClear = SmoothStep(42.2f, 46.8f, p.DistanceTo(new Vector2(185.0f, -6.0f)));
        float roadCorridorClear = SmoothStep(5.2f, 8.2f, roadDist);
        float catForecourtClear = SmoothStep(7.8f, 11.6f, p.DistanceTo(new Vector2(72.0f, 173.0f)));
        float necForecourtClear = SmoothStep(7.8f, 11.8f, p.DistanceTo(new Vector2(344.0f, -158.0f)));
        float promClear = SmoothStep(8.5f, 16.0f, rProm);
        float massifNoise = 0.80f + 0.45f * ridgedMid;
        float shelfMaskClear = 1.0f - shelfCoreMask;

        float massifAdd = 0.0f;
        // Oakhaven Bastion NW/SW/SE perimeter bluffs tying cleanly into MainRiver & EastRiver
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(149.0f, -23.0f), new(85.0f, -42.0f), 4.0f, 12.0f, 13.5f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(166.0f, 28.0f), new(118.0f, 52.0f), 4.0f, 11.0f, 12.0f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(138.0f, 44.0f), new(122.0f, 58.0f), 3.6f, 10.0f, 12.0f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(198.0f, 29.0f), new(202.0f, 54.0f), 3.6f, 11.0f, 10.5f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(202.0f, 54.0f), new(218.0f, 82.0f), 3.6f, 11.0f, 10.5f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(219.0f, 8.0f), new(260.0f, 40.0f), 4.0f, 12.0f, 10.5f * massifNoise) * hubWallClear * roadCorridorClear);

        // CragpassWardGate (14, -74) Anti-Bypass Granite Divide (keeps Highland Gorge Bridge at Z=-46 completely south of gate)
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(22.0f, -74.0f), new(46.0f, -68.0f), 5.0f, 14.0f, 22.0f * massifNoise) * roadCorridorClear * shelfMaskClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(6.0f, -74.0f), new(-55.0f, -72.0f), 5.0f, 16.0f, 22.0f * massifNoise) * roadCorridorClear * shelfMaskClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-36.0f, -74.0f), new(-22.0f, -135.0f), 6.0f, 16.0f, 22.0f * massifNoise) * roadCorridorClear * shelfMaskClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-22.0f, -135.0f), new(-28.0f, -280.0f), 6.0f, 18.0f, 22.0f * massifNoise) * roadCorridorClear * shelfMaskClear);

        // RotmireSwampGate (236, 71) rocky gorge into EastRiver + back-closure
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(231.0f, 74.0f), new(218.0f, 85.0f), 3.6f, 10.0f, 10.5f * massifNoise) * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(241.0f, 67.0f), new(258.0f, 45.0f), 3.6f, 10.0f, 10.5f * massifNoise) * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(258.0f, 45.0f), new(260.0f, 82.0f), 4.5f, 12.0f, 12.5f * massifNoise) * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(260.0f, 82.0f), new(238.0f, 94.0f), 4.5f, 12.0f, 12.5f * massifNoise) * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(238.0f, 94.0f), new(218.0f, 85.0f), 4.5f, 12.0f, 12.5f * massifNoise) * roadCorridorClear);

        // ObsidianPassGate (226, -42) Anti-Bypass Volcanic Divide (separates East Highlands X<=200 from Obsidian Ridge)
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(218.0f, -49.0f), new(212.0f, -320.0f), 6.0f, 16.0f, 24.0f * massifNoise) * hubWallClear * roadCorridorClear * shelfMaskClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(220.0f, -49.0f), new(201.0f, -38.0f), 3.5f, 10.0f, 14.0f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(232.5f, -35.5f), new(223.5f, -24.5f), 2.5f, 6.0f, 4.0f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(233.0f, -35.0f), new(252.0f, -26.0f), 2.5f, 7.0f, 4.8f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(253.0f, -26.0f), new(258.0f, -15.0f), 5.0f, 12.0f, 18.5f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(253.0f, -26.0f), new(460.0f, -18.0f), 5.5f, 14.0f, 20.0f * massifNoise) * hubWallClear * roadCorridorClear);

        // NE Obsidian Ritual Circle (262, -125) asymmetric N/NW volcanic spurs
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(254.0f, -138.0f), new(240.0f, -148.0f), 4.0f, 12.0f, 6.5f * massifNoise) * promClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(268.0f, -138.0f), new(276.0f, -150.0f), 4.0f, 12.0f, 6.5f * massifNoise) * promClear * roadCorridorClear);

        // NecropolisEntrance (344, -158) rear volcanic mountain massif wrapping behind gate & wings
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(335.0f, -162.0f), new(342.0f, -172.0f), 5.0f, 13.0f, 16.0f * massifNoise) * necForecourtClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(342.0f, -172.0f), new(356.0f, -170.0f), 5.0f, 13.0f, 16.0f * massifNoise) * necForecourtClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(356.0f, -170.0f), new(357.0f, -156.0f), 5.0f, 13.0f, 16.0f * massifNoise) * necForecourtClear * roadCorridorClear);

        // CatacombsEntrance (72, 174) rear mountain massif behind Z >= 178
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(52.0f, 182.0f), new(62.0f, 194.0f), 6.0f, 16.0f, 18.0f * massifNoise) * catForecourtClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(62.0f, 194.0f), new(82.0f, 194.0f), 6.0f, 16.0f, 20.0f * massifNoise) * catForecourtClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(82.0f, 194.0f), new(92.0f, 182.0f), 6.0f, 16.0f, 18.0f * massifNoise) * catForecourtClear * roadCorridorClear);

        h += massifAdd * (1.0f - bridgeSuppress);

        // 6. 58-75 deg Outer Perimeter Mountain Scarps (zero invisible RimObstacles!)
        float rimWarp = FbmSigned(x * 0.011f + 41.0f, z * 0.011f - 17.0f, 3) * 16.0f;
        float rimDistX = (HalfWidth - Mathf.Abs(x)) + rimWarp * 0.55f;
        float rimDistZ = (HalfDepth - Mathf.Abs(z)) + rimWarp * 0.50f;
        float rimEdge = Mathf.Min(rimDistX, rimDistZ);
        float basinRim = 1.0f - SmoothStep(18.0f, 36.0f, rimEdge); // 18m scarp width -> 58..75 deg slope
        if (basinRim > 0.001f)
        {
            float minWaterClear = Mathf.Min(riverDist - mainHw, Mathf.Min(creekDist - creekHw, eastRiverDist - eastHw));
            float waterNotch = SmoothStep(-1.5f, 8.5f, minWaterClear);
            float rimPeak = 32.0f + RidgedFbm(w.X * 0.013f, w.Y * 0.013f, 4) * 20.0f;
            h += basinRim * rimPeak * waterNotch * roadCorridorClear * shelfMaskClear;
        }

        // 7. Carve Catmull-Rom meandering riverways & Highland Tarn with elevation-following beds
        float bankNoise = FbmSigned(x * 0.045f, z * 0.045f, 2);
        h = ApplyRiverChannel(
            h, riverDist, mainHw,
            mainWaterY - 1.40f + FbmSigned(x * 0.09f, z * 0.09f, 2) * 0.08f,
            mainWaterY + 0.55f,
            5.8f + bankNoise * 1.8f);

        float fordWeight = 1.0f - SmoothStep(5.5f, 11.5f, p.DistanceTo(TimberFordCenter));
        float creekBedDepth = Mathf.Lerp(0.85f, 0.25f, fordWeight);
        float creekBankRim = Mathf.Lerp(creekWaterY + 0.45f, creekWaterY + 0.28f, fordWeight);
        h = ApplyRiverChannel(
            h, creekDist, creekHw,
            creekWaterY - creekBedDepth + FbmSigned(x * 0.10f, z * 0.10f, 2) * 0.04f,
            creekBankRim,
            4.4f + bankNoise * 1.2f);

        h = ApplyRiverChannel(
            h, eastRiverDist, eastHw,
            eastWaterY - 1.35f + FbmSigned(x * 0.08f, z * 0.08f, 2) * 0.08f,
            eastWaterY + 0.55f,
            5.0f + bankNoise * 1.5f);

        if (tarnDist < HighlandTarnRadius * 1.06f + 7.0f)
        {
            h = ApplyRiverChannel(
                h, tarnDist, HighlandTarnRadius,
                10.35f + FbmSigned(x * 0.08f, z * 0.08f, 2) * 0.06f,
                11.55f,
                6.5f + bankNoise * 1.2f);
        }

        // 8. Stabilize all 10 bridgehead banks so full bridge width meets level approach terrain
        for (int i = 0; i < Bridgeheads.Length; i++)
        {
            ref readonly BridgeheadSpec bh = ref Bridgeheads[i];
            float d = p.DistanceTo(new Vector2(bh.X, bh.Z));
            if (d < bh.OuterRadius)
            {
                float wBh = 1.0f - SmoothStep(bh.InnerRadius, bh.OuterRadius, d);
                h = Mathf.Lerp(h, bh.Height, wBh);
            }
        }

        return h;
    }

    private static float ApplyRiverChannel(float terrainY, float dist, float halfWidth, float bedY, float bankRimY, float outerSlopedWidth)
    {
        float outerLimit = halfWidth * 1.06f + outerSlopedWidth;
        if (dist >= outerLimit) return terrainY;

        float innerChannel = halfWidth * 0.58f;
        float shorelineEdge = halfWidth * 1.06f;

        if (dist <= shorelineEdge)
        {
            float tShore = SmoothStep(innerChannel, shorelineEdge, dist);
            return Mathf.Lerp(bedY, bankRimY, tShore);
        }

        float tBank = SmoothStep(shorelineEdge, outerLimit, dist);
        float bankTarget = Mathf.Max(terrainY, bankRimY + 0.12f);
        return Mathf.Lerp(bankRimY, bankTarget, tBank);
    }

    private static float RidgeDelta(Vector2 p, Vector2 a, Vector2 b, float flatHalfWidth, float falloffWidth, float amp)
    {
        float d = DistanceToSegment(p, a, b, out _);
        if (d >= flatHalfWidth + falloffWidth) return 0.0f;
        return amp * (1.0f - SmoothStep(flatHalfWidth, flatHalfWidth + falloffWidth, d));
    }

    public static Color SampleSplat(float x, float z, float y)
    {
        float hDx = (SampleHeight(x + 1.5f, z) - y) / 1.5f;
        float hDz = (SampleHeight(x, z + 1.5f) - y) / 1.5f;
        float ny = 1.0f / Mathf.Sqrt(1.0f + hDx * hDx + hDz * hDz);
        return SampleSplatWithNy(x, z, y, ny);
    }

    private static Color SampleSplatWithNy(float x, float z, float y, float ny)
    {
        Vector2 p = new(x, z);
        Vector2 w = DomainWarp(x, z, 0.007f, 42.0f);
        float fbmMacro = Fbm01(w.X * 0.015f, w.Y * 0.015f, 4);
        float fbmDetail = Fbm01(x * 0.042f, z * 0.042f, 3);
        float fbmEdge = FbmSigned(x * 0.045f, z * 0.045f, 3);
        float roadPerturb = FbmSigned(x * 0.18f, z * 0.18f, 2) * 0.85f;

        // R = 3-tier road/trail/footpath + cobblestone plazas
        float roadW = EvaluateRoadSplat(p, roadPerturb);

        float plazaJitter = fbmEdge * 1.4f;
        float hubDist = p.DistanceTo(new Vector2(185.0f, -6.0f));
        float hubCobble = 1.0f - SmoothStep(27.0f, 34.0f, hubDist);
        float awakeCobble = (1.0f - SmoothStep(5.0f, 8.5f, p.DistanceTo(new Vector2(-340.0f, 170.0f)) + plazaJitter * 0.4f)) * 0.92f;
        float crossCobble = (1.0f - SmoothStep(7.0f, 12.5f, p.DistanceTo(new Vector2(-260.0f, 130.0f)) + plazaJitter)) * 0.92f;
        float abbeyCobble = (1.0f - SmoothStep(7.5f, 13.5f, p.DistanceTo(new Vector2(-156.0f, 96.0f)) + plazaJitter)) * 0.90f;
        float watchtowerCobble = (1.0f - SmoothStep(4.5f, 9.5f, p.DistanceTo(new Vector2(40.5f, 21.0f)) + plazaJitter * 0.6f)) * 0.78f;
        float deadwoodObeliskCobble = (1.0f - SmoothStep(6.5f, 11.0f, p.DistanceTo(new Vector2(82.0f, 34.0f)) + plazaJitter * 0.6f)) * 0.88f;
        float cryptForecourt = (1.0f - SmoothStep(4.5f, 10.0f, p.DistanceTo(new Vector2(-248.0f, 55.5f)) + plazaJitter * 0.7f)) * 0.82f;
        float cragForecourt = (1.0f - SmoothStep(5.5f, 12.5f, p.DistanceTo(new Vector2(14.0f, -88.0f)) + plazaJitter)) * 0.72f;
        float catForecourt = (1.0f - SmoothStep(6.5f, 13.5f, p.DistanceTo(new Vector2(72.0f, 174.0f)) + plazaJitter)) * 0.78f;
        float necForecourt = (1.0f - SmoothStep(6.5f, 14.0f, p.DistanceTo(new Vector2(344.0f, -158.0f)) + plazaJitter)) * 0.76f;
        float obsidianRitualCobble = (1.0f - SmoothStep(5.0f, 11.0f, p.DistanceTo(new Vector2(262.0f, -125.0f)) + plazaJitter * 0.7f)) * 0.72f;
        float gladeFlare = (1.0f - SmoothStep(5.0f, 13.5f, p.DistanceTo(new Vector2(-60.0f, -6.0f)) + plazaJitter)) * 0.48f;
        roadW = Mathf.Max(roadW, Mathf.Max(hubCobble, Mathf.Max(awakeCobble, Mathf.Max(crossCobble,
            Mathf.Max(abbeyCobble, Mathf.Max(watchtowerCobble, Mathf.Max(deadwoodObeliskCobble,
            Mathf.Max(cryptForecourt, Mathf.Max(cragForecourt,
            Mathf.Max(catForecourt, Mathf.Max(necForecourt, Mathf.Max(obsidianRitualCobble, gladeFlare))))))))))));

        // G = Organic Forest Loam / Moss across valley & lower/middle Highland shelves
        float meadowBase = SmoothStep(0.22f, 0.74f, fbmMacro * 0.72f + fbmDetail * 0.28f);
        float forestAffinity = 0.42f + 0.38f * SmoothStep(-300.0f, -20.0f, w.X) * (1.0f - SmoothStep(130.0f, 220.0f, w.X));
        float rotmireAffinity = 0.35f * SmoothStep(180.0f, 260.0f, w.X) * SmoothStep(20.0f, 95.0f, w.Y);
        float slopeShade = SmoothStep(0.96f, 0.84f, ny) * 0.28f;
        float alpineThin = 1.0f - SmoothStep(11.5f, 22.0f, y);
        float mossW = Mathf.Clamp((meadowBase * (0.65f + forestAffinity + rotmireAffinity) + slopeShade) * alpineThin, 0.0f, 1.0f);

        // B = Domain-warped oblique Obsidian Ridge (NE) + Ashbloom & Ash-Crowned Shrine burned alcoves
        float neDiag = (w.X - 210.0f) * 0.72f + (-w.Y - 25.0f) * 0.69f + fbmEdge * 22.0f;
        float volcRidge = SmoothStep(-25.0f, 52.0f, neDiag) * SmoothStep(1.4f, 5.2f, y);
        float ashbloomMask = 0.0f;
        ashbloomMask = Mathf.Max(ashbloomMask, 1.0f - SmoothStep(3.0f, 6.8f, p.DistanceTo(new Vector2(-254.0f, 150.0f)) + fbmEdge * 0.8f));
        ashbloomMask = Mathf.Max(ashbloomMask, 1.0f - SmoothStep(3.0f, 6.8f, p.DistanceTo(new Vector2(-182.0f, 168.0f)) + fbmEdge * 0.8f));
        ashbloomMask = Mathf.Max(ashbloomMask, 1.0f - SmoothStep(3.0f, 6.8f, p.DistanceTo(new Vector2(-144.0f, 84.0f)) + fbmEdge * 0.8f));
        ashbloomMask = Mathf.Max(ashbloomMask, 1.0f - SmoothStep(3.0f, 6.8f, p.DistanceTo(new Vector2(-258.0f, 61.0f)) + fbmEdge * 0.8f));
        ashbloomMask = Mathf.Max(ashbloomMask, 1.0f - SmoothStep(3.0f, 6.8f, p.DistanceTo(new Vector2(-168.0f, 108.0f)) + fbmEdge * 0.8f));
        ashbloomMask = Mathf.Max(ashbloomMask, 1.0f - SmoothStep(4.5f, 10.5f, p.DistanceTo(new Vector2(172.0f, -175.0f)) + fbmEdge * 1.1f));
        float volcW = Mathf.Clamp(Mathf.Max(volcRidge, ashbloomMask * 0.42f), 0.0f, 1.0f);
        mossW *= (1.0f - volcW);

        // A = Riverbank gravel/damp mud along meandering channels + Highland Tarn
        float dMain = DistanceToRiverSpline(p, SampledMainRiver, out float hwMain, out float wyMain) - hwMain;
        float dCreek = DistanceToRiverSpline(p, SampledCreek, out float hwCreek, out float wyCreek) - hwCreek;
        float dEast = DistanceToRiverSpline(p, SampledEastRiver, out float hwEast, out float wyEast) - hwEast;
        float dTarn = p.DistanceTo(HighlandTarnCenter) - HighlandTarnRadius;
        float waterEdgeDist = Mathf.Min(Mathf.Min(dMain, dTarn), Mathf.Min(dCreek, dEast));
        float localWaterY = wyMain;
        if (dTarn <= dMain && dTarn <= dCreek && dTarn <= dEast) localWaterY = HighlandTarnWaterY;
        else if (dCreek <= dMain && dCreek <= dEast) localWaterY = wyCreek;
        else if (dEast <= dMain) localWaterY = wyEast;

        float bankW = 1.0f - SmoothStep(-0.8f, 4.8f, waterEdgeDist + fbmEdge * 2.0f);
        if (y < localWaterY + 0.70f && waterEdgeDist < 8.5f)
        {
            bankW = Mathf.Max(bankW, 1.0f - SmoothStep(localWaterY - 0.10f, localWaterY + 0.72f, y));
        }

        // Suppress moss/ash on roads (respecting tier ratios)
        float roadMossSuppress = 0.78f;
        if (roadW > 0.01f && roadW < 0.36f) roadMossSuppress = 0.55f;
        mossW *= (1.0f - roadW * roadMossSuppress);
        volcW *= (1.0f - roadW * 0.65f);

        return new Color(
            Mathf.Clamp(roadW, 0.0f, 1.0f),
            Mathf.Clamp(mossW, 0.0f, 1.0f),
            Mathf.Clamp(volcW, 0.0f, 1.0f),
            Mathf.Clamp(bankW, 0.0f, 1.0f));
    }

    private static void BuildGlobalTerrainGrid(
        out Vector3[] positions,
        out Vector3[] normals,
        out Color[] colors,
        out Vector2[] uvs)
    {
        int vertsX = QuadsX + 1; // 721
        int vertsZ = QuadsZ + 1; // 481
        int count = vertsX * vertsZ;
        positions = new Vector3[count];
        normals = new Vector3[count];
        colors = new Color[count];
        uvs = new Vector2[count];

        for (int gz = 0; gz < vertsZ; gz++)
        {
            float z = -HalfDepth + gz * GridStep;
            for (int gx = 0; gx < vertsX; gx++)
            {
                float x = -HalfWidth + gx * GridStep;
                float y = SampleHeight(x, z);
                int idx = gz * vertsX + gx;
                positions[idx] = new Vector3(x, y, z);
                uvs[idx] = new Vector2(gx / (float)QuadsX, gz / (float)QuadsZ);
            }
        }

        // Central finite-difference normals computed once across the full grid -> 0.0 seam diff across tiles
        for (int gz = 0; gz < vertsZ; gz++)
        {
            int gzPrev = Mathf.Max(0, gz - 1);
            int gzNext = Mathf.Min(vertsZ - 1, gz + 1);
            float dz = (gzNext - gzPrev) * GridStep;
            for (int gx = 0; gx < vertsX; gx++)
            {
                int gxPrev = Mathf.Max(0, gx - 1);
                int gxNext = Mathf.Min(vertsX - 1, gx + 1);
                float dx = (gxNext - gxPrev) * GridStep;

                int idx = gz * vertsX + gx;
                float y = positions[idx].Y;
                float hL = positions[gz * vertsX + gxPrev].Y;
                float hR = positions[gz * vertsX + gxNext].Y;
                float hD = positions[gzPrev * vertsX + gx].Y;
                float hU = positions[gzNext * vertsX + gx].Y;

                normals[idx] = new Vector3((hL - hR) / dx, 1.0f, (hD - hU) / dz).Normalized();

                float fwdDx = gx < QuadsX
                    ? (hR - y) / GridStep
                    : (SampleHeight(positions[idx].X + GridStep, positions[idx].Z) - y) / GridStep;
                float fwdDz = gz < QuadsZ
                    ? (hU - y) / GridStep
                    : (SampleHeight(positions[idx].X, positions[idx].Z + GridStep) - y) / GridStep;
                float ny = 1.0f / Mathf.Sqrt(1.0f + fwdDx * fwdDx + fwdDz * fwdDz);
                colors[idx] = SampleSplatWithNy(positions[idx].X, positions[idx].Z, y, ny);
            }
        }
    }

    public static ArrayMesh[] BuildTerrainTileMeshes()
    {
        BuildGlobalTerrainGrid(out Vector3[] gPos, out Vector3[] gNorm, out Color[] gCol, out Vector2[] gUv);
        int gVertsX = QuadsX + 1;
        int tVerts = TileQuads + 1; // 121
        int tVertCount = tVerts * tVerts;
        var meshes = new ArrayMesh[MeshTilesX * MeshTilesZ];

        for (int tz = 0; tz < MeshTilesZ; tz++)
        {
            int gz0 = tz * TileQuads;
            for (int tx = 0; tx < MeshTilesX; tx++)
            {
                int gx0 = tx * TileQuads;
                var pos = new Vector3[tVertCount];
                var nrm = new Vector3[tVertCount];
                var col = new Color[tVertCount];
                var uv = new Vector2[tVertCount];

                for (int lz = 0; lz < tVerts; lz++)
                {
                    int gRow = (gz0 + lz) * gVertsX + gx0;
                    int lRow = lz * tVerts;
                    for (int lx = 0; lx < tVerts; lx++)
                    {
                        int gi = gRow + lx;
                        int li = lRow + lx;
                        pos[li] = gPos[gi];
                        nrm[li] = gNorm[gi];
                        col[li] = gCol[gi];
                        uv[li] = gUv[gi];
                    }
                }

                var indices = new int[TileQuads * TileQuads * 6];
                int k = 0;
                for (int lz = 0; lz < TileQuads; lz++)
                {
                    for (int lx = 0; lx < TileQuads; lx++)
                    {
                        int v00 = lz * tVerts + lx;
                        int v10 = v00 + 1;
                        int v01 = (lz + 1) * tVerts + lx;
                        int v11 = v01 + 1;
                        indices[k++] = v00; indices[k++] = v10; indices[k++] = v01;
                        indices[k++] = v10; indices[k++] = v11; indices[k++] = v01;
                    }
                }

                var arrays = new Godot.Collections.Array();
                arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex] = pos;
                arrays[(int)Mesh.ArrayType.Normal] = nrm;
                arrays[(int)Mesh.ArrayType.Color] = col;
                arrays[(int)Mesh.ArrayType.TexUV] = uv;
                arrays[(int)Mesh.ArrayType.Index] = indices;

                var mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
                meshes[tz * MeshTilesX + tx] = mesh;
            }
        }
        return meshes;
    }

    public static ConcavePolygonShape3D[] BuildTerrainCollisionChunks()
    {
        BuildGlobalTerrainGrid(out Vector3[] gPos, out _, out _, out _);
        int gVertsX = QuadsX + 1;
        var shapes = new ConcavePolygonShape3D[CollisionChunksX * CollisionChunksZ];

        for (int cz = 0; cz < CollisionChunksZ; cz++)
        {
            int gz0 = cz * ChunkQuads;
            for (int cx = 0; cx < CollisionChunksX; cx++)
            {
                int gx0 = cx * ChunkQuads;
                var faces = new Vector3[ChunkQuads * ChunkQuads * 6];
                int k = 0;
                for (int lz = 0; lz < ChunkQuads; lz++)
                {
                    int row0 = (gz0 + lz) * gVertsX + gx0;
                    int row1 = (gz0 + lz + 1) * gVertsX + gx0;
                    for (int lx = 0; lx < ChunkQuads; lx++)
                    {
                        Vector3 p00 = gPos[row0 + lx];
                        Vector3 p10 = gPos[row0 + lx + 1];
                        Vector3 p01 = gPos[row1 + lx];
                        Vector3 p11 = gPos[row1 + lx + 1];
                        faces[k++] = p00; faces[k++] = p10; faces[k++] = p01;
                        faces[k++] = p10; faces[k++] = p11; faces[k++] = p01;
                    }
                }
                var shape = new ConcavePolygonShape3D();
                shape.SetFaces(faces);
                shapes[cz * CollisionChunksX + cx] = shape;
            }
        }
        return shapes;
    }

    public static ArrayMesh BuildTerrainMesh()
    {
        BuildGlobalTerrainGrid(out Vector3[] positions, out Vector3[] normals, out Color[] colors, out Vector2[] uvs);
        int vertsX = QuadsX + 1;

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

        AppendRibbon(SampledMainRiver, verts, normals, uvs, indices);
        AppendRibbon(SampledCreek, verts, normals, uvs, indices);
        AppendRibbon(SampledEastRiver, verts, normals, uvs, indices);
        AppendDisc(new Vector3(HighlandTarnCenter.X, HighlandTarnWaterY, HighlandTarnCenter.Y), HighlandTarnRadius * 1.06f, 32, verts, normals, uvs, indices);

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
        RiverSample[] samples,
        List<Vector3> verts,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<int> indices)
    {
        int startIndex = verts.Count;
        for (int i = 0; i < samples.Length; i++)
        {
            Vector2 right = new(-samples[i].Tangent.Y, samples[i].Tangent.X);
            float effectiveHalfWidth = samples[i].HalfWidth * 1.06f;
            float sampleY = samples[i].WaterY;

            Vector2 pL = samples[i].Pos - right * effectiveHalfWidth;
            Vector2 pR = samples[i].Pos + right * effectiveHalfWidth;

            verts.Add(new Vector3(pL.X, sampleY, pL.Y));
            verts.Add(new Vector3(pR.X, sampleY, pR.Y));
            normals.Add(Vector3.Up);
            normals.Add(Vector3.Up);
            uvs.Add(new Vector2(0.0f, samples[i].AccumLen * 0.05f));
            uvs.Add(new Vector2(1.0f, samples[i].AccumLen * 0.05f));
        }

        for (int i = 0; i < samples.Length - 1; i++)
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

    private static void AppendDisc(
        Vector3 center,
        float radius,
        int segments,
        List<Vector3> verts,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<int> indices)
    {
        int centerIdx = verts.Count;
        verts.Add(center);
        normals.Add(Vector3.Up);
        uvs.Add(new Vector2(0.5f, 0.5f));

        for (int i = 0; i <= segments; i++)
        {
            float ang = (Mathf.Tau * i) / segments;
            float cx = Mathf.Cos(ang);
            float cz = Mathf.Sin(ang);
            verts.Add(new Vector3(center.X + cx * radius, center.Y, center.Z + cz * radius));
            normals.Add(Vector3.Up);
            uvs.Add(new Vector2(0.5f + cx * 0.5f, 0.5f + cz * 0.5f));
        }

        for (int i = 0; i < segments; i++)
        {
            indices.Add(centerIdx);
            indices.Add(centerIdx + 1 + i);
            indices.Add(centerIdx + 2 + i);
        }
    }
}
