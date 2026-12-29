#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NotMyBag.Text;

namespace NotMyBag.Client
{
    public enum PictureQuality { Low, Medium, High }
    public enum TextSize { Normal, Large, Huge }
    /// <summary>When the voice is sent: while the key is held, after a press until the next one, or always.</summary>
    public enum Talk { Hold, Toggle, Open }

    /// <summary>
    /// What a player chooses once and finds again next time, as in docs/DESENHO.md, sections 4 and 5. Percentages go from 0 to 100.
    /// A new setting is a property and a line in Each.
    /// </summary>
    public sealed class SettingsFile
    {
        /// <summary>One of Say.Languages, or empty to follow Steam and Windows.</summary>
        public string Language { get; set; } = "";

        public PictureQuality Quality { get; set; } = PictureQuality.High;
        public bool FullScreen { get; set; } = true;
        /// <summary>0 is the size of the monitor.</summary>
        public int ScreenWidth { get; set; }
        public int ScreenHeight { get; set; }
        /// <summary>In degrees, from top to bottom.</summary>
        public int FieldOfView { get; set; } = 70;

        public int MainVolume { get; set; } = 100;
        /// <summary>The train and the weather.</summary>
        public int TrainVolume { get; set; } = 100;
        public int EffectsVolume { get; set; } = 100;
        public int MusicVolume { get; set; } = 100;
        public int VoiceVolume { get; set; } = 100;

        /// <summary>Its name in Windows, or empty for the first one.</summary>
        public string Microphone { get; set; } = "";
        /// <summary>False for who plays without a microphone.</summary>
        public bool UsesMicrophone { get; set; } = true;
        public Talk Talk { get; set; } = Talk.Hold;
        /// <summary>From Calibration, by the name of the microphone, in dB. Without one, only the key makes a shout count.</summary>
        public Dictionary<string, float> ShoutThresholds { get; private set; } = new Dictionary<string, float>();

        /// <summary>From Echo, by the name of the microphone: how much louder the game comes back out of the loudspeakers. Without one, it does not come back.</summary>
        public Dictionary<string, float> Echoes { get; private set; } = new Dictionary<string, float>();

        /// <summary>1 is the normal speed, for the mouse and for the stick.</summary>
        public float Sensitivity { get; set; } = 1f;
        public bool InvertY { get; set; }
        public bool RunToggles { get; set; }
        public bool CrouchToggles { get; set; }
        /// <summary>Only what the player changed: the name of the action, and the path of the key as the Input System writes it.</summary>
        public Dictionary<string, string> Keys { get; private set; } = new Dictionary<string, string>();

        public TextSize TextSize { get; set; } = TextSize.Normal;
        public bool Captions { get; set; } = true;
        public bool Hints { get; set; } = true;
        public bool FewerFlashes { get; set; }
        public int ScreenShake { get; set; } = 100;

        /// <summary>Never fails. What is missing or makes no sense stays as in a new game.</summary>
        /// <param name="problem">Not null when nothing at all could be read.</param>
        public static SettingsFile Read(string text, out string? problem)
        {
            var settings = new SettingsFile();
            problem = null;
            try
            {
                if (Json.Read(text) is Dictionary<string, object?> saved) settings.Each(new Sheet(saved));
                else problem = "Not a list of settings";
            }
            catch (FormatException e)
            {
                problem = e.Message;
            }
            return settings;
        }

        /// <summary>Also brings every value back inside its limits.</summary>
        public string Write()
        {
            var sheet = new Sheet(null);
            Each(sheet);
            return Json.Write(sheet.Values);
        }

