using System.Collections.Generic;
using UnityEngine;
using Yanki.Atmosphere;

namespace Yanki.EditorTools
{
    /// <summary>
    /// The yard: outhouse, wood-gathering corner, irregular split-rail fences, the relay mast,
    /// fuel tank, a yard lamp, stumps and the invisible boundary.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private static readonly Vector3 OuthousePos = new Vector3(-14f, 0f, -2f);
        private static readonly Vector3 WoodshedPos = new Vector3(12.5f, 0f, -10.5f);
        private static readonly Vector3 MastPos = new Vector3(17f, 0f, 12f);
        private static readonly Vector3 LampPostPos = new Vector3(-4.2f, 0f, -21f);
        private static readonly Vector3 FuelTankPos = new Vector3(11f, 0f, -2f);
        // Far enough out that the forest body (58 m) and the walk around it are inside the play area
        // (the tower NavMesh reaches 70 m).
        private const float BoundaryRadius = 68f;
        private static readonly Vector2 BoundaryCenter = new Vector2(0f, -2f);

        private static void BuildYard()
        {
            Transform yard = Group("Yard");
            BuildOuthouse(Group("Outhouse", yard));
            BuildWoodshed(Group("WoodArea", yard));
            BuildFences(Group("Fences", yard));
            BuildMast(Group("RelayMast", yard));
            BuildFuelTank(Group("FuelTank", yard));
            BuildLampPost(Group("LampPost", yard));
            BuildStumps(Group("Stumps", yard));
            BuildBoundary(Group("Boundary", yard));
        }

        private static Vector3 OnGround(Vector3 p) => new Vector3(p.x, GroundHeight(p.x, p.z), p.z);

