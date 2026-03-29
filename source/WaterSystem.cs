using UnityEngine;
using System.Collections.Generic;

namespace GrappleArena
{
    // Adds animated ripples, waves, and physics interaction to water surfaces
    public class WaterAnimator : MonoBehaviour
    {
        public static WaterAnimator Instance;

        public float waveHeight = 0.15f;
        public float waveSpeed = 1.5f;
        public float waveFreq = 2f;
        public float rippleDecay = 2f;
        public bool active = false;

        private List<Ripple> ripples = new List<Ripple>();
        private List<WaterSurface> surfaces = new List<WaterSurface>();
        private float lastPlayerCheck = 0f;

        struct Ripple
        {
            public Vector3 origin;
            public float time;
            public float strength;
        }

        struct WaterSurface
        {
            public Renderer renderer;
            public Vector3 originalPos;
            public float baseY;
        }

        void Awake() { Instance = this; }

        public void Setup(string style)
        {
            active = true;
            surfaces.Clear();
            ripples.Clear();

            // Find all water renderers
            var renderers = FindObjectsOfType<Renderer>();
            foreach (var r in renderers)
            {
                if (IsWater(r.gameObject))
                {
                    surfaces.Add(new WaterSurface
                    {
                        renderer = r,
                        originalPos = r.transform.position,
                        baseY = r.transform.position.y
                    });
                }
            }

            switch (style)
            {
                case "blender":
                    waveHeight = 0.08f;
                    waveSpeed = 0.8f;
                    waveFreq = 1.5f;
                    rippleDecay = 1.5f;
                    break;
                case "minecraft":
                    waveHeight = 0.12f;
                    waveSpeed = 2f;
                    waveFreq = 3f;
                    rippleDecay = 3f;
                    break;
                case "realistic":
                    waveHeight = 0.05f;
                    waveSpeed = 0.5f;
                    waveFreq = 1f;
                    rippleDecay = 1f;
                    break;
            }

            Debug.Log("[GrappleMod] Water animator active: " + surfaces.Count + " surfaces, style=" + style);
        }

        public void Deactivate()
        {
            active = false;
            // Restore original positions
            foreach (var s in surfaces)
            {
                if (s.renderer != null)
                    s.renderer.transform.position = s.originalPos;
            }
            surfaces.Clear();
            ripples.Clear();
        }

        void Update()
        {
            if (!active) return;

            // Check player near water — spawn ripples
            lastPlayerCheck += Time.deltaTime;
            if (lastPlayerCheck > 0.3f)
            {
                lastPlayerCheck = 0f;
                CheckPlayerRipples();
            }

            // Clean up old ripples
            ripples.RemoveAll(r => (Time.time - r.time) > 3f);

            // Animate water surfaces
            foreach (var s in surfaces)
            {
                if (s.renderer == null) continue;
                var t = s.renderer.transform;
                Vector3 pos = s.originalPos;

                // Base wave motion — gentle up/down
                float wave1 = Mathf.Sin(Time.time * waveSpeed + pos.x * 0.1f) * waveHeight;
                float wave2 = Mathf.Sin(Time.time * waveSpeed * 0.7f + pos.z * 0.15f) * waveHeight * 0.6f;
                float wave3 = Mathf.Sin(Time.time * waveSpeed * 1.3f + (pos.x + pos.z) * 0.08f) * waveHeight * 0.3f;

                float totalWave = wave1 + wave2 + wave3;

                // Add ripple contributions
                foreach (var ripple in ripples)
                {
                    float age = Time.time - ripple.time;
                    float dist = Vector3.Distance(new Vector3(pos.x, 0, pos.z), new Vector3(ripple.origin.x, 0, ripple.origin.z));
                    float rippleRadius = age * 5f;
                    float rippleWidth = 2f;

                    if (Mathf.Abs(dist - rippleRadius) < rippleWidth)
                    {
                        float fade = Mathf.Exp(-age * rippleDecay) * ripple.strength;
                        float rippleWave = Mathf.Sin((dist - rippleRadius) * waveFreq * 3f) * fade * 0.1f;
                        totalWave += rippleWave;
                    }
                }

                t.position = new Vector3(pos.x, s.baseY + totalWave, pos.z);

                // Also animate material properties for visual waves
                foreach (var mat in s.renderer.materials)
                {
                    if (mat == null) continue;
                    // Scroll UVs for wave animation
                    if (mat.HasProperty("_BumpScale"))
                    {
                        float normalAnim = 1f + Mathf.Sin(Time.time * waveSpeed * 0.5f) * 0.3f;
                        mat.SetFloat("_BumpScale", normalAnim * waveFreq);
                    }
                    // Animate offset for flowing look
                    if (mat.HasProperty("_MainTex"))
                    {
                        Vector2 offset = new Vector2(
                            Time.time * waveSpeed * 0.02f,
                            Time.time * waveSpeed * 0.015f
                        );
                        mat.SetTextureOffset("_MainTex", offset);
                    }
                    if (mat.HasProperty("_BumpMap"))
                    {
                        Vector2 normalOffset = new Vector2(
                            Time.time * waveSpeed * 0.03f,
                            Mathf.Sin(Time.time * 0.5f) * 0.01f
                        );
                        mat.SetTextureOffset("_BumpMap", normalOffset);
                    }
                }
            }
        }

        void CheckPlayerRipples()
        {
            var player = FindObjectOfType<Barji.Player.PlayerController>();
            if (player == null) return;

            Vector3 playerPos = player.transform.position;

            // Check if player is near any water surface
            foreach (var s in surfaces)
            {
                if (s.renderer == null) continue;
                float waterY = s.baseY;
                float dist = Mathf.Abs(playerPos.y - waterY);

                if (dist < 2f)
                {
                    // Player near water — check horizontal proximity
                    Bounds bounds = s.renderer.bounds;
                    if (bounds.Contains(new Vector3(playerPos.x, waterY, playerPos.z)) ||
                        Vector3.Distance(new Vector3(playerPos.x, 0, playerPos.z),
                            new Vector3(bounds.center.x, 0, bounds.center.z)) < bounds.extents.magnitude)
                    {
                        // Check if player is moving
                        var rb = player.GetComponent<Rigidbody>();
                        if (rb != null && rb.velocity.magnitude > 1f)
                        {
                            SpawnRipple(playerPos, rb.velocity.magnitude * 0.1f);
                        }
                    }
                }
            }
        }

        public void SpawnRipple(Vector3 pos, float strength)
        {
            ripples.Add(new Ripple { origin = pos, time = Time.time, strength = Mathf.Clamp(strength, 0.1f, 1f) });
        }

        bool IsWater(GameObject obj)
        {
            string n = obj.name.ToLower();
            if (n.Contains("water") || n.Contains("ocean") || n.Contains("lake") || n.Contains("river")) return true;
            if (obj.GetComponent<Bitgem.VFX.StylisedWater.WaterVolumeBase>() != null) return true;
            var p = obj.transform.parent;
            while (p != null) { if (p.name.ToLower().Contains("water")) return true; p = p.parent; }
            return false;
        }
    }
}
