using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DawnPassenger
{
    internal sealed class CoopRunWorld : IDisposable
    {
        private readonly Transform road, car;
        private readonly Camera seat;
        private readonly Material litSurface, emissiveSurface;
        private readonly List<Object> assets = new List<Object>();
        private readonly Light[] headlights = new Light[2];
        private readonly AudioSource knock, engine;
        private readonly Transform steeringWheel, window, map, boothLamp, flashLamp, exitArm;
        private readonly Vector3 mapTarget = new Vector3(.5f, 1.12f, .54f);
        private readonly Vector3 windowTarget = new Vector3(.92f, 1.27f, .24f);
        private CoopRunSnapshot displayed;
        private float shownDistance, shownLateral;
        private bool showedState;

        internal CoopRunWorld(Transform owner)
        {
            litSurface = LoadSurfaceTemplate("MidnightLit");
            emissiveSurface = LoadSurfaceTemplate("MidnightEmissive");
            road = Group(owner, "Seowon Ring Road", Vector3.zero);
            car = Group(owner, "Shared car", Vector3.zero);
            seat = new GameObject("Local seat camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            seat.transform.SetParent(car, false);
            seat.clearFlags = CameraClearFlags.SolidColor;
            seat.backgroundColor = new Color(.025f, .037f, .045f);
            seat.nearClipPlane = .04f;
            seat.farClipPlane = 195f;
            seat.fieldOfView = 64f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = seat.backgroundColor;
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 185f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.115f, .14f, .15f);
            var moon = LightAt(road, "Moonlight", Vector3.zero, new Color(.60f, .70f, .84f), .17f, 0f, LightType.Directional);
            moon.transform.rotation = Quaternion.Euler(43f, -27f, 0f);

            var metal = Surface(new Color(.28f, .31f, .32f), grain: true);
            var concrete = Surface(new Color(.38f, .37f, .32f), grain: true);
            var paint = Surface(new Color(.72f, .68f, .51f), .31f);
            var amber = Surface(new Color(.91f, .48f, .17f), .6f);
            var guide = Surface(new Color(.23f, .64f, .52f), 1.1f);
            var bark = Surface(new Color(.115f, .12f, .10f));
            var needles = Surface(new Color(.085f, .14f, .12f));
            var trim = Surface(new Color(.19f, .18f, .16f), .17f, true);
            var dash = Surface(new Color(.24f, .23f, .20f), .23f, true);
            var gauge = Surface(new Color(.31f, .58f, .47f), .75f);
            var paper = Surface(new Color(.75f, .70f, .51f), .25f, true);
            var dark = Surface(new Color(.073f, .09f, .09f));
            var silver = Surface(new Color(.51f, .52f, .49f), .1f);

            Box(road, "Ground", new Vector3(0, -.35f, 2030), new Vector3(220, .38f, 4200), bark);
            var asphalt = Surface(new Color(.17f, .19f, .19f), grain: true);
            Ribbon("Road surface", asphalt, -3.7f, 3.7f);
            Ribbon("Left edge", paint, -3.22f, -3.16f, .014f);
            Ribbon("Right edge", paint, 3.16f, 3.22f, .014f);
            for (var s = 8f; s < CoopRunRules.CheckpointStop + 50f; s += 12f)
                RoadBox("Center line", s, 0, .014f, new Vector3(.085f, .02f, 4.2f), paint);

            for (var s = 40f; s < CoopRunRules.CheckpointStop; s += 37f)
            {
                if (s > CoopRunRules.TunnelStart - 18f && s < CoopRunRules.TunnelEnd + 18f ||
                    Mathf.Abs(s - CoopRunRules.BoothStop) < 30f || Mathf.Abs(s - CoopRunRules.CheckpointStop) < 48f) continue;
                for (var side = -1; side < 2; side += 2)
                {
                    var x = side * (6.5f + Mathf.Repeat(s + side * 3f, 5));
                    var height = 4.2f + Mathf.Repeat(s / 3f, 3);
                    RoadBox("Pine trunk", s, x, height * .47f, new Vector3(.24f, height, .24f), bark);
                    RoadBox("Pine crown", s, x, height * .96f, new Vector3(2.1f, height * .9f, 2.8f), needles);
                    RoadBox("Road reflector", s + 6f, side * 4.1f, .54f, new Vector3(.09f, .99f, .1f), metal);
                    RoadBox("Reflective cap", s + 6f, side * 4.1f, 1.03f, new Vector3(.12f, .10f, .14f), paint);
                }
            }

            var station = Group(road, "Seowon filling station", new Vector3(10.4f, 0f, 1.8f));
            Box(station, "Concrete canopy", new Vector3(-3f, 3.85f, 6f), new Vector3(15f, .35f, 16f), concrete);
            Box(station, "Shop front", new Vector3(3.4f, 1.45f, 6f), new Vector3(4f, 2.9f, 13f), metal);
            Box(station, "Shop windows", new Vector3(1.37f, 1.62f, 7f), new Vector3(.03f, 1.16f, 6f), gauge);
            Box(station, "Column", new Vector3(-6.8f, 1.92f, 13f), new Vector3(.36f, 3.84f, .36f), concrete);
            Box(station, "Pump", new Vector3(-3.7f, .72f, 6f), new Vector3(.51f, 1.44f, .55f), metal);
            Box(station, "Pump display", new Vector3(-3.7f, .97f, 5.69f), new Vector3(.22f, .21f, .03f), gauge);
            LightAt(station, "Fluorescent", new Vector3(-2f, 3.45f, 4f), new Color(.66f, .84f, .94f), 2.5f, 16f);
            LightAt(station, "Shop glow", new Vector3(1f, 2f, 10f), new Color(.86f, .86f, .73f), 1.8f, 11f);
            Label(station, "SEOWON  •  FUEL", new Vector3(-1.5f, 3.84f, -2.05f), .12f, Color.white);

            Sign("<>   JUNCTION", CoopRunRules.Junction - 57f, 4.15f, metal, paint);
            var closedSpur = RoadBox("Closed reservoir fork", CoopRunRules.Junction + 2f, -13.6f, -.025f,
                new Vector3(6.3f, .028f, 29f), asphalt);
            closedSpur.rotation *= Quaternion.Euler(0f, -65f, 0f);
            Sign("ROAD CLOSED", CoopRunRules.Junction + 1f, -2.05f, metal, amber);
            RoadBox("Closed arm", CoopRunRules.Junction + 1f, -2f, 1f, new Vector3(3.2f, .12f, .13f), amber);
            Sign("SEOWON TUNNEL", CoopRunRules.TunnelSign, 4.14f, metal, paint);
            flashLamp = RoadBox("Emergency flash", CoopRunRules.TunnelSignal + 7f, -.75f, 3.08f, new Vector3(.48f, .20f, .20f), amber);

            var span = CoopRunRules.TunnelEnd - CoopRunRules.TunnelStart;
            var midpoint = CoopRunRules.TunnelStart + span / 2f;
            for (var side = -1; side < 2; side += 2)
            {
                RoadBox("Tunnel wall", midpoint, side * 4.18f, 2.04f, new Vector3(.58f, 4.08f, span + 14f), concrete);
                RoadBox("Damp wall base", midpoint, side * 3.89f, .43f, new Vector3(.032f, .86f, span + 14f), metal);
                for (var s = CoopRunRules.TunnelStart; s <= CoopRunRules.TunnelEnd; s += 4f)
                    RoadBox("Low guide light", s, side * 3.39f, .14f, new Vector3(.11f, .10f, .29f), guide);
                for (var s = CoopRunRules.TunnelStart; s <= CoopRunRules.TunnelEnd; s += 14f)
                    RoadBox("Concrete seam", s, side * 3.87f, 2.13f, new Vector3(.04f, 3.75f, .075f), metal);
            }
            RoadBox("Tunnel ceiling", midpoint, 0f, 4.01f, new Vector3(8.75f, .38f, span + 14f), concrete);
            RoadBox("Portal lintel", CoopRunRules.TunnelStart - 6f, 0, 4.05f, new Vector3(9.2f, .55f, 1.2f), metal);
            RoadBox("Lights-off line", CoopRunRules.TunnelStart, 0f, .035f, new Vector3(6.7f, .04f, .27f), amber);
            RoadBox("Lights-on line", CoopRunRules.TunnelEnd, 0f, .033f, new Vector3(6.7f, .04f, .27f), guide);

            RoadBox("Inspection booth", CoopRunRules.BoothStop + .8f, 4.14f, 1.13f, new Vector3(1.42f, 2.26f, 2.8f), metal);
            RoadBox("Booth window", CoopRunRules.BoothStop + .5f, 3.41f, 1.51f, new Vector3(.025f, .68f, 1.26f), dark);
            RoadBox("Booth canopy", CoopRunRules.BoothStop + .8f, 3.88f, 2.35f, new Vector3(2.4f, .14f, 3.02f), concrete);
            RoadBox("White booth marker", CoopRunRules.BoothStop - .62f, 4.08f, 1.85f, new Vector3(.31f, .31f, .04f), paint);
            boothLamp = RoadBox("Booth indicator", CoopRunRules.BoothStop + .26f, 3.4f, 1.91f, new Vector3(.058f, .14f, .25f), paint);
            LightAt(road, "Booth light", RoadPosition(CoopRunRules.BoothStop, 3.5f, 2.15f), new Color(.78f, .80f, .66f), 1.9f, 11f);
            RoadBox("Booth stop line", CoopRunRules.BoothStop + 1.3f, CoopRunRules.LaneOffset, .028f, new Vector3(3.32f, .025f, .18f), paint);
            Sign("STOP  •  BOOTH", CoopRunRules.BoothStop - 33f, 4.12f, metal, paint);

            Sign("O", CoopRunRules.CheckpointStop - 16f, -2.2f, metal, paint);
            Sign("/\\", CoopRunRules.CheckpointStop - 16f, 2.2f, metal, paint);
            RoadBox("Exit lane divider", CoopRunRules.CheckpointStop - 2f, 0f, .27f, new Vector3(.36f, .55f, 24f), concrete);
            RoadBox("Exit kiosk", CoopRunRules.CheckpointStop + .45f, 4.28f, 1.27f, new Vector3(1.58f, 2.54f, 3.6f), metal);
            RoadBox("Exit kiosk glass", CoopRunRules.CheckpointStop + .45f, 3.46f, 1.56f, new Vector3(.032f, .7f, 1.3f), gauge);
            RoadBox("Exit stop line", CoopRunRules.CheckpointStop + 1.3f, CoopRunRules.LaneOffset, .028f, new Vector3(3.18f, .025f, .18f), paint);
            RoadBox("Closed exit", CoopRunRules.CheckpointStop + 2f, -2f, .97f, new Vector3(3.3f, .12f, .12f), amber);
            exitArm = RoadBox("Exit barrier", CoopRunRules.CheckpointStop + 2f, 2.07f, .97f, new Vector3(3.8f, .12f, .12f), amber);
            LightAt(road, "Exit light", RoadPosition(CoopRunRules.CheckpointStop, 3.5f, 2.28f), new Color(.68f, .78f, .83f), 3f, 15f);

            Box(car, "Dashboard", new Vector3(0, .89f, .67f), new Vector3(1.66f, .27f, .55f), dash);
            Box(car, "Vent seam", new Vector3(0, 1.031f, .65f), new Vector3(1.57f, .015f, .18f), dark);
            Box(car, "Header", new Vector3(0, 1.68f, .58f), new Vector3(1.76f, .092f, .13f), trim);
            Box(car, "Rear view mirror", new Vector3(0, 1.56f, .60f), new Vector3(.29f, .07f, .037f), dark);
            for (var side = -1; side < 2; side += 2)
            {
                var pillar = Box(car, "Windshield pillar", new Vector3(side * .83f, 1.31f, .58f), new Vector3(.095f, .77f, .115f), trim);
                pillar.localRotation = Quaternion.Euler(0, 0, side * 8f);
                Box(car, "Window sill", new Vector3(side * .83f, .99f, .0f), new Vector3(.14f, .084f, 1.22f), dash);
                Box(car, "Side header", new Vector3(side * .83f, 1.68f, .0f), new Vector3(.11f, .09f, 1.24f), trim);
                Box(car, "Door trim", new Vector3(side * .83f, .75f, .0f), new Vector3(.13f, .45f, 1.24f), trim);
                var beam = LightAt(car, "Headlight", new Vector3(side * .57f, .64f, 1f), new Color(1f, .87f, .69f), 4.2f, 72f, LightType.Spot);
                beam.spotAngle = 68f;
                beam.transform.localRotation = Quaternion.Euler(4f, side * 2f, 0f);
                headlights[side == -1 ? 0 : 1] = beam;
            }
            Box(car, "Instrument hood", new Vector3(-.46f, 1.053f, .60f), new Vector3(.38f, .185f, .20f), dark);
            Box(car, "Speedometer face", new Vector3(-.46f, 1.075f, .491f), new Vector3(.235f, .121f, .018f), Surface(new Color(.10f, .22f, .18f), .24f));
            for (var i = -3; i <= 3; i++)
            {
                var angle = i * 22f;
                var offset = Quaternion.Euler(0f, 0f, angle) * new Vector3(0, .051f, 0);
                Box(car, "Illuminated gauge tick", new Vector3(-.46f, 1.048f, .478f) + offset,
                    new Vector3(.007f, .011f, .003f), gauge).localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            Box(car, "Glovebox", new Vector3(.49f, .99f, .43f), new Vector3(.44f, .13f, .13f), dark);
            map = Group(car, "Folded road map", mapTarget);
            map.localRotation = Quaternion.Euler(-12f, 0f, -4f);
            Box(map, "Paper", Vector3.zero, new Vector3(.29f, .011f, .21f), paper);
            var ink = Surface(new Color(.11f, .24f, .18f), .25f);
            var stamped = Surface(new Color(.48f, .24f, .15f), .26f);
            Box(map, "Document header", new Vector3(-.051f, .007f, .074f), new Vector3(.14f, .001f, .011f), ink);
            Box(map, "Fold seam", new Vector3(.008f, .007f, 0f), new Vector3(.002f, .001f, .204f), silver);
            for (var i = 0; i < 4; i++)
                Box(map, "Printed rules", new Vector3(-.065f, .007f, .043f - i * .027f), new Vector3(.1f - i % 2 * .019f, .001f, .004f), ink);
            Box(map, "Printed route", new Vector3(.075f, .007f, .015f), new Vector3(.008f, .001f, .115f), stamped).localRotation = Quaternion.Euler(0f, -17f, 0f);
            Box(map, "Inspection stamp", new Vector3(.101f, .007f, -.064f), new Vector3(.029f, .001f, .025f), stamped);
            window = Box(car, "Side glass lower edge", new Vector3(.889f, 1.46f, .03f), new Vector3(.019f, .022f, 1.09f), silver);
            steeringWheel = Group(car, "Steering wheel", new Vector3(-.46f, 1.05f, .42f));
            for (var i = 0; i < 18; i++)
            {
                var rotation = Quaternion.Euler(0, 0, i * 20f);
                Box(steeringWheel, "Rim", rotation * new Vector3(0, .147f, 0), new Vector3(.056f, .029f, .026f), trim).localRotation = rotation;
            }
            Box(steeringWheel, "Spokes", Vector3.zero, new Vector3(.26f, .045f, .035f), dark);

            knock = AudioAt("Right window", windowTarget, TunnelEntrance.CreateClip("Glass knock", .25f, TunnelEntrance.KnockSample));
            knock.spatialBlend = 1f;
            knock.minDistance = .85f;
            engine = AudioAt("Engine", Vector3.zero, TunnelEntrance.CreateClip("Engine idle", 1f, TunnelEntrance.EngineSample));
            engine.loop = true;
            engine.volume = .24f;
            engine.Play();
        }

        internal void SetSeat(bool driver) => seat.transform.localPosition = new Vector3(driver ? -.46f : .46f, 1.35f, 0);

        internal void Show(CoopRunSnapshot state, bool driver, float yaw, float pitch, float seconds)
        {
            var smooth = showedState && !driver && displayed.Revision == state.Revision && state.PassengerPresent;
            var weight = smooth ? 1f - Mathf.Exp(-seconds * 18f) : 1f;
            shownDistance = Mathf.Lerp(shownDistance, state.Distance, weight);
            shownLateral = Mathf.Lerp(shownLateral, state.Lateral, weight);
            car.SetPositionAndRotation(RoadPosition(shownDistance, shownLateral, 0f), RoadRotation(shownDistance));
            seat.transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
            foreach (var headlight in headlights) headlight.enabled = state.LightsOn;
            map.gameObject.SetActive(!driver);
            boothLamp.gameObject.SetActive(state.BoothLamp);
            flashLamp.gameObject.SetActive(driver && state.SignalLit);
            window.localPosition = new Vector3(.889f, state.WindowOpen ? 1.03f : 1.46f, .03f);
            exitArm.gameObject.SetActive(state.Phase != CoopPhase.Escaped);
            steeringWheel.localRotation = Quaternion.Euler(16f, 0f, 0f);
            engine.pitch = Mathf.Lerp(.86f, 1.52f, state.Speed / 15f);
            if (showedState)
            {
                if (state.WindowKnocked && !displayed.WindowKnocked) knock.Play();
                if (state.Phase == CoopPhase.Booth && displayed.Phase == CoopPhase.Booth &&
                    ((displayed.PhaseTime < state.BoothFirstKnock && state.PhaseTime >= state.BoothFirstKnock) ||
                     (!displayed.BoothReady && state.BoothReady))) knock.Play();
            }
            displayed = state;
            showedState = true;
        }

        internal CoopAction? LookedAt(CoopRunSnapshot state)
        {
            if (state.Phase == CoopPhase.CheckpointStopped && PointsAt(windowTarget, .93f)) return CoopAction.Pass;
            if (state.Phase == CoopPhase.Booth && PointsAt(windowTarget, .93f)) return CoopAction.Window;
            if ((state.Phase == CoopPhase.Station || state.HasMap) && PointsAt(mapTarget, .94f)) return CoopAction.Map;
            return null;
        }

        private bool PointsAt(Vector3 target, float minimumDot) => Vector3.Dot(seat.transform.forward,
            (car.TransformPoint(target) - seat.transform.position).normalized) >= minimumDot;

        private void Sign(string text, float distance, float sideways, Material metal, Material ink)
        {
            RoadBox("Sign pole", distance, sideways, .87f, new Vector3(.075f, 1.74f, .075f), metal);
            var pose = Group(road, "Road sign " + text, RoadPosition(distance, sideways, 1.89f));
            pose.rotation = RoadRotation(distance) * Quaternion.Euler(0f, sideways > 3f ? 26f : 0f, 0f);
            var width = text.Length <= 2 ? .65f : 2.35f;
            Box(pose, "Sign face", Vector3.zero, new Vector3(width, .48f, .075f), ink);
            Label(pose, text, new Vector3(0, 0, -.043f), .098f, new Color(.06f, .083f, .075f));
        }

        private void Ribbon(string name, Material material, float left, float right, float height = 0f)
        {
            const int segments = 525;
            var vertices = new Vector3[(segments + 1) * 2];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                var distance = -25 + i * 8f;
                vertices[2 * i] = RoadPosition(distance, left, height);
                vertices[2 * i + 1] = RoadPosition(distance, right, height);
                uvs[2 * i] = new Vector2(0, distance * .4f);
                uvs[2 * i + 1] = new Vector2(2, distance * .4f);
                if (i == segments) continue;
                var index = 2 * i;
                var triangle = 6 * i;
                triangles[triangle] = index;
                triangles[triangle + 1] = index + 2;
                triangles[triangle + 2] = index + 1;
                triangles[triangle + 3] = index + 1;
                triangles[triangle + 4] = index + 2;
                triangles[triangle + 5] = index + 3;
            }
            var mesh = new Mesh { name = name, vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateNormals();
            assets.Add(mesh);
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(road, false);
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            item.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static float Curve(float distance)
        {
            var nearest = Mathf.Min(Mathf.Abs(distance - 10f) - 34f,
                Mathf.Abs(distance - 1750f) - 211f, Mathf.Abs(distance - CoopRunRules.BoothStop) - 35f,
                Mathf.Abs(distance - CoopRunRules.CheckpointStop) - 57f);
            return (20f * Mathf.Sin(distance * .011f) + 12f * Mathf.Sin(distance * .0057f)) * Mathf.SmoothStep(0f, 1f, nearest / 90f);
        }

        private static Quaternion RoadRotation(float distance) => Quaternion.LookRotation(new Vector3(Curve(distance + 1f) - Curve(distance - 1f), 0, 2f));

        private static Vector3 RoadPosition(float distance, float sideways, float height) =>
            new Vector3(Curve(distance), height, distance) + RoadRotation(distance) * Vector3.right * sideways;

        private Transform RoadBox(string name, float distance, float sideways, float height, Vector3 size, Material material)
        {
            var item = Box(road, name, RoadPosition(distance, sideways, height), size, material);
            item.rotation = RoadRotation(distance);
            return item;
        }

        private static Material LoadSurfaceTemplate(string name)
        {
            var material = Resources.Load<Material>(name);
            if (material == null || material.shader == null || material.shader.name != "Standard")
                throw new InvalidOperationException($"Required Standard material '{name}' is missing from the player.");
            return material;
        }

        private Material Surface(Color tint, float emission = 0f, bool grain = false)
        {
            var material = new Material(emission > 0f ? emissiveSurface : litSurface) { color = tint };
            material.SetFloat("_Glossiness", .20f);
            if (emission > 0f)
                material.SetColor("_EmissionColor", tint * emission);
            if (grain)
            {
                const int size = 64;
                var texture = new Texture2D(size, size) { name = "Surface grain", wrapMode = TextureWrapMode.Repeat };
                var pixels = new Color32[size * size];
                var random = new System.Random(41);
                for (var i = 0; i < pixels.Length; i++)
                {
                    var value = (byte)random.Next(170, 245);
                    pixels[i] = new Color32(value, value, value, 255);
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                material.mainTexture = texture;
                assets.Add(texture);
            }
            assets.Add(material);
            return material;
        }

        private static Transform Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = size;
            item.GetComponent<Renderer>().sharedMaterial = material;
            Object.Destroy(item.GetComponent<Collider>());
            return item.transform;
        }

        private static Transform Group(Transform parent, string name, Vector3 position)
        {
            var item = new GameObject(name).transform;
            item.SetParent(parent, false);
            item.localPosition = position;
            return item;
        }

        private static Light LightAt(Transform parent, string name, Vector3 position, Color color, float intensity,
            float range, LightType type = LightType.Point)
        {
            var light = Group(parent, name, position).gameObject.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.renderMode = LightRenderMode.ForcePixel;
            return light;
        }

        private static void Label(Transform parent, string text, Vector3 position, float size, Color color)
        {
            var mesh = Group(parent, text, position).gameObject.AddComponent<TextMesh>();
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.fontSize = 48;
            mesh.characterSize = size;
            mesh.color = color;
        }

        private AudioSource AudioAt(string name, Vector3 position, AudioClip clip)
        {
            var source = Group(car, name, position).gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0f;
            source.clip = clip;
            assets.Add(clip);
            return source;
        }

        public void Dispose()
        {
            foreach (var asset in assets) Object.Destroy(asset);
        }
    }
}
