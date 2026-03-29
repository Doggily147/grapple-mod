using UnityEngine;

namespace GrappleArena
{
    // Second grapple hook on right mouse button — uses same SpringJoint physics as the game's Hook
    public class DualGrapple : MonoBehaviour
    {
        // References
        private Barji.Player.Hook mainHook;
        private Rigidbody playerRb;
        private Transform cam;

        // Second grapple state
        private bool isGrappling2 = false;
        private SpringJoint joint2;
        private Transform grappleTarget2;
        private Vector3 grapplePoint2;
        private Vector3 localGrapplePoint2;

        // Rope visual
        private LineRenderer ropeLine;
        private float ropeWaveTimer = 0f;

        // Settings (mirrored from main hook)
        private float maxDistance = 150f;
        private float strength = 4.5f;
        private float damper = 7f;
        private float mass = 4.5f;
        private float upthrust = 2f;
        private LayerMask groundMask;

        // Color
        private Color ropeColor;

        private bool initialized = false;

        void Update()
        {
            if (!CityBoot.CityMode) return;

            if (!initialized) Initialize();
            if (!initialized) return;

            // Right click to shoot second grapple
            if (Input.GetMouseButtonDown(1))
            {
                if (isGrappling2)
                    StopGrapple2();
                else
                    TryShootGrapple2();
            }

            // Release right click to detach
            if (!Input.GetMouseButton(1) && isGrappling2)
                StopGrapple2();

            // Update rope visual
            UpdateRope();
        }

        void FixedUpdate()
        {
            if (!isGrappling2 || joint2 == null || playerRb == null) return;

            // Update connected anchor if target moves
            if (grappleTarget2 != null)
                joint2.connectedAnchor = GetGrapplePoint2();

            // Apply upthrust — same as main hook
            Vector3 dir = (joint2.connectedAnchor - playerRb.position).normalized;
            playerRb.AddForce(dir * upthrust);
        }

        void Initialize()
        {
            mainHook = FindObjectOfType<Barji.Player.Hook>();
            if (mainHook == null) return;

            playerRb = GetField<Rigidbody>(mainHook, "rb");
            cam = GetField<Transform>(mainHook, "cam");
            groundMask = GetField<LayerMask>(mainHook, "groundMask");
            maxDistance = GetField<float>(mainHook, "maxDistance");
            strength = GetField<float>(mainHook, "strength");
            damper = GetField<float>(mainHook, "damper");
            mass = GetField<float>(mainHook, "mass");
            upthrust = GetField<float>(mainHook, "upthrust");

            if (cam == null || playerRb == null) return;

            // Get main grapple color and compute opposite
            var customizeMenu = FindObjectOfType<Barji.UI.CustomizeMenu>();
            Color mainColor = new Color(0.3f, 0.7f, 1f); // default blue
            if (customizeMenu != null)
            {
                var colorField = typeof(Barji.UI.CustomizeMenu).GetField("color",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (colorField != null)
                    mainColor = (Color)colorField.GetValue(customizeMenu);
            }

            // Opposite on color wheel — invert hue
            float h, s, v;
            Color.RGBToHSV(mainColor, out h, out s, out v);
            h = (h + 0.5f) % 1f; // opposite hue
            ropeColor = Color.HSVToRGB(h, Mathf.Max(s, 0.5f), Mathf.Max(v, 0.7f));

            // Create rope visual
            var ropeObj = new GameObject("SecondRope");
            DontDestroyOnLoad(ropeObj);
            ropeLine = ropeObj.AddComponent<LineRenderer>();
            ropeLine.startWidth = 0.06f;
            ropeLine.endWidth = 0.03f;
            ropeLine.positionCount = 20;
            ropeLine.useWorldSpace = true;
            ropeLine.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Diffuse");
            var mat = new Material(shader);
            mat.color = ropeColor;
            ropeLine.material = mat;
            ropeLine.startColor = ropeColor;
            ropeLine.endColor = ropeColor;

            initialized = true;
            Debug.Log("[DualGrapple] Init — color: " + ropeColor + " maxDist: " + maxDistance);
        }

        void TryShootGrapple2()
        {
            if (cam == null) return;

            RaycastHit hit;
            if (Physics.Raycast(cam.position, cam.forward, out hit, maxDistance, groundMask))
            {
                StartGrapple2(hit.transform, hit.point);
            }
        }

        void StartGrapple2(Transform target, Vector3 point)
        {
            grappleTarget2 = target;
            grapplePoint2 = point;
            localGrapplePoint2 = target.InverseTransformPoint(point);

            // Create SpringJoint — exact same setup as the game's Hook.StartGrapple
            joint2 = playerRb.gameObject.AddComponent<SpringJoint>();
            joint2.autoConfigureConnectedAnchor = false;
            joint2.connectedAnchor = point;
            joint2.tolerance = float.NegativeInfinity;

            float dist = Vector3.Distance(point, playerRb.position);
            joint2.maxDistance = dist * 0.8f;
            joint2.minDistance = dist * 0.2f;
            joint2.spring = strength;
            joint2.damper = damper;
            joint2.massScale = mass;

            isGrappling2 = true;
            ropeLine.enabled = true;
            ropeWaveTimer = 0f;

            Debug.Log("[DualGrapple] Attached at " + point);
        }

        void StopGrapple2()
        {
            if (joint2 != null)
                Destroy(joint2);
            joint2 = null;
            isGrappling2 = false;
            grappleTarget2 = null;
            ropeLine.enabled = false;
        }

        Vector3 GetGrapplePoint2()
        {
            if (grappleTarget2 != null)
                return grappleTarget2.TransformPoint(localGrapplePoint2);
            return grapplePoint2;
        }

        void UpdateRope()
        {
            if (!isGrappling2 || ropeLine == null || !ropeLine.enabled) return;
            if (cam == null || playerRb == null) return;

            ropeWaveTimer += Time.deltaTime;

            // Hand position (near camera, offset right)
            Vector3 handPos = cam.position + cam.forward * 0.3f - cam.right * 0.15f - cam.up * 0.1f;
            Vector3 target = GetGrapplePoint2();

            // Rope with wave effect — same style as game's Rope class
            int segments = ropeLine.positionCount;
            for (int i = 0; i < segments; i++)
            {
                float t = (float)i / (segments - 1);
                Vector3 pos = Vector3.Lerp(handPos, target, t);

                // Wave effect that settles over time
                float wave = Mathf.Sin(t * Mathf.PI * 4 + ropeWaveTimer * 8f);
                float waveStrength = Mathf.Exp(-ropeWaveTimer * 3f) * (1f - t) * 0.5f;
                Vector3 up = Vector3.Cross(target - handPos, Vector3.up).normalized;
                pos += up * wave * waveStrength;

                ropeLine.SetPosition(i, pos);
            }
        }

        void OnDestroy()
        {
            if (joint2 != null) Destroy(joint2);
            if (ropeLine != null) Destroy(ropeLine.gameObject);
        }

        static T GetField<T>(object obj, string name)
        {
            var f = obj.GetType().GetField(name,
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f != null) return (T)f.GetValue(obj);
            return default(T);
        }
    }
}
