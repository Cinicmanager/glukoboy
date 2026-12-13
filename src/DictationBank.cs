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
        // IDs 01-20 are archived in drafts. Active three-syllable words use IDs 21-60.
        internal static readonly ReadOnlyCollection<DictationCard> All = Array.AsReadOnly(new DictationCard[] {
            new DictationCard(21, "сапоги", "са", "по", "ги"),
            new DictationCard(22, "собака", "со", "ба", "ка"),
            new DictationCard(23, "корова", "ко", "ро", "ва"),
            new DictationCard(24, "ворона", "во", "ро", "на"),
            new DictationCard(25, "сорока", "со", "ро", "ка"),
            new DictationCard(26, "малина", "ма", "ли", "на"),
            new DictationCard(27, "бананы", "ба", "на", "ны"),
            new DictationCard(28, "лимоны", "ли", "мо", "ны"),
            new DictationCard(29, "молоко", "мо", "ло", "ко"),
            new DictationCard(30, "кубики", "ку", "би", "ки"),
            new DictationCard(31, "лопата", "ло", "па", "та"),
            new DictationCard(32, "панама", "па", "на", "ма"),
            new DictationCard(33, "ракета", "ра", "ке", "та"),
            new DictationCard(34, "монета", "мо", "не", "та"),
            new DictationCard(35, "бумага", "бу", "ма", "га"),
            new DictationCard(36, "вагоны", "ва", "го", "ны"),
            new DictationCard(37, "ворота", "во", "ро", "та"),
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
            new DictationCard(52, "болото", "бо", "ло", "то"),
            new DictationCard(53, "посуда", "по", "су", "да"),
            new DictationCard(54, "кабина", "ка", "би", "на"),
            new DictationCard(55, "заборы", "за", "бо", "ры"),
            new DictationCard(56, "золото", "зо", "ло", "то"),
            new DictationCard(57, "пилоты", "пи", "ло", "ты"),
            new DictationCard(58, "дорога", "до", "ро", "га"),
            new DictationCard(59, "газета", "га", "зе", "та"),
            new DictationCard(60, "кулаки", "ку", "ла", "ки")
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
        private string previous = "";
        internal DictationDeck(Random random)
        {
            if (random == null) throw new ArgumentNullException("random");
            this.random = random;
        }
        internal void BeginAttack() { attackIds.Clear(); }
        internal DictationCard Next()
        {
            if (remaining.Count == 0)
            {
                remaining.AddRange(DictationBank.All);
                for (int i = remaining.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    DictationCard saved = remaining[i]; remaining[i] = remaining[j]; remaining[j] = saved;
                }
            }
            // At a cycle boundary, postpone the previous word and any word
            // already used in this attack without discarding it from the new cycle.
            int index = remaining.FindIndex(delegate(DictationCard item) {
                return item.Id != previous && !attackIds.Contains(item.Id);
            });
            if (index < 0) throw new InvalidOperationException("Все доступные диктанты уже были в этой атаке.");
            DictationCard card = remaining[index];
            remaining.RemoveAt(index);
            attackIds.Add(card.Id);
            previous = card.Id;
            return card;
        }
    }
}
