using UnityEngine;

namespace GrappleArena
{
    // Grapple hooks with visible fist + arm models
    // LMB    = main grapple (game handles, but we redirect rope from left fist)
    // RMB    = snap grapple from right fist (inverted color)
    // Middle = mega grapple from chest (blended color, mega thick)
    public class DualGrapple : MonoBehaviour
    {
        // References
        private Barji.Player.Hook mainHook;
        private Rigidbody playerRb;
        private Transform cam;
        private LineRenderer gameRopeLine;
        private LayerMask groundMask;
        private float maxDistance = 150f;

        // === ARM + FIST MODELS ===
        private GameObject leftArmRoot, rightArmRoot;
        private Material leftMat, rightMat;

        // === LEFT HAND ROPE OVERRIDE (replaces game's rope so it comes from left fist) ===
        private LineRenderer leftRopeOverride;
        private float waveLeft = 0f;
        private bool wasMainGrappling = false;

        // === GRAPPLE 2 (RMB) ===
        private bool active2 = false;
        private SpringJoint joint2;
        private Transform target2;
        private Vector3 point2, localPoint2;
        private LineRenderer rope2;
        private float wave2 = 0f;

        // === GRAPPLE 3 (Middle Click) ===
        private bool active3 = false;
        private SpringJoint joint3;
        private Transform target3;
        private Vector3 point3, localPoint3;
        private LineRenderer rope3;
        private float wave3 = 0f;

        private bool initialized = false;

        // Arm visibility — toggled from mod menu
        public static bool showArms = true;

        // ======================== BODY POSITIONS ========================
        // Hands are raised up and angled like aiming web-shooters — NOT straight ahead
        Vector3 LeftFistPos
        {
            get
            {
                if (VRInput.IsVR) return VRInput.LeftHandPosition;
                // Lower-left of view, raised up and forward like holding fists up
                return cam.position - cam.up * 0.18f - cam.right * 0.25f + cam.forward * 0.42f;
            }
        }
        Vector3 RightFistPos
        {
            get
            {
                if (VRInput.IsVR) return VRInput.RightHandPosition;
                return cam.position - cam.up * 0.18f + cam.right * 0.25f + cam.forward * 0.42f;
            }
        }
        Quaternion LeftFistRot
        {
            get
            {
                if (VRInput.IsVR) return VRInput.LeftHandRotation;
                // Angled UP and slightly inward — like aiming webs at a building above you
                return cam.rotation * Quaternion.Euler(-25f, 12f, -10f);
            }
        }
        Quaternion RightFistRot
        {
            get
            {
                if (VRInput.IsVR) return VRInput.RightHandRotation;
                return cam.rotation * Quaternion.Euler(-25f, -12f, 10f);
            }
        }

        // Rope shoots from the PALM when arms visible, or from screen edge when hidden
        Vector3 LeftPalm
        {
            get
            {
                if (!showArms)
                    return cam.position - cam.up * 0.5f - cam.right * 0.3f + cam.forward * 0.4f;
                if (leftArmRoot != null)
                    return leftArmRoot.transform.position + (leftArmRoot.transform.rotation * Vector3.forward) * 0.1f;
                return LeftFistPos + (LeftFistRot * Vector3.forward) * 0.1f;
            }
        }
        Vector3 RightPalm
        {
            get
            {
                if (!showArms)
                    return cam.position - cam.up * 0.5f + cam.right * 0.3f + cam.forward * 0.4f;
                if (rightArmRoot != null)
                    return rightArmRoot.transform.position + (rightArmRoot.transform.rotation * Vector3.forward) * 0.1f;
                return RightFistPos + (RightFistRot * Vector3.forward) * 0.1f;
            }
        }
        Vector3 ChestPos { get { return cam.position - cam.up * 0.4f + cam.forward * 0.1f; } }

