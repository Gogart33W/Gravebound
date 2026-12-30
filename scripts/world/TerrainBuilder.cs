using System;
using System.Collections.Generic;
using Godot;

namespace Gravebound.World;

[GlobalClass]
public partial class TerrainBuilder : Node3D
{
    public const float WorldWidth = 780.0f;
    public const float WorldDepth = 501.0f;
    public const float HalfWidth = WorldWidth * 0.5f;   // 390.0
    public const float HalfDepth = WorldDepth * 0.5f;   // 250.5
    public const float GridStep = 1.5f;
    public const int QuadsX = 520;
    public const int QuadsZ = 334;

    public float GetHeightAt(float x, float z) => SampleHeight(x, z);
    public float GetRoadDistance(float x, float z) => NearestRoadDistanceAndHeight(new Vector2(x, z), out _);
    public Godot.Collections.Array GetRoadPolylines()
    {
        var result = new Godot.Collections.Array();
        for (int i = 0; i < RoadPolylines.Length; i++)
        {
            var pts = new Godot.Collections.Array();
            for (int j = 0; j < RoadPolylines[i].Length; j++)
            {
                pts.Add(RoadPolylines[i][j]);
            }
            result.Add(pts);
        }
        return result;
    }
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

    // Stabilize all 8 bridge approach banks across the 4 river/creek crossings so full bridge width
    // meets flat, continuous terrain with zero riverbank collapse or approach troughs.
    private static readonly BridgeheadSpec[] Bridgeheads =
    {
        // 1. Creek Bridge (WoodenStoneBridge14 at (-100, 106), crossing dir = (0.9734, -0.2290))
        new(-110.2f, 108.4f, 4.5f, 8.0f, 0.40f),
        new(-89.8f, 103.6f, 4.5f, 8.0f, 0.40f),
        // 2. Main River Stone Bridge (WoodenStoneBridge24 at (102, 34), E-W along Z=34)
        new(84.5f, 34.0f, 5.6f, 9.0f, 0.65f),
        new(119.5f, 34.0f, 5.6f, 9.0f, 0.65f),
        // 3. Oakhaven SE Stone Bridge (WoodenStoneBridge14 at (228, 62) over EastRiverPoints, dir = (0.65, 0.76))
        new(221.2f, 54.0f, 4.6f, 8.0f, 0.75f),
        new(234.8f, 70.0f, 4.6f, 8.0f, 0.75f),
        // 4. SW Foothills Crossing (WoodenStoneBridge24 centered at (138, 78) over MainRiverPoints, dir = (-0.822, 0.569))
        new(152.4f, 68.0f, 5.6f, 9.0f, 0.65f),
        new(123.6f, 88.0f, 5.6f, 9.0f, 0.65f),
    };

    private static readonly Vector2[] MainRiverPoints =
    {
        new(-28.0f, -250.0f),
        new(-8.0f, -205.0f),
        new(-22.0f, -162.0f),
        new(18.0f, -124.0f),
        new(54.0f, -96.0f),
        new(44.0f, -56.0f),
        new(76.0f, -24.0f),
        new(100.0f, 12.0f),
        new(102.0f, 34.0f),   // MainRiverBridge_West (E-W bridge -> N-S river tangent)
        new(108.0f, 48.0f),
        new(124.0f, 58.0f),
        new(138.0f, 78.0f),   // SWFoothillsCrossing_South (river tangent ~(0.57, 0.82))
        new(154.0f, 98.0f),
        new(184.0f, 106.0f),
        new(212.0f, 108.0f),  // Confluence with EastRiver
        new(236.0f, 138.0f),
        new(224.0f, 178.0f),
        new(268.0f, 214.0f),
        new(310.0f, 250.0f)
    };

    private static readonly Vector2[] CreekPoints =
    {
        new(-124.0f, 12.0f),
        new(-118.0f, 36.0f),
        new(-126.0f, 62.0f),
        new(-108.0f, 86.0f),
        new(-100.0f, 106.0f), // CreekBridge_AshgravesFord
        new(-94.0f, 132.0f),
        new(-106.0f, 162.0f),
        new(-84.0f, 194.0f),
        new(-72.0f, 224.0f),
        new(-76.0f, 250.0f)
    };

    private static readonly Vector2[] EastRiverPoints =
    {
        new(388.0f, -12.0f),
        new(344.0f, -2.0f),
        new(308.0f, 22.0f),
        new(274.0f, 24.0f),
        new(248.0f, 46.0f),
        new(228.0f, 62.0f),   // OakhavenSEBridge_East
        new(214.0f, 82.0f),
        new(212.0f, 108.0f)
    };

    private readonly struct RiverSample
    {
        public readonly Vector2 Pos;
        public readonly Vector2 Tangent;
        public readonly float HalfWidth;
        public readonly float AccumLen;

        public RiverSample(Vector2 pos, Vector2 tangent, float halfWidth, float accumLen)
        {
            Pos = pos;
            Tangent = tangent;
            HalfWidth = halfWidth;
            AccumLen = accumLen;
        }
    }

    private static readonly Vector2[] BridgeCenters =
    {
        new(-100.0f, 106.0f),
        new(102.0f, 34.0f),
        new(138.0f, 78.0f),
        new(228.0f, 62.0f),
    };

