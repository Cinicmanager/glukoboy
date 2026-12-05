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
        internal const string IntroResource = "dictation-intro.wav";
        internal const int MaxAnswerLength = 64;
        // Keep the original twenty whole-word recordings; new six-letter words
        // are spoken as three separate open syllables with 300 ms between them.
        internal static readonly ReadOnlyCollection<DictationCard> All = Array.AsReadOnly(new DictationCard[] {
            new DictationCard(1, "лапа"),
            new DictationCard(2, "жаба"),
            new DictationCard(3, "шуба"),
            new DictationCard(4, "вата"),
            new DictationCard(5, "репа"),
            new DictationCard(6, "пена"),
            new DictationCard(7, "сито"),
            new DictationCard(8, "сено"),
            new DictationCard(9, "море"),
            new DictationCard(10, "поле"),
            new DictationCard(11, "бусы"),
            new DictationCard(12, "ноты"),
            new DictationCard(13, "лужа"),
            new DictationCard(14, "лыжи"),
            new DictationCard(15, "коса"),
            new DictationCard(16, "кора"),
            new DictationCard(17, "гора"),
            new DictationCard(18, "нора"),
            new DictationCard(19, "пила"),
            new DictationCard(20, "дуга"),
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
            new DictationCard(40, "погода", "по", "го", "да")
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
