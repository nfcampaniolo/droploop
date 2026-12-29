using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Catena4.Game
{
    /// <summary>Le poche chiamate al sistema: condivisione e vibrazione. In editor la condivisione copia il testo negli appunti.</summary>
    public static class Native
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void C4_ShareText(string text);
        [DllImport("__Internal")] static extern void C4_Haptic(int strength);
#endif

        /// <summary>Ritorna true se si e' aperto il foglio di condivisione, false se il testo e' stato solo copiato.</summary>
        public static bool Share(string text)
        {
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using (var intentClass = new AndroidJavaClass("android.content.Intent"))
                using (var intent = new AndroidJavaObject("android.content.Intent", intentClass.GetStatic<string>("ACTION_SEND")))
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    intent.Call<AndroidJavaObject>("setType", "text/plain").Dispose();
                    intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), text).Dispose();
                    using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, "Condividi"))
                        activity.Call("startActivity", chooser);
                }
                return true;
#elif UNITY_IOS && !UNITY_EDITOR
                C4_ShareText(text);
                return true;
#endif
            }
            catch (Exception e) { Debug.LogWarning("Condivisione: " + e.Message); }
#pragma warning disable CS0162
            GUIUtility.systemCopyBuffer = text;
            return false;
#pragma warning restore CS0162
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject _vibrator;
        static int _sdk;
#endif

        public static void Haptic(int ms, int strength)
        {
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (_vibrator == null)
                {
                    using (var v = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = v.GetStatic<int>("SDK_INT");
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                if (_sdk >= 26)
                    using (var fx = new AndroidJavaClass("android.os.VibrationEffect"))
                    using (var one = fx.CallStatic<AndroidJavaObject>("createOneShot", (long)ms, strength == 0 ? 70 : strength == 1 ? 140 : 255))
                        _vibrator.Call("vibrate", one);
                else _vibrator.Call("vibrate", (long)ms);
#elif UNITY_IOS && !UNITY_EDITOR
                C4_Haptic(strength);
#endif
            }
            catch (Exception e) { Debug.LogWarning("Vibrazione: " + e.Message); }
        }

#if UNITY_ANDROID
        /// <summary>Mai chiamata: la sola presenza di Handheld.Vibrate fa aggiungere a Unity il permesso VIBRATE nel manifest.</summary>
        static void KeepVibratePermission() { Handheld.Vibrate(); }
#endif
    }
}