    private static readonly RiverSample[] SampledMainRiver = BuildCatmullRomRiver(MainRiverPoints, 9.2f, 3.5f, false);
    private static readonly RiverSample[] SampledCreek = BuildCatmullRomRiver(CreekPoints, 4.8f, 3.5f, true);
    private static readonly RiverSample[] SampledEastRiver = BuildCatmullRomRiver(EastRiverPoints, 6.4f, 3.5f, false);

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
                ["accum_len"] = src[i].AccumLen
            };
            arr.Add(d);
        }
        return arr;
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

    private static RiverSample[] BuildCatmullRomRiver(Vector2[] ctrl, float baseHalfWidth, float stepMeters, bool taperStart)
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
            if (taperStart && accum < 14.0f)
            {
                hw *= Mathf.Lerp(0.18f, 1.0f, SmoothStep(0.0f, 14.0f, accum));
            }
            result[i] = new RiverSample(raw[i], tangent, hw, accum);
        }
        return result;
    }

    private static readonly Vector2[][] RoadPolylines =
    {
        // 1. Main Spine Road (Beats 1 -> 10): Awakening -> Crossroads -> Cemetery (W & N perp gates) -> Abbey (W & E gates) -> Creek Bridge -> Ambush -> Watchtower Junction -> Main Bridge -> Oakhaven West Gatehouse
        new[]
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
            new Vector2(81.0f, 40.0f),
            new Vector2(82.0f, 34.0f),
            new Vector2(102.0f, 34.0f),
            new Vector2(122.0f, 34.0f),
            new Vector2(130.0f, 26.0f),
            new Vector2(134.0f, 14.0f),
            new Vector2(137.0f, 2.0f),
            new Vector2(141.0f, -4.0f),
            new Vector2(146.0f, -6.0f),
            new Vector2(153.0f, -6.0f)
        },
        // 2. Beat 4 NW Forgotten Crypts Loop (passes south of Crypt Forecourt Gate at (-248, 62), merges outside Abbey West Gate)
        new[]
        {
            new Vector2(-260.0f, 130.0f),
            new Vector2(-270.0f, 112.0f),
            new Vector2(-274.0f, 94.0f),
            new Vector2(-265.0f, 78.0f),
            new Vector2(-248.0f, 68.0f),
            new Vector2(-202.0f, 68.0f),
            new Vector2(-174.0f, 96.0f),
            new Vector2(-166.0f, 96.0f)
        },
        // 3. Beat 7 Deadwood Stalker Glade Spur
        new[]
        {
            new Vector2(-26.0f, 70.0f),
            new Vector2(-42.0f, 34.0f),
            new Vector2(-60.0f, -6.0f)
        },
        // 4. Beat 8 Cragpass Gate Spur (bypasses Watchtower shifted east to (43, 18))
        new[]
        {
            new Vector2(32.0f, 32.0f),
            new Vector2(20.0f, 18.0f),
            new Vector2(16.0f, -22.0f),
            new Vector2(14.0f, -74.0f),
            new Vector2(14.0f, -90.0f)
        },
        // 5. Stage 2 Foothills: South Postern (176, 26) -> SW Foothills Crossing (138, 78) -> Standing Stones -> Catacombs Entrance
        new[]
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
        },
        // 6. Stage 4 SE Gatehouse (209, 18) -> SE Bridge -> RotmireSwampGate -> ZoneEntrance_Rotmire
        new[]
        {
            new Vector2(209.0f, 18.0f),
            new Vector2(215.0f, 24.0f),
            new Vector2(221.2f, 54.0f),
            new Vector2(228.0f, 62.0f),
            new Vector2(234.8f, 70.0f),
            new Vector2(242.0f, 74.0f)
        },
        // 7. Stage 5 NE Gatehouse (209, -30) -> ObsidianPassGate -> Vanguard -> Switchbacks -> NecropolisEntrance
        new[]
        {
            new Vector2(209.0f, -30.0f),
            new Vector2(226.0f, -42.0f),
            new Vector2(254.0f, -64.0f),
            new Vector2(284.0f, -92.0f),
            new Vector2(314.0f, -122.0f),
            new Vector2(344.0f, -158.0f)
        },
        // 8. NW Forgotten Crypts Gate Spur (enters CryptNW_Gate (-248, 62) into forecourt)
        new[]
        {
            new Vector2(-248.0f, 68.0f),
            new Vector2(-248.0f, 62.0f),
            new Vector2(-248.0f, 53.5f)
        },
        // 9. Deadwood Obelisk Spur (connects spine road to obelisk_deadwood plaza at (16, 36))
        new[]
        {
            new Vector2(19.6f, 40.9f),
            new Vector2(18.5f, 38.8f)
        },
        // 10. Obsidian Ritual Circle Spur (ascends from (292, -100) clear of Rid2_Tower/Brazier to (262, -125))
        new[]
        {
            new Vector2(292.0f, -100.0f),
            new Vector2(284.0f, -110.0f),
            new Vector2(273.0f, -119.0f),
            new Vector2(262.0f, -125.0f)
        }
    };

    private static readonly PlateauSpec[] Plateaus =
    {
        // Ashgraves landmarks
        new(-340.0f, 170.0f, 13.5f, 23.0f, 0.15f), // Beat 1: Sunken Awakening Cairn (HeroSpawn + Barrow perimeter)
        new(-260.0f, 130.0f, 17.0f, 26.0f, 0.40f), // Beat 2: Ashgraves Crossroads + Order Waystation + obelisk_ashgraves
        new(-190.0f, 160.0f, 22.0f, 31.0f, 0.40f), // Beat 3: Flat 36x32m Fenced Cemetery Compound
        new(-248.0f, 54.0f, 17.5f, 26.0f, 0.80f),  // Beat 4: NW Forgotten Crypts 4-sided Compound
        new(-156.0f, 96.0f, 16.0f, 26.0f, 0.50f),  // Beat 5: Ruined Gothic Stone Abbey (20x20m)
        new(-80.0f, 110.0f, 8.0f, 13.5f, 0.45f),   // Beat 6: Creek Bridgehead Outpost
        // Deadwood Road & Stalker Glade
        new(-26.0f, 70.0f, 20.5f, 28.0f, 0.50f),   // Beat 7: Deadwood Raider Caravan Camp
        new(-60.0f, -6.0f, 14.0f, 24.0f, 0.50f),   // Beat 7: Deadwood Stalker Glade & Hunter Lodge
        new(43.0f, 18.0f, 5.0f, 8.8f, 1.60f),      // Beat 8: Elevated Watchtower Overlook (flush threshold pad)
        new(32.0f, 32.0f, 5.5f, 10.5f, 0.70f),     // Beat 8: Watchtower Road Junction (flat 0.70m)
        new(16.0f, -24.0f, 13.0f, 21.0f, 0.95f),   // Beat 8: Cragpass Border Guardhouse
        new(14.0f, -74.0f, 4.5f, 7.5f, 1.20f),     // Beat 8: CragpassWardGate & CacheDrop_WhisperingTower
        new(14.0f, -90.0f, 5.5f, 9.0f, 1.20f),     // Beat 8: ZoneEntrance_Cragpass
        new(16.0f, 36.0f, 4.5f, 8.5f, 0.70f),      // Beat 8b: obelisk_deadwood Plaza
        new(64.0f, 78.0f, 15.0f, 24.0f, 0.65f),    // Beat 9: Deadwood South Ruined Inn & Roadblock
        new(128.0f, 20.0f, 11.0f, 18.0f, 0.78f),   // Beat 9b: Oakhaven Outer West Barbican
        // Oakhaven Bastion (symmetric octagon centered (185, -6) + elevated Keep Citadel)
        new(185.0f, -6.0f, 40.5f, 45.0f, 1.10f),   // Beat 10: Oakhaven Bastion Courtyard, Wall Ring & BastionSpur seating
        new(185.0f, -26.5f, 7.0f, 10.8f, 2.40f),  // Beat 10: Oakhaven Keep Citadel Terrace
        // Catacombs Foothills (Stage 2)
        new(157.0f, 62.0f, 10.8f, 14.5f, 0.68f),   // SW Crossing Outpost
        new(96.0f, 108.0f, 14.5f, 23.5f, 1.20f),   // Standing Stones Wayshrine
        new(54.0f, 134.0f, 10.0f, 20.0f, 1.70f),   // Foothill Switchback
        new(44.0f, 126.0f, 4.8f, 9.5f, 1.70f),     // Foo3_Crypt flat pad
        new(58.0f, 150.0f, 13.0f, 20.0f, 1.88f),   // Catacombs Siege Outpost
        new(72.0f, 173.0f, 7.2f, 11.5f, 2.30f),    // CatacombsEntrance + Wings + SpawnFromCatacombs
        // Obsidian Ridge (Stage 5)
        new(226.0f, -42.0f, 4.5f, 7.5f, 1.40f),    // ObsidianPassGate (tightened so ObsidianFlankWall_W/E sit on ridge shoulders)
        new(254.0f, -64.0f, 14.5f, 22.5f, 2.30f),  // Ridge Vanguard Camp
        new(284.0f, -92.0f, 11.5f, 16.5f, 3.80f),  // Ruined Watch-Post (tightened to avoid pulling down Ritual spur)
        new(314.0f, -122.0f, 10.0f, 20.0f, 5.20f), // Volcanic Switchback
        new(344.0f, -158.0f, 8.5f, 13.0f, 6.80f)   // NecropolisEntrance + SpawnFromNecropolis (tightened forecourt)
    };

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
        => NearestRoadDistanceAndHeightFiltered(p, RoadPolylines.Length, out roadHeight);

    private static float NearestRoadDistanceAndHeightFiltered(Vector2 p, int maxPolylines, out float roadHeight)
    {
        float minD = float.MaxValue;
        roadHeight = 0.5f;

        // Height profiles along road vertices matching plateaus
        int count = Mathf.Min(maxPolylines, RoadPolylines.Length);
        for (int r = 0; r < count; r++)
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

    private static float GetEndpointBaseHeight(Vector2 pt)
    {
        // Obsidian Ritual Circle spur (292, -100) -> (284, -110) -> (273, -119) -> (262, -125)
        if (pt.X >= 256.0f && pt.X <= 268.0f && pt.Y <= -118.0f) return 11.88f;
        if (pt.X >= 268.0f && pt.X <= 278.0f && pt.Y <= -112.0f) return 9.80f;
        if (pt.X >= 278.0f && pt.X <= 288.0f && pt.Y <= -105.0f) return 7.10f;
        if (pt.X >= 288.0f && pt.X <= 296.0f && pt.Y <= -96.0f && pt.Y >= -104.0f) return 4.17f;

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
        if (pt.X > 165.0f && pt.Y > 40.0f && pt.Y < 58.0f) return 0.90f; // South Postern descent

        // Stage 2 Foothills & SW Crossing
        if (pt.X >= 118.0f && pt.X <= 156.0f && pt.Y >= 64.0f && pt.Y <= 92.0f) return 0.65f;
        if (pt.X > 85.0f && pt.X < 108.0f && pt.Y > 98.0f && pt.Y < 118.0f) return 1.20f;
        if (pt.X > 76.0f && pt.X <= 85.0f && pt.Y >= 114.0f && pt.Y <= 122.0f) return 1.38f;
        if (pt.X > 62.0f && pt.X <= 76.0f && pt.Y >= 122.0f && pt.Y <= 130.0f) return 1.56f;
        if (pt.X > 55.0f && pt.X <= 62.0f && pt.Y > 128.0f && pt.Y <= 136.0f) return 1.65f;
        if (pt.X > 44.0f && pt.X < 64.0f && pt.Y > 136.0f && pt.Y <= 146.0f) return 1.70f;
        if (pt.X > 55.0f && pt.X < 65.0f && pt.Y > 146.0f && pt.Y < 160.0f) return 1.92f;
        if (pt.X > 64.0f && pt.X < 74.0f && pt.Y >= 160.0f && pt.Y <= 169.0f) return 2.16f;
        if (pt.X > 62.0f && pt.X < 84.0f && pt.Y > 169.0f) return 2.30f;

        // Main River Bridge, smoothed Oakhaven West approach ramp, & West-Bank Plaza
        if (pt.X > 139.0f && pt.X < 145.0f && pt.Y >= -6.5f && pt.Y <= 0.0f) return 1.06f;
        if (pt.X > 135.0f && pt.X <= 139.0f && pt.Y > 0.0f && pt.Y <= 8.0f) return 0.98f;
        if (pt.X > 132.0f && pt.X <= 136.0f && pt.Y > 8.0f && pt.Y <= 20.0f) return 0.88f;
        if (pt.X > 126.0f && pt.X <= 132.0f && pt.Y > 20.0f && pt.Y <= 30.0f) return 0.75f;
        if (pt.X >= 42.0f && pt.X <= 126.0f && pt.Y >= 26.0f && pt.Y <= 88.0f) return 0.65f;

        // Cragpass Spur, Deadwood Obelisk Spur & Watchtower
        if (pt.Y < -65.0f && pt.X > 0.0f && pt.X < 30.0f) return 1.20f;
        if (pt.Y < -10.0f && pt.X > 10.0f && pt.X < 35.0f) return 0.95f;
        if (pt.X >= 14.0f && pt.X < 40.0f && pt.Y > 12.0f && pt.Y <= 43.0f) return 0.70f;

        // Deadwood Road & Stalker Glade
        if (pt.X > -4.0f && pt.X < 12.0f && pt.Y > 44.0f && pt.Y < 60.0f) return 0.60f;
        if (pt.X >= -70.0f && pt.X <= -18.0f && pt.Y >= -16.0f && pt.Y <= 80.0f) return 0.50f;
        if (pt.X >= -74.0f && pt.X <= -54.0f && pt.Y > 78.0f && pt.Y < 98.0f) return 0.45f;

        // Creek Bridge
        if (pt.X >= -116.0f && pt.X <= -84.0f && pt.Y >= 98.0f && pt.Y <= 116.0f) return 0.40f;

        // NW Forgotten Crypts Loop & Ruined Abbey
        if (pt.X < -230.0f && pt.Y < 75.0f) return 0.80f;
        if (pt.X <= -258.0f && pt.Y >= 75.0f && pt.Y <= 85.0f) return 0.72f;
        if (pt.X < -265.0f && pt.Y < 105.0f) return 0.60f;
        if (pt.X < -265.0f && pt.Y >= 105.0f && pt.Y < 120.0f) return 0.48f;
        if (pt.X < -190.0f && pt.Y < 80.0f) return 0.65f;
        if (pt.X < -140.0f && pt.Y < 106.0f) return 0.50f;
        if (pt.X < -120.0f && pt.Y < 142.0f) return 0.45f;

        // Ashgraves West
        if (pt.X < -320.0f) return 0.15f;
        if (pt.X < -285.0f) return 0.35f;
        return 0.40f;
    }

    private static float DistanceToRiverSpline(Vector2 p, RiverSample[] samples, out float localHalfWidth)
    {
        float minD = float.MaxValue;
        localHalfWidth = samples.Length > 0 ? samples[0].HalfWidth : 6.0f;
        for (int i = 0; i < samples.Length - 1; i++)
        {
            float d = DistanceToSegment(p, samples[i].Pos, samples[i + 1].Pos, out float t);
            if (d < minD)
            {
                minD = d;
                localHalfWidth = Mathf.Lerp(samples[i].HalfWidth, samples[i + 1].HalfWidth, t);
            }
        }
        return minD;
    }

    public static float SampleHeight(float x, float z)
    {
        Vector2 p = new(x, z);
        Vector2 w = DomainWarp(x, z, 0.0065f, 34.0f);

        // 1. Domain-warped FBM rolling valleys & foothills (replaces flat ±1.33m Sin/Cos pancake)
        float macroFbm = Fbm01(w.X * 0.0095f, w.Y * 0.0095f, 5);
        float detailFbm = FbmSigned(x * 0.024f, z * 0.024f, 3);
        float ridgedMid = RidgedFbm(w.X * 0.014f + 7.1f, w.Y * 0.014f - 3.4f, 4);
        float h = 0.35f + macroFbm * 4.8f + detailFbm * 0.90f;

        // 2. Organic domain-warped biome elevation trends matching Game_map.jpg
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

        float nonSpurRoadDist = NearestRoadDistanceAndHeightFiltered(p, RoadPolylines.Length - 1, out float roadH);
        float spurDist = PolylineDistanceAndHeight(p, RoadPolylines[RoadPolylines.Length - 1], out float spurH);
        float roadDist = Mathf.Min(nonSpurRoadDist, spurDist);
        float riverDist = DistanceToRiverSpline(p, SampledMainRiver, out float mainHw);
        float creekDist = DistanceToRiverSpline(p, SampledCreek, out float creekHw);
        float eastRiverDist = DistanceToRiverSpline(p, SampledEastRiver, out float eastHw);

        float plateauMask = 0.0f;
        float plateauCoreMask = 0.0f;
        for (int i = 0; i < Plateaus.Length; i++)
        {
            ref readonly PlateauSpec pl = ref Plateaus[i];
            float d = p.DistanceTo(new Vector2(pl.X, pl.Z));
            if (d < pl.OuterRadius + 3.0f)
            {
                plateauMask = Mathf.Max(plateauMask, 1.0f - SmoothStep(pl.InnerRadius, pl.OuterRadius + 3.0f, d));
                plateauCoreMask = Mathf.Max(plateauCoreMask, 1.0f - SmoothStep(pl.InnerRadius * 0.65f, pl.InnerRadius, d));
            }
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
        float poiSuppress = Mathf.Max(Mathf.Max(plateauMask, bridgeSuppress), Mathf.Max(hubSuppress, cemSuppress));

        // 2b. Off-road rolling hills & wooded mountain shoulders (outside Catmull-Rom variable-width riverbanks)
        float offRoadMask = SmoothStep(7.5f, 18.0f, nonSpurRoadDist);
        float offRiverMask = SmoothStep(mainHw * 0.95f, mainHw + 6.5f, riverDist)
                           * SmoothStep(creekHw * 0.95f, creekHw + 5.0f, creekDist)
                           * SmoothStep(eastHw * 0.95f, eastHw + 5.5f, eastRiverDist);
        float valleyMask = offRoadMask * (1.0f - poiSuppress) * offRiverMask;
        if (valleyMask > 0.001f)
        {
            float ridgeLift = ridgedMid * (4.2f + nwHillW * 12.5f + neRidgeW * 20.0f + southHillW * 9.0f + centralDivideW * 10.0f);
            float biomeLift = nwHillW * 4.5f + neRidgeW * 7.0f + southHillW * 3.0f + centralDivideW * 4.0f;
            h += (ridgeLift + biomeLift) * valleyMask;
        }

        // 3. Smooth road corridors with 0.12m road rut & 0.10m grassy verge shoulders (Polylines 0..8)
        if (nonSpurRoadDist < 15.0f)
        {
            float roadBlend = 1.0f - SmoothStep(3.4f, 15.0f, nonSpurRoadDist);
            h = Mathf.Lerp(h, roadH, roadBlend * 0.96f);

            float rutMask = 1.0f - SmoothStep(1.4f, 3.2f, nonSpurRoadDist);
            float vergeShoulder = 0.0f;
            if (nonSpurRoadDist >= 3.0f && nonSpurRoadDist <= 5.8f)
            {
                float vergeT = Mathf.Clamp((nonSpurRoadDist - 3.0f) / 2.8f, 0.0f, 1.0f);
                vergeShoulder = Mathf.Sin(vergeT * Mathf.Pi) * 0.10f;
            }
            float roadDetailSuppress = (1.0f - hubSuppress) * (1.0f - bridgeSuppress) * (1.0f - plateauCoreMask * 0.90f);
            h += (vergeShoulder - 0.12f * rutMask) * roadDetailSuppress;
        }

        // 4. Flat landmark & combat plateaus
        for (int i = 0; i < Plateaus.Length; i++)
        {
            ref readonly PlateauSpec pl = ref Plateaus[i];
            float d = p.DistanceTo(new Vector2(pl.X, pl.Z));
            if (d < pl.OuterRadius)
            {
                float wPl = 1.0f - SmoothStep(pl.InnerRadius, pl.OuterRadius, d);
                h = Mathf.Lerp(h, pl.Height, wPl);
            }
        }

        // 4b. NE Obsidian Ritual Circle Volcanic Promontory & Spur Spine (zero circular moat)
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

        // Guarantee entire 36x32m rectangular Ashgraves Cemetery compound (X in [-208,-172], Z in [144,176]) sits flat at Y=0.40m
        float cemBoxDist = Mathf.Max(Mathf.Abs(x + 190.0f) - 18.5f, Mathf.Abs(z - 160.0f) - 16.5f);
        if (cemBoxDist < 5.0f)
        {
            float cemW = 1.0f - SmoothStep(0.0f, 5.0f, cemBoxDist);
            h = Mathf.Lerp(h, 0.40f, cemW);
        }

        // Keep inland non-riverbed terrain safely above the -0.20m water plane
        if (offRiverMask > 0.001f)
        {
            h = Mathf.Lerp(h, Mathf.Max(h, 0.12f), offRiverMask);
        }

        // 5. Sculpted Interior Gate-Flanking Mountain Massifs (broad ridged ridges tied into rivers, preserving road & hub perimeters)
        float hubWallClear = SmoothStep(42.2f, 46.8f, p.DistanceTo(new Vector2(185.0f, -6.0f)));
        float roadCorridorClear = SmoothStep(5.2f, 8.2f, roadDist);
        float catForecourtClear = SmoothStep(7.8f, 11.6f, p.DistanceTo(new Vector2(72.0f, 173.0f)));
        float necForecourtClear = SmoothStep(7.8f, 11.8f, p.DistanceTo(new Vector2(344.0f, -158.0f)));
        float promClear = SmoothStep(8.5f, 16.0f, rProm);
        float massifNoise = 0.80f + 0.45f * ridgedMid;

        float massifAdd = 0.0f;
        // Oakhaven Bastion NW/SW/SE perimeter bluffs tying cleanly into MainRiver & EastRiver
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(149.0f, -23.0f), new(75.0f, -26.0f), 3.2f, 10.0f, 10.5f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(166.0f, 28.0f), new(118.0f, 52.0f), 3.6f, 10.0f, 12.0f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(138.0f, 44.0f), new(122.0f, 58.0f), 3.2f, 9.0f, 12.0f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(198.0f, 29.0f), new(202.0f, 54.0f), 3.2f, 10.0f, 10.5f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(202.0f, 54.0f), new(218.0f, 82.0f), 3.2f, 10.0f, 10.5f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(219.0f, 8.0f), new(260.0f, 40.0f), 3.2f, 10.0f, 10.5f * massifNoise) * hubWallClear * roadCorridorClear);

        // CragpassWardGate (14, -74) saddle massif & NW mountain divide
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(20.0f, -74.0f), new(56.0f, -72.0f), 5.0f, 14.0f, 15.5f * massifNoise) * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(8.0f, -74.0f), new(-42.0f, -74.0f), 5.0f, 16.0f, 18.0f * massifNoise) * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-42.0f, -74.0f), new(-34.0f, -114.0f), 6.0f, 18.0f, 20.0f * massifNoise) * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-34.0f, -114.0f), new(32.0f, -120.0f), 6.0f, 18.0f, 20.0f * massifNoise) * roadCorridorClear);

        // RotmireSwampGate (236, 71) rocky gorge into EastRiver + back-closure
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(231.0f, 74.0f), new(218.0f, 85.0f), 3.0f, 9.0f, 10.0f * massifNoise) * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(241.0f, 67.0f), new(258.0f, 45.0f), 3.0f, 9.0f, 10.0f * massifNoise) * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(258.0f, 45.0f), new(260.0f, 82.0f), 4.0f, 12.0f, 12.0f * massifNoise) * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(260.0f, 82.0f), new(238.0f, 94.0f), 4.0f, 12.0f, 12.0f * massifNoise) * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(238.0f, 94.0f), new(218.0f, 85.0f), 4.0f, 12.0f, 12.0f * massifNoise) * roadCorridorClear);

        // ObsidianPassGate (226, -42) volcanic mountain ridge (two-tier SE shoulder below IsoCamera + tall eastern massif set back)
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(220.0f, -49.0f), new(218.0f, -250.0f), 4.5f, 16.0f, 20.0f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(220.0f, -49.0f), new(201.0f, -38.0f), 2.8f, 9.0f, 11.5f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(232.5f, -35.5f), new(223.5f, -24.5f), 1.8f, 5.0f, 3.6f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(233.0f, -35.0f), new(252.0f, -26.0f), 2.0f, 6.0f, 4.2f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(253.0f, -26.0f), new(258.0f, -15.0f), 4.5f, 11.0f, 18.0f * massifNoise) * hubWallClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(253.0f, -26.0f), new(385.0f, -18.0f), 4.5f, 11.0f, 18.0f * massifNoise) * hubWallClear * roadCorridorClear);

        // NE Obsidian Ritual Circle (262, -125) asymmetric N/NW volcanic spurs
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(254.0f, -138.0f), new(240.0f, -148.0f), 4.0f, 11.0f, 6.5f * massifNoise) * promClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(268.0f, -138.0f), new(276.0f, -150.0f), 4.0f, 11.0f, 6.5f * massifNoise) * promClear * roadCorridorClear);

        // NecropolisEntrance (344, -158) rear volcanic mountain massif wrapping behind gate & wings
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(335.0f, -162.0f), new(342.0f, -172.0f), 5.0f, 13.0f, 16.0f * massifNoise) * necForecourtClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(342.0f, -172.0f), new(356.0f, -170.0f), 5.0f, 13.0f, 16.0f * massifNoise) * necForecourtClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(356.0f, -170.0f), new(357.0f, -156.0f), 5.0f, 13.0f, 16.0f * massifNoise) * necForecourtClear * roadCorridorClear);

        // CatacombsEntrance (72, 174) rear mountain massif behind Z >= 178
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(52.0f, 182.0f), new(62.0f, 194.0f), 6.0f, 16.0f, 18.0f * massifNoise) * catForecourtClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(62.0f, 194.0f), new(82.0f, 194.0f), 6.0f, 16.0f, 20.0f * massifNoise) * catForecourtClear * roadCorridorClear);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(82.0f, 194.0f), new(92.0f, 182.0f), 6.0f, 16.0f, 18.0f * massifNoise) * catForecourtClear * roadCorridorClear);

        // Ashgraves Funneling Divides (steer HeroSpawn -> Crossroads -> Cemetery/CryptNW -> Abbey -> CreekBridge)
        float abbeyClear = SmoothStep(10.0f, 15.0f, p.DistanceTo(new Vector2(-156.0f, 96.0f)));
        float ashFunnelMask = roadCorridorClear * (1.0f - cemSuppress) * abbeyClear;
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-304.0f, 176.0f), new(-274.0f, 170.0f), 4.5f, 5.5f, 13.5f * massifNoise) * ashFunnelMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-274.0f, 170.0f), new(-216.0f, 166.0f), 4.5f, 5.5f, 13.5f * massifNoise) * ashFunnelMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-250.0f, 98.0f), new(-224.0f, 90.0f), 5.0f, 5.5f, 14.0f * massifNoise) * ashFunnelMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-224.0f, 90.0f), new(-200.0f, 90.0f), 5.0f, 5.5f, 14.0f * massifNoise) * ashFunnelMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-244.0f, 134.0f), new(-236.0f, 114.0f), 5.0f, 5.5f, 14.0f * massifNoise) * ashFunnelMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-244.0f, 134.0f), new(-202.0f, 132.0f), 5.5f, 5.5f, 14.0f * massifNoise) * ashFunnelMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-160.0f, 118.0f), new(-132.0f, 118.0f), 6.5f, 5.5f, 14.0f * massifNoise) * ashFunnelMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-148.0f, 70.0f), new(-132.0f, 40.0f), 4.0f, 6.0f, 13.5f * massifNoise) * roadCorridorClear * offRiverMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-242.0f, 180.0f), new(-206.0f, 188.0f), 4.5f, 5.5f, 13.5f * massifNoise) * ashFunnelMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-206.0f, 188.0f), new(-162.0f, 182.0f), 4.5f, 5.5f, 13.5f * massifNoise) * ashFunnelMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-162.0f, 182.0f), new(-146.0f, 164.0f), 4.0f, 5.5f, 13.5f * massifNoise) * ashFunnelMask);

        // Deadwood Sightline Canyon Ridges (steer CreekBridge -> Ambush -> WatchtowerJct -> south loop -> MainBridge)
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-84.0f, 86.0f), new(-46.0f, 44.0f), 4.0f, 6.0f, 13.5f * massifNoise) * roadCorridorClear * offRiverMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-12.0f, 42.0f), new(8.0f, 22.0f), 3.5f, 5.5f, 13.5f * massifNoise) * roadCorridorClear * offRiverMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(62.0f, 18.0f), new(76.0f, 16.0f), 3.5f, 5.5f, 13.5f * massifNoise) * roadCorridorClear * offRiverMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(58.0f, 36.0f), new(66.0f, 48.0f), 4.0f, 4.5f, 13.5f * massifNoise) * roadCorridorClear * offRiverMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-54.0f, 108.0f), new(-22.0f, 92.0f), 4.0f, 5.5f, 13.5f * massifNoise) * roadCorridorClear * offRiverMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(-22.0f, 92.0f), new(8.0f, 74.0f), 4.0f, 5.5f, 13.5f * massifNoise) * roadCorridorClear * offRiverMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(8.0f, 74.0f), new(30.0f, 50.0f), 4.0f, 5.0f, 13.5f * massifNoise) * roadCorridorClear * offRiverMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(30.0f, 50.0f), new(40.0f, 76.0f), 4.0f, 5.0f, 13.5f * massifNoise) * roadCorridorClear * offRiverMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(40.0f, 76.0f), new(54.0f, 96.0f), 4.0f, 5.0f, 13.5f * massifNoise) * roadCorridorClear * offRiverMask);
        massifAdd = Mathf.Max(massifAdd, RidgeDelta(p, new(54.0f, 96.0f), new(84.0f, 92.0f), 4.0f, 5.5f, 13.5f * massifNoise) * roadCorridorClear * offRiverMask);

        h += massifAdd * (1.0f - bridgeSuppress);

        // 6. Organic Enclosing Basin Rim (+20m..+45m ridged mountain peaks, domain-warped inward)
        float rimWarp = FbmSigned(x * 0.012f + 41.0f, z * 0.012f - 17.0f, 3) * 18.0f;
        float rimDistX = (HalfWidth - Mathf.Abs(x)) + rimWarp * 0.65f;
        float rimDistZ = (HalfDepth - Mathf.Abs(z)) + rimWarp * 0.55f;
        float rimEdge = Mathf.Min(rimDistX, rimDistZ);
        float basinRim = 1.0f - SmoothStep(10.0f, 44.0f, rimEdge);
        if (basinRim > 0.001f)
        {
            float minWaterClear = Mathf.Min(riverDist - mainHw, Mathf.Min(creekDist - creekHw, eastRiverDist - eastHw));
            float waterNotch = SmoothStep(-2.0f, 9.0f, minWaterClear);
            float rimPeak = 13.5f + RidgedFbm(w.X * 0.013f, w.Y * 0.013f, 4) * 32.0f;
            h += basinRim * rimPeak * waterNotch * roadCorridorClear * (1.0f - plateauCoreMask);
        }

        // 7. Carve Catmull-Rom meandering riverways with variable width & 2-stage sloped muddy/rocky banks
        float bankNoise = FbmSigned(x * 0.045f, z * 0.045f, 2);
        h = ApplyRiverChannel(h, riverDist, mainHw, -1.55f + FbmSigned(x * 0.09f, z * 0.09f, 2) * 0.10f, 0.10f, 5.8f + bankNoise * 1.8f);
        h = ApplyRiverChannel(h, creekDist, creekHw, -0.95f + FbmSigned(x * 0.10f, z * 0.10f, 2) * 0.05f, 0.08f, 4.4f + bankNoise * 1.2f);
        h = ApplyRiverChannel(h, eastRiverDist, eastHw, -1.38f + FbmSigned(x * 0.08f, z * 0.08f, 2) * 0.08f, 0.10f, 5.0f + bankNoise * 1.5f);

        // 8. Stabilize bridgehead banks so full bridge width meets level approach terrain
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
            // Stage 1: deep center bed rising smoothly through shallow water shelf to shore rim
            float tShore = SmoothStep(innerChannel, shorelineEdge, dist);
            return Mathf.Lerp(bedY, bankRimY, tShore);
        }

        // Stage 2: gentle 14-22 deg muddy/rocky bank blending into valley floor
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
        Vector2 p = new(x, z);
        Vector2 w = DomainWarp(x, z, 0.007f, 42.0f);
        float fbmMacro = Fbm01(w.X * 0.015f, w.Y * 0.015f, 4);
        float fbmDetail = Fbm01(x * 0.042f, z * 0.042f, 3);
        float fbmEdge = FbmSigned(x * 0.045f, z * 0.045f, 3);
        float roadPerturb = FbmSigned(x * 0.18f, z * 0.18f, 2) * 0.85f;

        // Estimate local slope normal Y for highland rock/forest shade blending
        float hDx = (SampleHeight(x + 1.5f, z) - y) / 1.5f;
        float hDz = (SampleHeight(x, z + 1.5f) - y) / 1.5f;
        float ny = 1.0f / Mathf.Sqrt(1.0f + hDx * hDx + hDz * hDz);

        // R = road/cobble (roads max 0.88 with perturbed 1.6..6.2m organic skirt)
        float roadDist = NearestRoadDistanceAndHeight(p, out _);
        float roadW = (1.0f - SmoothStep(1.6f, 6.2f, roadDist + roadPerturb)) * 0.88f;

        // Oakhaven courtyard, Awakening Cairn, Ashgraves Crossroads, Ruined Abbey, Obelisk Plazas & terminal forecourts
        float plazaJitter = fbmEdge * 1.4f;
        float hubDist = p.DistanceTo(new Vector2(185.0f, -6.0f));
        float hubCobble = 1.0f - SmoothStep(27.0f, 34.0f, hubDist);
        float awakeCobble = (1.0f - SmoothStep(5.0f, 8.5f, p.DistanceTo(new Vector2(-340.0f, 170.0f)) + plazaJitter * 0.4f)) * 0.92f;
        float crossCobble = (1.0f - SmoothStep(7.0f, 12.5f, p.DistanceTo(new Vector2(-260.0f, 130.0f)) + plazaJitter)) * 0.92f;
        float abbeyCobble = (1.0f - SmoothStep(7.5f, 13.5f, p.DistanceTo(new Vector2(-156.0f, 96.0f)) + plazaJitter)) * 0.90f;
        float watchtowerCobble = (1.0f - SmoothStep(4.5f, 9.5f, p.DistanceTo(new Vector2(40.5f, 21.0f)) + plazaJitter * 0.6f)) * 0.78f;
        float deadwoodObeliskCobble = (1.0f - SmoothStep(3.5f, 7.5f, p.DistanceTo(new Vector2(16.0f, 36.0f)) + plazaJitter * 0.6f)) * 0.85f;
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

        // G = Organic Forest Loam / Moss across the entire valley (zero rectangular or circular masks)
        float meadowBase = SmoothStep(0.22f, 0.74f, fbmMacro * 0.72f + fbmDetail * 0.28f);
        float forestAffinity = 0.42f + 0.38f * SmoothStep(-300.0f, -20.0f, w.X) * (1.0f - SmoothStep(130.0f, 220.0f, w.X));
        float rotmireAffinity = 0.35f * SmoothStep(180.0f, 260.0f, w.X) * SmoothStep(20.0f, 95.0f, w.Y);
        float slopeShade = SmoothStep(0.96f, 0.84f, ny) * 0.28f;
        float alpineThin = 1.0f - SmoothStep(9.5f, 21.0f, y);
        float mossW = Mathf.Clamp((meadowBase * (0.65f + forestAffinity + rotmireAffinity) + slopeShade) * alpineThin, 0.0f, 1.0f);

        // B = Domain-warped oblique Obsidian Ridge (NE) + localized Ashbloom burned alcoves (<= 0.42)
        float neDiag = (w.X - 210.0f) * 0.72f + (-w.Y - 25.0f) * 0.69f + fbmEdge * 22.0f;
        float volcRidge = SmoothStep(-25.0f, 52.0f, neDiag) * SmoothStep(1.4f, 5.2f, y);
        float ashbloomMask = 0.0f;
        ashbloomMask = Mathf.Max(ashbloomMask, 1.0f - SmoothStep(3.0f, 6.8f, p.DistanceTo(new Vector2(-254.0f, 150.0f)) + fbmEdge * 0.8f));
        ashbloomMask = Mathf.Max(ashbloomMask, 1.0f - SmoothStep(3.0f, 6.8f, p.DistanceTo(new Vector2(-182.0f, 168.0f)) + fbmEdge * 0.8f));
        ashbloomMask = Mathf.Max(ashbloomMask, 1.0f - SmoothStep(3.0f, 6.8f, p.DistanceTo(new Vector2(-144.0f, 84.0f)) + fbmEdge * 0.8f));
        ashbloomMask = Mathf.Max(ashbloomMask, 1.0f - SmoothStep(3.0f, 6.8f, p.DistanceTo(new Vector2(-258.0f, 61.0f)) + fbmEdge * 0.8f));
        ashbloomMask = Mathf.Max(ashbloomMask, 1.0f - SmoothStep(3.0f, 6.8f, p.DistanceTo(new Vector2(-168.0f, 108.0f)) + fbmEdge * 0.8f));
        float volcW = Mathf.Clamp(Mathf.Max(volcRidge, ashbloomMask * 0.42f), 0.0f, 1.0f);
        mossW *= (1.0f - volcW);

        // A = Riverbank gravel/damp mud along meandering Catmull-Rom channels
        float dMain = DistanceToRiverSpline(p, SampledMainRiver, out float hwMain) - hwMain;
        float dCreek = DistanceToRiverSpline(p, SampledCreek, out float hwCreek) - hwCreek;
        float dEast = DistanceToRiverSpline(p, SampledEastRiver, out float hwEast) - hwEast;
        float waterEdgeDist = Mathf.Min(dMain, Mathf.Min(dCreek, dEast));
        float bankW = 1.0f - SmoothStep(-0.8f, 4.8f, waterEdgeDist + fbmEdge * 2.0f);
        if (y < 0.25f && waterEdgeDist < 8.5f)
        {
            bankW = Mathf.Max(bankW, 1.0f - SmoothStep(-0.35f, 0.28f, y));
        }

        // Suppress moss/ash directly on roads
        mossW *= (1.0f - roadW * 0.78f);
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

        AppendRibbon(SampledMainRiver, waterY: -0.45f, taperStart: false, verts, normals, uvs, indices);
        AppendRibbon(SampledCreek, waterY: -0.35f, taperStart: true, verts, normals, uvs, indices);
        AppendRibbon(SampledEastRiver, waterY: -0.45f, taperStart: false, verts, normals, uvs, indices);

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
        float waterY,
        bool taperStart,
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
            float sampleY = waterY;
            if (taperStart && samples[i].AccumLen < 12.0f)
            {
                float yT = SmoothStep(0.0f, 7.5f, samples[i].AccumLen);
                sampleY = Mathf.Lerp(waterY - 0.65f, waterY, yT);
            }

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
}
