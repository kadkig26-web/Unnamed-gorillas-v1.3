using System.Collections;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

// Asks for the microphone the way other VR games do: the headset shows its "Allow <game> to record
// audio?" popup. Voice chat needs this before the recorder starts, so GameBootstrap waits for the
// answer on the loading screen.
public static class MicPermission
{
    public enum State { Unknown, Granted, Denied, DeniedForever }

    public static State Current { get; private set; } = State.Unknown;
    public static bool Granted => Current == State.Granted;

    static bool requested;
    static volatile int callbackResult; // 0 = no answer yet, 1 = granted, 2 = denied, 3 = denied + "don't ask again"

#if UNITY_ANDROID && !UNITY_EDITOR
    static bool HasPermission()
    {
        return Permission.HasUserAuthorizedPermission(Permission.Microphone);
    }
#endif

    // Safe to call any number of times: the popup is only shown once per launch.
    public static void Request()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (HasPermission()) { Current = State.Granted; return; }
        if (requested) return;
        requested = true;

        PermissionCallbacks callbacks = new PermissionCallbacks();
        callbacks.PermissionGranted += _ => callbackResult = 1;
        callbacks.PermissionDenied += _ => callbackResult = 2;
        callbacks.PermissionDeniedAndDontAskAgain += _ => callbackResult = 3;
        Permission.RequestUserPermission(Permission.Microphone, callbacks);
#else
        Current = State.Granted;
#endif
    }

    static void Refresh()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (HasPermission()) { Current = State.Granted; return; }
        if (callbackResult == 2) Current = State.Denied;
        else if (callbackResult == 3) Current = State.DeniedForever;
#endif
    }

    // Used by GameBootstrap: yields until the player answers the popup (or two minutes pass).
    public static IEnumerator Ask(LoadingScreen screen)
    {
        Request();

        float waited = 0f;
        float nextPoll = 0f;
        while (Current == State.Unknown && waited < 120f)
        {
            if (screen) screen.SetStatus("ALLOW THE MICROPHONE POPUP");
            nextPoll -= Time.unscaledDeltaTime;
            if (nextPoll <= 0f) { Refresh(); nextPoll = 0.2f; }
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        if (Current == State.Unknown) Refresh();

        if (!screen) yield break;

        if (Current == State.Granted)
        {
            screen.SetStatus("MICROPHONE ON");
            yield return new WaitForSecondsRealtime(0.4f);
        }
        else if (Current == State.DeniedForever)
        {
            screen.SetStatus("MICROPHONE OFF - VOICE CHAT DISABLED\nTURN IT ON IN THE HEADSET'S APP PERMISSIONS");
            yield return new WaitForSecondsRealtime(3.5f);
        }
        else
        {
            screen.SetStatus("MICROPHONE OFF - VOICE CHAT DISABLED");
            yield return new WaitForSecondsRealtime(2.0f);
        }
        screen.SetStatus(null);
    }
}
