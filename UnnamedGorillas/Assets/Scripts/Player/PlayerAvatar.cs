using System.Collections.Generic;
using UnityEngine;

public class PlayerAvatar : MonoBehaviour
{
    public Transform headTarget;
    public Transform leftTarget;
    public Transform rightTarget;

    // 0..1 analog finger values.  curl = trigger -> middle finger (the one next to the thumb),
    // ring = grip -> ring finger (far side of the hand), thumb = A/B/X/Y buttons.
    // Hands rest relaxed and slightly curled (like a Gorilla Tag paw), never flat like a T-pose.
    public const float RestFinger = 0.3f;
    public const float RestThumb = 0.15f;
    public float leftCurl = RestFinger, rightCurl = RestFinger, leftRing = RestFinger, rightRing = RestFinger, leftThumb = RestThumb, rightThumb = RestThumb;

    // 1 = the original finger length. Short stubby fingers read better in VR.
    public float fingerLength = 0.8f;
    public float thumbLength = 0.88f;
    public bool flashlightOn;
    public bool isLocal;
    public bool hideHelperMeshes = true;

    public float armLength = 1f;
    public float curlSpeed = 12f;
    public Vector3 curlAxis = Vector3.right;
    public float leftCurlSign = 1f;
    public float rightCurlSign = 1f;
    public Vector3 handEuler = new Vector3(90f, 0f, 0f);
    public Vector3 neckOffset = new Vector3(0f, -0.1f, -0.03f);
    public float modelYawOffset = 0f;
    public float bodyTurnSpeed = 8f;

    class Finger
    {
        public Transform[] joints;
        public Quaternion[] bind;
        public Vector3[] axis;   // per joint, in the joint's own space: the way it turns to fold toward the palm
        public float[] maxAngle;
        public bool thumb;
    }

    class Arm
    {
        public Transform upper, forearm, hand;
        public Quaternion upperBind, forearmBind;
        public Finger[] fingers;
        public float curl, ring, thumb;
        public float sign;
        public float side;
    }

    Transform model;
    Transform headBone;
    Quaternion headBind;
    Arm left, right;
    readonly List<Renderer> renderers = new List<Renderer>();
    TextMesh nameText;
    Light flashlight;
    Light monsterLight;
    AudioSource growl;
    Color baseColor = new Color(0.6f, 0.4f, 0.2f);
    bool monster;
    float yaw;
    bool built;
    bool visible = true;

    static AudioClip growlClip;

    public static PlayerAvatar Create(Transform parent, bool local)
    {
        GameObject go = new GameObject(local ? "LocalAvatar" : "RemoteAvatar");
        go.transform.SetParent(parent, false);
        PlayerAvatar a = go.AddComponent<PlayerAvatar>();
        a.isLocal = local;
        return a;
    }

    public void Bind(Transform head, Transform l, Transform r)
    {
        headTarget = head;
        leftTarget = l;
        rightTarget = r;
        if (!built) Build();
    }

    void Build()
    {
        built = true;
        GameObject prefab = Resources.Load<GameObject>("PlayerModel/rizz pm");
        if (prefab == null)
        {
            Debug.LogError("Player model not found at Resources/PlayerModel/rizz pm");
            return;
        }

        model = Instantiate(prefab, transform).transform;
        model.localPosition = Vector3.zero;
        model.localRotation = Quaternion.identity;
        model.localScale = Vector3.one;

        foreach (Animator animator in model.GetComponentsInChildren<Animator>(true)) Destroy(animator);

        headBone = FindDeep(model, "Bone.001");
        left = BuildArm("L", 1f);
        right = BuildArm("R", -1f);

        if (left != null && right != null)
        {
            float length = Vector3.Distance(left.upper.position, left.forearm.position) + Vector3.Distance(left.forearm.position, left.hand.position);
            if (length > 0.0001f) model.localScale = Vector3.one * (armLength / length);
        }

        if (headBone) headBind = Quaternion.Inverse(model.rotation) * headBone.rotation;

        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            if (hideHelperMeshes && r.name.StartsWith("gt_rig")) { r.enabled = false; continue; }
            renderers.Add(r);
        }

