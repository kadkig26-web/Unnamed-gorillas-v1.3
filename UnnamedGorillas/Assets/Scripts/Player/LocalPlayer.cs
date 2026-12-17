using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class LocalPlayer : MonoBehaviour
{
    public const int BodyLayer = 8;

    public static LocalPlayer I;

    public Transform head, leftCtrl, rightCtrl, leftHand, rightHand;
    public GorillaMovement move;
    public PlayerAvatar avatar;
    public Rigidbody body;
    public Team team = Team.Spectator;

    TextMesh watch;
    bool bPrev;

    public static LocalPlayer Create()
    {
        GameObject root = new GameObject("LocalPlayer");
        LocalPlayer lp = root.AddComponent<LocalPlayer>();
        I = lp;

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.mass = 1f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        lp.body = rb;

        lp.head = MakeTracked(root.transform, "Head", XRNode.Head, new Vector3(0f, 1.6f, 0f));
        lp.leftCtrl = MakeTracked(root.transform, "LeftController", XRNode.LeftHand, new Vector3(-0.25f, 1.1f, 0.3f));
        lp.rightCtrl = MakeTracked(root.transform, "RightController", XRNode.RightHand, new Vector3(0.25f, 1.1f, 0.3f));

        Camera cam = lp.head.gameObject.AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 250f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        lp.head.gameObject.AddComponent<AudioListener>();

        GameObject bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(root.transform, false);
        bodyGo.layer = BodyLayer;
        CapsuleCollider capsule = bodyGo.AddComponent<CapsuleCollider>();
        capsule.radius = 0.2f;
        capsule.height = 0.5f;

        lp.leftHand = new GameObject("LeftHandTarget").transform;
        lp.rightHand = new GameObject("RightHandTarget").transform;
        lp.leftHand.SetParent(root.transform.parent, false);
        lp.rightHand.SetParent(root.transform.parent, false);

        GorillaMovement m = root.AddComponent<GorillaMovement>();
        m.head = lp.head;
        m.leftController = lp.leftCtrl;
        m.rightController = lp.rightCtrl;
        m.leftHand = lp.leftHand;
        m.rightHand = lp.rightHand;
        m.bodyCollider = capsule;
        m.climbableLayers = ~((1 << BodyLayer) | (1 << PressTarget.Layer));
        lp.move = m;

        root.AddComponent<GorillaTurning>();

        HandPresser presser = root.AddComponent<HandPresser>();
        presser.leftTip = lp.leftHand;
        presser.rightTip = lp.rightHand;

        lp.avatar = PlayerAvatar.Create(root.transform.parent, true);
        lp.avatar.Bind(lp.head, lp.leftHand, lp.rightHand);
        lp.avatar.SetColor(SettingsStore.PlayerColor);
        lp.avatar.SetName(SettingsStore.PlayerName);

        lp.BuildWatch();
        return lp;
    }

    static Transform MakeTracked(Transform parent, string name, XRNode node, Vector3 fallback)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        TrackedDevice t = go.AddComponent<TrackedDevice>();
        t.node = node;
        t.fallbackPosition = fallback;
        return go.transform;
    }

    void Start()
    {
        List<XRInputSubsystem> subsystems = new List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);
        foreach (XRInputSubsystem s in subsystems) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
    }

    void BuildWatch()
    {
        GameObject go = new GameObject("Watch");
        go.transform.SetParent(leftCtrl, false);
        go.transform.localPosition = new Vector3(0f, 0.04f, -0.06f);
        go.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
        watch = go.AddComponent<TextMesh>();
        watch.font = UiFont.Get();
        go.GetComponent<MeshRenderer>().sharedMaterial = watch.font.material;
        watch.anchor = TextAnchor.LowerCenter;
        watch.alignment = TextAlignment.Center;
        watch.characterSize = 0.004f;
        watch.fontSize = 80;
        watch.color = Color.white;
    }

    void Update()
    {
        ReadHand(XRNode.LeftHand, out float leftTrigger, out float leftGrip, out float leftThumb, out _);
        ReadHand(XRNode.RightHand, out float rightTrigger, out float rightGrip, out float rightThumb, out bool stickClick);

        // trigger = middle finger, grip = ring finger, A/B/X/Y = thumb. All analog: the harder you push, the more the finger bends.
        avatar.leftCurl = leftTrigger;
        avatar.leftRing = leftGrip;
        avatar.leftThumb = leftThumb;
        avatar.rightCurl = rightTrigger;
        avatar.rightRing = rightGrip;
        avatar.rightThumb = rightThumb;

        // B is the thumb now, so the flashlight moved to the right thumbstick click.
        if (stickClick && !bPrev) avatar.flashlightOn = !avatar.flashlightOn;
        bPrev = stickClick;

        if (watch) watch.text = AntiCheat.Blocked ? AntiCheat.WatchText() : GameManager.WatchText;
    }

    // Touch sensors on Quest controllers (reported by name, so no extra package reference is needed).
    static readonly InputFeatureUsage<bool> IndexTouch = new InputFeatureUsage<bool>("IndexTouch");
    static readonly InputFeatureUsage<bool> ThumbTouch = new InputFeatureUsage<bool>("ThumbTouch");

    // Returns finished 0..1 finger values (relaxed rest pose included): middle = trigger, ring = grip, thumb = A/B/X/Y.
    static void ReadHand(XRNode node, out float trigger, out float grip, out float thumb, out bool stickClick)
    {
        trigger = PlayerAvatar.RestFinger;
        grip = PlayerAvatar.RestFinger;
        thumb = PlayerAvatar.RestThumb;
        stickClick = false;
        InputDevice d = InputDevices.GetDeviceAtXRNode(node);
        if (!d.isValid) return;   // controller asleep or not tracked yet: keep the relaxed pose, never a flat T-pose hand

        d.TryGetFeatureValue(CommonUsages.trigger, out float triggerPush);
        d.TryGetFeatureValue(CommonUsages.grip, out float gripPush);
        bool hasIndexTouch = d.TryGetFeatureValue(IndexTouch, out bool indexTouch);
        bool hasThumbTouch = d.TryGetFeatureValue(ThumbTouch, out bool thumbRest);

        d.TryGetFeatureValue(CommonUsages.primaryButton, out bool a);
        d.TryGetFeatureValue(CommonUsages.secondaryButton, out bool b);
        d.TryGetFeatureValue(CommonUsages.primaryTouch, out bool aTouch);
        d.TryGetFeatureValue(CommonUsages.secondaryTouch, out bool bTouch);
        d.TryGetFeatureValue(CommonUsages.primary2DAxisTouch, out bool stickTouch);
        d.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out stickClick);

        // Buttons are not analog, so use their touch sensors for the in-between: resting on a button / the stick bends the thumb part way.
        float thumbPush = (a || b) ? 1f : ((aTouch || bTouch) ? 0.65f : (stickTouch ? 0.4f : 0f));

        // Trigger finger: lifted off the trigger = pointing (finger straight); resting on it = relaxed; pulling = curls to the palm.
        bool onTrigger = !hasIndexTouch || indexTouch || triggerPush > 0.05f;
        trigger = onTrigger ? Mathf.Lerp(PlayerAvatar.RestFinger, 1f, triggerPush) : 0f;

        // Grip finger: analog, from relaxed to a closed fist.
        grip = Mathf.Lerp(PlayerAvatar.RestFinger, 1f, gripPush);

        // Thumb: nothing touched = thumbs up (straight); on the buttons / stick / thumbrest = relaxed, pressing curls it in.
        bool thumbDown = !hasThumbTouch || thumbRest || aTouch || bTouch || stickTouch || a || b;
        thumb = thumbDown ? Mathf.Max(PlayerAvatar.RestThumb, thumbPush) : 0f;
    }

    public void SetTeam(Team t, bool showMonster)
    {
        team = t;
        avatar.SetMonster(showMonster);
    }

    public void Teleport(Vector3 position, float yaw)
    {
        float current = head.eulerAngles.y;
        transform.RotateAround(head.position, Vector3.up, yaw - current);

        Vector3 delta = new Vector3(position.x - head.position.x, position.y - transform.position.y, position.z - head.position.z);
        transform.position += delta;

        body.linearVelocity = Vector3.zero;
        move.ResetHands();
        Physics.SyncTransforms();
    }
}
