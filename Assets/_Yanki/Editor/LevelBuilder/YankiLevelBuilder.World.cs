using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Yanki.Atmosphere;
using Yanki.Player;
using Yanki.Scenario;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Sheriff's car and placeholder sheriff, the atmosphere rig (sun, moon, sky, storm particles,
    /// audio, snow tracks, post-processing) and gameplay wiring (player, zones, intro).
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private static Transform carRoot, carBody, carSeat;
        private static Transform[] carWheels;

        // ------------------------------------------------------------------ car

        private static void BuildCar()
        {
            if (TryBuildTundra()) return;   // realistic truck when the third-party model is in the project
            carSteeringRim = null;
            carEngine = null;
            carWheelRadius = 0.38f;
            carWheelBase = 2.9f;
            carRoot = Group("SheriffCar");
            carBody = Group("Body", carRoot);
            Transform b = carBody;

            // Chassis and two-tone body (green lower, white upper), hollow cabin.
            LBox("FloorPan", b, new Vector3(-0.88f, 0.42f, -2.35f), new Vector3(0.88f, 0.5f, 2.4f), matMetalDark);
            LBox("Front", b, new Vector3(-0.92f, 0.42f, 0.95f), new Vector3(0.92f, 1.05f, 2.4f), matCarGreen);
            LBox("Hood", b, new Vector3(-0.9f, 1.05f, 0.95f), new Vector3(0.9f, 1.15f, 2.38f), matCarWhite);
            LBox("Rear", b, new Vector3(-0.92f, 0.42f, -2.35f), new Vector3(0.92f, 0.95f, -1.55f), matCarGreen);
            foreach (float side in new[] { -1f, 1f })
            {
                float x0 = side < 0 ? -0.92f : 0.84f, x1 = side < 0 ? -0.84f : 0.92f;
                LBox("DoorLower", b, new Vector3(x0, 0.42f, -2.35f), new Vector3(x1, 1.05f, 0.95f), matCarGreen);
                LBox("DoorUpper", b, new Vector3(x0, 1.05f, -2.35f), new Vector3(x1, 1.22f, 0.95f), matCarWhite);
                LBox("Star", b, new Vector3(side * 0.925f - 0.01f, 0.68f, 0.05f), new Vector3(side * 0.925f + 0.01f, 0.88f, 0.3f), matBrass);
                LBox("Fender", b, new Vector3(x0 - side * 0.02f, 0.75f, 1.1f), new Vector3(x1 + side * 0.02f, 0.82f, 1.85f), matCarGreen);
            }

            // Greenhouse: pillars, roof, glass
            var pillars = new List<(Vector3, Vector3)>();
            foreach (float s in new[] { -0.86f, 0.86f })
            {
                pillars.Add((new Vector3(s, 1.22f, 0.93f), new Vector3(s * 0.95f, 1.96f, 0.42f)));
                pillars.Add((new Vector3(s, 1.22f, -0.4f), new Vector3(s * 0.95f, 1.96f, -0.4f)));
                pillars.Add((new Vector3(s, 1.22f, -1.5f), new Vector3(s * 0.95f, 1.96f, -1.5f)));
                pillars.Add((new Vector3(s, 1.22f, -2.3f), new Vector3(s * 0.95f, 1.96f, -2.3f)));
            }
            foreach ((Vector3 from, Vector3 to) in pillars)
                Beam("Pillar", b, b.TransformPoint(from), b.TransformPoint(to), 0.07f, 0.07f, matCarWhite);
            LBox("Roof", b, new Vector3(-0.87f, 1.95f, -2.33f), new Vector3(0.87f, 2.02f, 0.45f), matCarWhite);
            Beam("Windshield", b, b.TransformPoint(new Vector3(0f, 1.22f, 0.93f)), b.TransformPoint(new Vector3(0f, 1.96f, 0.43f)), 1.66f, 0.01f, matGlassClear);
            foreach (float s in new[] { -0.875f, 0.875f })
            {
                LBox("SideGlass", b, new Vector3(s - 0.005f, 1.22f, -2.3f), new Vector3(s + 0.005f, 1.95f, 0.42f), matGlassClear);
                LBox("QuarterGlass", b, new Vector3(s - 0.005f, 1.22f, 0.42f), new Vector3(s + 0.005f, 1.52f, 0.9f), matGlassClear);
            }
            LBox("RearGlass", b, new Vector3(-0.85f, 1.22f, -2.31f), new Vector3(0.85f, 1.95f, -2.3f), matGlassClear);
            LBox("Tailgate", b, new Vector3(-0.92f, 0.95f, -2.36f), new Vector3(0.92f, 1.22f, -2.3f), matCarWhite);

            // Light bar (off: it is just a ride), spot lamp, antenna
            LBox("LightBarBase", b, new Vector3(-0.62f, 2.02f, -0.25f), new Vector3(0.62f, 2.08f, 0.1f), matMetalDark);
            LBox("LightBarRed", b, new Vector3(-0.6f, 2.08f, -0.22f), new Vector3(-0.02f, 2.18f, 0.07f), matRedMetal);
            LBox("LightBarBlue", b, new Vector3(0.02f, 2.08f, -0.22f), new Vector3(0.6f, 2.18f, 0.07f), matPaintBlue);
            Beam("Antenna", b, b.TransformPoint(new Vector3(-0.85f, 1.05f, -2.1f)), b.TransformPoint(new Vector3(-0.9f, 2.4f, -2.3f)), 0.015f, 0.015f, matIron);

            // Front: bumper, grille, headlights with beams; rear lights
            LBox("BumperFront", b, new Vector3(-0.96f, 0.42f, 2.4f), new Vector3(0.96f, 0.6f, 2.55f), matChrome);
            LBox("BumperRear", b, new Vector3(-0.96f, 0.42f, -2.5f), new Vector3(0.96f, 0.6f, -2.35f), matChrome);
            LBox("Grille", b, new Vector3(-0.55f, 0.66f, 2.4f), new Vector3(0.55f, 1.0f, 2.42f), matMetalDark);
            foreach (float s in new[] { -0.7f, 0.7f })
            {
                LBox("Headlight", b, new Vector3(s - 0.1f, 0.76f, 2.4f), new Vector3(s + 0.1f, 0.94f, 2.43f), matHeadlight);
                LBox("Taillight", b, new Vector3(s - 0.08f, 0.7f, -2.37f), new Vector3(s + 0.12f, 0.92f, -2.35f), matTaillight);
                var beam = new GameObject("HeadlightBeam");
                beam.transform.SetParent(b, false);
                beam.transform.localPosition = new Vector3(s, 0.85f, 2.5f);
                beam.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                Light spot = beam.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.color = new Color(1f, 0.93f, 0.8f);
                spot.intensity = 9f;
                spot.range = 45f;
                spot.spotAngle = 60f;
                spot.innerSpotAngle = 25f;
                spot.shadows = s < 0 ? LightShadows.Soft : LightShadows.None;
            }

            // Interior: dash, seats, steering wheel
            LBox("Dash", b, new Vector3(-0.84f, 0.95f, 0.7f), new Vector3(0.84f, 1.28f, 0.95f), matMetalDark);
            LBox("Gauges", b, new Vector3(-0.62f, 1.1f, 0.69f), new Vector3(-0.25f, 1.22f, 0.7f), matScreenGreen);
            LBox("CbRadio", b, new Vector3(0.05f, 0.95f, 0.55f), new Vector3(0.3f, 1.02f, 0.7f), matMetalDark);
            foreach (float s in new[] { -0.42f, 0.42f })
            {
                LBox("SeatCushion", b, new Vector3(s - 0.3f, 0.5f, -0.35f), new Vector3(s + 0.3f, 0.78f, 0.25f), matJacket);
                LBox("SeatBack", b, new Vector3(s - 0.3f, 0.78f, -0.48f), new Vector3(s + 0.3f, 1.45f, -0.34f), matJacket);
            }
            LBox("RearBench", b, new Vector3(-0.8f, 0.5f, -1.45f), new Vector3(0.8f, 0.82f, -0.9f), matJacket);
            LBox("RearBack", b, new Vector3(-0.8f, 0.82f, -1.55f), new Vector3(0.8f, 1.4f, -1.42f), matJacket);
            GameObject wheel = Cylinder("SteeringWheel", b, Vector3.zero, 0.19f, 0.03f, 12, matIron, Quaternion.identity);
            wheel.transform.localPosition = new Vector3(-0.42f, 1.22f, 0.5f);
            wheel.transform.localRotation = Quaternion.Euler(-65f, 0f, 0f);

            // Ray Callahan at the wheel; low-poly stand-in if the Rocketbox avatars are missing.
            GameObject sheriff = PlaceCharacter("Sheriff_Ray", b, SheriffSeatLocal, 0f, seatedMale, "m_sit_chair_idle_neutral_01");
            if (sheriff == null) BuildSheriffPlaceholder(Group("Sheriff_Placeholder", b));
            else
            {
                // Hands on the wheel at ten and two, eyes on the road.
                var driver = sheriff.AddComponent<Yanki.Scenario.DriverPose>();
                var dso = new SerializedObject(driver);
                dso.FindProperty("steeringWheel").objectReferenceValue = wheel.transform;
                dso.FindProperty("rimRadius").floatValue = 0.19f;
                dso.FindProperty("fitToSeat").boolValue = false;
                dso.FindProperty("footWeight").floatValue = 0f;
                dso.ApplyModifiedPropertiesWithoutUndo();
            }

            // Wheels (pivot at the hub so they spin around local X)
            carWheels = new Transform[4];
            int w = 0;
            foreach (float z in new[] { 1.45f, -1.45f })
            {
                foreach (float x in new[] { -0.82f, 0.82f })
                {
                    Transform pivot = Group("Wheel", carRoot);
                    pivot.localPosition = new Vector3(x, 0.38f, z);
                    GameObject tyre = Cylinder("Tyre", pivot, Vector3.zero, 0.38f, 0.28f, 14, matRubber, Quaternion.identity);
                    tyre.transform.localPosition = Vector3.zero;
                    tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    GameObject hub = Cylinder("Hub", pivot, Vector3.zero, 0.2f, 0.3f, 10, matChrome, Quaternion.identity);
                    hub.transform.localPosition = Vector3.zero;
                    hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    carWheels[w++] = pivot;
                }
            }

            carSeat = Group("PassengerSeat", b);
            carSeat.localPosition = new Vector3(0.42f, 1.66f - PlayerEyeAboveCenter, -0.08f);

            // Snow and storm stay outside the cabin.
            var cabin = new GameObject("Interior_Car");
            cabin.transform.SetParent(carRoot, false);
            cabin.layer = 2;
            var cabinBox = cabin.AddComponent<BoxCollider>();
            cabinBox.isTrigger = true;
            cabinBox.center = new Vector3(0f, 1.4f, -0.7f);
            cabinBox.size = new Vector3(1.7f, 1.1f, 3.2f);
            // Thin steel and glass: the storm is muffled, not shut out.
            cabin.AddComponent<InteriorVolume>().Insulation = 0.45f;

            var tracks = carRoot.gameObject.AddComponent<WheelTrackEmitter>();
            tracks.SetWheels(carWheels);
        }

        private static readonly Vector3 SheriffSeatLocal = new Vector3(-0.42f, 0.3f, -0.12f);

        private static void BuildSheriffPlaceholder(Transform s)
        {
            // Low-poly stand-in for Ray Callahan until the NPC model is imported.
            const float x = -0.42f;
            LBox("Torso", s, new Vector3(x - 0.22f, 0.8f, -0.36f), new Vector3(x + 0.22f, 1.48f, -0.06f), matJacket);
            LBox("Collar", s, new Vector3(x - 0.2f, 1.4f, -0.34f), new Vector3(x + 0.2f, 1.5f, -0.1f), matFabricBeige);
            LBox("Thighs", s, new Vector3(x - 0.2f, 0.72f, -0.2f), new Vector3(x + 0.2f, 0.88f, 0.35f), matFabricGreen);
            LBox("Shins", s, new Vector3(x - 0.18f, 0.45f, 0.3f), new Vector3(x + 0.18f, 0.78f, 0.45f), matFabricGreen);
            ProBuilderMesh head = ShapeGenerator.GenerateIcosahedron(PivotLocation.Center, 0.12f, 1, true, false);
            head.gameObject.name = "Head";
            head.transform.SetParent(s, false);
            head.transform.localPosition = new Vector3(x, 1.63f, -0.18f);
            head.transform.localScale = new Vector3(1f, 1.15f, 1f);
            head.SetMaterial(head.faces, matSkin);
            head.ToMesh();
            head.Refresh();
            GameObject brim = Cylinder("HatBrim", s, Vector3.zero, 0.24f, 0.02f, 12, matHat, Quaternion.identity);
            brim.transform.localPosition = new Vector3(x, 1.74f, -0.18f);
            GameObject crown = Cylinder("HatCrown", s, Vector3.zero, 0.13f, 0.12f, 10, matHat, Quaternion.identity);
            crown.transform.localPosition = new Vector3(x, 1.8f, -0.18f);
            Beam("ArmL", s, s.TransformPoint(new Vector3(x - 0.22f, 1.4f, -0.2f)), s.TransformPoint(new Vector3(x - 0.17f, 1.22f, 0.45f)), 0.1f, 0.1f, matJacket);
            Beam("ArmR", s, s.TransformPoint(new Vector3(x + 0.22f, 1.4f, -0.2f)), s.TransformPoint(new Vector3(x + 0.15f, 1.22f, 0.45f)), 0.1f, 0.1f, matJacket);
            LBox("Moustache", s, new Vector3(x - 0.05f, 1.585f, -0.07f), new Vector3(x + 0.05f, 1.6f, -0.06f), matHat);
        }

        // ------------------------------------------------------------------ atmosphere

        private static void BuildAtmosphere()
        {
            Transform root = new GameObject(AtmosphereRootName).transform;

            Light sun = CreateDirectional("Sun", root, new Color(1f, 0.92f, 0.82f), LightShadows.Soft);
            Light moon = CreateDirectional("Moon", root, new Color(0.55f, 0.66f, 0.92f), LightShadows.None);

            var cycleGo = new GameObject("DayNightCycle");
            cycleGo.transform.SetParent(root, false);
            var cycle = cycleGo.AddComponent<DayNightCycle>();
            SetRefs(cycle, ("sun", sun), ("moon", moon), ("skyMaterial", matSky));
            SetFloat(cycle, "previewHour", 9.5f);

            // Depth haze: ground mist between the trees, ridge-behind-ridge silhouettes.
            var hazeGo = new GameObject("AerialHaze");
            hazeGo.transform.SetParent(root, false);
            hazeGo.AddComponent<AerialHaze>();
            EnsureHazeFeature();

            // Boot prints pressed into the snow (instanced decals, filled back in by the storm).
            var printsGo = new GameObject("FootprintDecals");
            printsGo.transform.SetParent(root, false);
            Material printMat = SaveMaterial("M_FootprintDecal", Shader.Find("Yanki/FootprintDecal"), m => m.enableInstancing = true);
            printsGo.AddComponent<FootprintDecals>().Configure(printMat);

            // Storm audio
            var audioGo = new GameObject("StormAudio");
            audioGo.transform.SetParent(root, false);
            var source = audioGo.AddComponent<AudioSource>();
            source.playOnAwake = true;
            source.loop = true;
            source.spatialBlend = 0f;
            source.priority = 10;
            var storm = audioGo.AddComponent<StormAudio>();

            // Quiet score (organ drone, a lone violin now and then)
            var musicGo = new GameObject("TensionMusic");
            musicGo.transform.SetParent(root, false);
            var musicSource = musicGo.AddComponent<AudioSource>();
            musicSource.playOnAwake = true;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.priority = 20;
            musicGo.AddComponent<TensionMusic>().ConfigureTracks(
                MusicTracks("DetunedPiano.mp3", "AmbientHorror01.ogg", "MysteryAmbient.mp3", "Creep.ogg", "HauntingPiano.mp3", "PostApocalypticWastelands.ogg",
                    "dark_cavern_ambient_001.ogg", "dark_cavern_ambient_002.ogg", "HorrorCliche.mp3"),
                MusicTracks("VicegripOfPursuit.mp3", "Insistent.ogg"));
            // The dark-ambient bed under everything (never a silent tower).
            musicGo.AddComponent<AmbientScore>();

            // Escape: pause, save / load the morning checkpoint, debug scenarios (F1).
            var pauseGo = new GameObject("PauseMenu");
            pauseGo.transform.SetParent(root, false);
            pauseGo.AddComponent<Yanki.UI.PauseMenu>().Configure(
                AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(GeneratedFolder + "/Fonts/Spectral-Regular SDF.asset"));

            // Snow tracks
            var trailGo = new GameObject("SnowTrails");
            trailGo.transform.SetParent(root, false);
            var trails = trailGo.AddComponent<SnowTrailSystem>();
            SetRefs(trails, ("stampShader", Shader.Find("Hidden/Yanki/SnowStamp")));
            var so = new SerializedObject(trails);
            so.FindProperty("areaCenter").vector2Value = InnerCenter;
            so.FindProperty("areaSize").floatValue = InnerHalf * 2f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Particles follow the camera
            Transform rig = new GameObject("SnowRig").transform;
            rig.SetParent(root, false);
            ParticleSystem fall = SnowFallSystem(rig);
            ParticleSystem drift = SnowDriftSystem(rig);
            ParticleSystem gusts = SnowGustSystem(rig);

            var weatherGo = new GameObject("Weather");
            weatherGo.transform.SetParent(root, false);
            var weather = weatherGo.AddComponent<WeatherController>();
            var windGo = new GameObject("Wind");
            windGo.transform.SetParent(weatherGo.transform, false);
            var wind = windGo.AddComponent<WindZone>();
            wind.mode = WindZoneMode.Directional;
            wind.windMain = 0.3f;
            wind.windTurbulence = 0.2f;
            // The BOTD conifers' CTI shaders read wind from their own component on the WindZone.
            foreach (System.Reflection.Assembly asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                System.Type cti = asm.GetType("CTI.CTI_URP_CustomWind");
                if (cti != null) { windGo.AddComponent(cti); break; }
            }
            SetRefs(weather, ("profile", LoadOrCreateWeatherProfile()), ("particleRig", rig), ("snowFall", fall),
                    ("snowDrift", drift), ("snowGusts", gusts), ("stormAudio", storm), ("windZone", wind));

            BuildPostProcessing(root);
            cycle.ApplyNow();

            RenderSettings.skybox = matSky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.sun = sun;

            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline != null)
            {
                pipeline.shadowDistance = 70f;
                // Two cascades are plenty for 70 m (four doubled the sun's shadow passes).
                pipeline.shadowCascadeCount = 2;
                EditorUtility.SetDirty(pipeline);
            }
        }

        private static Light CreateDirectional(string name, Transform parent, Color color, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.shadows = shadows;
            light.shadowStrength = 0.8f;
            light.intensity = 1f;
            return light;
        }

        private static WeatherProfile LoadOrCreateWeatherProfile()
        {
            const string path = "Assets/_Yanki/Data/WeatherProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<WeatherProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<WeatherProfile>();
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        private static ParticleSystem NewParticles(string name, Transform parent, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = matFlake;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private static ParticleSystem SnowFallSystem(Transform rig)
        {
            ParticleSystem ps = NewParticles("SnowFall", rig, Vector3.zero);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = 7f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 30000;
            main.gravityModifier = 0f;
            main.prewarm = true;
            var emission = ps.emission;
            emission.rateOverTime = 1500f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(56f, 2f, 56f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.7f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.4f;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.maxParticleSize = 0.2f;
            ps.Play();
            return ps;
        }

        private static ParticleSystem SnowDriftSystem(Transform rig)
        {
            // Ground-hugging streaks of blown snow, low around the camera's feet.
            ParticleSystem ps = NewParticles("SnowDrift", rig, new Vector3(0f, -10.3f, 0f));
            var main = ps.main;
            main.startLifetime = 2.4f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startColor = new Color(1f, 1f, 1f, 0.35f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 6000;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 0.6f, 40f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 1.4f;
            noise.frequency = 0.6f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.045f;
            renderer.lengthScale = 1.2f;
            ps.Play();
            return ps;
        }

        private static ParticleSystem SnowGustSystem(Transform rig)
        {
            // Big faint puffs: gusts read as sheets of snow sweeping past.
            ParticleSystem ps = NewParticles("SnowGusts", rig, new Vector3(0f, -7f, 0f));
            var main = ps.main;
            main.startLifetime = 4f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(5f, 11f);
            main.startColor = new Color(0.92f, 0.95f, 1f, 0.07f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(50f, 5f, 50f);
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.maxParticleSize = 3f;
            ps.Play();
            return ps;
        }

        /// <summary>Adds the AerialHaze full-screen pass to every URP renderer in use (once).</summary>
        private static void EnsureHazeFeature()
        {
            Shader shader = Shader.Find("Yanki/FullScreen/AerialHaze");
            if (shader == null) { Debug.LogWarning("[Yanki] AerialHaze shader missing"); return; }
            Material material = SaveMaterial("M_AerialHaze", shader, m => { });
            var asset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null) return;
            var so = new SerializedObject(asset);
            SerializedProperty list = so.FindProperty("m_RendererDataList");
            for (int i = 0; i < list.arraySize; i++)
            {
                var data = list.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererData;
                if (data == null) continue;
                FullScreenPassRendererFeature feature = null;
                foreach (ScriptableRendererFeature f in data.rendererFeatures)
                    if (f is FullScreenPassRendererFeature fs && f.name == "AerialHaze") feature = fs;
                if (feature == null)
                {
                    feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                    feature.name = "AerialHaze";
                    AssetDatabase.AddObjectToAsset(feature, data);
                    data.rendererFeatures.Add(feature);
                    var dso = new SerializedObject(data);
                    SerializedProperty map = dso.FindProperty("m_RendererFeatureMap");
                    map.arraySize++;
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long id);
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                    dso.ApplyModifiedPropertiesWithoutUndo();
                }
                feature.passMaterial = material;
                feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
                feature.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color;
                feature.fetchColorBuffer = true;
                feature.SetActive(true);
                EditorUtility.SetDirty(feature);
                EditorUtility.SetDirty(data);
            }
            AssetDatabase.SaveAssets();
        }

        private static void BuildPostProcessing(Transform parent)
        {
            string path = GeneratedFolder + "/Yanki_PostFX.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.72f);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(1.0f); // ACES + grading stack crushes a dim snow scene; compensate here
            color.contrast.Override(12f);
            color.saturation.Override(-38f);
            color.colorFilter.Override(new Color(0.86f, 0.92f, 0.98f));
            var white = profile.Add<WhiteBalance>(true);
            white.temperature.Override(-8f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.45f);
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin2);
            grain.intensity.Override(0.28f);
            grain.response.Override(0.75f);
            var lift = profile.Add<LiftGammaGain>(true);
            lift.lift.Override(new Vector4(0.97f, 1f, 1.05f, 0f));
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.42f, 0.5f, 0.56f));
            split.highlights.Override(new Color(0.55f, 0.55f, 0.5f));
            split.balance.Override(-25f);
            foreach (VolumeComponent component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var go = new GameObject("Global Volume");
            go.transform.SetParent(parent, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        // ------------------------------------------------------------------ gameplay wiring

        private static void WireGameplay()
        {
            // Player: spawn in the radio room (the intro moves them into the car on day 1)
            GameObject player = GameObject.Find("Player");
            if (player != null)
            {
                // A 1.75 m adult: eyes at about 1.62 m, well under the 2.1 m door frames.
                // (The player used to be stretched to 1.3x, which put the eyes at 2.2 m.)
                player.transform.localScale = Vector3.one;
                var controller = player.GetComponent<CharacterController>();
                if (controller != null)
                {
                    controller.height = PlayerHeight;
                    controller.radius = 0.3f;
                    controller.center = Vector3.zero;
                    controller.stepOffset = 0.35f;
                }
                Camera eye = player.GetComponentInChildren<Camera>();
                if (eye != null && eye.transform != player.transform)
                    eye.transform.localPosition = new Vector3(0f, PlayerEyeAboveCenter, 0f);
                if (controller != null) controller.enabled = false;
                player.transform.SetPositionAndRotation(wakeSpot.position, wakeSpot.rotation);
                if (controller != null) controller.enabled = true;
                if (player.GetComponent<FootprintEmitter>() == null) player.AddComponent<FootprintEmitter>();
                FootstepAudio steps = player.GetComponent<FootstepAudio>();
                if (steps == null)
                {
                    var stepSource = player.AddComponent<AudioSource>();
                    stepSource.playOnAwake = false;
                    stepSource.spatialBlend = 0f;
                    steps = player.AddComponent<FootstepAudio>();
                }
                // Always re-set, so a rebuild picks up new step recordings on an existing player.
                steps.Configure(WoodStepClip(), 1.15f, WoodStepClips(), BoardCreakClips());
                EditorUtility.SetDirty(steps);
                Camera cam = player.GetComponentInChildren<Camera>();
                if (cam != null)
                {
                    cam.farClipPlane = 2600f;
                    cam.clearFlags = CameraClearFlags.Skybox;
                    var data = cam.GetComponent<UniversalAdditionalCameraData>();
                    if (data != null) data.renderPostProcessing = true;
                }
                if (cam != null && cam.GetComponentInChildren<Flashlight>(true) == null)
                {
                    var torchGo = new GameObject("FlashlightBeam");
                    torchGo.transform.SetParent(cam.transform, false);
                    torchGo.transform.localPosition = new Vector3(0.18f, -0.15f, 0.1f);
                    Light beam = torchGo.AddComponent<Light>();
                    beam.type = LightType.Spot;
                    beam.spotAngle = 52f;
                    beam.innerSpotAngle = 22f;
                    beam.range = 22f;
                    beam.intensity = 6f;
                    beam.color = new Color(1f, 0.93f, 0.8f);
                    beam.shadows = LightShadows.Soft;
                    beam.enabled = false;
                    var click = torchGo.AddComponent<AudioSource>();
                    click.playOnAwake = false;
                    click.spatialBlend = 0f;
                    torchGo.AddComponent<Flashlight>().Configure(beam, click,
                        AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/My Audios/SFX/Sigorta Düğme sesi.wav"), 6f);
                }
                // The torch itself in the hand, held low on the right, its lens just behind the beam.
                Flashlight held = cam != null ? cam.GetComponentInChildren<Flashlight>(true) : null;
                GameObject torchPrefab = PolyHavenImport.Prefab("vintage_flashlight");
                if (held != null && torchPrefab != null && held.transform.Find("HeldTorch") == null)
                {
                    // The beam leaves from the lamp head, which sits on top of the torch body.
                    held.transform.localPosition = new Vector3(0.17f, -0.13f, 0.4f);
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(torchPrefab);
                    model.name = "HeldTorch";
                    model.transform.SetParent(held.transform, false);
                    // Lens (on the lamp head at the model's +z end) forward, body back toward the hand.
                    model.transform.localPosition = new Vector3(0f, -0.09f, -0.15f);
                    model.transform.localRotation = Quaternion.Euler(2f, -6f, 0f);
                    model.transform.localScale = Vector3.one * 0.85f;
                    foreach (Renderer r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    held.SetHeldModel(model);
                    model.SetActive(false);
                }
            }


            // Car intro along the road, ending in the yard
            List<Vector3> path = CarPath();
            carRoot.position = path[path.Count - 1];
            carRoot.rotation = Quaternion.LookRotation(path[path.Count - 1] - path[path.Count - 3]);
            var introGo = new GameObject("CarIntro");
            introGo.transform.SetParent(levelRoot, false);
            var intro = introGo.AddComponent<CarIntroSequence>();
            intro.Configure(carRoot, carBody, carSeat, carWheels, path.ToArray(), wakeSpot);
            SetFloat(intro, "wheelRadius", carWheelRadius);
            SetFloat(intro, "wheelBase", carWheelBase);
            intro.ConfigureCab(carSteeringRim, carEngine);
            BuildSkipHint(intro);

            // Task zones, guests, deer, clues, binoculars and the ending screen.
            BuildStory();
        }

        /// <summary>"Hold Tab to skip" in the HUD's bottom-right corner, with a thin progress line.</summary>
        private static void BuildSkipHint(CarIntroSequence intro)
        {
            GameObject hud = GameObject.Find("HUD Canvas");
            if (hud == null) return;
            Transform old = hud.transform.Find("SkipHint");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var root = new GameObject("SkipHint", typeof(RectTransform), typeof(CanvasGroup));
            var rect = (RectTransform)root.transform;
            rect.SetParent(hud.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-48f, 40f);
            rect.sizeDelta = new Vector2(320f, 34f);
            var group = root.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            var label = labelGo.GetComponent<TMPro.TextMeshProUGUI>();
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.SetParent(rect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(0f, 6f);
            labelRect.offsetMax = Vector2.zero;
            var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(GeneratedFolder + "/Fonts/Spectral-Italic SDF.asset");
            if (font != null) label.font = font;
            label.text = "Geçmek için  <b>Tab</b>  basılı tut";
            label.fontSize = 18f;
            label.alignment = TMPro.TextAlignmentOptions.BottomRight;
            label.color = new Color(0.86f, 0.84f, 0.8f, 1f);
            label.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var fillRect = (RectTransform)fillGo.transform;
            fillRect.SetParent(rect, false);
            fillRect.anchorMin = new Vector2(0.35f, 0f);
            fillRect.anchorMax = new Vector2(1f, 0f);
            fillRect.pivot = new Vector2(1f, 0f);
            fillRect.sizeDelta = new Vector2(0f, 1.5f);
            fillRect.anchoredPosition = Vector2.zero;
            var fill = fillGo.GetComponent<UnityEngine.UI.Image>();
            fill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Right;
            fill.fillAmount = 0f;
            fill.color = new Color(0.85f, 0.68f, 0.38f, 0.9f);
            fill.raycastTarget = false;

            intro.ConfigureSkip(group, fill);
            EditorUtility.SetDirty(intro);
        }

        private static List<Vector3> CarPath()
        {
            // Last ~1.2 km of the road, from far away into the yard (road points run yard -> outwards).
            var path = new List<Vector3>();
            float along = 0f;
            int startIndex = 0;
            for (int k = 1; k < roadPoints.Count; k++)
            {
                along += Vector2.Distance(roadPoints[k - 1], roadPoints[k]);
                startIndex = k;
                if (along > 1200f) break;
            }
            for (int k = startIndex; k >= 0; k--)
            {
                Vector2 p = roadPoints[k];
                path.Add(new Vector3(p.x, GroundHeight(p.x, p.y), p.y));
            }
            // Pull up beside the steps.
            path.Add(new Vector3(-0.5f, 0f, -13.5f));
            return path;
        }

        private static void Zone(Transform parent, string name, Vector3 min, Vector3 max, string zoneId = "room_inspect")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = (min + max) * 0.5f;
            go.layer = 2;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = max - min;
            var zone = go.AddComponent<TaskZone>();
            var so = new SerializedObject(zone);
            so.FindProperty("zoneId").stringValue = zoneId;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ serialized helpers

        /// <summary>
        /// Recorded score (ThirdParty/HorrorMusic, CC0): streamed from disk, compressed, so the
        /// long pieces cost no memory up front.
        /// </summary>
        private static AudioClip[] MusicTracks(params string[] files)
        {
            var clips = new List<AudioClip>();
            foreach (string file in files)
            {
                string path = "Assets/_Yanki/ThirdParty/HorrorMusic/" + file;
                if (AssetImporter.GetAtPath(path) is AudioImporter importer)
                {
                    AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                    if (settings.loadType != AudioClipLoadType.Streaming || settings.compressionFormat != AudioCompressionFormat.Vorbis)
                    {
                        settings.loadType = AudioClipLoadType.Streaming;
                        settings.compressionFormat = AudioCompressionFormat.Vorbis;
                        settings.quality = 0.6f;
                        importer.defaultSampleSettings = settings;
                        importer.SaveAndReimport();
                    }
                }
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null) clips.Add(clip);
                else Debug.LogWarning("[Yanki] Missing music " + path);
            }
            return clips.ToArray();
        }

        private static void SetRefs(Object target, params (string name, Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach ((string name, Object value) in refs)
            {
                SerializedProperty property = so.FindProperty(name);
                if (property == null) Debug.LogWarning($"[Yanki] {target.GetType().Name}.{name} not found");
                else property.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string name, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(name).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