        void Update()
        {
            // Hide on menu scene (scene 0)
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;
            if (scene == 0)
            {
                SetVisible(false);
                return;
            }

            if (!initialized) Initialize();
            if (!initialized) return;

            // Re-initialize if hook reference is lost (scene changed)
            if (mainHook == null)
            {
                initialized = false;
                Initialize();
                if (!initialized) return;
            }

            SetVisible(true);

            UpdateArms();

            // === RMB — right fist ===
            bool rmb = VRInput.IsVR ? VRInput.RightTrigger : Input.GetMouseButton(1);
            bool rmbDown = VRInput.IsVR ? VRInput.RightTriggerDown : Input.GetMouseButtonDown(1);
            if (rmbDown && !active2) ShootGrapple2();
            if (!rmb && active2) ReleaseGrapple2();

            // === Middle Click — chest ===
            bool mid = VRInput.IsVR ? VRInput.RightGrip : Input.GetMouseButton(2);
            bool midDown = VRInput.IsVR ? VRInput.RightGripDown : Input.GetMouseButtonDown(2);
            if (midDown && !active3) ShootGrapple3();
            if (!mid && active3) ReleaseGrapple3();

            // Draw ropes from fist/chest
            if (active2) DrawRope(rope2, wave2, RightPalm, WorldPoint2());
            if (active3) DrawRope(rope3, wave3, ChestPos, WorldPoint3());
            wave2 += Time.deltaTime;
            wave3 += Time.deltaTime;

            VRInput.UpdatePrevState();
        }

        void LateUpdate()
        {
            if (!initialized) return;

            // Hijack the game's main grapple rope — hide theirs, draw ours from the left fist
            OverrideMainRope();

            // Re-draw our ropes in LateUpdate so they track the hand perfectly
            if (active2) DrawRope(rope2, wave2, RightPalm, WorldPoint2());
            if (active3) DrawRope(rope3, wave3, ChestPos, WorldPoint3());
        }

        void FixedUpdate()
        {
            if (playerRb == null) return;
            if (active2 && joint2 != null)
            {
                if (target2 != null) joint2.connectedAnchor = WorldPoint2();
                playerRb.AddForce((joint2.connectedAnchor - playerRb.position).normalized * 6f);
            }
            if (active3 && joint3 != null)
            {
                if (target3 != null) joint3.connectedAnchor = WorldPoint3();
                playerRb.AddForce((joint3.connectedAnchor - playerRb.position).normalized * 12f);
            }
        }

        // ======================== ARM + FIST CREATION ========================
        void CreateArms(Color mainColor, Color invertedColor)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // === LEFT ARM (main grapple color) ===
            leftArmRoot = new GameObject("LeftArm");
            DontDestroyOnLoad(leftArmRoot);
            leftMat = new Material(shader);
            leftMat.color = mainColor;
            leftMat.EnableKeyword("_EMISSION");
            if (leftMat.HasProperty("_EmissionColor"))
                leftMat.SetColor("_EmissionColor", mainColor * 0.3f);

            BuildFistAndArm(leftArmRoot.transform, leftMat, false);

            // === RIGHT ARM (inverted color) ===
            rightArmRoot = new GameObject("RightArm");
            DontDestroyOnLoad(rightArmRoot);
            rightMat = new Material(shader);
            rightMat.color = invertedColor;
            rightMat.EnableKeyword("_EMISSION");
            if (rightMat.HasProperty("_EmissionColor"))
                rightMat.SetColor("_EmissionColor", invertedColor * 0.3f);

            BuildFistAndArm(rightArmRoot.transform, rightMat, true);
        }

        // Hand parts we need to animate (fist → open palm)
        private GameObject leftFingers, leftFingerTips, leftKnuckles, leftThumb;
        private GameObject rightFingers, rightFingerTips, rightKnuckles, rightThumb;

