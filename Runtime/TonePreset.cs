using UnityEngine;
namespace Kinan.SoundSmith
{
    /// <summary>A reusable copy of the tone and room parameters.</summary>
    [CreateAssetMenu(menuName="SoundSmith/Tone Preset")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kinan.AudioKit", "Kinan.AudioKit", "TonePreset")]
    public sealed class TonePreset : ScriptableObject
    {
        public Tone tone = Tone.Default;
    }
}
