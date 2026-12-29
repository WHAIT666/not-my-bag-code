using System.Collections;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Audio;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>Every sound of the list has its files inside the built game. It plays nothing.</summary>
    [Check("checkSounds", "sounds")]
    [Preserve]
    public sealed class SoundCheck : MonoBehaviour, ICheck
    {
        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            var files = 0;
            foreach (var sound in SoundList.All)
                for (var take = 1; take <= sound.Takes; take++, files++)
                {
                    var clip = Resources.Load<AudioClip>("Sounds/" + (sound.Takes == 1 ? sound.Name : $"{sound.Name}_{take}"));
                    if (clip == null || clip.length < 0.05f) Problem = (Problem == null ? "missing " : Problem + ", ") + sound.Name;
                }
            if (GetComponent<SoundPlayer>() == null) Problem = "the game has no SoundPlayer";
            Report = $"{SoundList.All.Count} sounds, {files} files";
            yield break;
        }
    }
}
