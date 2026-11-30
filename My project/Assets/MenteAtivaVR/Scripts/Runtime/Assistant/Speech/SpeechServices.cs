using System;
using UnityEngine;

namespace MenteAtiva.Speech
{
    /// <summary>Motor de síntese de voz.</summary>
    public interface ISpeechSynthesizer
    {
        bool IsReady { get; }
        bool IsSpeaking { get; }
        void Speak(string text, float rate);
        void Stop();
        void Shutdown();
    }

    /// <summary>Motor de reconhecimento de voz (opcional). Nunca grava nem guarda áudio.</summary>
    public interface ISpeechRecognizerService
    {
        bool IsAvailable { get; }
        bool IsListening { get; }
        void StartListening(Action<string> onResult, Action<string> onError);
        void StopListening();
        void Shutdown();
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>
    /// Text-to-Speech nativo do Android (android.speech.tts.TextToSpeech), com locale pt-PT.
    /// Funciona offline se o dispositivo tiver um motor TTS com voz portuguesa instalada.
    /// No Meta Quest pode não existir motor TTS: nesse caso IsReady fica falso e o jogo
    /// usa clips de áudio pré-gravados ou apenas legendas.
    /// </summary>
    public class AndroidTextToSpeech : ISpeechSynthesizer
    {
        private const int Success = 0;
        private AndroidJavaObject _tts;
        private volatile bool _initDone;
        private volatile bool _initOk;
        private bool _languageSet;
        private int _utterance;

        private class InitListener : AndroidJavaProxy
        {
            private readonly AndroidTextToSpeech _owner;
            public InitListener(AndroidTextToSpeech owner) : base("android.speech.tts.TextToSpeech$OnInitListener") { _owner = owner; }
            // chamado pelo Android (thread própria)
            public void onInit(int status) { _owner._initOk = status == Success; _owner._initDone = true; }
        }

        public AndroidTextToSpeech()
        {
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                    _tts = new AndroidJavaObject("android.speech.tts.TextToSpeech", activity, new InitListener(this));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MenteAtiva] TTS Android indisponível: {e.Message}");
                _initDone = true;
                _initOk = false;
            }
        }

        public bool IsReady
        {
            get
            {
                if (!_initDone || !_initOk || _tts == null) return false;
                if (!_languageSet)
                {
                    _languageSet = true;
                    try
                    {
                        using (var locale = new AndroidJavaObject("java.util.Locale", "pt", "PT"))
                        {
                            int r = _tts.Call<int>("setLanguage", locale);
                            // LANG_MISSING_DATA = -1, LANG_NOT_SUPPORTED = -2
                            if (r < 0)
                            {
                                Debug.LogWarning("[MenteAtiva] Voz pt-PT não instalada no motor TTS.");
                                _initOk = false;
                            }
                        }
                    }
                    catch (Exception e) { Debug.LogWarning(e.Message); _initOk = false; }
                }
                return _initOk;
            }
        }

        public bool IsSpeaking
        {
            get
            {
                try { return _tts != null && _tts.Call<bool>("isSpeaking"); }
                catch { return false; }
            }
        }

        public void Speak(string text, float rate)
        {
            if (!IsReady) return;
            try
            {
                _tts.Call<int>("setSpeechRate", rate);
                using (var bundle = new AndroidJavaObject("android.os.Bundle"))
                {
                    _tts.Call<int>("speak", text, 0 /* QUEUE_FLUSH */, bundle, "zeh" + (_utterance++));
                }
            }
            catch (Exception e) { Debug.LogWarning($"[MenteAtiva] Falha no TTS: {e.Message}"); }
        }

        public void Stop()
        {
            try { _tts?.Call<int>("stop"); } catch { }
        }

