#if CATENA_FIREBASE
using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Catena4.Backend
{
    /// <summary>
    /// La finestra «Accedi con Google» di Android (Credential Manager), chiamata senza file Java. Le librerie sono in Editor/GoogleDependencies.xml.
    /// Si chiede solo il gettone per Firebase: nome e foto non si leggono e non si salvano. Se un giorno si attiva R8 (minify), queste classi vanno conservate.
    /// </summary>
    public static class GoogleSignIn
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        const string Ids = "com.google.android.libraries.identity.googleid.";
        static AndroidJavaObject _cancel;      // vivi finche' la finestra e' aperta
        static Callback _callback; static Executor _executor;

        public static bool Available { get { return true; } }

        /// <summary>Il gettone dell'account scelto; null se il giocatore ha chiuso la finestra.</summary>
        public static async Task<string> TokenAsync()
        {
            var done = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var managers = new AndroidJavaClass("androidx.credentials.CredentialManager"))
            using (var manager = managers.CallStatic<AndroidJavaObject>("create", activity))
            using (var optionBuilder = new AndroidJavaObject(Ids + "GetSignInWithGoogleOption$Builder", WebClientId(activity)))
            using (var option = optionBuilder.Call<AndroidJavaObject>("build"))
            using (var requestBuilder = new AndroidJavaObject("androidx.credentials.GetCredentialRequest$Builder"))
            {
                requestBuilder.Call<AndroidJavaObject>("addCredentialOption", option).Dispose();
                using (var request = requestBuilder.Call<AndroidJavaObject>("build"))
                {
                    _cancel = new AndroidJavaObject("android.os.CancellationSignal"); _callback = new Callback(done); _executor = new Executor();
                    manager.Call("getCredentialAsync", activity, request, _cancel, _executor, _callback);
                }
            }
            try { return await done.Task; }
            finally { _cancel.Dispose(); _cancel = null; _callback = null; _executor = null; }
        }

        /// <summary>L'identificativo web del progetto: il plugin di Firebase lo mette tra le risorse leggendo google-services.json.</summary>
        static string WebClientId(AndroidJavaObject activity)
        {
            using (var res = activity.Call<AndroidJavaObject>("getResources"))
            {
                int id = res.Call<int>("getIdentifier", "default_web_client_id", "string", activity.Call<string>("getPackageName"));
                if (id == 0) throw new Exception("default_web_client_id manca: google-services.json senza accesso Google");
                return res.Call<string>("getString", id);
            }
        }

        sealed class Executor : AndroidJavaProxy
        {
            public Executor() : base("java.util.concurrent.Executor") { }
            [UnityEngine.Scripting.Preserve] public void execute(AndroidJavaObject command) { command.Call("run"); }
        }

        /// <summary>Chiamata da un thread di Android: qui si leggono solo i testi, il resto prosegue sul thread di chi aspetta.</summary>
        sealed class Callback : AndroidJavaProxy
        {
            readonly TaskCompletionSource<string> _done;
            public Callback(TaskCompletionSource<string> done) : base("androidx.credentials.CredentialManagerCallback") { _done = done; }

            [UnityEngine.Scripting.Preserve] public void onResult(AndroidJavaObject response)
            {
                try
                {
                    using (var credential = response.Call<AndroidJavaObject>("getCredential"))
                    using (var data = credential.Call<AndroidJavaObject>("getData"))
                    using (var ids = new AndroidJavaClass(Ids + "GoogleIdTokenCredential"))
                    using (var google = ids.CallStatic<AndroidJavaObject>("createFrom", data))
                        _done.TrySetResult(google.Call<string>("getIdToken"));
                }
                catch (Exception e) { _done.TrySetException(e); }
            }

            [UnityEngine.Scripting.Preserve] public void onError(AndroidJavaObject error)
            {
                try
                {
                    string type = error.Call<string>("getType"), text = error.Call<string>("toString");
                    // anche una configurazione sbagliata (impronta della firma) arriva come annullamento, ma con un codice tra parentesi quadre
                    if (type.EndsWith("TYPE_USER_CANCELED") && !text.Contains("[")) _done.TrySetResult(null);
                    else _done.TrySetException(new Exception("Accesso Google: " + text));
                }
                catch (Exception e) { _done.TrySetException(e); }
            }
        }
#else
        public static bool Available { get { return false; } }
        public static Task<string> TokenAsync() { return Task.FromResult<string>(null); }
#endif
    }
}
#endif
