using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Catena4.Backend;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>
    /// Punto d'ingresso: GameObject vuoto + questo componente + Play. Crea Canvas ed EventSystem da codice, carica i dati e il backend.
    /// Per ora mostra solo una schermata di prova (problemi caricati, tempo del solutore, un'IA di apertura): l'interfaccia vera
    /// si costruisce seguendo PROMPT_CLAUDE_CODE.md.
    /// </summary>
    public sealed class Catena4Bootstrap : MonoBehaviour
    {
        public static CatenaData Data { get; private set; }

        async void Start()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            EnsureEventSystem();
            Transform canvas = BuildCanvas();
            var background = UiKit.MakePanel(canvas, "Background", UiKit.Bg);
            UiKit.Place(background.rectTransform, 0, 0, 1, 1);
            var label = UiKit.MakeLabel(canvas, "Status", "Caricamento…", 44, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.Place(label.rectTransform, 0.08f, 0.3f, 0.92f, 0.7f);

            var save = new SaveStore();
            IBackend backend = CreateBackend(save);
            try { await backend.InitAsync(); }
            catch (Exception e)
            {
                Debug.LogWarning("Firebase non disponibile, gioco offline: " + e.Message);
                backend = new OfflineBackend(save);
            }

            var asset = Resources.Load<TextAsset>("catena_data");
            Data = JsonUtility.FromJson<CatenaData>(asset.text);

            // prova di fumo: un problema risolto dal solutore e una mossa dell'IA dalla scacchiera vuota, entrambi fuori dal thread principale
            var puzzle = Data.puzzles[0];
            var probe = await Task.Run(() =>
            {
                var an = new Analyzer(); var t0 = DateTime.UtcNow;
                var sc = an.Scores(new Position(State.FromMoves(puzzle.m), puzzle.m.Length, new GameEvent[0]), Piece.Hum, 4, 1000);
                var solveMs = (DateTime.UtcNow - t0).TotalMilliseconds;
                var plan = Progression.Plan(5);
                t0 = DateTime.UtcNow;
                int col = an.AiMove(new Position(new State(), 0, new GameEvent[0]), 0.0, plan.Depth, plan.NodeBudget, new System.Random(1));
                return new[] { (double)(an.LastWasExact ? 1 : 0), solveMs, (DateTime.UtcNow - t0).TotalMilliseconds, col };
            });
            label.text = "Catena 4\n\n" + Data.puzzles.Length + " problemi caricati\nsolutore esatto: " + (int)probe[1] + " ms\nIA di apertura: " + (int)probe[2] + " ms, colonna " + (int)probe[3]
                       + "\n\nL'interfaccia si costruisce con\nPROMPT_CLAUDE_CODE.md";
        }

        static IBackend CreateBackend(SaveStore save)
        {
#if CATENA_FIREBASE
            return new FirebaseBackend();
#else
            return new OfflineBackend(save);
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
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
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
