using UnityEngine;
using UnityEngine.Playables;

// (2026-12-13 사용자) Timeline SoundMarker를 받아 소리 재생. PlayableDirector와 같은 오브젝트에 붙임
public class SoundMarkerReceiver : MonoBehaviour, INotificationReceiver
{
    public void OnNotify(Playable origin, INotification notification, object context)
    {
        if (notification is SoundMarker marker && Application.isPlaying)
            SoundManager.Play(marker.sfx);
    }
}
