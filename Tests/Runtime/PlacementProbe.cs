using UnityEngine;
using UnityEngine.Events;

namespace Kinan.SoundSmith.Tests
{
    /// <summary>Stands in for a game script and a button when tests look for who plays a Sound.</summary>
    [AddComponentMenu("")]
    public sealed class PlacementProbe : MonoBehaviour
    {
        public Sound pickup;
        public UnityEvent onClick=new UnityEvent();
    }
}
