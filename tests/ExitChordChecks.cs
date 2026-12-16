using System;
using System.Windows.Forms;

namespace Bubliklyuk
{
    internal static class ExitChordChecks
    {
        internal static void Run(Action<bool, string> check)
        {
            Keys[] keys = { Keys.Q, Keys.O, Keys.Z, Keys.M };
            for (int mask = 0; mask < 16; mask++)
            {
                bool active = ExitChord.IsDown(delegate(Keys key)
                {
                    int bit = Array.IndexOf(keys, key);
                    if (bit < 0) throw new Exception("Unexpected key " + key);
                    // Released keys still report a previous tap.
                    return (mask & (1 << bit)) != 0 ? short.MinValue : (short)1;
                });
                check(active == (mask == 15), "QOZM simultaneous key mask " + mask);
            }
            foreach (Keys key in keys)
                check(!ExitChord.IsDown(k => k == key ? (short)-1 : (short)0), "Typing " + key);
        }
    }
}
