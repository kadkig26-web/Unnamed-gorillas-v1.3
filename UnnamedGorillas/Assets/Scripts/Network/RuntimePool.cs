#if PHOTON_UNITY_NETWORKING
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

public class RuntimePool : IPunPrefabPool
{
    public GameObject Instantiate(string prefabId, Vector3 position, Quaternion rotation)
    {
        GameObject go = new GameObject("NetPlayer");
        go.SetActive(false);
        go.transform.SetPositionAndRotation(position, rotation);

        PhotonView view = go.AddComponent<PhotonView>();
        NetPlayer player = go.AddComponent<NetPlayer>();
        view.ObservedComponents = new List<Component> { player };
        view.Synchronization = ViewSynchronization.UnreliableOnChange;
        view.OwnershipTransfer = OwnershipOption.Fixed;

#if PHOTON_VOICE_DEFINED
        // Voice: the Speaker plays this player's voice from their position (3D sound).
        Photon.Voice.Unity.Speaker speaker = go.AddComponent<Photon.Voice.Unity.Speaker>();
        AudioSource source = go.GetComponent<AudioSource>();
        if (source != null)
        {
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = 25f;
        }
        go.AddComponent<Photon.Voice.PUN.PhotonVoiceView>();
#endif
        return go;
    }

    public void Destroy(GameObject gameObject)
    {
        Object.Destroy(gameObject);
    }
}

#endif
