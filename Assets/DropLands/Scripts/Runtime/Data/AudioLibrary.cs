using System;
using System.Collections.Generic;
using UnityEngine;

namespace DropLands
{
    public enum Sfx { Launch, Stretch, Boom, BoomBig, Chop, Hit, Pick, Deposit, Upgrade, Deny, Hurt, Death, Bite, Growl, Howl, Kill, Heavy, Splash, Horn, Treasure }

    /// <summary>ART SLOT. Sound effects by event. An empty event plays the built-in synthesized placeholder (like the HTML game's WebAudio sounds).</summary>
    [CreateAssetMenu(menuName = "DropLands/Art/Audio Library", fileName = "AudioLibrary")]
    public class AudioLibrary : ScriptableObject
    {
        [Range(0, 1)] public float masterVolume = 0.5f;
        public List<Entry> entries = new List<Entry>();

        [Serializable]
        public class Entry
        {
            public Sfx id;
            [Tooltip("One is picked at random each time.")]
            public AudioClip[] clips;
            [Range(0, 1)] public float volume = 1f;
            public Vector2 pitch = new Vector2(0.95f, 1.05f);
        }

        public Entry Find(Sfx id)
        {
            foreach (var e in entries) if (e != null && e.id == id && e.clips != null && e.clips.Length > 0) return e;
            return null;
        }
    }
}
