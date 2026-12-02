using UnityEngine;

namespace DawnPassenger
{
    // Local driving sandbox for learning the Unity scene, camera, input and lighting workflow.
    public sealed class TunnelPractice : MonoBehaviour
    {
        private const float TunnelStart = 80f;
        private const float TunnelEnd = 255f;
        private const float Finish = 290f;
        private const float LaneLimit = 2.7f;
        private Transform car;
        private Transform seatCamera;
        private Light headlight;
        private TunnelEntrance entrance;
        private float speed;
        private bool passenger;

        private void Start()
        {
            entrance = GetComponent<TunnelEntrance>();
            var tunnelStart = entrance == null ? TunnelStart : TunnelEntrance.PortalDistance;
            var tunnelEnd = entrance == null ? TunnelEnd : TunnelEntrance.TunnelEndDistance;
            var roadMarkingsEnd = entrance == null ? Finish : tunnelEnd;
            RenderSettings.ambientLight = new Color(.19f, .23f, .24f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.055f, .075f, .08f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 25f;
            RenderSettings.fogEndDistance = 140f;
            if (entrance != null)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.095f, .12f, .12f);
                RenderSettings.fogColor = new Color(.023f, .035f, .038f);
                RenderSettings.fogStartDistance = 32f;
                RenderSettings.fogEndDistance = 181f;
            }

            var ground = MaterialFor(new Color(.12f, .15f, .13f));
            var asphalt = MaterialFor(new Color(.19f, .21f, .21f));
            var wall = MaterialFor(new Color(.31f, .32f, .30f));
            var paint = MaterialFor(new Color(.78f, .69f, .47f));
            var marker = MaterialFor(new Color(.14f, .52f, .35f), true);
            Cube("Terrain", new Vector3(0, -.5f, 150), new Vector3(50, .5f, 320), ground);
            Cube("Road", new Vector3(0, -.05f, 150), new Vector3(7, .1f, 310), asphalt);
            var tunnelPaint = entrance == null ? paint : MaterialFor(new Color(.31f, .32f, .24f), true);
            for (var z = 6f; z < roadMarkingsEnd; z += 8f)
            {
                var inside = z >= tunnelStart && z <= tunnelEnd;
                Cube("Lane dash", new Vector3(0, .015f, z), new Vector3(.08f, .025f, 3), inside ? tunnelPaint : paint);
                if (!inside || entrance != null) continue;
                Cube("Left reflector", new Vector3(-3.35f, .06f, z), new Vector3(.12f, .12f, .4f), marker);
                Cube("Right reflector", new Vector3(3.35f, .06f, z), new Vector3(.12f, .12f, .4f), marker);
            }

            var mid = (tunnelStart + tunnelEnd) / 2;
            var length = tunnelEnd - tunnelStart;
            Cube("Left wall", new Vector3(-4, 2, mid), new Vector3(.6f, 4, length), wall);
            Cube("Right wall", new Vector3(4, 2, mid), new Vector3(.6f, 4, length), wall);
            Cube("Ceiling", new Vector3(0, 4, mid), new Vector3(8.5f, .4f, length), wall);
            var moon = new GameObject("Moonlight", typeof(Light)).GetComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(.63f, .72f, .85f);
            moon.intensity = entrance == null ? .23f : .09f;
            moon.shadows = LightShadows.Hard;
            moon.transform.rotation = Quaternion.Euler(45, -28, 0);

            car = new GameObject("Car").transform;
            var camera = new GameObject("Seat Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            camera.fieldOfView = 68;
            seatCamera = camera.transform;
            seatCamera.SetParent(car, false);
            headlight = new GameObject("Headlight", typeof(Light)).GetComponent<Light>();
            headlight.type = LightType.Spot;
            headlight.range = 52;
            headlight.spotAngle = 62;
            headlight.intensity = 6;
            headlight.color = new Color(1, .87f, .66f);
            headlight.transform.SetParent(car, false);
            headlight.transform.localPosition = new Vector3(0, .72f, .5f);
            headlight.transform.localRotation = Quaternion.Euler(5, 0, 0);
            if (entrance != null) entrance.Initialize(car, camera);
            ResetCar();
        }

        private void Update()
        {
            if (entrance != null && !entrance.ReadLook()) return;
            if (Input.GetKeyDown(KeyCode.R)) ResetCar();
            if (Input.GetKeyDown(KeyCode.F)) headlight.enabled = !headlight.enabled;
            if (entrance == null && Input.GetKeyDown(KeyCode.Tab))
            {
                passenger = !passenger;
                UpdateSeat();
            }

            var accelerate = Input.GetKey(KeyCode.W);
            var brake = Input.GetKey(KeyCode.S);
            var steer = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
            var dt = Time.deltaTime;
            var topSpeed = entrance == null ? 10.5f : TunnelEntrance.TopSpeed;
            var finish = entrance == null ? Finish : TunnelEntrance.StopDistance;
            speed = Mathf.Clamp(speed + (brake ? -9 : accelerate ? 4.8f : -1.6f) * dt, 0, topSpeed);
            var position = car.position;
            position.x = Mathf.Clamp(position.x + steer * Mathf.Min(speed * .42f, 2.4f) * dt, -LaneLimit, LaneLimit);
            position.z = Mathf.Min(position.z + speed * dt, finish);
            car.position = position;
            if (position.z >= finish) speed = 0;
            if (entrance != null) entrance.UpdateDrive(position.z, speed, steer);
        }

        private void OnGUI()
        {
            if (car == null) return;
            if (entrance != null)
            {
                entrance.DrawHints(car.position.z, headlight.enabled);
                return;
            }
            GUILayout.BeginArea(new Rect(18, 18, 420, 110), GUI.skin.box);
            GUILayout.Label($"{(passenger ? "Passenger camera" : "Driver camera")}  |  {speed * 3.6f:0} km/h");
            GUILayout.Label($"WASD  Drive   F  Headlight   Tab  Switch seat   R  Reset");
            GUILayout.Label($"Road  {car.position.z:0} / {Finish:0} m");
            GUILayout.EndArea();
        }

        private void ResetCar()
        {
            speed = 0;
            car.position = new Vector3(1.6f, 0, 0);
            headlight.enabled = true;
            UpdateSeat();
            if (entrance != null) entrance.ResetSequence();
        }

        private void UpdateSeat() => seatCamera.localPosition = new Vector3(passenger ? .46f : -.46f, 1.35f, 0);

        private static Material MaterialFor(Color color, bool glow = false)
        {
            var material = new Material(Shader.Find("Standard")) { color = color };
            if (glow)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 1.8f);
            }
            return material;
        }

        private void Cube(string label, Vector3 center, Vector3 size, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = label;
            cube.transform.SetParent(transform, false);
            cube.transform.localPosition = center;
            cube.transform.localScale = size;
            cube.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