        void BuildFistAndArm(Transform root, Material mat, bool isRight)
        {
            float mirror = isRight ? -1f : 1f;

            // === HAND (starts as fist, opens to palm when grappling) ===
            // Palm base
            MakePart(root, "Palm", Vector3.zero, new Vector3(0.06f, 0.04f, 0.08f), mat);
            // Curled fingers (fist position — will animate open)
            var fingers = MakePart(root, "Fingers", new Vector3(0f, 0.012f, 0.04f), new Vector3(0.055f, 0.025f, 0.035f), mat);
            var fingerTips = MakePart(root, "FingerTips", new Vector3(0f, -0.005f, 0.045f), new Vector3(0.052f, 0.022f, 0.025f), mat);
            // Knuckles
            var knuckles = MakePart(root, "Knuckles", new Vector3(0f, 0.025f, 0.01f), new Vector3(0.058f, 0.012f, 0.03f), mat);
            // Thumb
            var thumb = MakePart(root, "Thumb", new Vector3(mirror * -0.032f, 0.006f, 0.015f), new Vector3(0.018f, 0.024f, 0.04f), mat);

            // Store references for animation
            if (isRight) { rightFingers = fingers; rightFingerTips = fingerTips; rightKnuckles = knuckles; rightThumb = thumb; }
            else { leftFingers = fingers; leftFingerTips = fingerTips; leftKnuckles = knuckles; leftThumb = thumb; }

            // === CONTINUOUS ARM (no gaps) ===
            // Wrist — overlaps with palm back
            MakePart(root, "Wrist", new Vector3(0f, 0f, -0.04f), new Vector3(0.05f, 0.04f, 0.04f), mat);
            // Forearm — single long continuous piece
            MakePart(root, "Forearm", new Vector3(0f, 0f, -0.19f), new Vector3(0.048f, 0.042f, 0.28f), mat);
            // Upper arm — overlapping with forearm, continuous
            MakePart(root, "UpperArm", new Vector3(0f, 0f, -0.40f), new Vector3(0.05f, 0.046f, 0.16f), mat);
        }

        // Arm thrust timers — tracks how long each arm has been grappling for punch animation
        private float leftGrappleTime = 0f;
        private float rightGrappleTime = 0f;
        private bool wasLeftGrappling = false;
        private bool wasRightGrappling = false;

        // Animate hand: idle fist → PUNCH forward + splay fingers open when shooting
        void AnimateHand(bool isRight, bool isGrappling)
        {
            GameObject fingers = isRight ? rightFingers : leftFingers;
            GameObject fingerTips = isRight ? rightFingerTips : leftFingerTips;
            GameObject knuckles = isRight ? rightKnuckles : leftKnuckles;
            GameObject thumb = isRight ? rightThumb : leftThumb;
            float mirror = isRight ? -1f : 1f;

            if (fingers == null) return;

            // Track grapple time for punch animation
            bool wasGrap = isRight ? wasRightGrappling : wasLeftGrappling;
            if (isGrappling && !wasGrap)
            {
                // Just started — reset timer
                if (isRight) rightGrappleTime = 0f; else leftGrappleTime = 0f;
            }
            if (isRight) { wasRightGrappling = isGrappling; rightGrappleTime += Time.deltaTime; }
            else { wasLeftGrappling = isGrappling; leftGrappleTime += Time.deltaTime; }

            float gTime = isRight ? rightGrappleTime : leftGrappleTime;
            float speed = 18f; // fast snappy animation

            if (isGrappling)
            {
                // Phase 1 (0-0.08s): PUNCH — arm thrusts forward, fingers start splaying
                // Phase 2 (0.08s+): HOLD — spider-man web pose, middle+ring curled, index+pinky out
                float punch = Mathf.Clamp01(gTime / 0.08f);
                float splay = Mathf.SmoothStep(0f, 1f, punch);

                // Web-shooter pose: index + pinky extended, middle + ring curled into palm
                // Fingers split into two groups
                fingers.transform.localPosition = Vector3.Lerp(fingers.transform.localPosition,
                    new Vector3(0f, -0.008f * splay, 0.04f + 0.02f * splay), Time.deltaTime * speed);
                fingers.transform.localScale = Vector3.Lerp(fingers.transform.localScale,
                    new Vector3(0.055f, 0.018f, 0.04f), Time.deltaTime * speed);
                // Fingertips extend forward and spread — the web shoots between them
                fingerTips.transform.localPosition = Vector3.Lerp(fingerTips.transform.localPosition,
                    new Vector3(0f, -0.015f * splay, 0.07f + 0.03f * splay), Time.deltaTime * speed);
                fingerTips.transform.localScale = Vector3.Lerp(fingerTips.transform.localScale,
                    new Vector3(0.06f, 0.01f, 0.025f), Time.deltaTime * speed);
                // Knuckles flatten out
                knuckles.transform.localPosition = Vector3.Lerp(knuckles.transform.localPosition,
                    new Vector3(0f, 0.008f, 0.03f), Time.deltaTime * speed);
                // Thumb tucks to the side (pressing the web-shooter)
                thumb.transform.localPosition = Vector3.Lerp(thumb.transform.localPosition,
                    new Vector3(mirror * -0.028f, -0.01f * splay, 0.025f + 0.015f * splay), Time.deltaTime * speed);
            }
            else
            {
                // RELAXED FIST — fingers loosely curled, ready to punch
                float relax = 8f;
                fingers.transform.localPosition = Vector3.Lerp(fingers.transform.localPosition,
                    new Vector3(0f, 0.012f, 0.04f), Time.deltaTime * relax);
                fingers.transform.localScale = Vector3.Lerp(fingers.transform.localScale,
                    new Vector3(0.055f, 0.025f, 0.035f), Time.deltaTime * relax);
                fingerTips.transform.localPosition = Vector3.Lerp(fingerTips.transform.localPosition,
                    new Vector3(0f, -0.005f, 0.045f), Time.deltaTime * relax);
                fingerTips.transform.localScale = Vector3.Lerp(fingerTips.transform.localScale,
                    new Vector3(0.052f, 0.022f, 0.025f), Time.deltaTime * relax);
                knuckles.transform.localPosition = Vector3.Lerp(knuckles.transform.localPosition,
                    new Vector3(0f, 0.025f, 0.01f), Time.deltaTime * relax);
                thumb.transform.localPosition = Vector3.Lerp(thumb.transform.localPosition,
                    new Vector3(mirror * -0.032f, 0.006f, 0.015f), Time.deltaTime * relax);
            }
        }

