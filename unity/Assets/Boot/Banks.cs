using System; using System.IO; using System.Linq;

namespace EnaPort
{
    // The game loads every sound bank whole into memory (225 MB) and passes each through script memory too. Here the banks are files (ena-convert aa),
    // and FMOD reads from them what it needs. tools/stage sends the game's questions here. GPL-3.0-or-later.
    public static class Banks
    {
        static string Dir => Path.Combine(GameStart.Dir, "aa", "banks");
        public static string[] Names(string label)      // fmod_master, fmod_c0, ...; the names keep ".strings", the ending ".bank" is added by FMOD's own script
        {
            var d = Path.Combine(Dir, label); var l = Directory.Exists(d) ? Directory.GetFiles(d, "*.bank").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.Ordinal).ToArray() : new string[0];
            UnityEngine.Debug.Log($"ENA play: sound banks {label}: {l.Length}"); return l;
        }
        public static string Where(string asked)      // FMOD's script asks for <its own folder>/<name>.bank
        {
            var f = Directory.Exists(Dir) ? Directory.GetFiles(Dir, Path.GetFileName(asked), SearchOption.AllDirectories).FirstOrDefault() : null; if (f == null) UnityEngine.Debug.Log("ENA play: FAIL no sound bank " + asked); return f ?? asked;
        }
    }
}