        private void Each(Sheet s)
        {
            Language = s.Words("language", Language);
            Quality = s.Choice("quality", Quality);
            FullScreen = s.Flag("fullScreen", FullScreen);
            ScreenWidth = s.Whole("screenWidth", ScreenWidth, 0, 16384);
            ScreenHeight = s.Whole("screenHeight", ScreenHeight, 0, 16384);
            FieldOfView = s.Whole("fieldOfView", FieldOfView, 60, 90);
            MainVolume = s.Whole("mainVolume", MainVolume, 0, 100);
            TrainVolume = s.Whole("trainVolume", TrainVolume, 0, 100);
            EffectsVolume = s.Whole("effectsVolume", EffectsVolume, 0, 100);
            MusicVolume = s.Whole("musicVolume", MusicVolume, 0, 100);
            VoiceVolume = s.Whole("voiceVolume", VoiceVolume, 0, 100);
            Microphone = s.Words("microphone", Microphone);
            UsesMicrophone = s.Flag("usesMicrophone", UsesMicrophone);
            Talk = s.Choice("talk", Talk);
            // Louder than anything digital, or quieter than silence, is not a threshold.
            ShoutThresholds = s.Map("shoutThresholds", ShoutThresholds, v => v is double d && d > -120 && d < 20, v => (float)(double)v!);
            Echoes = s.Map("echoes", Echoes, v => v is double d && d > -120 && d < 120, v => (float)(double)v!);
            Sensitivity = s.Number("sensitivity", Sensitivity, 0.1f, 5f);
            InvertY = s.Flag("invertY", InvertY);
            RunToggles = s.Flag("runToggles", RunToggles);
            CrouchToggles = s.Flag("crouchToggles", CrouchToggles);
            Keys = s.Map("keys", Keys, v => v is string, v => (string)v!);
            TextSize = s.Choice("textSize", TextSize);
            Captions = s.Flag("captions", Captions);
            Hints = s.Flag("hints", Hints);
            FewerFlashes = s.Flag("fewerFlashes", FewerFlashes);
            ScreenShake = s.Whole("screenShake", ScreenShake, 0, 100);
        }

        /// <summary>Takes each value from what was saved, if there is something and it fits, and keeps what it gave to be written.</summary>
        private sealed class Sheet
        {
            private readonly Dictionary<string, object?>? _saved;

            public Sheet(Dictionary<string, object?>? saved) => _saved = saved;

            public Dictionary<string, object?> Values { get; } = new Dictionary<string, object?>();

            public string Words(string name, string now) => Keep(name, Saved(name) as string ?? now);
            public bool Flag(string name, bool now) => Keep(name, Saved(name) as bool? ?? now);
            public int Whole(string name, int now, int least, int most) => Keep(name, (int)Math.Round(Within(Saved(name) as double? ?? now, least, most)));
            public float Number(string name, float now, float least, float most) => Keep(name, (float)Within(Saved(name) as double? ?? now, least, most));

            public T Choice<T>(string name, T now) where T : struct, Enum
            {
                var found = Saved(name) is string word && Enum.TryParse<T>(word, out var value) && Enum.IsDefined(typeof(T), value) ? value : now;
                Values[name] = found.ToString();
                return found;
            }

            public Dictionary<string, T> Map<T>(string name, Dictionary<string, T> now, Func<object?, bool> fits, Func<object?, T> read)
            {
                if (Saved(name) is Dictionary<string, object?> saved) now = saved.Where(p => fits(p.Value)).ToDictionary(p => p.Key, p => read(p.Value));
                Values[name] = now.ToDictionary(p => p.Key, p => (object?)p.Value);
                return now;
            }

            private object? Saved(string name) => _saved != null && _saved.TryGetValue(name, out var value) ? value : null;

            private T Keep<T>(string name, T value)
            {
                Values[name] = value;
                return value;
            }

            private static double Within(double value, double least, double most) => value >= least ? Math.Min(value, most) : least;
        }
    }

    public enum SettingsTrouble { None, Lost, NotSaved }

    /// <summary>The settings on the disk. A file that cannot be read is never written over: it stays beside the new one as .broken.</summary>
    public sealed class SettingsDisk
    {
        private readonly string _path;
        private bool _keepsOld;

        public SettingsDisk(string path) => _path = path;

        /// <summary>For the player, who would otherwise find their choices gone without knowing why.</summary>
        public SettingsTrouble Trouble { get; private set; }
        /// <summary>For the log.</summary>
        public string Reason { get; private set; } = "";

        public SettingsFile Load()
        {
            if (!File.Exists(_path)) return new SettingsFile();
            string? problem;
            try
            {
                var settings = SettingsFile.Read(File.ReadAllText(_path), out problem);
                if (problem == null) return settings;
                _keepsOld = true;
                File.Copy(_path, _path + ".broken", true);
                _keepsOld = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Another program may have it open only for a moment, and what is inside may be whole.
                (_keepsOld, problem) = (true, e.Message);
            }
            (Trouble, Reason) = (SettingsTrouble.Lost, problem);
            return new SettingsFile();
        }

        // Written beside the old file first: if the PC stops in the middle, one of the two is whole.
        public bool Save(SettingsFile settings)
        {
            var fresh = _path + ".new";
            try
            {
                File.WriteAllText(fresh, settings.Write());
                if (File.Exists(_path)) File.Replace(fresh, _path, _keepsOld ? _path + ".broken" : null);
                else File.Move(fresh, _path);
                _keepsOld = false;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                (Trouble, Reason) = (SettingsTrouble.NotSaved, e.Message);
                return false;
            }
        }
    }
}
