using System; using System.Runtime.InteropServices;

namespace EnaPort
{
    // Made by tools/sound/calls --bridge: do not edit. FMOD's functions that the game can reach, with plain types, so that compiled code does the passing of arguments.
    // The interpreter would hand over arrays, delegates and "out bool" wrongly. tools/stage --sound sends the game's own declarations here; the hand-made part is in Sound.cs. GPL-3.0-or-later.
    public static partial class SoundNative
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        const string Core = "fmod", Studio = "fmodstudio";      // two libraries there
#else
        const string Core = "fmodstudio", Studio = "fmodstudio";      // on Windows the game brings both in one
#endif
        [DllImport(Studio)] public static extern int FMOD_Studio_Bank_GetBusCount(IntPtr a, ref int b);
        [DllImport(Studio)] public static extern int FMOD_Studio_Bank_GetBusList(IntPtr a, [In, Out] IntPtr[] b, int c, ref int d);
        [DllImport(Studio)] public static extern int FMOD_Studio_Bank_GetSampleLoadingState(IntPtr a, ref int b);
        [DllImport(Studio)] public static extern int FMOD_Studio_Bank_LoadSampleData(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_Bank_Unload(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_Bus_GetChannelGroup(IntPtr a, ref IntPtr b);
        [DllImport(Studio)] public static extern int FMOD_Studio_Bus_GetPath(IntPtr a, IntPtr b, int c, ref int d);
        [DllImport(Studio)] public static extern int FMOD_Studio_Bus_LockChannelGroup(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_Bus_SetMute(IntPtr a, bool b);
        [DllImport(Studio)] public static extern int FMOD_Studio_Bus_SetPaused(IntPtr a, bool b);
        [DllImport(Studio)] public static extern int FMOD_Studio_Bus_SetVolume(IntPtr a, float b);
        [DllImport(Studio)] public static extern int FMOD_Studio_Bus_StopAllEvents(IntPtr a, int b);
        [DllImport(Studio)] public static extern int FMOD_Studio_Bus_UnlockChannelGroup(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_CreateInstance(IntPtr a, ref IntPtr b);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_GetMinMaxDistance(IntPtr a, ref float b, ref float c);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_GetParameterDescriptionByID(IntPtr a, ulong b, IntPtr c);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_GetParameterDescriptionByIndex(IntPtr a, int b, IntPtr c);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_GetParameterDescriptionByName(IntPtr a, byte[] b, IntPtr c);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_GetParameterDescriptionCount(IntPtr a, ref int b);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_GetPath(IntPtr a, IntPtr b, int c, ref int d);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_GetSampleLoadingState(IntPtr a, ref int b);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_Is3D(IntPtr a, ref bool b);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_IsOneshot(IntPtr a, ref bool b);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_IsSnapshot(IntPtr a, ref bool b);
        [DllImport(Studio)] public static extern bool FMOD_Studio_EventDescription_IsValid(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_LoadSampleData(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventDescription_UnloadSampleData(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_GetChannelGroup(IntPtr a, ref IntPtr b);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_GetDescription(IntPtr a, ref IntPtr b);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_GetPaused(IntPtr a, ref bool b);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_GetPlaybackState(IntPtr a, ref int b);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_GetUserData(IntPtr a, ref IntPtr b);
        [DllImport(Studio)] public static extern bool FMOD_Studio_EventInstance_IsValid(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_Release(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_Set3DAttributes(IntPtr a, IntPtr b);
        [DllImport(Studio, EntryPoint = "FMOD_Studio_EventInstance_SetCallback")] static extern int FMOD_Studio_EventInstance_SetCallback_(IntPtr a, IntPtr b, uint c);
        public static int FMOD_Studio_EventInstance_SetCallback(IntPtr a, Delegate b, uint c) => FMOD_Studio_EventInstance_SetCallback_(a, Pointer(b), c);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_SetParameterByID(IntPtr a, ulong b, float c, bool d);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_SetParameterByName(IntPtr a, byte[] b, float c, bool d);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_SetPitch(IntPtr a, float b);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_SetProperty(IntPtr a, int b, float c);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_SetUserData(IntPtr a, IntPtr b);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_SetVolume(IntPtr a, float b);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_Start(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_EventInstance_Stop(IntPtr a, int b);
        [DllImport(Studio)] public static extern int FMOD_Studio_ParseID(byte[] a, IntPtr b);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_Create(ref IntPtr a, uint b);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_FlushCommands(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_FlushSampleLoading(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_GetBankCount(IntPtr a, ref int b);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_GetBankList(IntPtr a, [In, Out] IntPtr[] b, int c, ref int d);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_GetBus(IntPtr a, byte[] b, ref IntPtr c);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_GetCoreSystem(IntPtr a, ref IntPtr b);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_GetCPUUsage(IntPtr a, IntPtr b, IntPtr c);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_GetEventByID(IntPtr a, IntPtr b, ref IntPtr c);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_GetParameterDescriptionByName(IntPtr a, byte[] b, IntPtr c);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_GetSoundInfo(IntPtr a, byte[] b, IntPtr c);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_GetVCA(IntPtr a, byte[] b, ref IntPtr c);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_Initialize(IntPtr a, int b, uint c, uint d, IntPtr e);
        [DllImport(Studio)] public static extern bool FMOD_Studio_System_IsValid(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_LoadBankFile(IntPtr a, byte[] b, uint c, ref IntPtr d);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_LoadBankMemory(IntPtr a, IntPtr b, int c, int d, uint e, ref IntPtr f);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_LookupID(IntPtr a, byte[] b, IntPtr c);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_Release(IntPtr a);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_SetAdvancedSettings(IntPtr a, IntPtr b);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_SetListenerAttributes(IntPtr a, int b, IntPtr c, IntPtr d);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_SetNumListeners(IntPtr a, int b);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_SetParameterByID(IntPtr a, ulong b, float c, bool d);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_SetParameterByName(IntPtr a, byte[] b, float c, bool d);
        [DllImport(Studio)] public static extern int FMOD_Studio_System_Update(IntPtr a);
        [DllImport(Core)] public static extern int FMOD5_ChannelGroup_GetDSP(IntPtr a, int b, ref IntPtr c);
        [DllImport(Core)] public static extern int FMOD5_ChannelGroup_GetNumDSPs(IntPtr a, ref int b);
        [DllImport(Core)] public static extern int FMOD5_DSP_GetInfo(IntPtr a, IntPtr b, ref uint c, ref int d, ref int e, ref int f);
        [DllImport(Core)] public static extern int FMOD5_DSP_GetMeteringEnabled(IntPtr a, ref bool b, ref bool c);
        [DllImport(Core)] public static extern int FMOD5_DSP_SetMeteringEnabled(IntPtr a, bool b, bool c);
        [DllImport(Core)] public static extern int FMOD5_DSP_SetParameterData(IntPtr a, int b, IntPtr c, uint d);
        [DllImport(Core)] public static extern int FMOD5_Memory_GetStats(ref int a, ref int b, bool c);
        [DllImport(Core)] public static extern int FMOD5_Sound_Release(IntPtr a);
        [DllImport(Core)] public static extern int FMOD5_System_CreateSound(IntPtr a, byte[] b, uint c, IntPtr d, ref IntPtr e);
        [DllImport(Core)] public static extern int FMOD5_System_CreateSound(IntPtr a, IntPtr b, uint c, IntPtr d, ref IntPtr e);
        [DllImport(Core)] public static extern int FMOD5_System_Get3DListenerAttributes(IntPtr a, int b, IntPtr c, IntPtr d, IntPtr e, IntPtr f);
        [DllImport(Core)] public static extern int FMOD5_System_GetChannelsPlaying(IntPtr a, ref int b, ref int c);
        [DllImport(Core)] public static extern int FMOD5_System_GetMasterChannelGroup(IntPtr a, ref IntPtr b);
        [DllImport(Core)] public static extern int FMOD5_System_LoadPlugin(IntPtr a, byte[] b, ref uint c, uint d);
        [DllImport(Core)] public static extern int FMOD5_System_MixerResume(IntPtr a);
        [DllImport(Core)] public static extern int FMOD5_System_MixerSuspend(IntPtr a);
        [DllImport(Core)] public static extern int FMOD5_System_SetAdvancedSettings(IntPtr a, IntPtr b);
        [DllImport(Core, EntryPoint = "FMOD5_System_SetCallback")] static extern int FMOD5_System_SetCallback_(IntPtr a, IntPtr b, uint c);
        public static int FMOD5_System_SetCallback(IntPtr a, Delegate b, uint c) => FMOD5_System_SetCallback_(a, Pointer(b), c);
        [DllImport(Core)] public static extern int FMOD5_System_SetDSPBufferSize(IntPtr a, uint b, int c);
        [DllImport(Core)] public static extern int FMOD5_System_SetOutput(IntPtr a, int b);
        [DllImport(Core)] public static extern int FMOD5_System_SetSoftwareChannels(IntPtr a, int b);
        [DllImport(Core)] public static extern int FMOD5_System_SetSoftwareFormat(IntPtr a, int b, int c, int d);
        [DllImport(Core)] public static extern int FMOD5_Thread_SetAttributes(int a, long b, int c, uint d);
    }
}
