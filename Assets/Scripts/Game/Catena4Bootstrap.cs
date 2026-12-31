using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Catena4.Backend;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>
    /// Punto d'ingresso: GameObject vuoto + questo componente + Play. Crea Canvas, EventSystem e camera da codice, carica dati e backend,
    /// poi passa la mano ad App.
    /// </summary>
    public sealed class Catena4Bootstrap : MonoBehaviour
    {
        const int ConnectMs = 2500;   // attesa massima del collegamento all'avvio; oltre si comincia offline e App si collega appena puo'
        public App App { get; private set; }

        async void Start()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.Portrait;

            EnsureEventSystem();
            EnsureCamera();
            Transform canvas = BuildCanvas();
            var background = UiKit.MakePanel(canvas, "Background", UiKit.Bg);
            UiKit.Place(background.rectTransform, 0, 0, 1, 1);
            var root = BuildSafeArea(canvas);
            var save = new SaveStore();
            Loc.Lang = save.Data.lang;
            var label = UiKit.MakeLabel(root, "Status", Loc.T("Loading…"), 44, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.Place(label.rectTransform, 0.08f, 0.3f, 0.92f, 0.7f);

            IBackend backend = CreateBackend();
            try
            {
                var init = backend.InitAsync();                            // senza rete non si resta fermi sul caricamento
                if (await System.Threading.Tasks.Task.WhenAny(init, System.Threading.Tasks.Task.Delay(ConnectMs)) != init) throw new TimeoutException("nessuna risposta");
                await init;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Si comincia offline: " + e.Message);
            }
            if (this == null) return;                                      // uscita da Play durante il collegamento

            var data = JsonUtility.FromJson<CatenaData>(Resources.Load<TextAsset>("catena_data").text);
            var book = Resources.Load<TextAsset>("opening_book");           // voti esatti nell'apertura; si prepara mentre si gioca
            if (book != null) { var bytes = book.bytes; _ = System.Threading.Tasks.Task.Run(() => OpeningBook.Load(bytes)); }
            var perfect = Resources.Load<TextAsset>("perfect_book");
            if (perfect != null) { var bytes = perfect.bytes; _ = System.Threading.Tasks.Task.Run(() => PerfectBook.Load(bytes)); }
            Destroy(label.gameObject);
            App = new App(gameObject, root, save, backend, data.puzzles);
            App.Log("app_open");
            App.Start();
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (Bench.Requested)
            {
                App.Toast("Benchmark running…");
                await Bench.RunAsync(line => Debug.Log("[Bench] " + line));
            }
#endif
        }

        void Update()
        {
            if (App != null) App.Tick();
#if ENABLE_LEGACY_INPUT_MANAGER
            if (App != null && Input.GetKeyDown(KeyCode.Escape)) App.Back();
#elif ENABLE_INPUT_SYSTEM
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (App != null && keys != null && keys.escapeKey.wasPressedThisFrame) App.Back();
#endif
        }

        void OnApplicationPause(bool paused) { if (App == null) return; if (paused) App.Save.Save(); else App.Resume(); }
        void OnDestroy() { if (App != null) App.Dispose(); }

        static RectTransform BuildSafeArea(Transform canvas)
        {
            var rt = UiKit.NewRect("SafeArea", canvas);
            Rect r = Screen.safeArea;
            UiKit.Place(rt, r.xMin / Screen.width, r.yMin / Screen.height, r.xMax / Screen.width, r.yMax / Screen.height);
            return rt;
        }

        static void EnsureCamera()
        {
            if (FindFirstObjectByType<Camera>() == null)
            {
                var cam = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = UiKit.Bg; cam.cullingMask = 0;
            }
            if (FindFirstObjectByType<AudioListener>() == null) new GameObject("AudioListener", typeof(AudioListener));
        }

        /// <summary>Le prove automatiche mettono qui un server finto (Editor/CloudCheck).</summary>
        public static Func<IBackend> TestBackend;

        static IBackend CreateBackend()
        {
            if (TestBackend != null) return TestBackend();
#if CATENA_FIREBASE
            if (Application.isBatchMode) return new OfflineBackend();   // le prove automatiche non toccano il database vero
            return new FirebaseBackend();
#else
            return new OfflineBackend();
#endif
        }

        static Transform BuildCanvas()
        {
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // sempre almeno 1080x1920: telefoni lunghi e tablet
            return go.transform;
        }

        static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }
    }
}
