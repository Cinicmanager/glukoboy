using System;
using System.Collections.Generic;
using System.IO;

namespace Bubliklyuk
{
    internal static class DictationHistoryChecks
    {
        internal static void Run(Action<bool, string> check)
        {
            string path = Settings.FilePath("dictation-test-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                int size = DictationBank.All.Count;
                HashSet<string> previousTail = new HashSet<string>();
                for (int cycle = 0; cycle < 3; cycle++)
                {
                    HashSet<string> all = new HashSet<string>(), tail = new HashSet<string>();
                    for (int i = 0; i < size; i++)
                    {
                        // Simulate process replacement after every single draw.
                        DictationDeck deck = new DictationDeck(new Random(117 + i), path);
                        deck.BeginAttack();
                        string id = deck.Next().Id;
                        check(all.Add(id), "No repeats across restarts in a cycle");
                        if (i < 10) check(!previousTail.Contains(id), "Previous ten excluded from first ten");
                        if (i >= size - 10) tail.Add(id);
                    }
                    previousTail = tail;
                }
                check(File.Exists(path), "Persisted dictation deck");
                string[] damaged = File.ReadAllLines(path);
                damaged[2] = "99,99";
                File.WriteAllLines(path, damaged);
                FullCycle(path, check);
                File.WriteAllText(path, "incomplete");
                FullCycle(path, check);
                FullCycle(Path.Combine(path, "not-a-directory"), check);
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        private static void FullCycle(string path, Action<bool, string> check)
        {
            DictationDeck deck = new DictationDeck(new Random(37), path);
            HashSet<string> ids = new HashSet<string>();
            for (int i = 0; i < DictationBank.All.Count; i++)
            {
                if (i % 2 == 0) deck.BeginAttack();
                check(ids.Add(deck.Next().Id), "Corrupt or unwritable history allows full cycle");
            }
        }
    }
}
