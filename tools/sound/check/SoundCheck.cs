using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Threading; using FMOD; using FMOD.Studio;

namespace EnaPort
{
    // Calls the game's own FMOD wrapper against tools/sound/standin and compares what arrived on either side. Only for test builds: it is loaded like a DLL of the game, so its code is interpreted on the phone. GPL-3.0-or-later.
    [AttributeUsage(AttributeTargets.Method)] public sealed class MonoPInvokeCallbackAttribute : Attribute { public MonoPInvokeCallbackAttribute(Type t) { } }
    public static class SoundCheck
    {
        // straight native calls out of interpreted code, plain numbers only. "fmodstudio" also answers for functions of libfmod.so, which it needs.
        [DllImport("fmodstudio")] static extern int EnaStandIn_Last(IntPtr text, int n);
        [DllImport("fmodstudio")] static extern int EnaStandIn_Voice(IntPtr ev, int wait);
        [DllImport("fmodstudio")] static extern int EnaStandIn_Music(IntPtr ev);
        [DllImport("fmodstudio")] static extern int EnaStandIn_FireSystem();
        [DllImport("fmodstudio")] static extern int EnaStandIn_Thread();
        [DllImport("fmodstudio", EntryPoint = "FMOD_Studio_EventInstance_GetPaused")] static extern int RawPaused(IntPtr ev, out bool paused);
        [StructLayout(LayoutKind.Sequential)] struct Guarded { public bool Value; public byte A, B, C; }

        static readonly List<string> bad = new List<string>(); static int good;
        static void Is(string what, object got, object want) { if (Equals(got, want)) good++; else bad.Add("FAIL " + what + ": got " + got + ", wanted " + want); }
        static string Last() { var p = Marshal.AllocHGlobal(1024); EnaStandIn_Last(p, 1024); var s = StandardText(p); Marshal.FreeHGlobal(p); return s; }
        static string StandardText(IntPtr p) { int n = 0; while (Marshal.ReadByte(p, n) != 0) n++; var b = new byte[n]; Marshal.Copy(p, b, 0, n); return System.Text.Encoding.UTF8.GetString(b); }
        static void Sent(RESULT r, string start, string rest) { Is(start + " result", r, RESULT.OK); var l = Last(); Is(start, l.StartsWith(start + " ") && l.EndsWith(rest) ? "" : l, ""); }

        static readonly List<string> heard = new List<string>(); static int voiceThread;
        [MonoPInvokeCallback(typeof(EVENT_CALLBACK))] static RESULT OnEvent(EVENT_CALLBACK_TYPE type, IntPtr ev, IntPtr data)
        {
            try
            {
                if (type == EVENT_CALLBACK_TYPE.TIMELINE_BEAT) { var b = (TIMELINE_BEAT_PROPERTIES)Marshal.PtrToStructure(data, typeof(TIMELINE_BEAT_PROPERTIES)); lock (heard) heard.Add($"beat {b.bar} {b.beat} {b.position} {b.tempo == 120.5f} {b.timesignatureupper} {b.timesignaturelower}"); }
                else if (type == EVENT_CALLBACK_TYPE.TIMELINE_MARKER) { var m = (TIMELINE_MARKER_PROPERTIES)Marshal.PtrToStructure(data, typeof(TIMELINE_MARKER_PROPERTIES)); lock (heard) heard.Add("marker " + (string)m.name + " " + m.position); }
                else if (type == EVENT_CALLBACK_TYPE.CREATE_PROGRAMMER_SOUND)
                {
                    voiceThread = EnaStandIn_Thread(); new EventInstance(ev).getUserData(out var user); var key = GCHandle.FromIntPtr(user).Target as string;
                    var p = (PROGRAMMER_SOUND_PROPERTIES)Marshal.PtrToStructure(data, typeof(PROGRAMMER_SOUND_PROPERTIES)); var info = default(SOUND_INFO); var r = studio.getSoundInfo(key, out info); var r2 = core.createSound(info.name_or_data, info.mode, ref info.exinfo, out var sound);
                    lock (heard) heard.Add($"voice {key} {(string)p.name} {p.subsoundIndex} {r} {r2} {info.subsoundindex} {info.exinfo.length}"); p.sound = sound.handle; p.subsoundIndex = info.subsoundindex; Marshal.StructureToPtr(p, data, false);
                    for (int i = 0; i < 200; i++) { var waste = new byte[1000]; waste[i] = 1; } GC.Collect();      // memory work on a foreign thread
                }
                else if (type == EVENT_CALLBACK_TYPE.DESTROY_PROGRAMMER_SOUND) { var p = (PROGRAMMER_SOUND_PROPERTIES)Marshal.PtrToStructure(data, typeof(PROGRAMMER_SOUND_PROPERTIES)); new Sound(p.sound).release(); lock (heard) heard.Add("gone " + (p.sound != IntPtr.Zero) + " " + p.subsoundIndex); }
                else lock (heard) heard.Add(type.ToString());
            }
            catch (Exception e) { lock (heard) heard.Add("exception " + e); }
            return RESULT.ERR_NEEDS3D;      // an answer that can be recognised
        }
        [MonoPInvokeCallback(typeof(FMOD.SYSTEM_CALLBACK))] static RESULT OnSystem(IntPtr system, FMOD.SYSTEM_CALLBACK_TYPE type, IntPtr a, IntPtr b, IntPtr user)
        {
            var e = (ERRORCALLBACK_INFO)Marshal.PtrToStructure(a, typeof(ERRORCALLBACK_INFO)); lock (heard) heard.Add($"error {(long)system:x} {(uint)type} {(int)e.result} {(int)e.instancetype} {(long)e.instance:x} {(string)e.functionname}({(string)e.functionparams}) {(long)b} {(long)user:x}"); return RESULT.ERR_FORMAT;
        }
        static FMOD.Studio.System studio; static FMOD.System core;

