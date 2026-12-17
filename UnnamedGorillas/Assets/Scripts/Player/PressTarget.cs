using System;
using UnityEngine;

public class PressTarget : MonoBehaviour
{
    public Action<PressTarget> onPress;
    public string id;
    public float travel = 0.012f;
    public Vector3 pressDirection = Vector3.down;
    Vector3 restPosition;
    float pressedAt = -10f;

    public const int Layer = 10;

    void Awake()
    {
        restPosition = transform.localPosition;
    }

    public bool TryPress()
    {
        if (Time.time - pressedAt < 0.25f) return false;
        pressedAt = Time.time;
        onPress?.Invoke(this);
        return true;
    }

    void Update()
    {
        float t = Mathf.Clamp01(1f - (Time.time - pressedAt) / 0.15f);
        transform.localPosition = restPosition + pressDirection * (travel * t);
    }
}
