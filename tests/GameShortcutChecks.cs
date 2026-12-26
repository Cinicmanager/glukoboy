using System;
using System.Windows.Forms;
using Command = Bubliklyuk.GameShortcuts.Command;

namespace Bubliklyuk
{
    internal static class GameShortcutChecks
    {
        internal static void Run(Action<bool, string> check)
        {
            Keys[] keys = { Keys.Q, Keys.Z, Keys.P, Keys.M, Keys.OemCloseBrackets, Keys.OemQuestion, Keys.O, Keys.L };
            for (int mask = 0; mask < 256; mask++)
            {
                bool held = false;
                Func<Keys, short> state = delegate(Keys key)
                {
                    int bit = Array.IndexOf(keys, key);
                    if (bit < 0) throw new Exception("Unexpected key " + key);
                    return (mask & (1 << bit)) != 0 ? short.MinValue : (short)1;
                };
                bool exit = (mask & 15) == 15, attack = (mask & 51) == 51;
                bool mixer = (mask & 135) == 135;
                int count = (exit ? 1 : 0) + (attack ? 1 : 0) + (mixer ? 1 : 0);
                Command expected = count != 1 ? Command.None : mixer ? Command.Mixer : exit ? Command.Exit : Command.Attack;
                check(GameShortcuts.Poll(state, ref held) == expected, "Simultaneous key mask " + mask);
                check(GameShortcuts.Poll(state, ref held) == Command.None, "No repeat on hold " + mask);
                check(GameShortcuts.Poll(k => 0, ref held) == Command.None, "Release");
                check(GameShortcuts.Poll(state, ref held) == expected, "Rearmed after release");
            }
            bool down = false;
            foreach (Keys key in keys)
                check(GameShortcuts.Poll(k => k == key ? (short)-1 : (short)0, ref down) == Command.None, "Typing " + key);
            check(GameShortcuts.Poll(k => "QOZM".IndexOf((char)k) >= 0 ? (short)-1 : (short)0, ref down) == Command.None, "Old exit retired");
        }
    }
}
