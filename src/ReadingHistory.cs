using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Bubliklyuk
{
    internal sealed class ReadingHistory
    {
        private sealed class Cycle
        {
            internal readonly string[] Cards;
            internal readonly List<string> Seen = new List<string>();
            internal int Used;
            internal Cycle(string[] cards) { Cards = cards; }
        }

        private readonly Dictionary<string, Cycle> cycles = new Dictionary<string, Cycle>();
        private readonly Random random;
        private readonly string path;

        internal ReadingHistory(Random random, string path, Dictionary<string, string[]> cards)
        {
            this.random = random;
            this.path = path;
            foreach (var pair in cards) cycles.Add(pair.Key, new Cycle(pair.Value));
            if (path == null) return;
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length > 32768) return;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string[] parts = line.Split('|');
                    Cycle cycle;
                    int used;
                    if (parts.Length != 3 || !cycles.TryGetValue(parts[0], out cycle) ||
                        cycle.Seen.Count != 0 || !Int32.TryParse(parts[1], out used) ||
                        used < 0 || used >= cycle.Cards.Length) continue;
                    string[] seen = parts[2].Split(',');
                    if (seen.Length < used || seen.Length > Math.Max(used, Window(cycle)) ||
                        new HashSet<string>(seen).Count != seen.Length ||
                        !Array.TrueForAll(seen, key => Array.IndexOf(cycle.Cards, key) >= 0)) continue;
                    cycle.Used = used;
                    cycle.Seen.AddRange(seen);
                }
            }
            catch (Exception ex) { Diag.Log("ReadingHistory.Load", ex); }
        }

        private static int Window(Cycle cycle) { return Math.Min(10, cycle.Cards.Length / 2); }

        internal int Draw(string kind)
        {
            Cycle cycle = cycles[kind];
            var available = new List<int>();
            for (int i = 0; i < cycle.Cards.Length; i++)
                if (!cycle.Seen.Contains(cycle.Cards[i])) available.Add(i);
            int next = available[random.Next(available.Count)];
            cycle.Seen.Add(cycle.Cards[next]);
            cycle.Used = (cycle.Used + 1) % cycle.Cards.Length;
            // Keep every draw in this cycle plus the latest ten across the boundary.
            // Dropping one old card per draw avoids permanently splitting the bank in half.
            int keep = Math.Max(cycle.Used, Window(cycle));
            if (cycle.Seen.Count > keep) cycle.Seen.RemoveRange(0, cycle.Seen.Count - keep);
            if (path != null) Save();
            return next;
        }

        private void Save()
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var lines = new List<string>();
                foreach (var pair in cycles)
                {
                    Cycle cycle = pair.Value;
                    if (cycle.Seen.Count != 0)
                        lines.Add(pair.Key + "|" + cycle.Used + "|" + String.Join(",", cycle.Seen.ToArray()));
                }
                File.WriteAllLines(temp, lines.ToArray(), Encoding.UTF8);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            catch (Exception ex)
            {
                Diag.Log("ReadingHistory.Save", ex);
                try { File.Delete(temp); }
                catch (Exception cleanup) { Diag.Log("ReadingHistory.Cleanup", cleanup); }
            }
        }
    }
}
