using System;
using System.Collections.Generic;
using System.IO;

namespace Bubliklyuk
{
    internal static class ReadingHistoryChecks
    {
        internal static void Run(Action<bool, string> check)
        {
            string path = Path.Combine(Path.GetTempPath(), "reading-history-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                Play(path, 40, true, check);
                check(File.Exists(path), "Reading progress survives generator replacement");
                File.WriteAllText(path, "incomplete");
                Play(path, 20, false, check);
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        private static void Play(string path, int attacks, bool replace, Action<bool, string> check)
        {
            var draws = new Dictionary<string, List<string>>();
            draws.Add("assemble", new List<string>());
            draws.Add("spelling", new List<string>());
            foreach (string kind in ReadingPractice.ChoiceKinds) draws.Add(kind, new List<string>());

            for (int attack = 0; attack < attacks; attack++)
            {
                // Simulate closing the game between attacks, including after failed cards.
                var generator = new TaskGenerator(new Settings(), new Random(900 + attack), null, path);
                generator.BeginAttack(8);
                for (int i = 0; i < 8; i++)
                {
                    Exercise card = generator.Next();
                    if (card.Kind == "dictation") continue;
                    if (card.Choice == null)
                    {
                        // Shuffling syllables or spellings does not make a new card.
                        draws[card.Kind].Add(card.Answer);
                        continue;
                    }
                    string kind = card.Choice.Kind;
                    draws[kind].Add(card.Choice.Id);
                    if (replace && attack % 2 == 1)
                    {
                        Exercise next = generator.NextChoice(kind);
                        check(next.Choice.Kind == kind, "Replacement keeps the reading skill");
                        draws[kind].Add(next.Choice.Id);
                    }
                }
            }
            foreach (var pair in draws)
            {
                string kind = pair.Key;
                List<string> cards = pair.Value;
                int size = kind == "assemble" ? ReadingPractice.Assemble.Length :
                    kind == "spelling" ? ReadingPractice.Spelling.Length :
                    ReadingPractice.Choices.FindAll(c => c.Kind == kind).Count;
                int extra = replace && Array.IndexOf(ReadingPractice.ChoiceKinds, kind) >= 0 ? attacks / 2 : 0;
                check(cards.Count == attacks + extra, "All scheduled and replacement draws counted for " + kind);
                var cycle = new HashSet<string>();
                for (int i = 0; i < cards.Count; i++)
                {
                    if (i % size == 0) cycle.Clear();
                    check(cycle.Add(cards[i]), "No repeat before exhausting " + kind + " at draw " + i);
                    int window = Math.Min(10, i);
                    check(!cards.GetRange(i - window, window).Contains(cards[i]),
                        "Last ten excluded across restarts and cycle boundaries for " + kind + " at draw " + i);
                }
            }
        }
    }
}