        public static string[] Run()
        {
            bad.Clear(); heard.Clear(); good = 0;
            // set-up, as the game does it
            Is("create", FMOD.Studio.System.create(out studio), RESULT.OK); Is("create version", Last(), "Create " + VERSION.number.ToString("x")); Is("valid", studio.isValid(), true); Is("not valid", default(FMOD.Studio.System).isValid(), false);
            Is("core", studio.getCoreSystem(out core), RESULT.OK); Is("core handle", core.hasHandle(), true);
            Sent(core.setOutput(OUTPUTTYPE.NOSOUND), "SetOutput", " " + (int)OUTPUTTYPE.NOSOUND); Sent(core.setSoftwareFormat(48000, SPEAKERMODE.STEREO, 0), "SetSoftwareFormat", " 48000 3 0"); Sent(core.setSoftwareChannels(256), "SetSoftwareChannels", " 256"); Sent(core.setDSPBufferSize(1024, 4), "SetDSPBufferSize", " 1024 4");
            var adv = new FMOD.ADVANCEDSETTINGS { maxVorbisCodecs = 32, maxFADPCMCodecs = 7, vol0virtualvol = 0.5f, profilePort = 9264, randomSeed = 4000000000, maxOpusCodecs = 3 }; Sent(core.setAdvancedSettings(ref adv), "SetAdvanced", "size=104 vorbis=32 fadpcm=7 vol0=0.5 port=9264 seed=4000000000 opus=3");
            Sent(studio.setAdvancedSettings(new FMOD.Studio.ADVANCEDSETTINGS { idlesampledatapoolsize = 99 }, "schlüssel"), "Studio_SetAdvanced", "size=32 idle=99 key=\"schlüssel\"");
            Sent(studio.initialize(256, FMOD.Studio.INITFLAGS.DEFERRED_CALLBACKS, FMOD.INITFLAGS.NORMAL, IntPtr.Zero), "Initialize", " 256 " + (uint)FMOD.Studio.INITFLAGS.DEFERRED_CALLBACKS + " 0 " + Zero());
            // text both ways, and text longer than usual
            Sent(studio.getBus("bus:/Müsik/日本", out var bus), "GetBus", "\"bus:/Müsik/日本\""); Sent(bus.setMute(true), "Bus_SetMute", " 1"); Sent(bus.setPaused(false), "Bus_SetPaused", " 0"); Sent(bus.setVolume(0.25f), "Bus_SetVolume", " 0.25"); Is("bus path", bus.getPath(out var path) + path, "OKbus:/stand-in");
            var longName = new string('x', 600); Sent(studio.getVCA(longName, out var vca), "GetVCA", longName + "\""); Is("no text", studio.getBus(null, out bus), RESULT.OK);
            var missing = studio.loadBankFile("/no/such.bank", LOAD_BANK_FLAGS.NORMAL, out var bank); Is("bank path", Last().EndsWith("\"/no/such.bank\" 0"), true); Is("bank answer", (int)missing, 18);
            Sent(studio.loadBankMemory(new byte[] { 5, 6, 7 }, LOAD_BANK_FLAGS.NORMAL, out bank), "LoadBankMemory", " 3 0 0 first=5 last=7");
            Sent(core.loadPlugin("resonance", out var plugin, 4), "LoadPlugin", "\"resonance\" 4"); Is("plugin", plugin, 77u);
            // numbers of 16 bytes, structs, lists
            Is("id", Util.parseID("{x}", out var id) + " " + (uint)id.Data1 + " " + (uint)id.Data2, "OK 2712847316 860098850"); Sent(studio.getEventByID(id, out var desc), "GetEventByID", "a1b2c3d4-1122-3344-01..08"); Is("lookup", studio.lookupID("event:/a", out var id2) == RESULT.OK && id2.Equals(id), true);
            Is("banks", studio.getBankList(out var banks) + " " + banks.Length + " " + (long)banks[1].handle, "OK 2 " + 0xBA01); Is("buses", banks[0].getBusList(out var buses) + " " + buses.Length + " " + (long)buses[1].handle, "OK 2 " + 0xB001);
            Is("parameter", desc.getParameterDescriptionByName("p", out var pd) + " " + (string)pd.name + " " + (pd.minimum == -1.5f) + (pd.maximum == 9.5f) + (pd.defaultvalue == 2.25f) + (int)pd.type + (uint)pd.flags + " " + pd.id.data1 + " " + pd.id.data2 + " " + pd.guid.Equals(id), "OK Stand-in parameter TrueTrueTrue35 286331153 572662306 True");
            Sent(desc.getParameterDescriptionByID(pd.id, out pd), "ParamByID", " 286331153,572662306");
            // yes and no, with neighbours that must stay as they are
            Is("3d", desc.is3D(out var yes) + " " + yes, "OK True"); Is("snapshot", desc.isSnapshot(out yes) + " " + yes, "OK False"); Is("oneshot", desc.isOneshot(out yes) + " " + yes, "OK True"); Is("distance", desc.getMinMaxDistance(out var min, out var max) + " " + (min == 1.5f) + (max == 40.25f), "OK TrueTrue");
            Is("event path", desc.getPath(out path) + path, "OKevent:/Stand-in/Müsik"); Is("loading", desc.getSampleLoadingState(out var load) + " " + load, "OK LOADED");
            desc.createInstance(out var ev); Is("event", ev.isValid(), true); Is("event back", ev.getDescription(out var desc2) == RESULT.OK && desc2.handle == desc.handle, true);
            var g = new Guarded { A = 0xEE, B = 0xEE, C = 0xEE }; Is("paused", ev.getPaused(out g.Value) + " " + g.Value + " " + g.A + g.B + g.C, "OK True 238238238");
            Sent(ev.setParameterByID(pd.id, 0.75f, true), "SetParamByID", " 286331153,572662306 0.75 1"); Sent(ev.setParameterByName("Größe", -2.5f), "SetParamByName", "\"Größe\" -2.5 0"); Sent(studio.setParameterByName("Global", 3f, true), "System_SetParamByName", "\"Global\" 3 1"); Sent(studio.setParameterByID(pd.id, 1f), "System_SetParamByID", " 286331153,572662306 1 0");
            var at = new ATTRIBUTES_3D { position = V(1, 2, 3), velocity = V(4, 5, 6), forward = V(7, 8, 9), up = V(10, 11, 12.5f) }; Sent(ev.set3DAttributes(at), "Set3D", " 1,2,3 4,5,6 7,8,9 10,11,12.5"); Sent(studio.setListenerAttributes(1, at), "SetListener", " 1 1,2,3 4,5,6 7,8,9 10,11,12.5 none"); Sent(studio.setListenerAttributes(0, at, V(-1, -2, -3)), "SetListener", " 0 1,2,3 4,5,6 7,8,9 10,11,12.5 -1,-2,-3");
            Is("listener", core.get3DListenerAttributes(0, out var a, out var b, out var c, out var d) + $" {a.x}{a.y}{a.z} {b.x} {c.y} {d.z}", "OK 123 4 8 12");
            Sent(ev.setProperty(EVENT_PROPERTY.MAXIMUM_DISTANCE, 12.5f), "SetProperty", " " + (int)EVENT_PROPERTY.MAXIMUM_DISTANCE + " 12.5"); Sent(ev.setPitch(1.5f), "SetPitch", " 1.5"); Is("position", ev.getTimelinePosition(out var pos) + " " + pos, "OK 4321"); Is("state", ev.getPlaybackState(out var state) + " " + state, "OK STOPPED");
            Is("cpu", studio.getCPUUsage(out var cu, out var cc) + " " + (cu.update == 1.25f) + (cc.dsp == 0.5f) + (cc.convolution2 == 5.5f), "OK TrueTrueTrue"); Is("channels", core.getChannelsPlaying(out var n, out var real) + " " + n + " " + real, "OK 9 7"); Is("memory", Memory.GetStats(out var cur, out var top) + " " + (cur >> 20) + " " + (top >> 20), "OK 11 22");
            // the loudness of a voice: the one struct with arrays inside
            ev.getChannelGroup(out var group); group.getDSP(-1, out var dsp); Is("metering on", dsp.getMeteringEnabled(out var on1, out var on2) + " " + on1 + on2, "OK FalseTrue"); Sent(dsp.setMeteringEnabled(on1, true), "SetMeteringEnabled", " 0 1");
            Is("metering", dsp.getMeteringInfo(IntPtr.Zero, out var level) + $" {level.numsamples} {level.numchannels} {level.peaklevel.Length} {level.peaklevel[2] * 1000:0.##} {level.rmslevel[31] * 1000:0.##}", "OK 512 2 32 1 " + (7.75f).ToString("0.##")); Is("dsp", dsp.getInfo(out var dn, out var ver, out var ch, out var w, out var h) + " " + dn + " " + ver + " " + ch + w + h, "OK stand-in dsp 66051 234"); Sent(dsp.setParameterData(1, new byte[] { 9, 8, 7 }), "SetParameterData", " 1 3 first=9 last=7");
            // sounds; the first form asks for the size of the big struct
            Sent(core.createSound("a.wav", MODE.NONBLOCKING, out var snd), "CreateSound", "\"a.wav\" 65536 size=224 length=0 seektype=0 threadid=0"); Is("sound", snd.hasHandle(), true); Is("sound info", studio.getSoundInfo("key", out var si) + " " + si.exinfo.length + " " + si.subsoundindex + " " + (uint)si.exinfo.initialseekpostype + " " + si.exinfo.nonblockthreadid, "OK 5555 12 6 88");
            // the library calls us: from this thread, and from a thread of its own
            ev.setCallback(OnEvent, EVENT_CALLBACK_TYPE.TIMELINE_MARKER | EVENT_CALLBACK_TYPE.TIMELINE_BEAT); Is("callback mask", Last().EndsWith(" set " + (uint)(EVENT_CALLBACK_TYPE.TIMELINE_MARKER | EVENT_CALLBACK_TYPE.TIMELINE_BEAT)), true); Is("music", EnaStandIn_Music(ev.handle), (int)RESULT.ERR_NEEDS3D); Hear("beat 1 2 3456 True 4 8; marker Stand-in märker 789");
            var key2 = GCHandle.Alloc("line_01"); ev.setUserData(GCHandle.ToIntPtr(key2)); ev.setCallback(OnEvent);
            for (int i = 0; i < 20; i++) { EnaStandIn_Voice(ev.handle, 1); int na = (int)RESULT.ERR_NEEDS3D; Is("voice " + i, Last().StartsWith($"Voice results={na},{na},{na} sound=1 sub=12 "), true); Hear("voice line_01 stand-in voice -7 OK OK 12 5555; gone True 12; DESTROYED"); } Is("other thread", voiceThread != 0 && voiceThread != EnaStandIn_Thread(), true); key2.Free();
            core.setCallback(OnSystem, FMOD.SYSTEM_CALLBACK_TYPE.ERROR); Is("error callback", EnaStandIn_FireSystem(), (int)RESULT.ERR_FORMAT); Hear("error 77 128 30 4 1234 Stand::in(1, 2) 0 55"); Sent(core.setCallback(null, 0), "System_SetCallback", " none 0");
            // for information: the same yes/no question asked straight from here. A runtime that passes "out bool" as it is overwrites the three neighbours.
            var raw = new Guarded { A = 0xEE, B = 0xEE, C = 0xEE }; RawPaused(ev.handle, out raw.Value); var note = "straight call with a yes/no answer: neighbours " + (raw.A + raw.B + raw.C == 3 * 0xEE ? "kept" : "OVERWRITTEN (why the bridge is needed)") + ", Marshal.SizeOf(CREATESOUNDEXINFO) = " + Marshal.SizeOf(typeof(CREATESOUNDEXINFO)) + " (right: 224)";
            // cost
            var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 10000; i++) ev.set3DAttributes(at); double us3d = sw.Elapsed.TotalMilliseconds / 10; sw.Restart(); for (int i = 0; i < 10000; i++) ev.isValid(); double usv = sw.Elapsed.TotalMilliseconds / 10; sw.Restart(); for (int i = 0; i < 2000; i++) ev.setParameterByName("Volume", 1f); double usn = sw.Elapsed.TotalMilliseconds / 2;
            studio.release(); bad.Insert(0, $"{good} right, {bad.Count} wrong"); bad.Add(note); bad.Add($"cost of one call, stand-in included: set3DAttributes {us3d:0.00} us, isValid {usv:0.00} us, setParameterByName {usn:0.00} us"); return bad.ToArray();
        }
        static VECTOR V(float x, float y, float z) => new VECTOR { x = x, y = y, z = z };
        static string Zero() => Environment.OSVersion.Platform == PlatformID.Win32NT ? "0000000000000000" : "0x0";      // how C writes an empty pointer
        static void Hear(string want) { string got; lock (heard) { got = string.Join("; ", heard); heard.Clear(); } Is("heard", got, want); }
    }
}
