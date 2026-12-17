using UnityEngine;
using UnityEngine.XR;

[DefaultExecutionOrder(-100)]
public class TrackedDevice : MonoBehaviour
{
    public XRNode node;
    public Vector3 fallbackPosition;
    InputDevice device;

    void Update()
    {
        if (!device.isValid) device = InputDevices.GetDeviceAtXRNode(node);
        if (!device.isValid)
        {
            transform.localPosition = fallbackPosition;
            return;
        }
        if (device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p)) transform.localPosition = p;
        if (device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion r)) transform.localRotation = r;
    }
}