        private static void BuildOuthouse(Transform root)
        {
            root.SetPositionAndRotation(OnGround(OuthousePos), Quaternion.Euler(0f, 82f, 0f));
            LBox("Floor", root, new Vector3(-0.65f, -0.1f, -0.65f), new Vector3(0.65f, 0.12f, 0.65f), matWoodOutdoor);
            LBox("Back", root, new Vector3(-0.65f, 0.12f, -0.65f), new Vector3(0.65f, 2.0f, -0.58f), matWoodOutdoor);
            LBox("SideL", root, new Vector3(-0.65f, 0.12f, -0.58f), new Vector3(-0.58f, 2.1f, 0.58f), matWoodOutdoor);
            LBox("SideR", root, new Vector3(0.58f, 0.12f, -0.58f), new Vector3(0.65f, 2.1f, 0.58f), matWoodOutdoor);
            LBox("FrontL", root, new Vector3(-0.65f, 0.12f, 0.58f), new Vector3(-0.35f, 2.25f, 0.65f), matWoodOutdoor);
            LBox("FrontR", root, new Vector3(0.35f, 0.12f, 0.58f), new Vector3(0.65f, 2.25f, 0.65f), matWoodOutdoor);
            LBox("FrontTop", root, new Vector3(-0.35f, 1.95f, 0.58f), new Vector3(0.35f, 2.25f, 0.65f), matWoodOutdoor);
            LBox("Bench", root, new Vector3(-0.58f, 0.12f, -0.58f), new Vector3(0.58f, 0.55f, -0.1f), matWoodOutdoor);

            Vector3 front = root.TransformPoint(new Vector3(0f, 2.32f, 0.9f));
            Vector3 back = root.TransformPoint(new Vector3(0f, 2.02f, -0.9f));
            GameObject roof = Beam("Roof", root, front, back, 1.6f, 0.07f, matRoof);
            roof.transform.rotation = Quaternion.LookRotation(back - front, root.up);

            Transform hinge = new GameObject("DoorHinge").transform;
            hinge.SetParent(root, false);
            hinge.localPosition = new Vector3(-0.35f, 0.12f, 0.64f);
            hinge.localRotation = Quaternion.Euler(0f, -28f, 0f);
            GameObject door = LBox("Door", hinge, new Vector3(0f, 0f, -0.02f), new Vector3(0.7f, 1.82f, 0.02f), matWoodOutdoor);
            LBox("MoonSlit", hinge, new Vector3(0.28f, 1.5f, 0.021f), new Vector3(0.42f, 1.62f, 0.03f), matIron);
            door.AddComponent<BoxCollider>();
            AddTaskTarget(door, "outhouse", "Tuvalet");

            var col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.1f, -0.05f);
            col.size = new Vector3(1.3f, 2.2f, 1.2f);
        }

        private static void BuildWoodshed(Transform root)
        {
            root.SetPositionAndRotation(OnGround(WoodshedPos), Quaternion.Euler(0f, -20f, 0f));
            // Lean-to: high front, low back, plank back wall
            foreach (Vector3 p in new[] { new Vector3(-1.6f, 0f, 1f), new Vector3(1.6f, 0f, 1f) })
                LBox("PostFront", root, p + new Vector3(-0.07f, -0.2f, -0.07f), p + new Vector3(0.07f, 2.3f, 0.07f), matWoodOutdoor);
            foreach (Vector3 p in new[] { new Vector3(-1.6f, 0f, -1f), new Vector3(1.6f, 0f, -1f) })
                LBox("PostBack", root, p + new Vector3(-0.07f, -0.2f, -0.07f), p + new Vector3(0.07f, 1.8f, 0.07f), matWoodOutdoor);
            LBox("BackWall", root, new Vector3(-1.65f, 0f, -1.08f), new Vector3(1.65f, 1.75f, -1.02f), matWoodOutdoor);
            Vector3 front = root.TransformPoint(new Vector3(0f, 2.38f, 1.3f));
            Vector3 back = root.TransformPoint(new Vector3(0f, 1.86f, -1.3f));
            GameObject roof = Beam("Roof", root, front, back, 3.6f, 0.08f, matRoof);
            roof.transform.rotation = Quaternion.LookRotation(back - front, root.up);

            // Stacked firewood: rows of logs lying front-to-back
            Transform pile = Group("Woodpile", root);
            for (int row = 0; row < 5; row++)
            {
                int logs = 14 - row;
                for (int i = 0; i < logs; i++)
                {
                    float radius = Random.Range(0.08f, 0.11f);
                    float x = -1.35f + (row * 0.1f) + i * 0.2f;
                    Vector3 local = new Vector3(x, 0.1f + row * 0.18f, -0.85f);
                    Vector3 basePoint = root.TransformPoint(local);
                    Cylinder("Log", pile, basePoint, radius, Random.Range(0.45f, 0.55f), 7, matLog, root.rotation * Quaternion.Euler(90f, Random.Range(-6f, 6f), 0f));
                }
            }
            var pileCol = pile.gameObject.AddComponent<BoxCollider>();
            pileCol.center = pile.InverseTransformPoint(root.TransformPoint(new Vector3(0f, 0.5f, -0.6f)));
            pileCol.size = new Vector3(3f, 1f, 0.6f);
            // The stack is only scenery now: wood for the stove is split at the block.

            // Chopping block with the axe stuck in it, split logs around
            Vector3 block = root.TransformPoint(new Vector3(0.4f, 0f, 2.6f));
            GameObject chop = Cylinder("ChoppingBlock", root, block, 0.32f, 0.55f, 9, matLog, Quaternion.identity, true);
            Cylinder("BlockTop", root, block + Vector3.up * 0.55f, 0.31f, 0.01f, 9, matLogEnd, Quaternion.identity);
            GameObject axe = Prop("wooden_axe", root, block + new Vector3(0.02f, 0.47f, 0f), 30f, 1f, false, 0.6f);
            axe.transform.rotation = Quaternion.Euler(0f, 30f, -28f);
            Prop("old_tyre", root, OnGround(root.TransformPoint(new Vector3(2.3f, 0f, 1.6f))) + Vector3.down * 0.05f, 70f, 1f, true, 1f);
            Prop("metal_jerrycan", root, OnGround(root.TransformPoint(new Vector3(-2.2f, 0f, 1.4f))), -40f, 1f, true, 1f);
            AddTaskTarget(chop, "woodpile", "Odun kes");
            ChopChore(chop, axe, root, block);
            for (int i = 0; i < 7; i++)
            {
                Vector3 p = block + new Vector3(Random.Range(-1.2f, 1.2f), 0.06f, Random.Range(-1f, 1f));
                p.y = GroundHeight(p.x, p.z) + 0.05f;
                Cylinder("Split", root, p, 0.07f, 0.42f, 5, matLogEnd, Quaternion.Euler(90f, Random.value * 360f, 0f) * Quaternion.Euler(0f, 0f, Random.Range(-15f, 15f)));
            }

            // Sawhorse
            Vector3 saw = root.TransformPoint(new Vector3(-1.4f, 0f, 2.3f));
            Beam("SawTop", root, saw + new Vector3(-0.5f, 0.75f, 0f), saw + new Vector3(0.5f, 0.75f, 0f), 0.09f, 0.09f, matWoodOutdoor, true);
            foreach (float sx in new[] { -0.45f, 0.45f })
            {
                Beam("SawLeg", root, saw + new Vector3(sx, 0.75f, 0f), saw + new Vector3(sx, 0f, 0.3f), 0.06f, 0.06f, matWoodOutdoor);
                Beam("SawLeg", root, saw + new Vector3(sx, 0.75f, 0f), saw + new Vector3(sx, 0f, -0.3f), 0.06f, 0.06f, matWoodOutdoor);
            }
        }

        private static void BuildFences(Transform root)
        {
            var runs = new List<Vector2[]>
            {
                new[] { new Vector2(-9f, -25f), new Vector2(-17f, -19f), new Vector2(-22f, -9f), new Vector2(-23f, 2f) },
                new[] { new Vector2(-21f, 9f), new Vector2(-15f, 17f), new Vector2(-6f, 20f) },
                new[] { new Vector2(7f, 21f), new Vector2(16f, 17f), new Vector2(22f, 8f) },
                new[] { new Vector2(23f, -2f), new Vector2(21f, -13f), new Vector2(15f, -21f), new Vector2(8f, -25f) },
            };

            int runIndex = 0;
            foreach (Vector2[] run in runs)
            {
                Transform group = Group("FenceRun" + runIndex++, root);
                // Not walkable along the whole run: people leave the yard through the gaps between runs.
                for (int s = 0; s < run.Length - 1; s++)
                {
                    Vector3 a = OnGround(new Vector3(run[s].x, 0f, run[s].y));
                    Vector3 b = OnGround(new Vector3(run[s + 1].x, 0f, run[s + 1].y));
                    var block = new GameObject("FenceNavBlock");
                    block.transform.SetParent(group, false);
                    block.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(b - a));
                    var volume = block.AddComponent<Unity.AI.Navigation.NavMeshModifierVolume>();
                    volume.size = new Vector3(0.7f, 6f, Vector3.Distance(a, b) + 0.8f);
                    volume.center = Vector3.zero;
                    volume.area = 1;   // Not Walkable
                }
                var posts = new List<Vector3>();
                for (int s = 0; s < run.Length - 1; s++)
                {
                    float length = Vector2.Distance(run[s], run[s + 1]);
                    int count = Mathf.Max(1, Mathf.RoundToInt(length / 2.3f));
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 p = Vector2.Lerp(run[s], run[s + 1], k / (float)count) + Random.insideUnitCircle * 0.25f;
                        posts.Add(OnGround(new Vector3(p.x, 0f, p.y)));
                    }
                }
                Vector2 last = run[run.Length - 1];
                posts.Add(OnGround(new Vector3(last.x, 0f, last.y)));

                var tops = new List<Vector3>();
                foreach (Vector3 post in posts)
                {
                    float height = Random.Range(1.05f, 1.3f);
                    Vector3 lean = new Vector3(Random.Range(-0.12f, 0.12f), 0f, Random.Range(-0.12f, 0.12f));
                    Vector3 top = post + Vector3.up * height + lean;
                    Beam("Post", group, post + Vector3.down * 0.3f, top, 0.11f, 0.11f, matWoodOutdoor, true);
                    tops.Add(top);
                }

                for (int i = 0; i < posts.Count - 1; i++)
                {
                    float roll = Random.value;
                    if (roll < 0.12f) continue; // missing section
                    foreach (float h in new[] { 0.45f, 0.88f })
                    {
                        Vector3 a = Vector3.Lerp(posts[i], tops[i], h);
                        Vector3 b = Vector3.Lerp(posts[i + 1], tops[i + 1], h);
                        if (roll < 0.25f && h > 0.5f)
                        {
                            // Broken rail: one end fallen into the snow.
                            b = new Vector3(b.x, GroundHeight(b.x, b.z) + 0.05f, b.z);
                        }
                        Beam("Rail", group, a, b, 0.07f, 0.1f, matWoodOutdoor, true);
                    }
                }
            }
        }

        private static void BuildMast(Transform root)
        {
            Vector3 basePos = OnGround(MastPos);
            const float height = 30f;
            const float baseRadius = 0.75f, topRadius = 0.3f;
            var legBase = new Vector3[3];
            var legTop = new Vector3[3];
            for (int i = 0; i < 3; i++)
            {
                float a = (i * 120f + 30f) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                legBase[i] = basePos + dir * baseRadius;
                legTop[i] = basePos + dir * topRadius + Vector3.up * height;
            }

            Box("Footing", root, basePos + new Vector3(-1.1f, -0.4f, -1.1f), basePos + new Vector3(1.1f, 0.25f, 1.1f), matFoundation);
            Transform legs = Group("Legs", root);
            const int segments = 10;
            for (int i = 0; i < 3; i++)
            {
                for (int s = 0; s < segments; s++)
                {
                    Vector3 a = Vector3.Lerp(legBase[i], legTop[i], s / (float)segments);
                    Vector3 b = Vector3.Lerp(legBase[i], legTop[i], (s + 1) / (float)segments);
                    Beam("Leg", legs, a, b, 0.09f, 0.09f, s % 2 == 0 ? matRedMetal : matWhiteMetal, s == 0);
                }
            }

            Transform braces = Group("Braces", root);
            const int levels = 15;
            for (int l = 0; l < levels; l++)
            {
                float t0 = l / (float)levels, t1 = (l + 1) / (float)levels;
                for (int i = 0; i < 3; i++)
                {
                    int j = (i + 1) % 3;
                    Vector3 a0 = Vector3.Lerp(legBase[i], legTop[i], t0), b0 = Vector3.Lerp(legBase[j], legTop[j], t0);
                    Vector3 b1 = Vector3.Lerp(legBase[j], legTop[j], t1);
                    Beam("Ring", braces, a0, b0, 0.04f, 0.04f, matWhiteMetal);
                    Beam("Diagonal", braces, a0, b1, 0.03f, 0.03f, matWhiteMetal);
                }
            }

            // Antennas and beacon on top
            Vector3 top = basePos + Vector3.up * height;
            Box("TopPlate", root, top + new Vector3(-0.45f, 0f, -0.45f), top + new Vector3(0.45f, 0.08f, 0.45f), matMetal, false);
            Beam("Whip", root, top, top + Vector3.up * 4f, 0.05f, 0.05f, matMetal);
            Beam("DipoleA", root, top + new Vector3(-1.4f, 1.2f, 0f), top + new Vector3(1.4f, 1.2f, 0f), 0.04f, 0.04f, matMetal);
            Beam("DipoleB", root, top + new Vector3(0f, 2.2f, -1.1f), top + new Vector3(0f, 2.2f, 1.1f), 0.04f, 0.04f, matMetal);
            Cylinder("Dish", root, top + new Vector3(0.5f, -3f, 0f), 0.6f, 0.15f, 12, matWhiteMetal, Quaternion.Euler(0f, 0f, -90f));
            Box("Beacon", root, top + new Vector3(-0.1f, 4f, -0.1f), top + new Vector3(0.1f, 4.2f, 0.1f), matRedLight, false);
            Light beacon = PointLight("BeaconLight", root, top + Vector3.up * 4.4f, new Color(1f, 0.1f, 0.05f), 3f, 18f);
            beacon.gameObject.AddComponent<LightFlicker>();
            SetFlicker(beacon, LightFlicker.Style.Beacon, 1f, 1f);
            Box("MidBeacon", root, top + new Vector3(-0.08f, -15f, -0.08f), top + new Vector3(0.08f, -14.84f, 0.08f), matRedLight, false);

            // Guy wires to three anchors
            Transform guys = Group("GuyWires", root);
            for (int i = 0; i < 3; i++)
            {
                float a = (i * 120f + 32f) * Mathf.Deg2Rad; // every anchor stays clear of the tower
                Vector3 anchor = OnGround(basePos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 14f);
                Box("Anchor", guys, anchor + new Vector3(-0.35f, -0.3f, -0.35f), anchor + new Vector3(0.35f, 0.25f, 0.35f), matFoundation);
                foreach (float h in new[] { 12f, 22f })
                {
                    Vector3 attach = Vector3.Lerp(basePos, top, h / height);
                    Beam("Wire", guys, anchor + Vector3.up * 0.25f, attach, 0.02f, 0.02f, matIron);
                }
            }

            // Equipment shed at the foot of the mast
            Transform shed = Group("EquipmentShed", root);
            Vector3 shedPos = OnGround(basePos + new Vector3(2.4f, 0f, 2.2f));
            BoxFaces("Body", shed, shedPos + new Vector3(-1f, -0.2f, -0.8f), shedPos + new Vector3(1f, 2.1f, 0.8f), matRoof, matWoodOutdoor, matSiding, null, shedPos);
            Box("Door", shed, shedPos + new Vector3(-0.35f, 0f, -0.82f), shedPos + new Vector3(0.35f, 1.9f, -0.8f), matMetal, false);
            Beam("Cable", shed, shedPos + new Vector3(-1f, 1.6f, 0f), basePos + new Vector3(0f, 2.5f, 0f), 0.04f, 0.04f, matIron);
        }

        private static void BuildFuelTank(Transform root)
        {
            Vector3 p = OnGround(FuelTankPos);
            Cylinder("Tank", root, p + new Vector3(0f, 1.15f, -1.4f), 0.7f, 2.8f, 14, matWhiteMetal, Quaternion.Euler(90f, 0f, 0f), true);
            foreach (float z in new[] { -0.9f, 0.9f })
            {
                Box("Stand", root, p + new Vector3(-0.55f, -0.2f, z - 0.08f), p + new Vector3(0.55f, 0.55f, z + 0.08f), matMetalDark);
            }
            Beam("FillPipe", root, p + new Vector3(0f, 1.85f, 0.8f), p + new Vector3(0f, 2.15f, 0.8f), 0.08f, 0.08f, matMetal);
            Beam("FeedPipe", root, p + new Vector3(-0.6f, 0.7f, 0f), new Vector3(BX + 0.14f, 0.4f, -2.5f), 0.06f, 0.06f, matMetal);
            AddTaskTarget(root.gameObject.transform.GetChild(0).gameObject, "fueltank", "Yakıt tankı");
        }

        private static void BuildLampPost(Transform root)
        {
            Vector3 p = OnGround(LampPostPos);
            Beam("Pole", root, p + Vector3.down * 0.5f, p + Vector3.up * 5.2f, 0.18f, 0.18f, matWoodOutdoor, true);
            Beam("Arm", root, p + new Vector3(0f, 5f, 0f), p + new Vector3(0.9f, 5f, 0.3f), 0.08f, 0.08f, matWoodOutdoor);
            Cone("Shade", root, p + new Vector3(0.9f, 4.72f, 0.3f), 0.3f, 0.25f, 8, matMetalDark);
            Box("Bulb", root, p + new Vector3(0.84f, 4.62f, 0.24f), p + new Vector3(0.96f, 4.72f, 0.36f), matBulb, false);
            Light l = PointLight("YardLight", root, p + new Vector3(0.9f, 4.4f, 0.3f), WarmLight, 2.4f, 14f, true);
            l.gameObject.AddComponent<LightFlicker>();
            SetFlicker(l, LightFlicker.Style.Bulb, 0.8f, 1.2f);
            Beam("PowerLine", root, p + new Vector3(0f, 5.1f, 0f), new Vector3(-6.5f, 4.4f, -6.16f), 0.025f, 0.025f, matIron);
        }

        private static void BuildStumps(Transform root)
        {
            for (int i = 0; i < 16; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                float r = Random.Range(14f, 30f);
                var p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r - 2f);
                if (IsNearRoad(p.x, p.z, 5f) || Vector3.Distance(p, OuthousePos) < 3f || Vector3.Distance(p, WoodshedPos) < 4f) continue;
                if (Mathf.Abs(p.x) < 11f && p.z > -13f && p.z < 14f) continue;
                p = OnGround(p);
                Prop(Random.value < 0.5f ? "tree_stump_01" : "tree_stump_02", root, p + Vector3.down * 0.06f, Random.value * 360f,
                     Random.Range(0.3f, 0.5f), true, 1f);
            }
        }

        private static void BuildBoundary(Transform root)
        {
            const int segments = 32;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i / (float)segments * Mathf.PI * 2f, a1 = (i + 1) / (float)segments * Mathf.PI * 2f;
                var p0 = new Vector3(BoundaryCenter.x + Mathf.Cos(a0) * BoundaryRadius, 0f, BoundaryCenter.y + Mathf.Sin(a0) * BoundaryRadius);
                var p1 = new Vector3(BoundaryCenter.x + Mathf.Cos(a1) * BoundaryRadius, 0f, BoundaryCenter.y + Mathf.Sin(a1) * BoundaryRadius);
                var go = new GameObject("Wall" + i);
                go.transform.SetParent(root, false);
                Vector3 mid = (p0 + p1) * 0.5f;
                mid.y = GroundHeight(mid.x, mid.z) + 4f;
                go.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(p1 - p0));
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(1f, 14f, Vector3.Distance(p0, p1) + 0.6f);
            }
        }
    }
}