        GameObject nameGo = new GameObject("NameTag");
        nameGo.transform.SetParent(transform, false);
        nameText = nameGo.AddComponent<TextMesh>();
        nameText.font = UiFont.Get();
        nameGo.GetComponent<MeshRenderer>().sharedMaterial = nameText.font.material;
        nameText.anchor = TextAnchor.MiddleCenter;
        nameText.alignment = TextAlignment.Center;
        nameText.characterSize = 0.03f;
        nameText.fontSize = 60;
        nameText.color = Color.white;
        nameGo.SetActive(!isLocal);

        if (headBone)
        {
            GameObject lightGo = new GameObject("MonsterLight");
            lightGo.transform.SetParent(headBone, false);
            monsterLight = lightGo.AddComponent<Light>();
            monsterLight.type = LightType.Point;
            monsterLight.color = new Color(1f, 0.1f, 0.05f);
            monsterLight.range = 7f;
            monsterLight.intensity = 1.2f;
            monsterLight.enabled = false;

            if (!isLocal)
            {
                growl = headBone.gameObject.AddComponent<AudioSource>();
                growl.clip = GetGrowl();
                growl.loop = true;
                growl.spatialBlend = 1f;
                growl.rolloffMode = AudioRolloffMode.Linear;
                growl.minDistance = 2f;
                growl.maxDistance = 25f;
                growl.playOnAwake = false;
            }
        }

