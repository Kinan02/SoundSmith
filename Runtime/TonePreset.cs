using UnityEngine;
namespace Kinan.AudioKit
{
    /// <summary>A reusable copy of the tone and room parameters.</summary>
    [CreateAssetMenu(menuName="Kinan AudioKit/Tone Preset")]
    public sealed class TonePreset : ScriptableObject
    {
        public Tone tone = Tone.Default;
    }
}