        GameObject MakePart(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.parent = parent;
            obj.transform.localPosition = localPos;
            obj.transform.localScale = scale;
            obj.transform.localRotation = Quaternion.identity;
            obj.GetComponent<Renderer>().material = mat;
            var col = obj.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            return obj;
        }

        void UpdateArms()
        {
            // Hide arms if toggled off
            if (!showArms)
            {
                if (leftArmRoot != null) leftArmRoot.SetActive(false);
                if (rightArmRoot != null) rightArmRoot.SetActive(false);
                return;
            }

            // Check if game's main grapple is active
            bool mainGrappling = false;
            if (mainHook != null)
            {
                var gf = typeof(Barji.Player.Hook).GetField("isGrappling",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (gf != null) mainGrappling = (bool)gf.GetValue(mainHook);
            }

            // Subtle idle sway
            float t = Time.time;
            float swayX = Mathf.Sin(t * 1.1f) * 0.006f;
            float swayY = Mathf.Sin(t * 0.9f + 0.5f) * 0.004f;
            float swayRot = Mathf.Sin(t * 1.3f + 1f) * 1.5f;

            // Arm thrust — punch forward when grappling
            float leftThrust = mainGrappling ? Mathf.Clamp01(leftGrappleTime / 0.06f) : 0f;
            float rightThrust = active2 ? Mathf.Clamp01(rightGrappleTime / 0.06f) : 0f;
            float thrustDist = 0.12f; // how far the arm punches forward
            float thrustUp = 0.06f;   // slight upward aim when punching

            if (leftArmRoot != null)
            {
                leftArmRoot.SetActive(true);
                Vector3 sway = cam.right * (-swayX) + cam.up * swayY;
                // Thrust forward + up when grappling
                Vector3 thrust = cam.forward * leftThrust * thrustDist + cam.up * leftThrust * thrustUp;
                leftArmRoot.transform.position = LeftFistPos + sway + thrust;
                // Tilt more upward when punching
                Quaternion punchRot = Quaternion.Euler(-leftThrust * 15f, 0f, 0f);
                leftArmRoot.transform.rotation = LeftFistRot * Quaternion.Euler(swayRot, -swayRot * 0.5f, 0f) * punchRot;
            }
            if (rightArmRoot != null)
            {
                rightArmRoot.SetActive(true);
                Vector3 sway = cam.right * swayX + cam.up * swayY;
                Vector3 thrust = cam.forward * rightThrust * thrustDist + cam.up * rightThrust * thrustUp;
                rightArmRoot.transform.position = RightFistPos + sway + thrust;
                Quaternion punchRot = Quaternion.Euler(-rightThrust * 15f, 0f, 0f);
                rightArmRoot.transform.rotation = RightFistRot * Quaternion.Euler(-swayRot, swayRot * 0.5f, 0f) * punchRot;
            }

            // Animate fingers: fist → web-shooter pose
            AnimateHand(false, mainGrappling);
            AnimateHand(true, active2);
        }

        // ======================== OVERRIDE MAIN GRAPPLE ROPE ========================
        void OverrideMainRope()
        {
            if (leftRopeOverride == null || mainHook == null) return;

            // Check if main hook is grappling
            bool mainGrappling = false;
            var gf = typeof(Barji.Player.Hook).GetField("isGrappling",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (gf != null) mainGrappling = (bool)gf.GetValue(mainHook);

            // Reset shoot timer when grapple first starts
            if (mainGrappling && !wasMainGrappling) waveLeft = 0f;
            wasMainGrappling = mainGrappling;

            if (mainGrappling)
            {
                waveLeft += Time.deltaTime;

                // Find the grapple point — try multiple sources
                Vector3 grappleEnd = Vector3.zero;
                bool found = false;

                // 1. Read from the Hook's grapple point field
                var gpField = typeof(Barji.Player.Hook).GetField("grapplePoint",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (gpField != null)
                {
                    grappleEnd = (Vector3)gpField.GetValue(mainHook);
                    if (grappleEnd.sqrMagnitude > 1f) found = true;
                }

                // 2. Try SpringJoint on hook or player
                if (!found)
                {
                    SpringJoint[] joints = playerRb != null ? playerRb.GetComponents<SpringJoint>() : null;
                    if (joints != null && joints.Length > 0)
                    {
                        // Use the first joint that's NOT ours (not joint2/joint3)
                        foreach (var sj in joints)
                        {
                            if (sj != joint2 && sj != joint3)
                            {
                                grappleEnd = sj.connectedAnchor;
                                found = true;
                                break;
                            }
                        }
                    }
                }

                // 3. Fallback: game's rope last position
                if (!found && gameRopeLine != null && gameRopeLine.positionCount > 1)
                {
                    grappleEnd = gameRopeLine.GetPosition(gameRopeLine.positionCount - 1);
                    found = true;
                }

                if (found)
                {
                    // Hide game's rope, draw ours from left wrist
                    if (gameRopeLine != null) gameRopeLine.widthMultiplier = 0f;
                    leftRopeOverride.enabled = true;
                    DrawRope(leftRopeOverride, waveLeft, LeftPalm, grappleEnd);
                }
            }
            else
            {
                leftRopeOverride.enabled = false;
                if (gameRopeLine != null && gameRopeLine.widthMultiplier < 0.01f)
                    gameRopeLine.widthMultiplier = 1f;
            }
        }

        // ======================== GRAPPLE 2 — SNAPPY (RMB, right fist) ========================
        void ShootGrapple2()
        {
            RefreshColors();
            Vector3 origin = VRInput.IsVR ? VRInput.RightHandPosition : cam.position;
            Vector3 dir = VRInput.IsVR ? VRInput.RightHandForward : cam.forward;
            RaycastHit hit;
            if (!Physics.Raycast(origin, dir, out hit, maxDistance, groundMask)) return;

            target2 = hit.transform;
            point2 = hit.point;
            localPoint2 = hit.transform.InverseTransformPoint(hit.point);

            joint2 = playerRb.gameObject.AddComponent<SpringJoint>();
            joint2.autoConfigureConnectedAnchor = false;
            joint2.connectedAnchor = hit.point;
            joint2.tolerance = float.NegativeInfinity;
            float dist = Vector3.Distance(hit.point, playerRb.position);
            joint2.maxDistance = dist * 0.6f;
            joint2.minDistance = dist * 0.1f;
            joint2.spring = 12f;
            joint2.damper = 5f;
            joint2.massScale = 3.5f;

            active2 = true;
            rope2.enabled = true;
            wave2 = 0f;
            if (VRInput.IsVR) VRInput.VibrateRight(0.4f, 0.12f);
        }

        void ReleaseGrapple2()
        {
            if (joint2 != null) Destroy(joint2);
            joint2 = null; active2 = false; target2 = null;
            rope2.enabled = false;
        }

        Vector3 WorldPoint2() { return target2 != null ? target2.TransformPoint(localPoint2) : point2; }

        // ======================== GRAPPLE 3 — MEGA (Middle Click, chest) ========================
        void ShootGrapple3()
        {
            RefreshColors();
            RaycastHit hit;
            if (!Physics.Raycast(cam.position, cam.forward, out hit, maxDistance, groundMask)) return;

            target3 = hit.transform;
            point3 = hit.point;
            localPoint3 = hit.transform.InverseTransformPoint(hit.point);

            joint3 = playerRb.gameObject.AddComponent<SpringJoint>();
            joint3.autoConfigureConnectedAnchor = false;
            joint3.connectedAnchor = hit.point;
            joint3.tolerance = float.NegativeInfinity;
            float dist = Vector3.Distance(hit.point, playerRb.position);
            joint3.maxDistance = dist * 0.9f;
            joint3.minDistance = dist * 0.05f;
            joint3.spring = 18f;
            joint3.damper = 3f;
            joint3.massScale = 6f;

            active3 = true;
            rope3.enabled = true;
            wave3 = 0f;
            if (VRInput.IsVR) VRInput.VibrateBoth(0.7f, 0.2f);
        }

        void ReleaseGrapple3()
        {
            if (joint3 != null) Destroy(joint3);
            joint3 = null; active3 = false; target3 = null;
            rope3.enabled = false;
        }

        Vector3 WorldPoint3() { return target3 != null ? target3.TransformPoint(localPoint3) : point3; }

        // ======================== INIT ========================
        void Initialize()
        {
            mainHook = FindObjectOfType<Barji.Player.Hook>();
            if (mainHook == null) return;

            playerRb = GetField<Rigidbody>(mainHook, "rb");
            cam = GetField<Transform>(mainHook, "cam");
            groundMask = GetField<LayerMask>(mainHook, "groundMask");
            maxDistance = GetField<float>(mainHook, "maxDistance");
            if (maxDistance < 30f) maxDistance = 150f; // city boost
            if (cam == null || playerRb == null) return;

            // Find the game's rope — check Hook children AND sibling Rope component
            gameRopeLine = mainHook.GetComponentInChildren<LineRenderer>();
            if (gameRopeLine == null)
            {
                // Try finding the Rope component in the scene
                var allLRs = FindObjectsOfType<LineRenderer>();
                foreach (var lr in allLRs)
                {
                    if (lr.transform.root == mainHook.transform.root)
                    {
                        gameRopeLine = lr;
                        break;
                    }
                }
            }

            VRInput.Refresh();

            Color mainColor = ReadMainColor();
            Color inverted = new Color(1f - mainColor.r, 1f - mainColor.g, 1f - mainColor.b, 1f);
            Color blended = Color.Lerp(mainColor, inverted, 0.5f);

            // Clean up old objects on re-init
            if (leftArmRoot != null) Destroy(leftArmRoot);
            if (rightArmRoot != null) Destroy(rightArmRoot);
            if (rope2 != null) Destroy(rope2.gameObject);
            if (rope3 != null) Destroy(rope3.gameObject);
            if (leftRopeOverride != null) Destroy(leftRopeOverride.gameObject);

            CreateArms(mainColor, inverted);

            rope2 = MakeRope("RopeRMB", inverted, 3f);
            rope3 = MakeRope("RopeMega", blended, 8f);
            leftRopeOverride = MakeRope("RopeLeftOverride", mainColor, 1.2f);

            initialized = true;
            Debug.Log("[DualGrapple] Init — arms + cape, scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex + " VR: " + VRInput.IsVR);
        }

        LineRenderer MakeRope(string name, Color color, float thicknessMult)
        {
            var obj = new GameObject(name);
            DontDestroyOnLoad(obj);
            var lr = obj.AddComponent<LineRenderer>();
            lr.positionCount = 20;
            lr.useWorldSpace = true;
            lr.enabled = false;

            if (gameRopeLine != null)
            {
                // Thick at the hand (start), tapers toward target — web shooting from wrist
                float baseW = Mathf.Max(gameRopeLine.startWidth, gameRopeLine.endWidth);
                lr.startWidth = baseW * 1.2f; // thick at hand
                lr.endWidth = baseW * 0.4f;   // thin at target
                lr.widthMultiplier = gameRopeLine.widthMultiplier * thicknessMult;
                lr.shadowCastingMode = gameRopeLine.shadowCastingMode;
                lr.receiveShadows = gameRopeLine.receiveShadows;
                lr.textureMode = gameRopeLine.textureMode;
                lr.alignment = gameRopeLine.alignment;
                lr.material = new Material(gameRopeLine.material);
            }
            else
            {
                lr.startWidth = 0.06f;
                lr.endWidth = 0.03f;
                var s = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
                lr.material = new Material(s);
            }
            SetColor(lr, color);
            return lr;
        }

        void SetColor(LineRenderer lr, Color c)
        {
            lr.startColor = c; lr.endColor = c;
            if (lr.material != null)
            {
                lr.material.color = c;
                if (lr.material.HasProperty("_Color")) lr.material.SetColor("_Color", c);
                if (lr.material.HasProperty("_BaseColor")) lr.material.SetColor("_BaseColor", c);
            }
        }

        Color ReadMainColor()
        {
            var cm = FindObjectOfType<Barji.UI.CustomizeMenu>();
            if (cm != null)
            {
                var f = typeof(Barji.UI.CustomizeMenu).GetField("color",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null) return (Color)f.GetValue(cm);
            }
            return Color.white;
        }

        void RefreshColors()
        {
            Color main = ReadMainColor();
            Color inv = new Color(1f - main.r, 1f - main.g, 1f - main.b, 1f);
            Color blend = Color.Lerp(main, inv, 0.5f);
            if (rope2 != null) SetColor(rope2, inv);
            if (rope3 != null) SetColor(rope3, blend);
            if (leftRopeOverride != null) SetColor(leftRopeOverride, main);
            if (leftMat != null)
            {
                leftMat.color = main;
                if (leftMat.HasProperty("_EmissionColor")) leftMat.SetColor("_EmissionColor", main * 0.3f);
            }
            if (rightMat != null)
            {
                rightMat.color = inv;
                if (rightMat.HasProperty("_EmissionColor")) rightMat.SetColor("_EmissionColor", inv * 0.3f);
            }
        }

        void DrawRope(LineRenderer lr, float timer, Vector3 hand, Vector3 target)
        {
            if (lr == null || !lr.enabled) return;
            int n = lr.positionCount;

            // Shoot-out animation — rope extends from hand toward target over 0.15s
            float shootT = Mathf.Clamp01(timer / 0.15f);
            // How far the rope has reached (0 = still at hand, 1 = fully connected)
            float reach = Mathf.SmoothStep(0f, 1f, shootT);

            // The tip of the rope — starts at hand and shoots outward to target
            Vector3 currentEnd = Vector3.Lerp(hand, target, reach);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / (n - 1);
                // Position along rope from hand (0) to current end
                Vector3 p = Vector3.Lerp(hand, currentEnd, t);

                // Wave effect — strongest right after shooting, fades out
                float wave = Mathf.Sin(t * Mathf.PI * 4 + timer * 8f);
                float waveStr = Mathf.Exp(-timer * 3f) * (1f - t) * 0.5f;
                Vector3 perp = Vector3.Cross(currentEnd - hand, Vector3.up).normalized;
                p += perp * wave * waveStr;

                // Slight sag/droop on the rope (gravity curve) once fully extended
                if (reach > 0.9f)
                {
                    float sag = Mathf.Sin(t * Mathf.PI) * 0.3f * (1f - Mathf.Exp(-timer * 2f));
                    p -= Vector3.up * sag;
                }

                lr.SetPosition(i, p);
            }
        }

        void OnDestroy()
        {
            if (joint2 != null) Destroy(joint2);
            if (joint3 != null) Destroy(joint3);
            if (rope2 != null) Destroy(rope2.gameObject);
            if (rope3 != null) Destroy(rope3.gameObject);
            if (leftRopeOverride != null) Destroy(leftRopeOverride.gameObject);
            if (leftArmRoot != null) Destroy(leftArmRoot);
            if (rightArmRoot != null) Destroy(rightArmRoot);
        }

        void SetVisible(bool vis)
        {
            if (leftArmRoot != null) leftArmRoot.SetActive(vis);
            if (rightArmRoot != null) rightArmRoot.SetActive(vis);
            if (!vis)
            {
                if (leftRopeOverride != null) leftRopeOverride.enabled = false;
                if (rope2 != null) rope2.enabled = false;
                if (rope3 != null) rope3.enabled = false;
            }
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
