// PC only: starts the check under Unity's own Mono, outside Unity. GPL-3.0-or-later.
class Host { static int Main() { var r = EnaPort.SoundCheck.Run(); foreach (var l in r) System.Console.WriteLine(l); return r[0].EndsWith(" 0 wrong") ? 0 : 1; } }
