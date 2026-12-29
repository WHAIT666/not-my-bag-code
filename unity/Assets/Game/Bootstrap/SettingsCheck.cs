using System.Collections;
using System.IO;
using NotMyBag.Client;
using NotMyBag.Text;
using NotMyBag.Voice;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// Three games, one after the other, share a settings file beside the game. The first changes settings, the second finds them when
    /// it starts and leaves the file broken, and the third starts all the same.
    /// </summary>
    [Check("checkSettingsWrite", "settings saved")]
    [Check("checkSettingsRead", "settings found")]
    [Check("checkSettingsBroken", "settings broken")]
    [Preserve]
    public sealed class SettingsCheck : MonoBehaviour, ICheck
    {
        private const string Device = "Microfone (Ação \"1\")", Broken = "{ \"language\": \"pt-BR\", \"fieldOf";
        private const float Threshold = -27f;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            if (argument == "checkSettingsWrite") Write();
            else if (argument == "checkSettingsRead") yield return Read();
            else StartBroken();
        }

        private void Write()
        {
            var changes = 0;
            Settings.Changed += () => changes++;
            Settings.Change(s => s.FieldOfView = 81);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Settings.Change(s => s.Talk = Talk.Toggle);
            Report = $"saved in {clock.Elapsed.TotalMilliseconds:F1} ms";
            Settings.Change(s => s.ShoutThresholds[Device] = Threshold);
            Settings.Change(s => s.Microphone = Device);
            Settings.Change(s => s.Language = Say.Brazil);
            if (Say.Language != Say.Brazil) Problem = "the language did not change at once";
            if (changes != 5) Problem = $"{changes} changes announced instead of 5";
            if (File.ReadAllText(Settings.FilePath) != Settings.Now.Write()) Problem = "the file is not what the game has";
        }

        private IEnumerator Read()
        {
            var now = Settings.Now;
            if (now.FieldOfView != 81 || now.Talk != Talk.Toggle || now.Language != Say.Brazil || Say.Language != Say.Brazil)
                Problem = $"started with {now.FieldOfView}, {now.Talk}, {now.Language}, and in {Say.Language}";

            // Boot gave the threshold to the voice when the game started, so a shout counts without any calibration now.
            var voice = LocalVoice.Current;
            var shouts = 0;
            voice.Shouted += () => shouts++;
            SyntheticVoice speaker = null;
            voice.Open(_ => speaker = new SyntheticVoice(14f, 0f, true), () => new[] { "Other", Device });
            yield return new WaitForSecondsRealtime(0.5f);
            if (voice.Active != Device || !voice.IsCalibrated) Problem = $"opened {voice.Active}, with a threshold: {voice.IsCalibrated}";
            foreach (var (sound, expected) in new[] { (Sound.LoudSpeech, 0), (Sound.Quiet, 0), (Sound.Shout, 1) })
            {
                speaker?.Say(sound);
                yield return new WaitForSecondsRealtime(0.6f);
                if (shouts != expected) Problem ??= $"{shouts} shouts after {sound}, with the saved threshold";
            }
            voice.Close();
            File.WriteAllText(Settings.FilePath, Broken);
            Report = "threshold, microphone and language back after a restart";
        }

        private void StartBroken()
        {
            if (Settings.Now.Write() != new SettingsFile().Write()) Problem = "not the settings of a new game";
            if (Say.Language != Say.First(null, null, TextFiles.WindowsLanguage)) Problem = $"started in {Say.Language}";
            if (!File.Exists(Settings.FilePath + ".broken") || File.ReadAllText(Settings.FilePath + ".broken") != Broken) Problem = "the broken file was not kept";
            Settings.Change(s => s.ScreenShake = 0);
            if (SettingsFile.Read(File.ReadAllText(Settings.FilePath), out _).ScreenShake != 0) Problem = "could not save over the broken file";
            File.Delete(Settings.FilePath);
            File.Delete(Settings.FilePath + ".broken");
            Report = "started all the same, and saved again";
        }
    }
}
