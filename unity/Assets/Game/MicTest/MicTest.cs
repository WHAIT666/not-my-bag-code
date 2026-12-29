using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NotMyBag.Voice;
using UnityEngine;

namespace NotMyBag.MicTest
{
    /// <summary>
    /// Task 4 of docs/PLANO.md: can the game tell shouts from loud speech on real microphones?
    /// Runs one microphone at a time: quiet, 3 loud phrases, 3 shouts, then 20 of each in random order.
    /// The person sees no level and no result until the end, so they cannot adjust to the detector.
    /// </summary>
    public sealed class MicTest : MonoBehaviour
    {
        private const float QuietSeconds = 2f;
        private const float ReadySeconds = 1.2f;
        private const float SpeakSeconds = 2.5f;
        private const float HeardAboveQuietDb = 8f;
        private const int CalibrationPhrases = 3;

        private static readonly string[] Shouts = { "NÃO É MINHA!", "FOI ELE!", "LARGA ISSO!", "CUIDADO!", "NÃO FUI EU!" };
        private static readonly string[] Phrases =
        {
            "Passa-me a mala, depressa.", "Vi alguém a mexer aí.", "Confia em mim, não é minha.",
            "Quem é que deixou isto aqui?", "Anda cá, que eu mostro-te."
        };

        private enum Page { Pick, Listen, Explain, Prompt, Result, Problem }

        private Page _page = Page.Pick;
        private IVoiceSource _source;
        private ShoutDetector _detector;
        private float[] _frame;
        private MicTestResult _result;
        private List<MicTestResult> _earlier = new List<MicTestResult>();
        private readonly List<string> _levels = new List<string>();

        private string _device;
        private string _title = "", _text = "", _notice = "";
        private Color _color = Color.white;
        private TrialPlan _plan;
        private int _attempt;
        private bool _discordOpen, _go, _paused, _speaking, _automatic;
        private float _heard, _peak;
        private bool _fired;

        /// <summary>The finished test, for the automatic check.</summary>
        public MicTestResult Result => _page == Page.Result ? _result : null;
        public string Problem => _page == Page.Problem ? _text : null;

        /// <summary>Runs the whole test with a synthetic voice, as fast as the PC allows.</summary>
        public IEnumerator RunAutomatic(SyntheticVoice voice, string folder)
        {
            _automatic = true;
            _device = "voz artificial";
            Open(voice);
            yield return Run(folder);
        }

        private void Start() => _earlier = MicTestResult.LoadLatest(MicTestResult.Folder);
        private void OnDestroy() => _source?.Dispose();

        private void Open(IVoiceSource source)
        {
            _source?.Dispose();
            _source = source;
            _detector = new ShoutDetector(source.SampleRate);
            _frame = new float[Mathf.RoundToInt(source.SampleRate * ShoutDetector.FrameSeconds)];
        }

        private void Update()
        {
            if (_page != Page.Listen) return;
            while (_source.TryRead(_frame)) _detector.Process(_frame);
            if (_source.Problem != null) Fail(_source.Problem);
        }

