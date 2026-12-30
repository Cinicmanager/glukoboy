using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

namespace Bubliklyuk
{
    // One introductory boss, then one per ten wins. Closing or suspending an
    // unfinished round doesn't spend a turn or lose the encounter.
    internal sealed class MissionProgress
    {
        private readonly string path;
        // 240 ten-win blocks have exactly 720 vaults (10 x 9 x 8 codes).
        private const int Cycle = 2400;
        private int wins;
        private int turn { get { return wins % 10; } }
        internal int SafeIndex { get { return Safe ? wins / 10 * 3 + turn / 3 : -1; } }
        internal bool Boss { get { return turn == 0; } }
        internal bool Safe { get { return Boss || turn == 3 || turn == 6; } }

        internal MissionProgress(string path)
        {
            this.path = path;
            try
            {
                int value;
                if (File.Exists(path) && new FileInfo(path).Length < 64 &&
                    Int32.TryParse(File.ReadAllText(path), out value) && value >= 0 && value < Cycle)
                    wins = value;
            }
            catch (Exception ex) { Diag.Log("MissionProgress.Load", ex); }
        }

        internal void Win()
        {
            wins = (wins + 1) % Cycle;
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, wins.ToString(), Encoding.ASCII);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            catch (Exception ex)
            {
                Diag.Log("MissionProgress.Save", ex);
                try { File.Delete(temp); } catch (Exception e) { Diag.Log("MissionProgress.Cleanup", e); }
            }
        }
    }

    internal static class SafePuzzle
    {
        internal static readonly string[] Words = {
            "ноль", "один", "два", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять"
        };
        private static readonly int[] order = ShuffleCodes();
        private static int[] ShuffleCodes()
        {
            // Fixed shuffle so the saved position also works after a restart.
            var shuffle = new Random(7331);
            int[] codes = new int[720];
            for (int i = 0; i < codes.Length; i++)
            {
                int j = shuffle.Next(i + 1);
                codes[i] = codes[j];
                codes[j] = i;
            }
            return codes;
        }

        internal static Exercise Create(Random random, int position)
        {
            var digits = new List<int> { 0,1,2,3,4,5,6,7,8,9 };
            int rank = order[position];
            string code = "";
            string[] hints = { "В начале ", "В середине ", "В конце " };
            for (int i = 0; i < hints.Length; i++)
            {
                int index = rank % digits.Count;
                rank /= digits.Count;
                code += (char)('0' + digits[index]);
                hints[i] += Words[digits[index]] + ".";
                digits.RemoveAt(index);
            }
            // Reading the clues in screen order should never be enough.
            int swap = random.Next(2);
            string tmp = hints[swap]; hints[swap] = hints[swap + 1]; hints[swap + 1] = tmp;
            return new Exercise("safe", "Открой сейф", String.Join(" ", hints), code, false, "");
        }
    }
}
