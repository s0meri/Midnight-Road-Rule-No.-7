using System;
using System.Collections.Generic;
using UnityEngine;

namespace DawnPassenger
{
    [DisallowMultipleComponent]
    public sealed class TunnelEntrance : MonoBehaviour
    {
        internal const float PortalDistance = 150f;
        internal const float StopDistance = 187f;
        internal const float TunnelEndDistance = StopDistance + 30f;
        internal const float TopSpeed = 8.8f;
        private const float LightsOffDistance = 131f;
        private const float MouseSensitivity = 3f;
        private const float MaxYaw = 85f;
        private const int SampleRate = 44100;

        private readonly TunnelKnockCue knockCue = new TunnelKnockCue();
        private readonly List<Material> materials = new List<Material>();
        private Transform view;
        private Transform wheel;
        private Transform speedNeedle;
        private AudioSource windowKnock;
        private AudioSource engine;
        private float yaw;
        private float pitch;

        internal void Initialize(Transform car, Camera camera)
        {
            view = camera.transform;
            camera.nearClipPlane = .045f;
            camera.fieldOfView = 61f;
            BuildRoadside();
            BuildCabin(car);

            // The emitter moves with the window. The listener remains at the driver's head.
            windowKnock = AddAudio(car, "Right window audio", new Vector3(.83f, 1.31f, .16f));
            windowKnock.spatialBlend = 1f;
            windowKnock.minDistance = .85f;
            windowKnock.maxDistance = 4f;
            windowKnock.clip = CreateClip("Glass knock", .26f, KnockSample);

            engine = AddAudio(car, "Engine audio", Vector3.zero);
            engine.clip = CreateClip("Engine idle", 1f, EngineSample);
            engine.loop = true;
            engine.volume = .36f;
            engine.Play();
        }

        internal bool ReadLook()
        {
            if (!Application.isFocused || Input.GetKeyDown(KeyCode.Escape))
            {
                ReleaseCursor();
                return false;
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (Input.GetMouseButtonDown(0)) Cursor.lockState = CursorLockMode.Locked;
                return false;
            }

            if (Input.GetKeyDown(KeyCode.V))
            {
                CenterView();
            }
            else
            {
                yaw = Mathf.Clamp(yaw + Input.GetAxisRaw("Mouse X") * MouseSensitivity, -MaxYaw, MaxYaw);
                pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * MouseSensitivity, -12f, 18f);
                view.localRotation = Quaternion.Euler(pitch, yaw, 0f);
            }
            return true;
        }

