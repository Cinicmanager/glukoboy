using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Bubliklyuk
{
    internal sealed class DictationCard
    {
        internal readonly string Id, Text, Resource;
        internal readonly ReadOnlyCollection<string> SpokenSyllables;
        internal DictationCard(int number, string text, params string[] spokenSyllables)
        {
            Id = number.ToString("00", CultureInfo.InvariantCulture);
            Text = text;
            Resource = "dictation-" + Id + ".wav";
            SpokenSyllables = Array.AsReadOnly((string[])spokenSyllables.Clone());
        }
        internal Exercise ToExercise()
        {
            return new Exercise("dictation", "Запиши слово", "Слушай и печатай", Text,
                false, "", null, null, Resource);
        }
    }

    internal static class DictationBank
    {
        internal static readonly ReadOnlyCollection<string> IntroResources = DictationIntros.Resources;
        internal const int MaxAnswerLength = 64;
        // Preserve stable IDs across releases, including gaps for retired words.
        internal static readonly ReadOnlyCollection<DictationCard> All = Array.AsReadOnly(new DictationCard[] {
            new DictationCard(22, "собака", "со", "ба", "ка"),
            new DictationCard(23, "корова", "ко", "ро", "ва"),
            new DictationCard(24, "ворона", "во", "ро", "на"),
            new DictationCard(25, "сорока", "со", "ро", "ка"),
            new DictationCard(26, "малина", "ма", "ли", "на"),
            new DictationCard(28, "лимоны", "ли", "мо", "ны"),
            new DictationCard(29, "молоко", "мо", "ло", "ко"),
            new DictationCard(30, "кубики", "ку", "би", "ки"),
            new DictationCard(31, "лопата", "ло", "па", "та"),
            new DictationCard(32, "панама", "па", "на", "ма"),
            new DictationCard(33, "ракета", "ра", "ке", "та"),
            new DictationCard(34, "монета", "мо", "не", "та"),
            new DictationCard(35, "бумага", "бу", "ма", "га"),
            new DictationCard(36, "вагоны", "ва", "го", "ны"),
            new DictationCard(38, "колено", "ко", "ле", "но"),
            new DictationCard(39, "полено", "по", "ле", "но"),
            new DictationCard(40, "погода", "по", "го", "да"),
            new DictationCard(41, "солома", "со", "ло", "ма"),
            new DictationCard(42, "лопухи", "ло", "пу", "хи"),
            new DictationCard(43, "машина", "ма", "ши", "на"),
            new DictationCard(44, "рыбаки", "ры", "ба", "ки"),
            new DictationCard(45, "петухи", "пе", "ту", "хи"),
            new DictationCard(46, "синица", "си", "ни", "ца"),
            new DictationCard(47, "пироги", "пи", "ро", "ги"),
            new DictationCard(48, "пижама", "пи", "жа", "ма"),
            new DictationCard(49, "радуга", "ра", "ду", "га"),
            new DictationCard(50, "голова", "го", "ло", "ва"),
            new DictationCard(51, "волосы", "во", "ло", "сы"),
            new DictationCard(53, "посуда", "по", "су", "да"),
            new DictationCard(54, "кабина", "ка", "би", "на"),
            new DictationCard(55, "заборы", "за", "бо", "ры"),
            new DictationCard(56, "золото", "зо", "ло", "то"),
            new DictationCard(57, "пилоты", "пи", "ло", "ты"),
            new DictationCard(58, "дорога", "до", "ро", "га"),
            new DictationCard(59, "газета", "га", "зе", "та"),
            new DictationCard(60, "кулаки", "ку", "ла", "ки"),
            new DictationCard(61, "калина", "ка", "ли", "на"),
            new DictationCard(62, "кабаны", "ка", "ба", "ны"),
            new DictationCard(63, "комары", "ко", "ма", "ры"),
            new DictationCard(64, "канава", "ка", "на", "ва"),
            new DictationCard(65, "лисица", "ли", "си", "ца"),
            new DictationCard(66, "палата", "па", "ла", "та"),
            new DictationCard(67, "пираты", "пи", "ра", "ты"),
            new DictationCard(68, "топоры", "то", "по", "ры"),
            new DictationCard(69, "батоны", "ба", "то", "ны"),
            new DictationCard(70, "караси", "ка", "ра", "си"),
            new DictationCard(71, "томаты", "то", "ма", "ты"),
            new DictationCard(72, "туманы", "ту", "ма", "ны"),
            new DictationCard(73, "носики", "но", "си", "ки"),
            new DictationCard(74, "пакеты", "па", "ке", "ты"),
            new DictationCard(75, "корона", "ко", "ро", "на"),
            new DictationCard(76, "билеты", "би", "ле", "ты"),
            new DictationCard(77, "букеты", "бу", "ке", "ты"),
            new DictationCard(78, "пожары", "по", "жа", "ры"),
            new DictationCard(79, "долина", "до", "ли", "на"),
            new DictationCard(80, "газоны", "га", "зо", "ны")
        });

        internal static bool Matches(string expected, string input)
        {
            if (input == null || input.Length > MaxAnswerLength) return false;
            string value = AnswerRules.Normalize(input);
            if (value.EndsWith(".", StringComparison.Ordinal))
                value = value.Substring(0, value.Length - 1).TrimEnd();
            return value.Length > 0 && value == AnswerRules.Normalize(expected);
        }
    }

    internal sealed class DictationDeck
    {
        private readonly Random random;
        private readonly List<DictationCard> remaining = new List<DictationCard>();
        private readonly HashSet<string> attackIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly Queue<string> recent = new Queue<string>();
        private readonly DictationHistory history;
        internal DictationDeck(Random random) : this(random, null) { }
        internal DictationDeck(Random random, string historyPath)
        {
            if (random == null) throw new ArgumentNullException("random");
            this.random = random;
            if (historyPath != null)
            {
                history = new DictationHistory(historyPath);
                history.Load(remaining, recent);
            }
        }
        internal void BeginAttack() { attackIds.Clear(); }
        private void Shuffle(int first)
        {
            for (int i = remaining.Count - 1; i > first; i--)
            {
                int j = random.Next(first, i + 1);
                DictationCard saved = remaining[i]; remaining[i] = remaining[j]; remaining[j] = saved;
            }
        }
        internal DictationCard Next()
        {
            if (remaining.Count == 0)
            {
                // Pick the first ten draws without the previous cycle's tail.
                // Shuffle the postponed cards back into the rest of the cycle.
                foreach (DictationCard item in DictationBank.All)
                    if (!recent.Contains(item.Id)) remaining.Add(item);
                Shuffle(0);
                if (recent.Count > 0)
                {
                    int head = Math.Min(DictationHistory.Window, remaining.Count);
                    foreach (DictationCard item in DictationBank.All)
                        if (recent.Contains(item.Id)) remaining.Add(item);
                    Shuffle(head);
                }
            }
            int index = remaining.FindIndex(item => !attackIds.Contains(item.Id));
            if (index < 0) throw new InvalidOperationException("Все доступные диктанты уже были в этой атаке.");
            DictationCard card = remaining[index];
            remaining.RemoveAt(index);
            attackIds.Add(card.Id);
            recent.Enqueue(card.Id);
            if (recent.Count > DictationHistory.Window) recent.Dequeue();
            if (history != null) history.Save(remaining, recent);
            return card;
        }
    }
}