        private IEnumerator Run(string folder)
        {
            _result = new MicTestResult
            {
                device = _device, date = DateTime.Now.ToString("s", CultureInfo.InvariantCulture),
                discordOpen = _discordOpen, sampleRate = _source.SampleRate, loudestPeak = FrameLevels.Silence
            };
            _levels.Clear();
            _notice = "";
            _plan = null;
            _attempt = 0;
            _paused = false;
            _peak = FrameLevels.Silence;

            yield return Explain("Primeiro, silêncio", "Fica calado durante 2 segundos, para medir o barulho da sala.");
            Show("CALADO", "", Color.gray);
            yield return Listen(QuietSeconds, Sound.Quiet);
            if (_page == Page.Problem) yield break;
            _result.quiet = _heard;

            yield return Explain("Agora fala alto, sem gritar", "Como se falasses com alguém na divisão ao lado. São 3 frases.\nFica à distância normal do microfone e não te mexas durante a prova.");
            var speech = new float[CalibrationPhrases];
            for (var i = 0; i < speech.Length; i++)
            {
                yield return Say(false, Phrases[i]);
                if (_page == Page.Problem) yield break;
                speech[i] = _heard;
            }

            yield return Explain("Agora grita", "Como gritarias a jogar, sem magoar a garganta. São 3 gritos.");
            var shouts = new float[CalibrationPhrases];
            for (var i = 0; i < shouts.Length; i++)
            {
                yield return Say(true, Shouts[i]);
                if (_page == Page.Problem) yield break;
                shouts[i] = _heard;
            }

            _result.calibrationSpeech = speech;
            _result.calibrationShouts = shouts;
            var separated = Calibration.TryFindThreshold(speech, shouts, out _result.threshold, out _result.gap);
            if (!separated)
            {
                _result.Save(folder, _levels);
                Fail($"Neste microfone, os teus gritos ficaram quase iguais à fala alta (diferença de {_result.gap:F1} dB, preciso de {Calibration.SmallestGapDb:F0}).\n" +
                     "Baixa o volume do microfone no Windows, desliga o ajuste automático de volume e tenta outra vez.");
                yield break;
            }

            yield return Explain("Começa a prova", $"São {2 * MicTestResult.PerKind} frases, com gritos e falas misturados. Demora cerca de 3 minutos.\n" +
                "Espaço faz pausa. Se te enganares, carrega logo em R e essa frase volta mais tarde.");
            _detector.Threshold = _result.threshold;
            _plan = new TrialPlan(Shouts, Phrases, MicTestResult.PerKind, new System.Random());
            while (_plan.Current != null)
            {
                while (_paused) yield return null;
                yield return Say(_plan.Current.shout, _plan.Current.phrase);
                if (_page == Page.Problem) yield break;
                _plan.Record(_attempt, _heard, _fired);
                if (_plan.Current != null) continue;

                // The last phrase can be repeated too.
                Show("", "Se te enganaste na última, carrega em R.", Color.gray);
                yield return Listen(_automatic ? 0f : 2f, Sound.Quiet);
                if (_page == Page.Problem) yield break;
                _plan.PutBackRepeat();
            }

            _result.trials = _plan.Done;
            _result.discarded = _plan.Discarded;
            _result.loudestPeak = _peak;
            _result.Save(folder, _levels);
            _source.Dispose();
            _source = null;
            _earlier = MicTestResult.LoadLatest(folder);
            _page = Page.Result;
        }

        /// <summary>Asks for one phrase, again and again until something is heard.</summary>
        private IEnumerator Say(bool shout, string phrase)
        {
            while (true)
            {
                var color = shout ? new Color(1f, 0.5f, 0.45f) : new Color(0.55f, 0.8f, 1f);
                Show(shout ? "Prepara-te para GRITAR" : "Prepara-te para FALAR ALTO", phrase, color);
                yield return Listen(ReadySeconds, Sound.Quiet);
                if (_page == Page.Problem) yield break;
                Show(shout ? "GRITA" : "FALA ALTO", phrase, color);
                _attempt++;
                _speaking = true;
                yield return Listen(SpeakSeconds, shout ? Sound.Shout : Sound.LoudSpeech);
                _speaking = false;
                if (_page == Page.Problem) yield break;
                var heard = _heard >= _result.quiet + HeardAboveQuietDb;
                _notice = heard ? "" : "Não te ouvi. Vamos repetir essa.";
                if (heard) yield break;
            }
        }

