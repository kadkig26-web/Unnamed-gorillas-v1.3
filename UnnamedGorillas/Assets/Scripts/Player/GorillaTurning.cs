using UnityEngine;
using UnityEngine.XR;

[RequireComponent(typeof(GorillaMovement))]
public class GorillaTurning : MonoBehaviour
{
    public float snapAngle = 45f;
    public float deadzone = 0.6f;

    GorillaMovement movement;
    bool snapReady = true;

    void Start()
    {
        movement = GetComponent<GorillaMovement>();
    }

    void Update()
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (!device.isValid || !device.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 stick)) return;

        float x = stick.x;
        if (Mathf.Abs(x) < deadzone)
        {
            snapReady = true;
            return;
        }

        if (SettingsStore.SmoothTurn)
        {
            float strength = Mathf.InverseLerp(deadzone, 1f, Mathf.Abs(x));
            movement.Turn(Mathf.Sign(x) * strength * SettingsStore.TurnSpeed * Time.deltaTime);
        }
        else if (snapReady)
        {
            movement.Turn(Mathf.Sign(x) * snapAngle);
            snapReady = false;
        }
    }
}
