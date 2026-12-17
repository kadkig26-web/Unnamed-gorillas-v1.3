using UnityEngine;
using UnityEngine.XR;

public class HandPresser : MonoBehaviour
{
    public Transform leftTip;
    public Transform rightTip;
    public float radius = 0.035f;

    readonly Collider[] buffer = new Collider[8];
    PressTarget leftInside, rightInside;

    void Update()
    {
        Check(leftTip, XRNode.LeftHand, ref leftInside);
        Check(rightTip, XRNode.RightHand, ref rightInside);
    }

    void Check(Transform tip, XRNode node, ref PressTarget inside)
    {
        if (!tip) return;
        int count = Physics.OverlapSphereNonAlloc(tip.position, radius, buffer, 1 << PressTarget.Layer, QueryTriggerInteraction.Collide);
        PressTarget found = null;
        for (int i = 0; i < count; i++)
        {
            found = buffer[i].GetComponentInParent<PressTarget>();
            if (found) break;
        }

        if (found && found != inside && found.TryPress())
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid) device.SendHapticImpulse(0, 0.4f, 0.06f);
        }
        inside = found;
    }
}