        /// <summary>Measures for some seconds of sound. Leaves the loudest score in _heard and whether a shout was noticed in _fired.</summary>
        private IEnumerator Listen(float seconds, Sound expected)
        {
            (_source as SyntheticVoice)?.Say(expected);
            _source.SkipToNow();
            _detector.Reset();
            _heard = FrameLevels.Silence;
            _fired = false;
            var left = Mathf.RoundToInt(seconds / ShoutDetector.FrameSeconds);
            while (left > 0)
            {
                while (left > 0 && _source.TryRead(_frame))
                {
                    var l = _detector.Process(_frame);
                    left--;
                    _heard = Mathf.Max(_heard, _detector.Score);
                    _fired |= _detector.Fired;
                    if (expected == Sound.Quiet) continue;
                    _peak = Mathf.Max(_peak, l.Peak);
                    _levels.Add(string.Format(CultureInfo.InvariantCulture, "{0};{1};{2:F1};{3:F1};{4:F1};{5:F1};{6:F1};{7:F1};{8:F1}",
                        _attempt, expected == Sound.Shout ? 1 : 0, l.Total, l.Low, l.Mid, l.High, l.Air, l.Peak, _detector.Score));
                }
                if (_source.Problem != null)
                {
                    Fail(_source.Problem);
                    yield break;
                }
                if (left > 0) yield return null;
            }
        }

        private IEnumerator Explain(string title, string text)
        {
            if (_automatic) yield break;
            Show(title, text, Color.white);
            _page = Page.Explain;
            _go = false;
            while (!_go) yield return null;
        }

        private void Show(string title, string text, Color color)
        {
            _page = Page.Prompt;
            _title = title;
            _text = text;
            _color = color;
        }

        private void Fail(string text)
        {
            _source?.Dispose();
            _source = null;
            _text = text;
            _speaking = false;
            _page = Page.Problem;
        }

        private void OnGUI()
        {
            var scale = Screen.height / 720f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var width = Screen.width / scale;
            // The whole screen changes when it is time to speak, so nobody has to read to follow.
            GUI.color = _page == Page.Prompt && _speaking ? _color : new Color(0.07f, 0.08f, 0.1f);
            GUI.DrawTexture(new Rect(0, 0, width, 720), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var big = new GUIStyle(GUI.skin.label) { fontSize = 60, alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Bold };
            var normal = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            var button = new GUIStyle(GUI.skin.button) { fontSize = 22, wordWrap = true };
            var toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 20 };
            var area = new Rect(width / 2 - 480, 40, 960, 640);

            var key = Event.current.type == EventType.KeyDown ? Event.current.keyCode : KeyCode.None;
            if (key != KeyCode.None) Event.current.Use();

            GUILayout.BeginArea(area);
            switch (_page)
            {
                case Page.Pick: DrawPick(normal, button, toggle); break;
                case Page.Listen: DrawListen(normal, button); break;
                case Page.Explain:
                    GUILayout.Space(120);
                    GUILayout.Label(_title, big);
                    GUILayout.Label(_text, normal);
                    GUILayout.Space(40);
                    if (GUILayout.Button("Continuar (Espaço)", button, GUILayout.Height(60)) || key == KeyCode.Space) _go = true;
                    break;
                case Page.Prompt:
                    if (key == KeyCode.Space && _plan != null) _paused = !_paused;
                    if (key == KeyCode.R) _plan?.AskToRepeat(_speaking);
                    GUILayout.Space(120);
                    GUI.contentColor = _speaking ? Color.black : _color;
                    GUILayout.Label(_title, big);
                    GUILayout.Label(_text, big);
                    GUI.contentColor = _speaking ? Color.black : Color.white;
                    GUILayout.Space(40);
                    GUILayout.Label(_paused ? "PAUSA depois desta. Espaço continua." : _plan?.Repeat != null ? $"Vai voltar a aparecer: {_plan.Repeat.phrase}" : _notice, normal);
                    if (_plan != null) GUILayout.Label($"{_plan.Done.Count} de {2 * MicTestResult.PerKind}", normal);
                    GUI.contentColor = Color.white;
                    break;
                case Page.Result: DrawResult(big, normal, button); break;
                case Page.Problem:
                    GUILayout.Space(160);
                    GUILayout.Label("Não deu", big);
                    GUILayout.Label(_text, normal);
                    GUILayout.Space(40);
                    if (GUILayout.Button("Voltar aos microfones", button, GUILayout.Height(60))) _page = Page.Pick;
                    break;
            }
            GUILayout.EndArea();
        }

