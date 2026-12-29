using System;
using System.IO;
using System.Linq;
using NotMyBag.Text;
using UnityEngine;

namespace NotMyBag.Client
{
    /// <summary>
    /// The settings of this player, read before the first scene: Settings.Now.FieldOfView. To change them, Settings.Change(s => s.FieldOfView = 80),
    /// which also saves them and tells whoever listens to Changed.
    /// </summary>
    public static class Settings
    {
        private static string _asked, _steam;
        private static SettingsDisk _disk;
        private static bool _told;

        public static SettingsFile Now { get; private set; } = new SettingsFile();
        public static event Action Changed;
        /// <summary>Nothing was ever saved: this person starts the game for the first time.</summary>
        public static bool IsNew { get; private set; }

        /// <summary>Something that the player must be told, once. The menu takes it back to None.</summary>
        public static SettingsTrouble Trouble { get; set; }

        /// <summary>Beside the game while a check runs, so that no check depends on the person at this PC or changes what is theirs.</summary>
        public static string FilePath { get; private set; }

        public static void Change(Action<SettingsFile> change)
        {
            var language = Now.Language;
            change(Now);
            if (Now.Language != language) _asked = null;
            Save();
            IsNew = false;
            ChooseLanguage();
            Changed?.Invoke();
        }

        /// <param name="language">As Steam writes it, or null. It counts until the player chooses one.</param>
        public static void UseSteamLanguage(string language)
        {
            _steam = language;
            ChooseLanguage();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            var args = Environment.GetCommandLineArgs();
            var checking = args.Any(a => a.StartsWith("-check", StringComparison.Ordinal));
            FilePath = checking ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "settings-check.json")) : Path.Combine(Application.persistentDataPath, "settings.json");
            // -language pt-BR starts in that language without saving it, for pictures and for trying it out.
            var index = Array.IndexOf(args, "-language");
            _asked = index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
            IsNew = !File.Exists(FilePath);
            _disk = new SettingsDisk(FilePath);
            Now = _disk.Load();
            if (_disk.Trouble != SettingsTrouble.None) Debug.LogWarning("[settings] starting again, the old file is kept as .broken: " + _disk.Reason);
            Trouble = _disk.Trouble;
            ChooseLanguage();
        }

        private static void Save()
        {
            if (_disk.Save(Now)) return;
            Debug.LogWarning("[settings] not saved: " + _disk.Reason);
            // Once is enough: every other choice would say the same.
            if (!_told) Trouble = SettingsTrouble.NotSaved;
            _told = true;
        }

        private static void ChooseLanguage() => Say.Language = Say.First(_asked ?? Now.Language, _steam, TextFiles.WindowsLanguage);
    }
}
