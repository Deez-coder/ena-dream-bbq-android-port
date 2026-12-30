using System; using System.Linq; using System.Reflection; using System.Runtime.InteropServices;

namespace EnaPort
{
    // Real sound on the phone. FMOD's own library is not ours and is not in this folder. GPL-3.0-or-later.
    public static class Sound
    {
        public static bool StandIn { get; private set; }      // tools/sound/standin instead of FMOD: silent, for tests
        // called by FMOD's script (tools/stage --sound) right before its first native call. What FMOD's script does itself when it is compiled for Android, which the game's was not.
        // It asks for this again for every sound source and listener, so only the first time counts.
        static bool s_Started;
        public static void Start()
        {
            if (s_Started) return; s_Started = true;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var system = new UnityEngine.AndroidJavaClass("java.lang.System")) { system.CallStatic("loadLibrary", "fmod"); system.CallStatic("loadLibrary", "fmodstudio"); }      // this order; Java must load them so that the library can find its Java half
            }
            catch (Exception e) { UnityEngine.Debug.Log("ENA play: FAIL sound library not loaded: " + e.Message); }
#endif
            try { StandIn = SoundNative.EnaStandIn_Version() > 0; } catch (EntryPointNotFoundException) { } catch (DllNotFoundException e) { UnityEngine.Debug.Log("ENA play: FAIL no sound library: " + e.Message); return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!StandIn) try
            {
                using (var player = new UnityEngine.AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var activity = player.GetStatic<UnityEngine.AndroidJavaObject>("currentActivity")) using (var java = new UnityEngine.AndroidJavaClass("org.fmod.FMOD")) java.CallStatic("init", activity);
            }
            catch (Exception e) { UnityEngine.Debug.Log("ENA play: FAIL FMOD's Java part (fmod.jar) did not start: " + e.Message); }
#endif
            UnityEngine.Debug.Log("ENA play: sound library: " + (StandIn ? "our silent stand-in" : "FMOD"));
            if (!StandIn) return;
            var check = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("EnaPort.SoundCheck")).FirstOrDefault(t => t != null);      // tools/sound/check, only in test builds
            if (check != null) try { foreach (var line in (string[])check.GetMethod("Run").Invoke(null, null)) UnityEngine.Debug.Log("ENA sound-check: " + line); } catch (Exception e) { UnityEngine.Debug.Log("ENA sound-check: FAIL " + e); }
        }
    }

    public static partial class SoundNative
    {
        static IntPtr Pointer(Delegate d) => d == null ? IntPtr.Zero : Marshal.GetFunctionPointerForDelegate(d);      // the caller keeps the delegate or its method alive, as with FMOD's own script

        [DllImport(Core)] internal static extern int EnaStandIn_Version();

        // Loudness of a voice. The native form is one block of 66 numbers of 4 bytes: samples, 32 peaks, 32 averages, channels (2 bytes).
        [DllImport(Core, EntryPoint = "FMOD5_DSP_GetMeteringInfo")] static extern int Metering(IntPtr dsp, IntPtr input, [In, Out] int[] output);
        static readonly int[] block = new int[66];
        public static int FMOD5_DSP_GetMeteringInfo(IntPtr dsp, IntPtr input, ref int samples, ref float[] peak, ref float[] rms, ref short channels)
        {
            lock (block)
            {
                Array.Clear(block, 0, 66); int r = Metering(dsp, input, block); samples = block[0]; channels = (short)block[65];
                peak = new float[32]; rms = new float[32]; Buffer.BlockCopy(block, 4, peak, 0, 128); Buffer.BlockCopy(block, 132, rms, 0, 128); return r;
            }
        }
    }
}
