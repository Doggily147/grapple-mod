using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

namespace GrappleArena
{
    public static class CityBoot
    {
        public static bool CityMode = false;
        private static GameObject cityObj;

        public static void EnterCity()
        {
            CityMode = true;
            SceneManager.LoadScene(1); // Load into a game scene so all game systems initialize
        }

        public static void OnSceneLoaded(Scene scene)
        {
            if (!CityMode || scene.buildIndex == 0) return;

            if (cityObj == null)
            {
                cityObj = new GameObject("__CityMode__");
                Object.DontDestroyOnLoad(cityObj);
                cityObj.AddComponent<CitySetup>();
            }
            else
            {
                var setup = cityObj.GetComponent<CitySetup>();
                if (setup != null) setup.Run();
            }
        }

        public static void ExitCity()
        {
            CityMode = false;
            SceneManager.LoadScene(0);
        }
    }

    public class CitySetup : MonoBehaviour
    {
        private GameObject cityRoot;
        private bool setupRunning = false;

        // Materials
        Material concrete, darkConcrete, glass, road, sidewalk, metal, roof, litWindow, park, trunk, leaf, stripe, waterMat;

        void Start() { Run(); }

        public void Run()
        {
            if (setupRunning) return;
            setupRunning = true;
            StartCoroutine(Setup());
        }

        IEnumerator Setup()
        {
            yield return new WaitForSeconds(0.5f);

            // === FIND GAME REFERENCES BEFORE DESTROYING ANYTHING ===
            var player = FindObjectOfType<Barji.Player.PlayerController>();
            var gm = FindObjectOfType<Barji.Managers.Game.GameManager>();
            var hook = FindObjectOfType<Barji.Player.Hook>();

            // Figure out what layer the ground uses so jump + grapple work
            // Try named layer first, then fall back to reading from PlayerController's groundMask
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer == -1)
            {
                // Try other common names
                groundLayer = LayerMask.NameToLayer("ground");
                if (groundLayer == -1) groundLayer = LayerMask.NameToLayer("Terrain");
            }
            if (groundLayer == -1 && player != null)
            {
                var maskField = typeof(Barji.Player.PlayerController).GetField("groundMask",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (maskField != null)
                {
                    LayerMask mask = (LayerMask)maskField.GetValue(player);
                    // Find the highest layer bit (skip layer 0 Default — likely wrong)
                    for (int i = 31; i >= 0; i--)
                    {
                        if ((mask.value & (1 << i)) != 0) { groundLayer = i; break; }
                    }
                }
            }
            if (groundLayer == -1) groundLayer = 0;
            Debug.Log("[CityMode] Ground layer: " + groundLayer + " (" + LayerMask.LayerToName(groundLayer) + ")");

            // === DESTROY ALL LEVEL GEOMETRY INCLUDING BRIDGE/ENVIRONMENT ===
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var root in roots)
            {
                if (root == null) continue;

                // Keep ONLY essential game systems
                bool keep = false;
                if (root.GetComponent<Camera>() != null) keep = true;
                if (root.GetComponent<Barji.Managers.Game.GameManager>() != null) keep = true;
                if (root.GetComponent<Canvas>() != null) keep = true;
                if (root.GetComponent<UnityEngine.EventSystems.EventSystem>() != null) keep = true;
                if (player != null && root.transform == player.transform.root) keep = true;
                if (root.name.StartsWith("__")) keep = true;

                // Keep manager/system objects
                string n = root.name.ToLower();
                if (n.Contains("manager") || n.Contains("system")) keep = true;

                if (!keep)
                {
                    Debug.Log("[CityMode] Destroying: " + root.name);
                    Destroy(root);
                }
            }

            // Also destroy children that might be bridges/environment in kept objects
            // Search all objects for bridge-like things
            yield return null;
            var allObjects = FindObjectsOfType<Transform>();
            foreach (var t in allObjects)
            {
                if (t == null || t.gameObject == null) continue;
                // NEVER destroy anything that's a child of the player
                if (player != null && t.root == player.transform.root) continue;
                string objName = t.gameObject.name.ToLower();
                if (objName.Contains("bridge") || objName.Contains("environment") ||
                    objName.Contains("level_") || objName.Contains("terrain") ||
                    objName.Contains("platform"))
                {
                    // Don't destroy if it's part of our city or a kept system
                    if (t.root.name.StartsWith("__") || t.root.name == "City") continue;
                    if (t.GetComponent<Barji.Managers.Game.GameManager>() != null) continue;
                    if (t.GetComponent<Canvas>() != null) continue;
                    Debug.Log("[CityMode] Removing leftover: " + t.gameObject.name);
                    Destroy(t.gameObject);
                }
            }

