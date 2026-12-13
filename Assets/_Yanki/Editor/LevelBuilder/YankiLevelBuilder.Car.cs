using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Yanki.Atmosphere;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Ray Callahan's truck: "Toyota Tundra, Sheriff's Truck" by David_Holiday (Sketchfab, CC-BY 4.0,
    /// credit in ThirdParty/SheriffTundra/CREDITS.md). The model's cabin is bare, so the builder adds
    /// the steering wheel, gauges and CB radio; tyres get their own pivots so the intro can spin them.
    /// Measurements below are in the truck's local space (front = +Z, driver on the left, -X).
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private static float carWheelRadius = 0.38f, carWheelBase = 2.9f;
        private static Transform carSteeringRim;
        private static Yanki.Scenario.CarEngineAudio carEngine;

        // Sheriff Ray: Rocketbox avatars are 1.84 m; Ray sits a little smaller so he fits the cab
        // and matches the passenger's eye height.
        private const float SheriffScale = 0.93f;
        private static readonly Vector3 TundraHipPoint = new Vector3(-0.45f, 1.02f, 0.5f);
        private static readonly Vector3 TundraLeftFoot = new Vector3(-0.6f, 0.72f, 1.12f);
        private static readonly Vector3 TundraRightFoot = new Vector3(-0.34f, 0.74f, 1.18f);
        private const float SteeringRimRadius = 0.185f;

        private static readonly Vector3 TundraDriverRoot = new Vector3(-0.45f, 0.38f, 0.62f);
        // Player pivot in the passenger seat: eyes at 1.63 m in the car (a pickup sits high), level with Ray's.
        private static readonly Vector3 TundraPassengerSeat = new Vector3(0.45f, 1.63f - PlayerEyeAboveCenter, 0.62f);
        private static readonly Vector3 TundraSteeringWheel = new Vector3(-0.45f, 1.27f, 0.98f);

        private static bool TryBuildTundra()
        {
            carSteeringRim = null;
            carEngine = null;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(TundraImport.ModelPath);
            if (model == null) return false;

            carRoot = Group("SheriffCar");
            carBody = Group("Body", carRoot);
            Transform b = carBody;

            var truck = (GameObject)PrefabUtility.InstantiatePrefab(model, b);
            PrefabUtility.UnpackPrefabInstance(truck, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            truck.name = "Tundra";

            // Tyres on hub pivots (spin around local X), outside the shaking body.
            carWheels = new Transform[4];
            int w = 0;
            float radius = 0.43f;
            var tyres = new System.Collections.Generic.List<Transform>();
            foreach (Transform child in truck.transform) if (child.name.StartsWith("Tire")) tyres.Add(child);
            tyres.Sort((p, q) => string.CompareOrdinal(p.name, q.name));
            float front = 0f, rear = 0f;
            foreach (Transform tyre in tyres)
            {
                Bounds bounds = tyre.GetComponent<Renderer>().bounds;
                Transform pivot = Group("Wheel", carRoot);
                pivot.position = bounds.center;
                tyre.SetParent(pivot, true);
                radius = bounds.extents.y;
                if (bounds.center.z > 0f) front = bounds.center.z; else rear = bounds.center.z;
                if (w < carWheels.Length) carWheels[w++] = pivot;
            }
            carWheelRadius = radius;
            carWheelBase = front - rear;

            foreach (Renderer r in truck.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = ShadowCastingMode.On;

            // Something solid for the player to bump into once the truck is parked.
            var shell = new GameObject("Collider");
            shell.transform.SetParent(carRoot, false);
            var lower = shell.AddComponent<BoxCollider>();
            lower.center = new Vector3(0f, 0.85f, 0f);
            lower.size = new Vector3(2.0f, 0.9f, 5.8f);
            var cab = shell.AddComponent<BoxCollider>();
            cab.center = new Vector3(0f, 1.6f, 0.1f);
            cab.size = new Vector3(1.85f, 0.7f, 2.5f);

            // Cabin details missing from the model: a real three-spoke wheel on a column,
            // a softly lit instrument cluster (warm amber, no coloured lights in the cab) and a CB radio.
            Transform wheelMount = Group("SteeringWheel", b);
            wheelMount.localPosition = TundraSteeringWheel;
            wheelMount.localRotation = Quaternion.Euler(-62f, 0f, 0f);
            var rim = new GameObject("Rim");
            rim.transform.SetParent(wheelMount, false);
            rim.AddComponent<MeshFilter>().sharedMesh = SaveMesh(SteeringWheelMesh(SteeringRimRadius, 0.017f), "SteeringWheel");
            var rimRenderer = rim.AddComponent<MeshRenderer>();
            rimRenderer.sharedMaterial = matRubber;
            carSteeringRim = rim.transform;
            Beam("SteeringColumn", b, wheelMount.TransformPoint(new Vector3(0f, -0.06f, 0f)),
                 b.TransformPoint(new Vector3(-0.45f, 1.16f, 1.14f)), 0.06f, 0.06f, matMetalDark);

            Material gaugeMat = Emissive("M_GaugeAmber", new Color(0.05f, 0.035f, 0.02f), new Color(0.06f, 0.03f, 0.008f));
            LBox("GaugeHood", b, new Vector3(-0.66f, 1.29f, 1.06f), new Vector3(-0.24f, 1.43f, 1.13f), matMetalDark);
            LBox("Gauges", b, new Vector3(-0.62f, 1.31f, 1.055f), new Vector3(-0.28f, 1.39f, 1.06f), gaugeMat);
            LBox("CbRadio", b, new Vector3(-0.12f, 1.0f, 1.0f), new Vector3(0.12f, 1.07f, 1.16f), matMetalDark);
            LBox("CbRadioLed", b, new Vector3(0.07f, 1.045f, 0.995f), new Vector3(0.085f, 1.055f, 1.0f), gaugeMat);

            // No cab light: Ray's face stays in the dark, lit only by the grey daylight through the glass.

            BuildHeadlights(truck, b);

            // Engine heard from the cab.
            var engineGo = new GameObject("EngineAudio");
            engineGo.transform.SetParent(carRoot, false);
            var engineSource = engineGo.AddComponent<AudioSource>();
            engineSource.playOnAwake = true;
            engineSource.loop = true;
            engineSource.spatialBlend = 0f;
            engineSource.priority = 20;
            carEngine = engineGo.AddComponent<Yanki.Scenario.CarEngineAudio>();

            // Ray at the wheel: hips on the cushion, hands on the rim, feet on the pedals, eyes on the road.
            GameObject sheriff = PlaceCharacter("Sheriff_Ray", b, TundraDriverRoot, 0f, seatedMale, "m_sit_chair_idle_neutral_01");
            if (sheriff == null) BuildSheriffPlaceholder(Group("Sheriff_Placeholder", b));
            else
            {
                sheriff.transform.localScale = Vector3.one * SheriffScale;
                var driver = sheriff.AddComponent<Yanki.Scenario.DriverPose>();
                driver.Configure(carSteeringRim, TundraHipPoint, TundraLeftFoot, TundraRightFoot, SteeringRimRadius);
                driver.FitToSeat(); // edit-mode preview; runs again in play mode
                EditorUtility.SetDirty(driver);
            }

            carSeat = Group("PassengerSeat", b);
            carSeat.localPosition = TundraPassengerSeat;

            var cabin = new GameObject("Interior_Car");
            cabin.transform.SetParent(carRoot, false);
            cabin.layer = 2;
            var cabinBox = cabin.AddComponent<BoxCollider>();
            cabinBox.isTrigger = true;
            cabinBox.center = new Vector3(0f, 1.3f, 0.1f);
            cabinBox.size = new Vector3(1.65f, 1.25f, 2.3f);
            // Thin steel and glass: the storm is muffled, not shut out.
            cabin.AddComponent<InteriorVolume>().Insulation = 0.45f;

            var tracks = carRoot.gameObject.AddComponent<WheelTrackEmitter>();
            tracks.SetWheels(carWheels);
            return true;
        }

        /// <summary>
        /// Headlights placed on the actual lamp surfaces (found by raycasting the model), each with a
        /// shadowed spot light just in front of the glass, a glowing lens and a soft volumetric beam.
        /// </summary>
        private static void BuildHeadlights(GameObject truck, Transform b)
        {
            // Temporary colliders so we can find the front of the lamps.
            var temp = new System.Collections.Generic.List<MeshCollider>();
            foreach (MeshFilter mf in truck.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                temp.Add(mc);
            }
            Physics.SyncTransforms();

            Mesh beamMesh = SaveMesh(BeamConeMesh(16f, 3.2f, 0.09f, 24, 10), "HeadlightBeamCone");
            Material beamMat = SaveMaterial("M_HeadlightBeam", Shader.Find("Yanki/HeadlightBeam"), m =>
            {
                m.SetColor("_Color", new Color(1f, 0.92f, 0.76f));
                m.SetFloat("_Intensity", 2.5f);
                m.SetFloat("_EdgePower", 1.5f);
                m.SetFloat("_DustAmount", 0.5f);
                m.SetFloat("_SoftDistance", 1.2f);
                m.SetFloat("_NearFade", 1.5f);
            });

            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 lamp = new Vector3(side * 0.7f, 1.0f, 2.92f);
                Vector3 origin = b.TransformPoint(new Vector3(side * 0.7f, 1.0f, 4f));
                if (Physics.Raycast(origin, -b.forward, out RaycastHit hit, 2f)) lamp = b.InverseTransformPoint(hit.point);

                var lens = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(lens.GetComponent<Collider>());
                lens.name = "HeadlightLens";
                lens.transform.SetParent(b, false);
                lens.transform.localPosition = lamp + new Vector3(0f, 0f, 0.012f);
                lens.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                lens.transform.localScale = new Vector3(0.26f, 0.13f, 1f);
                lens.GetComponent<MeshRenderer>().sharedMaterial = matHeadlight;
                lens.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

                var lightGo = new GameObject("Headlight");
                lightGo.transform.SetParent(b, false);
                lightGo.transform.localPosition = lamp + new Vector3(0f, 0f, 0.15f);
                // Tipped down so the light lands on the road instead of grazing it.
                lightGo.transform.localRotation = Quaternion.Euler(9f, side * 2f, 0f);
                Light spot = lightGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.color = new Color(1f, 0.92f, 0.78f);
                spot.intensity = 140f;
                spot.range = 90f;
                spot.spotAngle = 70f;
                spot.innerSpotAngle = 30f;
                spot.shadows = side < 0f ? LightShadows.Soft : LightShadows.None;
                spot.shadowNearPlane = 0.1f;

                var beam = new GameObject("HeadlightBeam");
                beam.transform.SetParent(lightGo.transform, false);
                beam.transform.localPosition = new Vector3(0f, 0f, -0.12f);
                beam.AddComponent<MeshFilter>().sharedMesh = beamMesh;
                var beamRenderer = beam.AddComponent<MeshRenderer>();
                beamRenderer.sharedMaterial = beamMat;
                beamRenderer.shadowCastingMode = ShadowCastingMode.Off;
                beamRenderer.receiveShadows = false;
            }

            foreach (MeshCollider mc in temp) Object.DestroyImmediate(mc);
        }

        /// <summary>Open cone along +Z from the apex; uv.y runs 0 (lamp) to 1 (end).</summary>
        private static Mesh BeamConeMesh(float length, float endRadius, float startRadius, int sides, int rings)
        {
            var vertices = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var triangles = new System.Collections.Generic.List<int>();
            float slope = (endRadius - startRadius) / length;
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float z = t * length;
                float radius = Mathf.Lerp(startRadius, endRadius, t);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    vertices.Add(radial * radius + Vector3.forward * z);
                    normals.Add((radial - Vector3.forward * slope).normalized);
                    uvs.Add(new Vector2(s / (float)sides, t));
                }
            }
            int row = sides + 1;
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int i = r * row + s;
                triangles.Add(i); triangles.Add(i + row); triangles.Add(i + 1);
                triangles.Add(i + 1); triangles.Add(i + row); triangles.Add(i + row + 1);
            }
            var mesh = new Mesh { name = "HeadlightBeamCone" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Three-spoke steering wheel in its own space: axis = +Y (towards the driver), top of the rim = +Z.
        /// Torus rim, spokes at 3, 9 and 6 o'clock, and a padded hub set back towards the column.
        /// </summary>
        private static Mesh SteeringWheelMesh(float radius, float tube)
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var n = new System.Collections.Generic.List<Vector3>();
            var t = new System.Collections.Generic.List<int>();
            const int around = 40, minor = 10;
            for (int i = 0; i <= around; i++)
            {
                float a = i / (float)around * Mathf.PI * 2f;
                Vector3 radial = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                for (int j = 0; j <= minor; j++)
                {
                    float p = j / (float)minor * Mathf.PI * 2f;
                    Vector3 normal = radial * Mathf.Cos(p) + Vector3.up * Mathf.Sin(p);
                    v.Add(radial * radius + normal * tube);
                    n.Add(normal);
                }
            }
            int row = minor + 1;
            for (int i = 0; i < around; i++)
            for (int j = 0; j < minor; j++)
            {
                int k = i * row + j;
                t.Add(k); t.Add(k + row); t.Add(k + 1);
                t.Add(k + 1); t.Add(k + row); t.Add(k + row + 1);
            }

            Vector3 hub = new Vector3(0f, -0.035f, 0f);
            AddBox(v, n, t, hub, new Vector3(0.12f, 0.05f, 0.1f), Quaternion.identity);
            foreach (float angle in new[] { 90f, 270f, 180f })
            {
                float a = angle * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 start = hub + dir * 0.05f;
                Vector3 end = dir * (radius - tube * 0.5f);
                Vector3 mid = (start + end) * 0.5f;
                Vector3 span = end - start;
                Quaternion rotation = Quaternion.LookRotation(span.normalized, Vector3.up);
                AddBox(v, n, t, mid, new Vector3(angle == 180f ? 0.035f : 0.045f, 0.012f, span.magnitude), rotation);
            }

            var mesh = new Mesh { name = "SteeringWheel" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddBox(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<Vector3> n,
                                   System.Collections.Generic.List<int> t, Vector3 center, Vector3 size, Quaternion rotation)
        {
            Vector3 h = size * 0.5f;
            Vector3[] axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 face in axes)
            {
                Vector3 u = Mathf.Abs(face.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(face, u);
                int start = v.Count;
                for (int c = 0; c < 4; c++)
                {
                    float su = (c == 1 || c == 2) ? 1f : -1f;
                    float sw = c >= 2 ? 1f : -1f;
                    Vector3 local = Vector3.Scale(face + u * su + w * sw, h);
                    v.Add(center + rotation * local);
                    n.Add(rotation * face);
                }
                t.Add(start); t.Add(start + 1); t.Add(start + 2);
                t.Add(start); t.Add(start + 2); t.Add(start + 3);
            }
        }
    }
}
