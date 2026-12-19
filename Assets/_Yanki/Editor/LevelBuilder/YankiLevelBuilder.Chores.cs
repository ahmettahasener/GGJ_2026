using UnityEngine;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>Hand-done chores: moving parts and the step-by-step components on fuse box, generator, block and stove.</summary>
    public static partial class YankiLevelBuilder
    {
        private static Bounds RendererBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.4f);
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        private static AudioSource ChoreSource(GameObject go, float maxDistance = 18f)
        {
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            return source;
        }

        /// <summary>Fuse box facing +z: a hinged lid over a row of fuses, the main switch on the right side.</summary>
        private static void FuseBoxChore(GameObject fuseBox, Transform parent)
        {
            Bounds b = RendererBounds(fuseBox);
            float front = b.max.z + 0.012f;
            float w = b.size.x * 0.82f, h = b.size.y * 0.62f;
            float x0 = b.center.x - w * 0.5f, y0 = b.center.y - h * 0.5f;

            // Fuses behind the lid: six porcelain plugs, the third one blown (blackened).
            Renderer blown = null;
            for (int i = 0; i < 6; i++)
            {
                float x = x0 + w * (0.12f + i * 0.152f);
                GameObject fuse = Box("Fuse" + i, parent, new Vector3(x - 0.025f, b.center.y - 0.04f, front - 0.006f),
                                      new Vector3(x + 0.025f, b.center.y + 0.04f, front + 0.02f), i == 2 ? matIron : matBrass, false);
                if (i == 2) blown = fuse.GetComponent<Renderer>();
            }

            var hinge = new GameObject("LidHinge").transform;
            hinge.SetParent(parent, false);
            hinge.position = new Vector3(x0, y0, front + 0.028f);
            LBox("Lid", hinge, new Vector3(0f, 0f, 0f), new Vector3(w, h, 0.012f), matMetal);
            LBox("LidHandle", hinge, new Vector3(w - 0.05f, h * 0.45f, 0.012f), new Vector3(w - 0.03f, h * 0.55f, 0.03f), matIron);

            var lever = new GameObject("MainSwitch").transform;
            lever.SetParent(parent, false);
            lever.position = new Vector3(b.max.x + 0.03f, b.center.y, b.center.z);
            Box("SwitchPlate", parent, new Vector3(b.max.x, b.center.y - 0.08f, b.center.z - 0.05f),
                new Vector3(b.max.x + 0.02f, b.center.y + 0.08f, b.center.z + 0.05f), matIron, false);
            LBox("Lever", lever, new Vector3(0f, 0f, -0.015f), new Vector3(0.025f, 0.16f, 0.015f), matRedMetal);

            fuseBox.AddComponent<FuseBoxMechanism>().Configure("fusebox", ChoreSource(fuseBox), hinge, lever, blown, matBrass,
                Clip("Sigorta Düğme sesi.wav"), Clip("kapi sesi.ogg"));
        }

        /// <summary>Generator: a pull-cord handle on its side and an engine sound source.</summary>
        private static void GeneratorChore(GameObject generator, Transform parent)
        {
            Bounds b = RendererBounds(generator);
            var handle = new GameObject("CordHandle").transform;
            handle.SetParent(parent, false);
            handle.position = new Vector3(b.max.x + 0.04f, b.center.y + b.extents.y * 0.3f, b.center.z);
            LBox("Grip", handle, new Vector3(0f, -0.015f, -0.06f), new Vector3(0.03f, 0.015f, 0.06f), matRubber);
            Beam("Cord", parent, handle.position, new Vector3(b.max.x - 0.02f, handle.position.y, b.center.z), 0.006f, 0.006f, matIron);

            AudioSource engine = ChoreSource(generator, 30f);
            engine.volume = 0.7f;
            generator.AddComponent<GeneratorMechanism>().Configure("generator", ChoreSource(generator), engine, handle);
        }

        /// <summary>Chopping block: the axe stuck in it, a round to set on it, two halves that fly apart.</summary>
        private static void ChopChore(GameObject block, GameObject axe, Transform parent, Vector3 blockBase)
        {
            Vector3 top = blockBase + Vector3.up * 0.56f;
            var holder = new GameObject("ChopParts").transform;
            holder.SetParent(parent, false);
            holder.position = top;
            holder.rotation = Quaternion.identity;

            axe.transform.SetParent(holder, true);

            GameObject round = Cylinder("Round", holder, top, 0.14f, 0.42f, 8, matLog, Quaternion.identity);
            Cylinder("RoundEnd", round.transform, top + Vector3.up * 0.42f, 0.135f, 0.005f, 8, matLogEnd, Quaternion.identity);

            GameObject a = HalfLog("HalfA", holder, top + new Vector3(-0.55f, -0.5f, 0.1f));
            GameObject c = HalfLog("HalfB", holder, top + new Vector3(0.5f, -0.5f, -0.15f));

            var chopper = block.AddComponent<ChoppingBlock>();
            chopper.Configure(ChoreSource(block), axe.transform, round.transform, a.transform, c.transform);
            a.AddComponent<SplitHalf>().Configure(chopper);
            c.AddComponent<SplitHalf>().Configure(chopper);
        }

        private static GameObject HalfLog(string name, Transform parent, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at + Vector3.up * 0.08f;
            go.transform.rotation = Quaternion.Euler(0f, Random.value * 360f, 90f);
            LBox("Bark", go.transform, new Vector3(-0.2f, -0.06f, -0.07f), new Vector3(0.2f, 0.06f, 0.07f), matLog);
            LBox("Face", go.transform, new Vector3(-0.2f, -0.061f, -0.071f), new Vector3(0.2f, 0.061f, -0.068f), matLogEnd);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(0.45f, 0.16f, 0.2f);
            return go;
        }

        /// <summary>Stove: a hinged door on the side facing the room, logs inside, the fire light and crackle.</summary>
        private static void StoveChore(GameObject body, Transform parent, Light fire, GameObject glow)
        {
            Bounds b = RendererBounds(body);
            float face = Mathf.Max(b.max.x, glow != null ? RendererBounds(glow).max.x : b.max.x) + 0.012f;
            var hinge = new GameObject("StoveDoorHinge").transform;
            hinge.SetParent(parent, false);
            hinge.position = new Vector3(face, GroundFloor + 0.28f, -0.41f);
            // Door plate in local space, swinging around the hinge's vertical axis.
            // A cast-iron frame around a mica window, so the fire still shows when the door is shut.
            LBox("DoorBottom", hinge, new Vector3(0f, 0f, 0f), new Vector3(0.015f, 0.05f, 0.32f), matIron);
            LBox("DoorTop", hinge, new Vector3(0f, 0.21f, 0f), new Vector3(0.015f, 0.26f, 0.32f), matIron);
            LBox("DoorLeft", hinge, new Vector3(0f, 0.05f, 0f), new Vector3(0.015f, 0.21f, 0.05f), matIron);
            LBox("DoorRight", hinge, new Vector3(0f, 0.05f, 0.27f), new Vector3(0.015f, 0.21f, 0.32f), matIron);
            LBox("DoorMica", hinge, new Vector3(0.004f, 0.05f, 0.05f), new Vector3(0.008f, 0.21f, 0.27f), matGlassClear);
            LBox("StoveDoorHandle", hinge, new Vector3(0.015f, 0.11f, 0.26f), new Vector3(0.04f, 0.15f, 0.29f), matChrome);

            var logs = new GameObject("FireLogs");
            logs.transform.SetParent(parent, false);
            for (int i = 0; i < 3; i++)
                Cylinder("FireLog", logs.transform, new Vector3(b.center.x + 0.05f, b.min.y + b.size.y * 0.3f + i * 0.05f, b.center.z - 0.18f + i * 0.06f),
                         0.045f, 0.36f, 6, matLog, Quaternion.Euler(90f, 0f, 0f));

            AudioSource crackle = ChoreSource(body, 12f);
            fire.intensity = 2.6f;
            fire.range = 7.5f;
            fire.shadows = LightShadows.Soft;
            body.AddComponent<StoveMechanism>().Configure("stove", ChoreSource(body), crackle, hinge, logs, fire,
                glow != null ? glow.GetComponent<Renderer>() : null);
        }
    }
}