            yield return null;

            // === BUILD CITY ===
            if (cityRoot != null) Destroy(cityRoot);
            cityRoot = new GameObject("City");
            MakeMats();
            BuildCity(groundLayer);

            // === FORCE-BUILD A DEDICATED SPAWN BUILDING ===
            // Place a guaranteed large building next to the park for the player to spawn on
            float spawnX = 97.5f; // block (1,0) center
            float spawnZ = 32.5f;
            float spawnH = 80f;
            float spawnW = 20f;
            float spawnD = 20f;
            // Main body
            MakeBox(new Vector3(spawnX, spawnH / 2, spawnZ), new Vector3(spawnW, spawnH, spawnD), concrete, groundLayer);
            // Roof — large flat walkable surface
            MakeBox(new Vector3(spawnX, spawnH + 0.25f, spawnZ), new Vector3(spawnW + 1f, 0.5f, spawnD + 1f), roof, groundLayer);
            Debug.Log("[CityMode] Spawn building at (" + spawnX + ", " + spawnH + ", " + spawnZ + ") layer=" + groundLayer);

            // === SPAWN PLAYER ON THE SPAWN BUILDING ===
            if (player != null)
            {
                player.transform.position = new Vector3(spawnX, spawnH + 2f, spawnZ);
                var rb = player.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.velocity = Vector3.zero;
                    // Don't touch useGravity — game uses its own planetary gravity system
                }
            }

            // Increase grapple range and pull strength for tall buildings
            if (hook != null)
            {
                SetField(hook, "maxDistance", 150f);
                SetField(hook, "strength", 8f);
                SetField(hook, "upthrust", 6f); // Strong pull toward grapple point
            }