        public void Shutdown()
        {
            try { _tts?.Call("shutdown"); _tts?.Dispose(); } catch { }
            _tts = null;
        }
    }

    /// <summary>
    /// Reconhecimento de voz do Android (android.speech.SpeechRecognizer), pt-PT.
    /// Requer permissão de microfone. Nem todos os dispositivos (incluindo o Quest) têm
    /// um serviço de reconhecimento instalado: IsAvailable indica-o.
    /// </summary>
    public class AndroidSpeechRecognizer : ISpeechRecognizerService
    {
        private AndroidJavaObject _activity;
        private AndroidJavaObject _recognizer;
        private Action<string> _onResult;
        private Action<string> _onError;
        private volatile string _pendingResult;
        private volatile string _pendingError;
        private bool _available;

        private class Listener : AndroidJavaProxy
        {
            private readonly AndroidSpeechRecognizer _o;
            public Listener(AndroidSpeechRecognizer o) : base("android.speech.RecognitionListener") { _o = o; }
            public void onReadyForSpeech(AndroidJavaObject p) { }
            public void onBeginningOfSpeech() { }
            public void onRmsChanged(float v) { }
            public void onBufferReceived(AndroidJavaObject b) { }
            public void onEndOfSpeech() { }
            public void onError(int error) { _o._pendingError = "erro " + error; _o.IsListening = false; }
            public void onPartialResults(AndroidJavaObject b) { }
            public void onEvent(int t, AndroidJavaObject b) { }
            public void onResults(AndroidJavaObject bundle)
            {
                string text = null;
                try
                {
                    using (var list = bundle.Call<AndroidJavaObject>("getStringArrayList", "results_recognition"))
                    {
                        if (list != null && list.Call<int>("size") > 0) text = list.Call<string>("get", 0);
                    }
                }
                catch (Exception e) { _o._pendingError = e.Message; }
                if (text != null) _o._pendingResult = text; else if (_o._pendingError == null) _o._pendingError = "sem resultado";
                _o.IsListening = false;
            }
        }

        public AndroidSpeechRecognizer()
        {
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    _activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using (var sr = new AndroidJavaClass("android.speech.SpeechRecognizer"))
                    _available = sr.CallStatic<bool>("isRecognitionAvailable", _activity);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MenteAtiva] Reconhecimento de voz indisponível: {e.Message}");
                _available = false;
            }
        }

        public bool IsAvailable => _available && Microphone.devices.Length > 0;
        public bool IsListening { get; private set; }

        public void StartListening(Action<string> onResult, Action<string> onError)
        {
            if (!IsAvailable) { onError?.Invoke("indisponível"); return; }
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                onError?.Invoke("sem permissão");
                return;
            }
            _onResult = onResult;
            _onError = onError;
            _pendingResult = null;
            _pendingError = null;
            IsListening = true;
            _activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                try
                {
                    if (_recognizer == null)
                    {
                        using (var sr = new AndroidJavaClass("android.speech.SpeechRecognizer"))
                            _recognizer = sr.CallStatic<AndroidJavaObject>("createSpeechRecognizer", _activity);
                        _recognizer.Call("setRecognitionListener", new Listener(this));
                    }
                    using (var intent = new AndroidJavaObject("android.content.Intent", "android.speech.action.RECOGNIZE_SPEECH"))
                    {
                        intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE_MODEL", "free_form");
                        intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE", "pt-PT");
                        intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.MAX_RESULTS", 1);
                        _recognizer.Call("startListening", intent);
                    }
                }
                catch (Exception e) { _pendingError = e.Message; IsListening = false; }
            }));
        }

        /// <summary>Deve ser chamado no Update (entrega resultados na thread principal).</summary>
        public void Poll()
        {
            if (_pendingResult != null) { var r = _pendingResult; _pendingResult = null; _onResult?.Invoke(r); }
            if (_pendingError != null) { var e = _pendingError; _pendingError = null; _onError?.Invoke(e); }
        }

        public void StopListening()
        {
            IsListening = false;
            if (_recognizer == null) return;
            _activity.Call("runOnUiThread", new AndroidJavaRunnable(() => { try { _recognizer.Call("stopListening"); } catch { } }));
        }

        public void Shutdown()
        {
            if (_recognizer == null) return;
            var rec = _recognizer;
            _recognizer = null;
            _activity.Call("runOnUiThread", new AndroidJavaRunnable(() => { try { rec.Call("destroy"); } catch { } }));
        }
    }
#endif

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    /// <summary>Ditado do Windows (apenas para testar no Editor/PC). Usa o idioma do sistema.</summary>
    public class WindowsDictationRecognizer : ISpeechRecognizerService
    {
        private UnityEngine.Windows.Speech.DictationRecognizer _dictation;
        private Action<string> _onResult;
        private Action<string> _onError;

        public bool IsAvailable => UnityEngine.Windows.Speech.PhraseRecognitionSystem.isSupported && Microphone.devices.Length > 0;
        public bool IsListening { get; private set; }

        public void StartListening(Action<string> onResult, Action<string> onError)
        {
            if (!IsAvailable) { onError?.Invoke("indisponível"); return; }
            _onResult = onResult;
            _onError = onError;
            try
            {
                if (_dictation == null)
                {
                    _dictation = new UnityEngine.Windows.Speech.DictationRecognizer();
                    _dictation.DictationResult += (text, conf) => { IsListening = false; _dictation.Stop(); _onResult?.Invoke(text); };
                    _dictation.DictationError += (err, hr) => { IsListening = false; _onError?.Invoke(err); };
                    _dictation.DictationComplete += cause =>
                    {
                        if (IsListening && cause != UnityEngine.Windows.Speech.DictationCompletionCause.Complete)
                            _onError?.Invoke(cause.ToString());
                        IsListening = false;
                    };
                }
                _dictation.Start();
                IsListening = true;
            }
            catch (Exception e) { IsListening = false; onError?.Invoke(e.Message); }
        }

        public void StopListening()
        {
            IsListening = false;
            try { if (_dictation != null && _dictation.Status == UnityEngine.Windows.Speech.SpeechSystemStatus.Running) _dictation.Stop(); } catch { }
        }

        public void Shutdown()
        {
            StopListening();
            _dictation?.Dispose();
            _dictation = null;
        }
    }
#endif
}
