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
            AudioSource hands = ChoreSource(generator);
            hands.minDistance = 3f;
            var mechanism = generator.AddComponent<GeneratorMechanism>();
            mechanism.Configure("generator", hands, engine, handle);

            // The tank filler on top (front left, over the model's own cap): a cap that comes off,
            // a dark filler neck under it.
            var capPoint = new Vector3(b.center.x, b.max.y - 0.033f, b.center.z - 0.29f);
            Material black = Lit("M_RubberBlack", new Color(0.05f, 0.05f, 0.055f), texNoise, 2f, 0f);
            Cylinder("FillerNeck", parent, capPoint + Vector3.up * 0.029f, 0.058f, 0.004f, 16, black, Quaternion.identity);
            var cap = new GameObject("FuelCap").transform;
            cap.SetParent(parent, false);
            cap.position = capPoint;
            Cylinder("CapBody", cap, capPoint, 0.085f, 0.036f, 16, matMetalDark, Quaternion.identity);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                LBox("Grip", cap, new Vector3(Mathf.Cos(a) * 0.082f - 0.006f, 0.004f, Mathf.Sin(a) * 0.082f - 0.006f), new Vector3(Mathf.Cos(a) * 0.082f + 0.006f, 0.034f, Mathf.Sin(a) * 0.082f + 0.006f), matMetalDark);
            }

            // A full can on the floor beside it, and where it is held to pour (tipped about its thin
            // side, so the spout comes down over the filler).
            GameObject can = Prop("metal_jerrycan", parent, new Vector3(b.max.x + 0.55f, BasementFloor, capPoint.z - 0.2f), 0f);
            can.name = "FuelCan";
            // The spout: the highest point of the can, in its own space.
            Vector3 spout = new Vector3(-0.13f, 0.46f, 0.04f);
            float spoutY = float.MinValue;
            foreach (MeshFilter mf in can.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                foreach (Vector3 v in mf.sharedMesh.vertices)
                {
                    Vector3 local = can.transform.InverseTransformPoint(mf.transform.TransformPoint(v));
                    if (local.y <= spoutY) continue;
                    spoutY = local.y;
                    spout = local;
                }
            }
            // The spout tip 30 cm over the filler (the stream below spans that); the can held with
            // its body out over the side of the generator, away from the tank.
            var pose = new GameObject("CanOverTank").transform;
            pose.SetParent(parent, false);
            pose.SetPositionAndRotation(capPoint + Vector3.up * 0.3f, Quaternion.Euler(0f, spout.x < 0f ? 0f : 180f, 0f));
            var stream = new GameObject("PourStream").transform;
            stream.SetParent(parent, false);
            stream.position = capPoint + Vector3.up * 0.3f;
            Material diesel = Lit("M_Diesel", new Color(0.62f, 0.45f, 0.12f), texNoise, 3f, 0f);
            Cylinder("Diesel", stream, capPoint + Vector3.up * 0.03f, 0.008f, 0.27f, 8, diesel, Quaternion.identity);
            stream.gameObject.SetActive(false);

            // Fuel valve (a small lever, vertical when shut) and the choke knob on the front panel.
            var valve = new GameObject("FuelValve").transform;
            valve.SetParent(parent, false);
            valve.position = new Vector3(b.max.x - 0.045f, b.min.y + 0.28f, b.center.z - 0.3f);
            LBox("Lever", valve, new Vector3(-0.006f, -0.005f, -0.006f), new Vector3(0.006f, 0.065f, 0.006f), matRedMetal);
            LBox("Boss", valve, new Vector3(-0.015f, -0.015f, -0.015f), new Vector3(0.015f, 0.015f, 0.015f), matMetalDark);
            var choke = new GameObject("ChokeKnob").transform;
            choke.SetParent(parent, false);
            choke.position = new Vector3(b.max.x - 0.05f, b.center.y + 0.13f, b.center.z + 0.15f);
            Cylinder("Knob", choke, choke.position, 0.018f, 0.035f, 10, black, Quaternion.Euler(0f, 0f, -90f));
            mechanism.ConfigureParts(cap, can.transform, pose, spout, stream, valve, choke);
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
            // The old flat glow plate floated on the curve of the barrel: replaced by a firebox front.
            if (glow != null) Object.DestroyImmediate(glow);
            float gf = GroundFloor;
            float barrel = b.max.x;
            // A cast-iron firebox front bolted through the barrel wall: a deep frame (its back sunk
            // into the barrel past the curve, so the two read as one piece) round a real opening.
            const float z0 = -0.43f, z1 = -0.07f, y0 = 0.26f, y1 = 0.56f, bar = 0.045f, proud = 0.045f;
            float back = barrel - 0.08f, front = barrel + proud;
            Transform mouth = Group("FireboxFront", parent);
            Box("FrameBottom", mouth, new Vector3(back, gf + y0, z0), new Vector3(front, gf + y0 + bar, z1), matIron, false);
            Box("FrameTop", mouth, new Vector3(back, gf + y1 - bar, z0), new Vector3(front, gf + y1, z1), matIron, false);
            Box("FrameLeft", mouth, new Vector3(back, gf + y0 + bar, z0), new Vector3(front, gf + y1 - bar, z0 + bar), matIron, false);
            Box("FrameRight", mouth, new Vector3(back, gf + y0 + bar, z1 - bar), new Vector3(front, gf + y1 - bar, z1), matIron, false);
            Box("Lip", mouth, new Vector3(front, gf + y0 - 0.012f, z0 - 0.012f), new Vector3(front + 0.006f, gf + y0 + 0.004f, z1 + 0.012f), matIron, false);
            // Inside: soot-black back wall, the glow of the fire on it, a bed of coals.
            Box("Soot", mouth, new Vector3(barrel + 0.001f, gf + y0 + bar, z0 + bar), new Vector3(barrel + 0.004f, gf + y1 - bar, z1 - bar), matMetalDark, false);
            GameObject glowWall = Box("Glow", mouth, new Vector3(barrel + 0.0045f, gf + y0 + bar, z0 + bar), new Vector3(barrel + 0.0065f, gf + y1 - bar, z1 - bar),
                Emissive("M_StoveFirebox", new Color(0.07f, 0.025f, 0.012f), new Color(0.75f, 0.2f, 0.04f)), false);
            Material coalsMat = Emissive("M_StoveCoals", new Color(0.18f, 0.05f, 0.02f), new Color(1.6f, 0.32f, 0.06f));
            Box("Coals", mouth, new Vector3(barrel + 0.007f, gf + y0 + bar, z0 + bar), new Vector3(front - 0.004f, gf + y0 + bar + 0.018f, z1 - bar), coalsMat, false);

            float face = front;
            var hinge = new GameObject("StoveDoorHinge").transform;
            hinge.SetParent(parent, false);
            hinge.position = new Vector3(face, gf + y0 + 0.02f, z0 + 0.02f);
            float w = (z1 - z0) - 0.04f, h = (y1 - y0) - 0.04f;
            // Door plate in local space, swinging around the hinge's vertical axis: a cast-iron frame
            // round a smoked mica window, so the fire still shows when the door is shut.
            Material mica = SaveMaterial("M_StoveMica", Shader.Find("Yanki/Glass"), m =>
            {
                // Smoked amber all over: the frost and rim colours match the tint, because the
                // pane's world-space UVs would otherwise read as "edge" and frost it white.
                var smoked = new Color(0.22f, 0.1f, 0.04f, 0.38f);
                m.SetColor("_Tint", smoked);
                m.SetColor("_FrostColor", smoked);
                m.SetColor("_RimColor", new Color(0.12f, 0.06f, 0.03f, 0.6f));
                m.SetFloat("_FrostHeight", 0f);
                m.SetFloat("_Frosted", 0f);
            });
            LBox("DoorBottom", hinge, new Vector3(0f, 0f, 0f), new Vector3(0.015f, 0.05f, w), matIron);
            LBox("DoorTop", hinge, new Vector3(0f, h - 0.05f, 0f), new Vector3(0.015f, h, w), matIron);
            LBox("DoorLeft", hinge, new Vector3(0f, 0.05f, 0f), new Vector3(0.015f, h - 0.05f, 0.05f), matIron);
            LBox("DoorRight", hinge, new Vector3(0f, 0.05f, w - 0.05f), new Vector3(0.015f, h - 0.05f, w), matIron);
            LBox("DoorMica", hinge, new Vector3(0.006f, 0.05f, 0.05f), new Vector3(0.009f, h - 0.05f, w - 0.05f), mica);
            LBox("Rivets", hinge, new Vector3(0.015f, h - 0.035f, 0.02f), new Vector3(0.019f, h - 0.025f, w - 0.02f), matIron);
            LBox("StoveDoorHandle", hinge, new Vector3(0.015f, h * 0.45f, w - 0.045f), new Vector3(0.045f, h * 0.55f, w - 0.02f), matChrome);

            // Two split logs on the coals, burning (what the player lays in on the chore).
            var logs = new GameObject("FireLogs");
            logs.transform.SetParent(parent, false);
            float logX = barrel + 0.022f;
            Cylinder("FireLog", logs.transform, new Vector3(logX, gf + y0 + bar + 0.03f, z0 + bar + 0.01f), 0.016f, (z1 - z0) - 2f * bar - 0.02f, 6, matLog, Quaternion.Euler(90f, 0f, 0f));
            Cylinder("FireLog", logs.transform, new Vector3(logX - 0.004f, gf + y0 + bar + 0.055f, z0 + bar + 0.04f), 0.013f, (z1 - z0) - 2f * bar - 0.08f, 6, matLog, Quaternion.Euler(90f, 0f, 0f));

            // Fire on the logs, sparks, and (once out) a thin smoke off the coals.
            Vector3 hearth = new Vector3(logX, gf + y0 + bar + 0.045f, (z0 + z1) * 0.5f);
            ParticleSystem flames = StoveParticles("Flames", parent, hearth, "cfxr fire blur fade hdr ab.mat", 1, 1);
            {
                var main = flames.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.075f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.62f, 0.25f, 0.9f), new Color(1f, 0.4f, 0.12f, 0.8f));
                main.maxParticles = 80;
                var emission = flames.emission;
                emission.rateOverTime = 45f;
                var shape = flames.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(0.008f, (z1 - z0) - 2f * bar - 0.04f, 0.005f);
                var size = flames.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.25f));
                var color = flames.colorOverLifetime;
                color.enabled = true;
                var fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.08f), 0.6f), new GradientColorKey(new Color(0.6f, 0.1f, 0.02f), 1f) },
                             new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
                color.color = fade;
            }
            ParticleSystem embers = StoveParticles("Embers", parent, hearth, "cfxr ember blur hdr ab.mat", 1, 1);
            {
                var main = embers.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.012f);
                main.startColor = new Color(1f, 0.55f, 0.2f, 1f);
                main.maxParticles = 30;
                var emission = embers.emission;
                emission.rateOverTime = 7f;
                var shape = embers.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(0.008f, (z1 - z0) - 2f * bar - 0.04f, 0.005f);
                var noise = embers.noise;
                noise.enabled = true;
                noise.strength = 0.08f;
                noise.frequency = 2f;
            }
            ParticleSystem smoke = StoveParticles("Smoke", parent, hearth + Vector3.up * 0.02f, "cfxr smoke cloud x4 ab.mat", 2, 2);
            {
                var main = smoke.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                main.startColor = new Color(0.45f, 0.44f, 0.43f, 0.32f);
                main.maxParticles = 20;
                var emission = smoke.emission;
                emission.rateOverTime = 4f;
                var shape = smoke.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(0.008f, 0.16f, 0.005f);
                var size = smoke.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
                var color = smoke.colorOverLifetime;
                color.enabled = true;
                var fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
                color.color = fade;
                var sheet = smoke.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = 2;
                sheet.numTilesY = 2;
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 3f);
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            }

            AudioSource crackle = ChoreSource(body, 12f);
            // Far enough out that the barrel above the door is not blasted orange by it.
            fire.transform.position = new Vector3(face + 0.55f, gf + 0.32f, (z0 + z1) * 0.5f);
            fire.intensity = 2.6f;
            fire.range = 7.5f;
            fire.shadows = LightShadows.Soft;
            var mechanism = body.AddComponent<StoveMechanism>();
            mechanism.Configure("stove", ChoreSource(body), crackle, hinge, logs, fire, glowWall.GetComponent<Renderer>());
            mechanism.ConfigureEffects(flames, embers, smoke);
        }

        /// <summary>A small particle system for the stove (emits upwards; plays by script).</summary>
        private static ParticleSystem StoveParticles(string name, Transform parent, Vector3 position, string material, int tilesX, int tilesY)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(-90f, 0f, 0f));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Assets/Graphics/" + material);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 0.3f;
            return ps;
        }
    }
}