            Debug.Log("[CityMode] City ready! Layer=" + groundLayer);
            setupRunning = false;
        }

        void MakeMats()
        {
            var s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Diffuse");
            concrete = M(s, new Color(0.72f, 0.7f, 0.67f), 0.2f, 0f);
            darkConcrete = M(s, new Color(0.38f, 0.36f, 0.34f), 0.15f, 0f);
            glass = M(s, new Color(0.45f, 0.6f, 0.78f), 0.88f, 0.25f);
            road = M(s, new Color(0.2f, 0.2f, 0.22f), 0.08f, 0f);
            sidewalk = M(s, new Color(0.58f, 0.56f, 0.53f), 0.12f, 0f);
            metal = M(s, new Color(0.5f, 0.5f, 0.55f), 0.7f, 0.5f);
            roof = M(s, new Color(0.28f, 0.28f, 0.3f), 0.15f, 0f);
            park = M(s, new Color(0.18f, 0.45f, 0.12f), 0.1f, 0f);
            trunk = M(s, new Color(0.38f, 0.25f, 0.12f), 0.15f, 0f);
            leaf = M(s, new Color(0.15f, 0.4f, 0.1f), 0.12f, 0f);
            stripe = M(s, new Color(0.85f, 0.8f, 0.2f), 0.2f, 0f);

            waterMat = new Material(s);
            waterMat.color = new Color(0.1f, 0.3f, 0.5f, 0.6f);
            if (waterMat.HasProperty("_Smoothness")) waterMat.SetFloat("_Smoothness", 0.95f);
            if (waterMat.HasProperty("_Surface")) waterMat.SetFloat("_Surface", 1f); // transparent
            if (waterMat.HasProperty("_Blend")) waterMat.SetFloat("_Blend", 0f);
            waterMat.SetFloat("_DstBlend", 10f);
            waterMat.SetFloat("_SrcBlend", 5f);
            waterMat.SetFloat("_ZWrite", 0f);
            waterMat.renderQueue = 3000;

            litWindow = new Material(s);
            litWindow.color = new Color(1f, 0.88f, 0.6f);
            if (litWindow.HasProperty("_Smoothness")) litWindow.SetFloat("_Smoothness", 0.8f);
            litWindow.EnableKeyword("_EMISSION");
            if (litWindow.HasProperty("_EmissionColor"))
                litWindow.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.5f) * 0.5f);
        }

        Material M(Shader s, Color c, float sm, float mt)
        {
            var m = new Material(s); m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", mt);
            return m;
        }

        void BuildCity(int layer)
        {
            int grid = 5;
            float block = 65f;
            float roadW = 15f;
            var rng = new System.Random(12345);

            // Ground — on the correct layer so player can jump
            MakeBox(new Vector3(0, -0.5f, 0), new Vector3(600, 1, 600), darkConcrete, layer);

            // Roads + sidewalks
            for (int i = -grid; i <= grid; i++)
            {
                float p = i * block;
                MakeBox(new Vector3(p, 0.02f, 0), new Vector3(roadW, 0.04f, block * grid * 2 + roadW), road, layer);
                MakeBox(new Vector3(0, 0.02f, p), new Vector3(block * grid * 2 + roadW, 0.04f, roadW), road, layer);
                // Center stripe
                MakeBox(new Vector3(p, 0.05f, 0), new Vector3(0.25f, 0.02f, block * grid * 2), stripe, layer);
                MakeBox(new Vector3(0, 0.05f, p), new Vector3(block * grid * 2, 0.02f, 0.25f), stripe, layer);
                // Sidewalks
                MakeBox(new Vector3(p - roadW / 2 - 1.5f, 0.12f, 0), new Vector3(3, 0.25f, block * grid * 2), sidewalk, layer);
                MakeBox(new Vector3(p + roadW / 2 + 1.5f, 0.12f, 0), new Vector3(3, 0.25f, block * grid * 2), sidewalk, layer);
            }

            // City blocks
            for (int bx = -grid; bx < grid; bx++)
            {
                for (int bz = -grid; bz < grid; bz++)
                {
                    float cx = bx * block + block / 2f;
                    float cz = bz * block + block / 2f;

                    // Central park with pond
                    if (Mathf.Abs(bx) <= 0 && Mathf.Abs(bz) <= 0)
                    {
                        MakeBox(new Vector3(cx, 0.04f, cz), new Vector3(55, 0.08f, 55), park, layer);
                        // Main pond
                        MakePond(cx + 8, cz - 5, 12, 10, layer);
                        // Small pond
                        MakePond(cx - 12, cz + 10, 6, 5, layer);
                        for (int t = 0; t < 15; t++)
                        {
                            float tx = cx + (float)(rng.NextDouble() - 0.5) * 45;
                            float tz = cz + (float)(rng.NextDouble() - 0.5) * 45;
                            // Don't place trees in ponds
                            if (Mathf.Abs(tx - (cx+8)) < 7 && Mathf.Abs(tz - (cz-5)) < 6) continue;
                            MakeTree(tx, tz, layer);
                        }
                        continue;
                    }

                    // Random ponds between some blocks
                    if (rng.NextDouble() < 0.12)
                    {
                        float pw = 8 + (float)rng.NextDouble() * 12;
                        float pd = 6 + (float)rng.NextDouble() * 10;
                        MakePond(cx, cz, pw, pd, layer);
                        continue; // skip buildings for this block
                    }

                    int n = rng.Next(1, 4);
                    for (int i = 0; i < n; i++)
                    {
                        float ox = (float)(rng.NextDouble() - 0.5) * (block - 22);
                        float oz = (float)(rng.NextDouble() - 0.5) * (block - 22);
                        float w = 9f + (float)rng.NextDouble() * 15f;
                        float d = 9f + (float)rng.NextDouble() * 15f;
                        float dist = Mathf.Sqrt(cx * cx + cz * cz);
                        float maxH = Mathf.Lerp(130f, 25f, dist / (grid * block));
                        float h = 18f + (float)rng.NextDouble() * maxH;
                        MakeBuilding(cx + ox, cz + oz, w, d, h, rng, layer);
                    }
                }
            }

            // Street lights
            for (int x = -grid; x <= grid; x++)
                for (int z = -grid; z <= grid; z++)
                    MakeStreetLight(x * block + 9, z * block + 9, layer);
        }

        void MakeBuilding(float x, float z, float w, float d, float h, System.Random rng, int layer)
        {
            Material body = rng.NextDouble() > 0.5 ? concrete : darkConcrete;
            // Main body — grappleable + jumpable
            MakeBox(new Vector3(x, h / 2, z), new Vector3(w, h, d), body, layer);

            // Windows
            float floorH = 4f;
            int floors = (int)(h / floorH);
            for (int f = 0; f < floors; f++)
            {
                float fy = f * floorH + floorH / 2f + 1f;
                Material win = rng.NextDouble() > 0.4 ? litWindow : glass;
                MakeBox(new Vector3(x, fy, z + d / 2 + 0.15f), new Vector3(w * 0.82f, floorH * 0.55f, 0.12f), win, layer);
                MakeBox(new Vector3(x, fy, z - d / 2 - 0.15f), new Vector3(w * 0.82f, floorH * 0.55f, 0.12f), win, layer);
                MakeBox(new Vector3(x + w / 2 + 0.15f, fy, z), new Vector3(0.12f, floorH * 0.55f, d * 0.82f), win, layer);
                MakeBox(new Vector3(x - w / 2 - 0.15f, fy, z), new Vector3(0.12f, floorH * 0.55f, d * 0.82f), win, layer);
                // Floor line
                MakeBox(new Vector3(x, f * floorH + 1f, z + d / 2 + 0.25f), new Vector3(w + 0.3f, 0.15f, 0.08f), metal, layer);
            }

            // Roof — walkable
            MakeBox(new Vector3(x, h + 0.25f, z), new Vector3(w + 0.5f, 0.5f, d + 0.5f), roof, layer);

            // Rooftop AC units
            if (h > 40 && rng.NextDouble() > 0.3)
                MakeBox(new Vector3(x, h + 1.5f, z), new Vector3(2.5f, 2.5f, 2.5f), metal, layer);

            // Antenna
            if (h > 80)
            {
                MakeCyl(new Vector3(x, h + 7, z), new Vector3(0.12f, 7, 0.12f), metal, layer);
                var lo = new GameObject("AL"); lo.transform.parent = cityRoot.transform;
                lo.transform.position = new Vector3(x, h + 14, z);
                var l = lo.AddComponent<Light>(); l.type = LightType.Point; l.color = Color.red; l.intensity = 2; l.range = 12;
            }
        }

        void MakeTree(float x, float z, int layer)
        {
            MakeCyl(new Vector3(x, 2.2f, z), new Vector3(0.3f, 4.4f, 0.3f), trunk, layer);
            var canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            canopy.transform.parent = cityRoot.transform;
            canopy.transform.position = new Vector3(x, 5.8f, z);
            canopy.transform.localScale = new Vector3(4.5f, 3.8f, 4.5f);
            canopy.GetComponent<Renderer>().material = leaf;
            canopy.layer = layer;
        }

        void MakePond(float x, float z, float w, float d, int layer)
        {
            // Pond basin (dark bottom)
            MakeBox(new Vector3(x, -0.3f, z), new Vector3(w + 1, 0.6f, d + 1), darkConcrete, layer);
            // Water surface
            var water = MakeBox(new Vector3(x, 0.08f, z), new Vector3(w, 0.05f, d), waterMat, layer);
            // Stone edge around pond
            MakeBox(new Vector3(x, 0.15f, z + d / 2 + 0.4f), new Vector3(w + 1.5f, 0.3f, 0.8f), sidewalk, layer);
            MakeBox(new Vector3(x, 0.15f, z - d / 2 - 0.4f), new Vector3(w + 1.5f, 0.3f, 0.8f), sidewalk, layer);
            MakeBox(new Vector3(x + w / 2 + 0.4f, 0.15f, z), new Vector3(0.8f, 0.3f, d + 1.5f), sidewalk, layer);
            MakeBox(new Vector3(x - w / 2 - 0.4f, 0.15f, z), new Vector3(0.8f, 0.3f, d + 1.5f), sidewalk, layer);
        }

        void MakeStreetLight(float x, float z, int layer)
        {
            MakeCyl(new Vector3(x, 4, z), new Vector3(0.1f, 8, 0.1f), metal, layer);
            MakeBox(new Vector3(x, 8.2f, z), new Vector3(2.5f, 0.2f, 0.2f), metal, layer);
            var lo = new GameObject("SL"); lo.transform.parent = cityRoot.transform;
            lo.transform.position = new Vector3(x + 1, 8, z);
            lo.transform.rotation = Quaternion.Euler(90, 0, 0);
            var l = lo.AddComponent<Light>(); l.type = LightType.Spot;
            l.color = new Color(1, 0.9f, 0.7f); l.intensity = 2.5f; l.range = 18; l.spotAngle = 85;
        }

        // Create primitives on the correct LAYER so ground check and grapple work
        GameObject MakeBox(Vector3 pos, Vector3 scale, Material mat, int layer)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
            o.transform.parent = cityRoot.transform;
            o.transform.position = pos;
            o.transform.localScale = scale;
            o.GetComponent<Renderer>().material = mat;
            o.layer = layer;
            return o;
        }

        GameObject MakeCyl(Vector3 pos, Vector3 scale, Material mat, int layer)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            o.transform.parent = cityRoot.transform;
            o.transform.position = pos;
            o.transform.localScale = scale;
            o.GetComponent<Renderer>().material = mat;
            o.layer = layer;
            return o;
        }

        static void SetField(object obj, string name, object val)
        {
            var f = obj.GetType().GetField(name,
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f != null) f.SetValue(obj, val);
        }

        // Tracking
        private float totalDistance = 0f;
        private float maxSpeed = 0f;
        private Vector3 lastPos;
        private bool trackingStarted = false;

        void OnGUI()
        {
            if (!CityBoot.CityMode) return;

            var player = FindObjectOfType<Barji.Player.PlayerController>();
            if (player == null) return;

            var rb = player.GetComponent<Rigidbody>();
            float speed = rb != null ? rb.velocity.magnitude : 0;
            float speedKmh = speed * 3.6f;

            // Track distance
            if (!trackingStarted) { lastPos = player.transform.position; trackingStarted = true; }
            float frameDist = Vector3.Distance(player.transform.position, lastPos);
            if (frameDist < 50) totalDistance += frameDist; // ignore teleports
            lastPos = player.transform.position;
            if (speedKmh > maxSpeed) maxSpeed = speedKmh;

            float distKm = totalDistance / 1000f;

            // === HUD - top right panel ===
            float px = Screen.width - 220, py = 12, pw = 210;

            // Speed — color changes with velocity
            Color speedCol = Color.white;
            if (speedKmh > 150) speedCol = new Color(1f, 0.3f, 0.1f);
            else if (speedKmh > 80) speedCol = new Color(1f, 0.7f, 0.2f);
            else if (speedKmh > 30) speedCol = new Color(0.3f, 0.8f, 1f);

            GUI.Label(new Rect(px, py, pw, 30),
                Mathf.RoundToInt(speedKmh) + " km/h",
                new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight, normal = { textColor = speedCol } });

            // Speed bar
            float barW = 180, barH = 4;
            float barX = Screen.width - barW - 15;
            float barY = py + 30;
            float speedFrac = Mathf.Clamp01(speedKmh / 200f);
            GUI.color = new Color(0.15f, 0.15f, 0.15f, 0.5f);
            GUI.DrawTexture(new Rect(barX, barY, barW, barH), Texture2D.whiteTexture);
            GUI.color = speedCol;
            GUI.DrawTexture(new Rect(barX, barY, barW * speedFrac, barH), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Altitude
            GUI.Label(new Rect(px, barY + 8, pw, 18),
                "Alt: " + Mathf.RoundToInt(player.transform.position.y) + "m",
                new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.UpperRight, normal = { textColor = new Color(0.75f, 0.75f, 0.75f) } });

            // Distance traveled
            string distStr = distKm >= 1 ? distKm.ToString("F2") + " km" : Mathf.RoundToInt(totalDistance) + " m";
            GUI.Label(new Rect(px, barY + 24, pw, 18),
                "Dist: " + distStr,
                new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.UpperRight, normal = { textColor = new Color(0.75f, 0.75f, 0.75f) } });

            // Max speed
            GUI.Label(new Rect(px, barY + 40, pw, 18),
                "Max: " + Mathf.RoundToInt(maxSpeed) + " km/h",
                new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.UpperRight, normal = { textColor = new Color(0.55f, 0.55f, 0.55f) } });

            // Grapple status
            var hook = FindObjectOfType<Barji.Player.Hook>();
            if (hook != null)
            {
                var grapField = typeof(Barji.Player.Hook).GetField("isGrappling",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (grapField != null && (bool)grapField.GetValue(hook))
                {
                    GUI.Label(new Rect(px, barY + 58, pw, 18), "GRAPPLING",
                        new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight, normal = { textColor = new Color(0.4f, 0.7f, 1f) } });
                }
            }

            // Controls
            string controls = VRInput.IsVR
                ? "LT = Grapple  |  RT = Snap  |  RGrip = Mega  |  A = Jump  |  Menu = Exit"
                : "LMB = Grapple  |  RMB = Snap  |  MMB = Mega  |  Space = Jump  |  ESC = Exit";
            GUI.Label(new Rect(0, Screen.height - 25, Screen.width, 20),
                controls,
                new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.LowerCenter, normal = { textColor = new Color(1, 1, 1, 0.3f) } });
        }

        void Update()
        {
            if (!CityBoot.CityMode) return;
            if (Input.GetKeyDown(KeyCode.Escape) || VRInput.MenuDown)
                CityBoot.ExitCity();
        }
    }
}