        ApplyColor();
        UpdateDrips();
        if (!visible) SetVisible(false);
    }

    // Remote players stay hidden until their first position packet arrives (otherwise a model flashes at the world origin while they load in).
    public void SetVisible(bool value)
    {
        visible = value;
        foreach (Renderer r in renderers) if (r) r.enabled = value;
        if (nameText) nameText.gameObject.SetActive(value && !isLocal);
    }

    // Monsters drip blood from their head (other players only) and both hands.
    void UpdateDrips()
    {
        if (!built) return;
        SetDripping(isLocal ? null : headBone, monster);
        SetDripping(left != null ? left.hand : null, monster);
        SetDripping(right != null ? right.hand : null, monster);
    }

    static void SetDripping(Transform bone, bool on)
    {
        if (bone == null) return;
        if (on) Gore.AddDripper(bone);
        else Gore.RemoveDripper(bone);
    }

    Arm BuildArm(string suffix, float side)
    {
        Transform upper = FindDeep(model, "Bone.003." + suffix);
        Transform forearm = FindDeep(model, "Bone.004." + suffix);
        Transform hand = FindDeep(model, "Bone.005." + suffix);
        if (!upper || !forearm || !hand) return null;

        Arm arm = new Arm
        {
            upper = upper,
            forearm = forearm,
            hand = hand,
            upperBind = upper.localRotation,
            forearmBind = forearm.localRotation,
            sign = suffix == "L" ? leftCurlSign : rightCurlSign,
            side = side
        };

        arm.fingers = new[]
        {
            MakeFinger(model, new[] { "Bone.007.", "Bone.008.", "Bone.009." }, suffix, new[] { 75f, 90f, 55f }, false),
            MakeFinger(model, new[] { "Bone.010.", "Bone.011.", "Bone.012." }, suffix, new[] { 75f, 90f, 55f }, false),
            MakeFinger(model, new[] { "Bone.013.", "Bone.014." }, suffix, new[] { 45f, 40f }, true)
        };

        // shorter fingers: scaling the first bone of a chain shortens the whole chain (its children inherit it)
        foreach (Finger f in arm.fingers)
            if (f.joints[0]) f.joints[0].localScale *= f.thumb ? thumbLength : fingerLength;
        return arm;
    }

    static Finger MakeFinger(Transform root, string[] prefixes, string suffix, float[] angles, bool thumb)
    {
        Finger f = new Finger { joints = new Transform[prefixes.Length], bind = new Quaternion[prefixes.Length], axis = new Vector3[prefixes.Length], maxAngle = angles, thumb = thumb };
        for (int i = 0; i < prefixes.Length; i++)
        {
            f.joints[i] = FindDeep(root, prefixes[i] + suffix);
            if (f.joints[i]) f.bind[i] = f.joints[i].localRotation;
            f.axis[i] = Vector3.right;
        }

        // In the rest pose the hands lie flat with the palms facing down. Each joint has to turn about the axis that
        // swings the finger down toward the palm. It is worked out from the bones themselves, so the left and the right
        // hand both fold the right way whatever the bone axes of the model are.
        Vector3 palm = Vector3.down;
        for (int i = 0; i < f.joints.Length; i++)
        {
            Transform joint = f.joints[i];
            if (!joint) continue;

            Transform next = (i + 1 < f.joints.Length && f.joints[i + 1]) ? f.joints[i + 1] : (joint.childCount > 0 ? joint.GetChild(0) : null);
            if (next == null)
            {
                if (i > 0) f.axis[i] = f.axis[i - 1];   // last joint without an end bone: same hinge as the one before it
                continue;
            }

            Vector3 along = next.position - joint.position;
            if (along.sqrMagnitude < 0.0000001f) continue;
            along.Normalize();

            Vector3 axisWorld = Vector3.Cross(along, palm);
            if (axisWorld.sqrMagnitude < 0.000001f) continue;
            Vector3 axisLocal = Quaternion.Inverse(joint.rotation) * axisWorld.normalized;

            // Check on the real bones: turn the joint a little and see whether the next bone moved toward the palm.
            // If not, flip the axis. (This also copes with a mirrored right-hand rig.)
            Quaternion rest = joint.localRotation;
            float before = Vector3.Dot(along, palm);
            joint.localRotation = rest * Quaternion.AngleAxis(10f, axisLocal);
            float after = Vector3.Dot((next.position - joint.position).normalized, palm);
            joint.localRotation = rest;
            if (after < before) axisLocal = -axisLocal;

            f.axis[i] = axisLocal;
        }
        return f;
    }

    static Transform FindDeep(Transform t, string n)
    {
        if (t.name == n) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            Transform r = FindDeep(t.GetChild(i), n);
            if (r) return r;
        }
        return null;
    }

    public void SetColor(Color c)
    {
        baseColor = c;
        ApplyColor();
    }

    public void SetName(string n)
    {
        if (nameText) nameText.text = n;
    }

    public void SetMonster(bool value)
    {
        if (monster == value && built) return;
        monster = value;
        ApplyColor();
        UpdateDrips();
        if (monsterLight) monsterLight.enabled = value;
        if (growl)
        {
            if (value && !growl.isPlaying) growl.Play();
            if (!value) growl.Stop();
        }
    }

    void ApplyColor()
    {
        Color c = monster ? new Color(0.32f, 0.02f, 0.02f) : baseColor;
        foreach (Renderer r in renderers)
        {
            if (!r) continue;
            foreach (Material m in r.materials) m.color = c;
        }
        if (nameText) nameText.color = monster ? new Color(1f, 0.25f, 0.2f) : Color.white;
    }

    void LateUpdate()
    {
        if (!built || model == null || headTarget == null) return;

        float targetYaw = headTarget.eulerAngles.y;
        yaw = Mathf.LerpAngle(yaw, targetYaw, 1f - Mathf.Exp(-bodyTurnSpeed * Time.deltaTime));
        Quaternion facing = Quaternion.Euler(0f, yaw, 0f);

        model.rotation = facing * Quaternion.Euler(0f, modelYawOffset, 0f);
        if (headBone)
        {
            Vector3 desired = headTarget.position + facing * neckOffset;
            model.position += desired - headBone.position;
            Quaternion relative = headTarget.rotation * Quaternion.Inverse(facing);
            headBone.rotation = relative * (model.rotation * headBind);
        }

        Solve(left, leftTarget, leftCurl, leftRing, leftThumb, facing);
        Solve(right, rightTarget, rightCurl, rightRing, rightThumb, facing);

        // You never see your own head from the inside: collapse the head bone (it is a leaf, the arms are not under it).
        if (isLocal && headBone) headBone.localScale = Vector3.zero;

        if (growl && monster) growl.volume = SettingsStore.MonsterVolume;

        UpdateFlashlight();
        UpdateNameTag();
    }

    void Solve(Arm arm, Transform target, float curlTarget, float ringTarget, float thumbTarget, Quaternion facing)
    {
        if (arm == null || target == null) return;

        arm.upper.localRotation = arm.upperBind;
        arm.forearm.localRotation = arm.forearmBind;

        Vector3 shoulder = arm.upper.position;
        float upperLength = Vector3.Distance(shoulder, arm.forearm.position);
        float lowerLength = Vector3.Distance(arm.forearm.position, arm.hand.position);

        Vector3 toTarget = target.position - shoulder;
        float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.001f, upperLength + lowerLength - 0.001f);
        Vector3 direction = toTarget.sqrMagnitude > 0.000001f ? toTarget.normalized : Vector3.down;

        Vector3 hint = facing * new Vector3(arm.side * -0.5f, -1f, -0.4f);
        Vector3 bend = Vector3.ProjectOnPlane(hint, direction);
        bend = bend.sqrMagnitude > 0.000001f ? bend.normalized : Vector3.back;

        float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
        float height = Mathf.Sqrt(Mathf.Max(upperLength * upperLength - along * along, 0f));
        Vector3 elbow = shoulder + direction * along + bend * height;

        arm.upper.rotation = Quaternion.FromToRotation(arm.forearm.position - shoulder, elbow - shoulder) * arm.upper.rotation;
        arm.forearm.rotation = Quaternion.FromToRotation(arm.hand.position - arm.forearm.position, target.position - arm.forearm.position) * arm.forearm.rotation;
        arm.hand.rotation = target.rotation * Quaternion.Euler(handEuler);

        arm.curl = Mathf.MoveTowards(arm.curl, Mathf.Clamp01(curlTarget), curlSpeed * Time.deltaTime);
        arm.ring = Mathf.MoveTowards(arm.ring, Mathf.Clamp01(ringTarget), curlSpeed * Time.deltaTime);
        arm.thumb = Mathf.MoveTowards(arm.thumb, Mathf.Clamp01(thumbTarget), curlSpeed * Time.deltaTime);

        // fingers[0] = middle (next to the thumb), fingers[1] = ring (far side), fingers[2] = thumb
        for (int fi = 0; fi < arm.fingers.Length; fi++)
        {
            Finger f = arm.fingers[fi];
            float amount = f.thumb ? arm.thumb : (fi == 0 ? arm.curl : arm.ring);
            for (int i = 0; i < f.joints.Length; i++)
            {
                if (!f.joints[i]) continue;
                f.joints[i].localRotation = f.bind[i] * Quaternion.AngleAxis(amount * f.maxAngle[i], f.axis[i]);
            }
        }
    }

    void UpdateFlashlight()
    {
        if (rightTarget == null) return;
        if (flashlight == null)
        {
            GameObject go = new GameObject("Flashlight");
            go.transform.SetParent(rightTarget, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            go.transform.localRotation = Quaternion.identity;
            flashlight = go.AddComponent<Light>();
            flashlight.type = LightType.Spot;
            flashlight.range = 28f;
            flashlight.spotAngle = 65f;
            flashlight.intensity = 2.2f;
            flashlight.color = new Color(1f, 0.96f, 0.85f);
        }
        flashlight.enabled = flashlightOn;
    }

    void UpdateNameTag()
    {
        if (isLocal || nameText == null || Camera.main == null) return;
        Transform t = nameText.transform;
        t.position = headTarget.position + Vector3.up * 0.35f;
        t.rotation = Quaternion.LookRotation(t.position - Camera.main.transform.position);
    }

    static AudioClip GetGrowl()
    {
        if (growlClip) return growlClip;
        int rate = 22050;
        int n = rate * 2;
        float[] data = new float[n];
        System.Random rng = new System.Random(7);
        float lowpass = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lowpass += (noise - lowpass) * 0.05f;
            float tone = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 83f * t) * 0.3f;
            float lfo = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 3f * t);
            data[i] = (tone * 0.5f + lowpass * 1.5f) * lfo * 0.5f;
        }
        growlClip = AudioClip.Create("growl", n, 1, rate, false);
        growlClip.SetData(data, 0);
        return growlClip;
    }
}

public static class UiFont
{
    static Font font;
    public static Font Get()
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return font;
    }
}
