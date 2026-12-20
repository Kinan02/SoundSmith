using UnityEngine;

namespace Kinan.AudioKit.Samples
{
    /// <summary>Add to a GameObject. Use the component context menu in Play Mode to try the other actions.</summary>
    public sealed class FirstSound : MonoBehaviour
    {
        public AudioCue sound;
        public SoundCatalog catalog;
        public int soundId=1;
        VoiceHandle current;
        long sequence;

        void Start() => Play();
        [ContextMenu("Play")]
        public void Play()
        {
            if(Application.isPlaying) current=Audio.Play(sound);
        }
        [ContextMenu("Play here")]
        public void PlayHere()
        {
            if(Application.isPlaying) current=Audio.PlayAt(sound,transform.position);
        }
        [ContextMenu("Fade out")]
        public void Fade() => current.FadeOut(.25f);

        [ContextMenu("Simulate predicted and confirmed sound")]
        public void NetworkExample()
        {
            if(!Application.isPlaying || !catalog) return;
            double now=Time.unscaledTimeAsDouble;
            var message=new SoundEvent {
                eventId=++sequence, soundId=soundId, startTime=now, seed=305,
                position=transform.position, spatial=true
            };
            current=Audio.PlayEvent(catalog,message,now);
            // The same event ID is ignored on confirmation.
            Audio.PlayEvent(catalog,message,now+.03);
        }
        void OnDisable()=>current.Stop();
    }
}