        private void DrawPick(GUIStyle normal, GUIStyle button, GUIStyle toggle)
        {
            GUILayout.Label("Prova do microfone", new GUIStyle(normal) { fontSize = 40 });
            GUILayout.Label("O jogo mede só o volume. Nunca guarda som.", normal);
            _discordOpen = GUILayout.Toggle(_discordOpen, "  Tenho o Discord aberto, numa chamada com este microfone", toggle, GUILayout.Height(40));
            GUILayout.Space(10);
            foreach (var device in Microphone.devices)
            {
                var last = _earlier.FirstOrDefault(r => r.device == device);
                var label = last == null ? device : $"{device}\n{Summary(last)}";
                if (!GUILayout.Button(label, button, GUILayout.Height(70))) continue;
                _device = device;
                Open(new MicCapture(device));
                _page = Page.Listen;
            }
            if (Microphone.devices.Length == 0) GUILayout.Label("O Windows não encontra nenhum microfone.", normal);
            GUILayout.Space(10);
            GUILayout.Label(Overall(), normal);
        }

        private void DrawListen(GUIStyle normal, GUIStyle button)
        {
            GUILayout.Space(120);
            GUILayout.Label(_device, normal);
            GUILayout.Label("Fala um pouco. A barra mexe-se?", normal);
            GUILayout.Space(20);
            var bar = GUILayoutUtility.GetRect(960, 40);
            GUI.color = new Color(0.2f, 0.22f, 0.26f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(0.4f, 0.85f, 0.5f);
            bar.width *= Mathf.InverseLerp(-80f, 0f, _detector.Score);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUILayout.Space(40);
            if (GUILayout.Button("Sim, começar", button, GUILayout.Height(60))) StartCoroutine(Run(MicTestResult.Folder));
            GUILayout.Space(10);
            if (GUILayout.Button("Não, escolher outro", button, GUILayout.Height(60)))
            {
                _source.Dispose();
                _source = null;
                _page = Page.Pick;
            }
        }

        private void DrawResult(GUIStyle big, GUIStyle normal, GUIStyle button)
        {
            GUILayout.Space(60);
            GUI.contentColor = _result.Passed ? new Color(0.4f, 0.85f, 0.5f) : new Color(1f, 0.35f, 0.3f);
            GUILayout.Label(_result.Passed ? "Este microfone passou" : "Este microfone não passou", big);
            GUI.contentColor = Color.white;
            GUILayout.Label(_result.device, normal);
            GUILayout.Label($"Gritos apanhados: {_result.ShoutsRight} de {MicTestResult.PerKind}\n" +
                            $"Falas altas que não contaram como grito: {_result.SpeechRight} de {MicTestResult.PerKind}\n" +
                            $"São precisos {MicTestResult.NeededPerMic} em cada.", normal);
            GUILayout.Space(20);
            GUILayout.Label(Overall(), normal);
            GUILayout.Space(30);
            if (GUILayout.Button("Provar outro microfone", button, GUILayout.Height(60))) _page = Page.Pick;
        }

        private static string Summary(MicTestResult r) =>
            $"{(r.Passed ? "passou" : "não passou")}: gritos {r.ShoutsRight}/{MicTestResult.PerKind}, falas {r.SpeechRight}/{MicTestResult.PerKind}";

        private string Overall()
        {
            if (_earlier.Count == 0) return $"Faltam {MicTestResult.MicsWanted} microfones.";
            var all = _earlier.Count * MicTestResult.PerKind;
            var needed = Mathf.CeilToInt(all * MicTestResult.NeededOverall);
            return $"Microfones provados: {_earlier.Count} de {MicTestResult.MicsWanted}. No total, gritos {_earlier.Sum(r => r.ShoutsRight)} de {all} " +
                   $"e falas {_earlier.Sum(r => r.SpeechRight)} de {all}. São precisos {needed} em cada.";
        }
    }
}
