using System.ComponentModel;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

// (2026-12-13 사용자) Timeline 소리 표시: 재생 위치가 지나가면 SoundManager.Play(sfx)
//   Timeline 창 맨 위 마커 줄(Markers)에 놓음 → 드래그로 시점 조절, 인스펙터에서 SFXType 변경. 소리 파일은 Sound Picker에서 고름
//   받는 쪽 = PlayableDirector와 같은 오브젝트의 SoundMarkerReceiver (예: 타이틀 인트로 = TitleIntroCanvas)
[DisplayName("Sound Marker")]
public class SoundMarker : Marker, INotification
{
    public SFXType sfx;

    public PropertyName id => new PropertyName("SoundMarker");
}
