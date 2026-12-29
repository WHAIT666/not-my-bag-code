using System;
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>
    /// Shows one screen at a time. Screens are drawn at 1920 x 1080: wider windows keep them in the middle, taller ones keep Low pieces at the bottom.
    /// Something is always chosen, so that a keyboard or a controller never gets lost.
    /// </summary>
    public sealed class Stage : MonoBehaviour
    {
        public const float Width = 1920f, Height = 1080f;

        private PanelSettings _settings;
        private UIDocument _document;
        private VisualElement _screen, _chosen;
        private bool _waits, _listens;

        /// <summary>Draws there instead of the window, in the size of the picture.</summary>
        public RenderTexture Target
        {
            set
            {
                _settings.targetTexture = value;
                // In the window, the picture of the game is behind.
                _settings.clearColor = value != null;
                _settings.colorClearValue = Color.clear;
            }
        }

        public VisualElement Chosen => _chosen;
        /// <summary>Among everything that can be chosen, or 0.</summary>
        public int ChosenIndex => Math.Max(0, Choices().IndexOf(_chosen));

        /// <summary>True keeps every key of the menus from them.</summary>
        public Func<bool> IsQuiet { get; set; } = () => false;

        /// <summary>Esc, or B on a controller.</summary>
        public event Action Cancelled;

        public static Stage Open()
        {
            var home = new GameObject("Stage");
            // The document looks for its settings as it wakes up.
            home.SetActive(false);
            var stage = home.AddComponent<Stage>();
            stage._settings = Instantiate(Resources.Load<PanelSettings>("Panel"));
            stage._document = home.AddComponent<UIDocument>();
            stage._document.panelSettings = stage._settings;
            home.SetActive(true);
            Settings.Changed += stage.SizeText;
            return stage;
        }

        /// <param name="behind">Covers the whole window, also outside the 16:9 in the middle.</param>
        /// <param name="chosen">What is chosen at first, among everything that can be. -1 for nothing until a key asks for it.</param>
        public void Show(VisualElement screen, VisualElement behind = null, int chosen = 0)
        {
            var root = _document.rootVisualElement;
            root.Clear();
            root.style.unityFontDefinition = FontDefinition.FromSDFFont(Look.Font);
            SizeText();
            root.style.alignItems = Align.Center;
            root.style.width = root.style.height = Length.Percent(100f);
            if (behind != null)
            {
                behind.style.position = Position.Absolute;
                behind.style.left = behind.style.right = behind.style.top = behind.style.bottom = 0f;
                root.Add(behind);
            }
            if (!_listens && root.panel != null)
            {
                _listens = true;
                // With nothing chosen, the keys of the menus come to the panel itself.
                root.panel.visualTree.RegisterCallback<NavigationMoveEvent>(_ =>
                {
                    if (!_waits) return;
                    _waits = false;
                    ChooseAgain();
                });
            }
            screen.style.width = Width;
            screen.style.flexGrow = 1f;
            root.Add(screen);
            _screen = screen;
            screen.RegisterCallback<FocusInEvent>(e => _chosen = (VisualElement)e.target);
            // A click beside the buttons would leave nothing chosen.
            screen.RegisterCallback<FocusOutEvent>(e => { if (e.relatedTarget == null) screen.schedule.Execute(ChooseAgain); });
            void Quiet(EventBase e)
            {
                if (!IsQuiet()) return;
                screen.focusController?.IgnoreEvent(e);
                e.StopImmediatePropagation();
            }
            screen.RegisterCallback<NavigationMoveEvent>(Quiet, TrickleDown.TrickleDown);
            screen.RegisterCallback<NavigationSubmitEvent>(Quiet, TrickleDown.TrickleDown);
            screen.RegisterCallback<NavigationCancelEvent>(_ => Cancelled?.Invoke());
            _chosen = Choices().ElementAtOrDefault(chosen);
            _waits = chosen < 0;
            screen.schedule.Execute(ChooseAgain);
        }

        public void Clear()
        {
            _document.rootVisualElement.Clear();
            _screen = _chosen = null;
        }

        private List<VisualElement> Choices() => _screen == null ? new List<VisualElement>() : _screen.Query<VisualElement>().Where(e => e.focusable && e.enabledInHierarchy && e.style.display != DisplayStyle.None).ToList();

        private void SizeText()
        {
            var root = _document.rootVisualElement;
            root.EnableInClassList("text-100", Settings.Now.TextSize == TextSize.Normal);
            root.EnableInClassList("text-125", Settings.Now.TextSize == TextSize.Large);
            root.EnableInClassList("text-150", Settings.Now.TextSize == TextSize.Huge);
        }

        private void ChooseAgain()
        {
            if (_waits || _screen?.panel == null || _screen.panel.focusController.focusedElement != null) return;
            var next = _chosen != null && _chosen.panel != null && _chosen.enabledInHierarchy ? _chosen : Choices().FirstOrDefault(e => e.canGrabFocus);
            next?.Focus();
        }

        private void OnDestroy()
        {
            Settings.Changed -= SizeText;
            Destroy(_settings);
        }
    }
}
