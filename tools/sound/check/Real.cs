using System; using System.IO; using System.Collections.Generic; using System.Linq; using System.Runtime.InteropServices; using System.Threading; using FMOD; using FMOD.Studio; using Thread = System.Threading.Thread;

// PC only: the game's staged FMOD wrapper and our bridge against the real Windows library and the game's banks. Output goes into a .wav file, not to the speakers. Usage: Real.exe <folder with banks> <out.wav>. GPL-3.0-or-later.
static class Real
{
    static readonly HashSet<string> heard = new HashSet<string>(); static readonly HashSet<int> threads = new HashSet<int>(); static int calls;
    static RESULT OnEvent(EVENT_CALLBACK_TYPE type, IntPtr ev, IntPtr data) { lock (heard) { calls++; heard.Add(type.ToString()); threads.Add(Thread.CurrentThread.ManagedThreadId); } return RESULT.OK; }
    static void Must(RESULT r, string what) { if (r != RESULT.OK) throw new Exception(what + ": " + r); }
    static int Main(string[] a)
    {
        Must(FMOD.Studio.System.create(out var s), "create"); Must(s.getCoreSystem(out var core), "core"); Must(core.setOutput(OUTPUTTYPE.WAVWRITER), "output"); Must(core.setSoftwareFormat(48000, SPEAKERMODE.STEREO, 0), "format");
        var adv = new FMOD.ADVANCEDSETTINGS { randomSeed = 5 }; Must(core.setAdvancedSettings(ref adv), "advanced"); var wav = Marshal.StringToHGlobalAnsi(a[1]); Must(s.initialize(256, FMOD.Studio.INITFLAGS.DEFERRED_CALLBACKS, FMOD.INITFLAGS.NORMAL, wav), "initialize");
        int loaded = 0; foreach (var f in Directory.GetFiles(a[0], "*", SearchOption.AllDirectories)) { var h = new byte[4]; using (var t = File.OpenRead(f)) t.Read(h, 0, 4); if (h[0] != 'R' || h[1] != 'I' || h[2] != 'F' || h[3] != 'F') continue; Must(s.loadBankFile(f, LOAD_BANK_FLAGS.NORMAL, out var b), "bank " + Path.GetFileName(f)); loaded++; }
        Must(s.getBankList(out var banks), "list"); var events = new List<EventDescription>(); foreach (var b in banks) { if (b.getEventList(out var l) == RESULT.OK) events.AddRange(l); }
        int named = 0, d3 = 0, shots = 0, pars = 0, back = 0; foreach (var e in events) { if (e.getPath(out var p) == RESULT.OK && p.StartsWith("event:/")) named++; if (e.is3D(out var x) == RESULT.OK && x) d3++; if (e.isOneshot(out x) == RESULT.OK && x) shots++; if (p != null && s.lookupID(p, out var id) == RESULT.OK && s.getEventByID(id, out var e2) == RESULT.OK && e2.handle == e.handle) back++; if (e.getParameterDescriptionCount(out int n) == RESULT.OK) for (int i = 0; i < n; i++) if (e.getParameterDescriptionByIndex(i, out var pd) == RESULT.OK && ((string)pd.name).Length > 0) pars++; }
        Console.WriteLine($"{loaded} bank files, {banks.Length} banks, {events.Count} events: {named} with a name, {back} found again by name and id, {d3} in space, {shots} one-shots, {pars} parameters read");
        EVENT_CALLBACK cb = OnEvent; float peak = 0; int played = 0, sounding = 0; Must(s.getBus("bus:/", out var master), "master"); Must(master.lockChannelGroup(), "lock"); s.flushCommands(); Must(master.getChannelGroup(out var g), "group"); Must(g.getDSP(-1, out var dsp), "dsp"); Must(dsp.setMeteringEnabled(false, true), "metering");
        Must(s.setListenerAttributes(0, new ATTRIBUTES_3D { forward = new VECTOR { z = 1 }, up = new VECTOR { y = 1 } }), "listener");
        foreach (var e in events.Take(40))
        {
            if (e.createInstance(out var i) != RESULT.OK) continue; i.set3DAttributes(new ATTRIBUTES_3D { forward = new VECTOR { z = 1 }, up = new VECTOR { y = 1 } }); Must(i.setCallback(cb), "callback"); Must(i.start(), "start"); played++; float here = 0;
            for (int t = 0; t < 12; t++) { Must(s.update(), "update"); Thread.Sleep(20); if (dsp.getMeteringInfo(IntPtr.Zero, out var m) == RESULT.OK) for (int c = 0; c < m.numchannels; c++) here = Math.Max(here, m.peaklevel[c]); }
            if (here > 0.001f) sounding++; peak = Math.Max(peak, here); i.stop(FMOD.Studio.STOP_MODE.IMMEDIATE); i.release();
        }
        for (int t = 0; t < 10; t++) { s.update(); Thread.Sleep(20); }
        Console.WriteLine($"{played} events played, {sounding} gave sound, loudest {peak:0.000}; {calls} callbacks from {threads.Count} threads: {string.Join(", ", heard)}"); Must(s.release(), "release"); GC.KeepAlive(cb); Console.WriteLine($"sound file: {new FileInfo(a[1]).Length} bytes");
        return loaded > 0 && named > 0 && sounding > 0 ? 0 : 1;
    }
}