        internal void UpdateDrive(float distance, float speed, float steer)
        {
            var speedRatio = speed / TopSpeed;
            wheel.localRotation = Quaternion.Euler(16f, 0f, -steer * 22f);
            speedNeedle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(67f, -67f, speedRatio));
            engine.pitch = Mathf.Lerp(.85f, 1.52f, speedRatio);
            if (knockCue.Sample(distance, yaw)) windowKnock.Play();
        }

        internal void DrawHints(float distance, bool headlightsOn)
        {
            string hint = null;
            if (Cursor.lockState != CursorLockMode.Locked)
                hint = "Click to drive   |   WASD drive   /   Mouse look   /   V face forward";
            else if (distance >= StopDistance)
                hint = "R  Drive again";
            else if (distance >= LightsOffDistance && distance < PortalDistance + 8f && headlightsOn)
                hint = "F  Switch off headlights";
            else if (distance < 11f)
                hint = "Look for a sign on the right   /   Esc release cursor";

            if (hint != null) GUI.Box(new Rect(16, Screen.height - 48, 465, 30), hint);
        }

        internal void ResetSequence()
        {
            CenterView();
            knockCue.Reset();
            windowKnock.Stop();
            engine.pitch = .85f;
            wheel.localRotation = Quaternion.Euler(16f, 0f, 0f);
            speedNeedle.localRotation = Quaternion.Euler(0f, 0f, 67f);
        }

        private void CenterView()
        {
            yaw = pitch = 0f;
            view.localRotation = Quaternion.identity;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseCursor();
        }

        private void OnDisable() => ReleaseCursor();

        private static void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnDestroy()
        {
            if (windowKnock != null) Destroy(windowKnock.clip);
            if (engine != null) Destroy(engine.clip);
            foreach (var material in materials) Destroy(material);
        }

        private void BuildRoadside()
        {
            var metal = Finish(new Color(.25f, .28f, .28f));
            var concrete = Finish(new Color(.31f, .31f, .27f));
            var stain = Finish(new Color(.17f, .18f, .17f));
            var forest = Finish(new Color(.105f, .135f, .123f));
            var bark = Finish(new Color(.17f, .15f, .135f));
            var reflector = Finish(new Color(.73f, .67f, .46f), .24f);
            var edgePaint = Finish(new Color(.56f, .54f, .43f), .13f);
            var signFace = Finish(new Color(.48f, .55f, .48f), .23f);
            var symbol = Finish(new Color(.12f, .16f, .13f));
            var guide = Finish(new Color(.25f, .57f, .47f), 1f);
            var path = transform;

            for (int side = -1; side <= 1; side += 2)
            {
                Box(path, "Road edge", new Vector3(side * 3.18f, .024f, TunnelEndDistance / 2f), new Vector3(.07f, .013f, TunnelEndDistance), edgePaint);
                Box(path, "Guardrail", new Vector3(side * 4.95f, .68f, 71f), new Vector3(.17f, .21f, 145f), metal);
                for (var z = 2; z < 145; z += 7)
                {
                    Box(path, "Rail post", new Vector3(side * 5.02f, .36f, z), new Vector3(.11f, .72f, .13f), metal);
                    Box(path, "Reflector", new Vector3(side * 4.84f, .67f, z - .13f), new Vector3(.028f, .075f, .14f), reflector);
                }
                for (var z = 7; z < 145; z += 10)
                {
                    var x = side * (6.7f + z % 9 * .53f);
                    var height = 3.8f + z % 7 * .42f;
                    Box(path, "Trunk", new Vector3(x, height * .43f, z), new Vector3(.22f, height * .86f, .21f), bark, 0f, z % 9 - 4f);
                    Box(path, "Tree crown", new Vector3(x, height * .82f, z), new Vector3(2.2f, height * .71f, 2.1f), forest, z % 45, 8f);
                }

                Box(path, "Portal pier", new Vector3(side * 4.16f, 2.05f, PortalDistance), new Vector3(.86f, 4.1f, 1.4f), concrete);
                Box(path, "Portal curb", new Vector3(side * 3.64f, .11f, PortalDistance + 18f), new Vector3(.34f, .22f, 39f), stain);
                for (var z = PortalDistance + 1f; z < TunnelEndDistance; z += 3.2f)
                    Box(path, "Low guide light", new Vector3(side * 3.39f, .15f, z), new Vector3(.06f, .06f, .26f), guide);
            }

            Box(path, "Portal lintel", new Vector3(0, 4.03f, PortalDistance), new Vector3(9.18f, .74f, 1.4f), concrete);
            Box(path, "Portal fascia", new Vector3(0, 4.25f, PortalDistance - .72f), new Vector3(4.6f, .25f, .04f), stain);

            const float signDistance = TunnelKnockCue.SignDistance;
            Box(path, "Sign post", new Vector3(4.23f, .72f, signDistance), new Vector3(.075f, 1.44f, .075f), metal);
            var plate = Box(path, "Right roadside sign", new Vector3(4.23f, 1.56f, signDistance), new Vector3(1f, 1f, 1f), null, 35f);
            Box(plate, "Sign border", Vector3.zero, new Vector3(.92f, .57f, .055f), metal);
            Box(plate, "Sign face", new Vector3(0, 0, -.032f), new Vector3(.84f, .49f, .012f), signFace);
            Box(plate, "Diamond sign mark", new Vector3(0, 0, -.041f), new Vector3(.23f, .23f, .012f), symbol, 0f, 45f);
            Box(plate, "Sign surface wear", new Vector3(.27f, -.17f, -.041f), new Vector3(.18f, .02f, .01f), metal);
        }

        private void BuildCabin(Transform car)
        {
            var trim = Finish(new Color(.155f, .157f, .147f), .16f);
            var dash = Finish(new Color(.23f, .22f, .19f), .14f);
            var seams = Finish(new Color(.10f, .105f, .10f), .12f);
            var gauge = Finish(new Color(.13f, .27f, .23f), .65f);
            var tick = Finish(new Color(.55f, .73f, .61f), .6f);
            var needle = Finish(new Color(.70f, .4f, .26f), .55f);
            Box(car, "Dashboard", new Vector3(0, .89f, .67f), new Vector3(1.65f, .27f, .55f), dash);
            Box(car, "Dashboard seam", new Vector3(0, .98f, .386f), new Vector3(1.57f, .012f, .013f), seams);
            Box(car, "Windshield header", new Vector3(0, 1.67f, .58f), new Vector3(1.73f, .093f, .14f), trim);
            Box(car, "Rear-view mirror", new Vector3(0, 1.56f, .60f), new Vector3(.28f, .066f, .035f), seams);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(car, "Windshield pillar", new Vector3(side * .81f, 1.31f, .58f), new Vector3(.093f, .76f, .12f), trim, 0f, side * 8f);
                Box(car, "Side window sill", new Vector3(side * .82f, .99f, .0f), new Vector3(.13f, .084f, 1.23f), dash);
                Box(car, "Side window header", new Vector3(side * .82f, 1.67f, .0f), new Vector3(.1f, .085f, 1.23f), trim);
                Box(car, "Door trim", new Vector3(side * .82f, .77f, .0f), new Vector3(.12f, .38f, 1.23f), trim);
            }

            Box(car, "Instrument hood", new Vector3(-.46f, 1.035f, .601f), new Vector3(.37f, .19f, .19f), seams);
            Box(car, "Speedometer face", new Vector3(-.46f, 1.047f, .498f), new Vector3(.24f, .132f, .018f), gauge);
            for (var i = -3; i <= 3; i++)
            {
                var angle = i * 22f;
                var position = Quaternion.Euler(0f, 0f, angle) * new Vector3(0, .056f, 0);
                Box(car, "Speedometer tick", new Vector3(-.46f, 1.025f, .485f) + position, new Vector3(.008f, .013f, .004f), tick, 0f, angle);
            }
            speedNeedle = Box(car, "Speed needle pivot", new Vector3(-.46f, 1.025f, .477f), Vector3.one, null);
            Box(speedNeedle, "Speed needle", new Vector3(0, .023f, 0), new Vector3(.006f, .047f, .004f), needle);

            wheel = Box(car, "Steering wheel pivot", new Vector3(-.46f, 1.04f, .42f), Vector3.one, null);
            for (var i = 0; i < 18; i++)
            {
                var angle = i * 20f;
                var offset = Quaternion.Euler(0f, 0f, angle) * new Vector3(0, .145f, 0);
                Box(wheel, "Steering wheel rim", offset, new Vector3(.055f, .027f, .029f), trim, 0f, angle);
            }
            Box(wheel, "Wheel hub", Vector3.zero, new Vector3(.13f, .075f, .044f), seams);
            Box(wheel, "Wheel spokes", Vector3.zero, new Vector3(.27f, .027f, .022f), trim);
            Box(wheel, "Lower spoke", new Vector3(0, -.08f, 0), new Vector3(.035f, .14f, .022f), trim);
        }

        private Material Finish(Color color, float emission = 0f)
        {
            var material = new Material(Shader.Find("Standard")) { color = color };
            material.SetFloat("_Glossiness", .18f);
            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            materials.Add(material);
            return material;
        }

        private static Transform Box(Transform parent, string name, Vector3 position, Vector3 size, Material material, float angleY = 0f, float angleZ = 0f)
        {
            var item = material == null ? new GameObject() : GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, angleY, angleZ));
            item.transform.localScale = size;
            if (material != null)
            {
                item.GetComponent<Renderer>().sharedMaterial = material;
                Destroy(item.GetComponent<Collider>());
            }
            return item.transform;
        }

        private static AudioSource AddAudio(Transform car, string name, Vector3 position)
        {
            var source = new GameObject(name, typeof(AudioSource)).GetComponent<AudioSource>();
            source.transform.SetParent(car, false);
            source.transform.localPosition = position;
            source.playOnAwake = false;
            source.dopplerLevel = 0f;
            return source;
        }

        internal static AudioClip CreateClip(string name, float duration, Func<float, float> sample)
        {
            var samples = new float[Mathf.RoundToInt(duration * SampleRate)];
            for (var i = 0; i < samples.Length; i++) samples[i] = sample(i / (float)SampleRate);
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        internal static float KnockSample(float time)
        {
            var attack = Mathf.Min(time * 1400f, 1f);
            var tap = (.56f * Wave(246f, time) + .32f * Wave(531f, time)) * Mathf.Exp(-time * 44f);
            var glass = .29f * Wave(1635f, time) * Mathf.Exp(-time * 112f);
            return attack * (tap + glass) * .82f;
        }

        internal static float EngineSample(float time)
        {
            var pulse = .74f + .26f * Wave(12f, time);
            return pulse * (.56f * Wave(49f, time) + .28f * Wave(98f, time) + .09f * Wave(147f, time));
        }

        private static float Wave(float frequency, float time) => Mathf.Sin(2f * Mathf.PI * frequency * time);
    }
}
