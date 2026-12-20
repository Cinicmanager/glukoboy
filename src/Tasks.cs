using System;
using System.Collections.Generic;

namespace Bubliklyuk
{
    internal sealed class Exercise
    {
        internal readonly string Kind, Instruction, Text, Answer, Question, Key, Picture, DictationResource;
        internal readonly bool Numeric;
        internal readonly ChoiceQuestion Choice;
        internal bool LongText { get { return Question.Length > 0; } }

        internal Exercise(string kind, string instruction, string text, string answer, bool numeric,
            string question, string picture = null, ChoiceQuestion choice = null, string dictationResource = null)
        {
            Kind = kind; Instruction = instruction; Text = text; Answer = answer;
            Question = question ?? ""; Numeric = numeric;
            Picture = String.IsNullOrEmpty(picture) ? null : picture;
            Choice = choice;
            DictationResource = dictationResource;
            Key = kind + "|" + (dictationResource ?? text) + "|" + Question;
        }

        internal bool Matches(string input)
        {
            return Kind == "dictation" ? DictationBank.Matches(Answer, input) :
                AnswerRules.Matches(Answer, Numeric, input);
        }
        internal static string Normalize(string text)
        {
            return AnswerRules.Normalize(text);
        }
    }

    internal sealed class TaskGenerator
    {
        private readonly Random random;
        private readonly ChoiceDeck choices;
        private readonly DictationDeck dictations;
        private readonly int mathMax;
        private readonly Queue<string> mix = new Queue<string>();
        private readonly Queue<string> recent = new Queue<string>();
        private Queue<GradedCard> syllables = new Queue<GradedCard>();
        private string previous = "";
        private int russianIndex;

        internal TaskGenerator(Settings settings)
            : this(settings, new Random(), Settings.FilePath("dictation-history.txt")) { }
        // Kept for callers that still inspect the archived reading bank. The active
        // difficulty and exercises do not depend on a bank or old Grade/Level values.
        internal TaskGenerator(Settings settings, ReadingBank bank) : this(settings, new Random()) { }
        internal TaskGenerator(Settings settings, Random random) : this(settings, random, null) { }
        private TaskGenerator(Settings settings, Random random, string historyPath)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            if (random == null) throw new ArgumentNullException("random");
            this.random = random;
            choices = new ChoiceDeck(random);
            dictations = new DictationDeck(random, historyPath);
            mathMax = Math.Max(3, Math.Min(10, settings.MathMax));
        }
        internal void BeginAttack(int count)
        {
            if (count < 8 || count > 12) throw new ArgumentOutOfRangeException("count");
            string[] subjects = { "dictation", "russian", "math" };
            int[] left = { 2, (count - 1) / 2, (count - 2) / 2 };
            string last = previous;
            mix.Clear();
            for (int slots = count; slots > 0; slots--)
            {
                // A majority must go next to leave enough separators for it.
                // Otherwise any available subject except the last one is safe.
                int pick = -1, options = 0;
                for (int i = 0; i < left.Length; i++)
                {
                    if (left[i] == 0 || subjects[i] == last) continue;
                    if (left[i] * 2 > slots) { pick = i; break; }
                    if (random.Next(++options) == 0) pick = i;
                }
                left[pick]--;
                last = subjects[pick];
                mix.Enqueue(last);
            }
            dictations.BeginAttack();
        }
        internal Exercise Next()
        {
            if (mix.Count == 0) BeginAttack(8);
            string subject = mix.Dequeue();
            previous = subject;
            if (subject == "dictation") return dictations.Next().ToExercise();
            if (subject == "russian" && russianIndex++ % 2 != 0) return NextChoice(null);
            GradedCard card;
            if (subject == "russian") card = NextSyllables();
            else
            {
                card = null;
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    card = GradedContent.Math(1, 2, mathMax, random);
                    if (!recent.Contains(card.Key)) break;
                }
            }
            recent.Enqueue(card.Key);
            while (recent.Count > 12) recent.Dequeue();
            string kind = card.Type == "syll" ? "syllables" : card.Type;
            return new Exercise(kind, card.Instruction, card.Text, card.Answers, card.Numeric, card.Question, card.Picture);
        }
        private GradedCard NextSyllables()
        {
            if (syllables.Count == 0)
            {
                List<GradedCard> cards = GradedContent.Russian(1, 2, "syll");
                for (int i = cards.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    GradedCard saved = cards[i]; cards[i] = cards[j]; cards[j] = saved;
                }
                List<GradedCard> ordered = cards.FindAll(
                    delegate(GradedCard item) { return !recent.Contains(item.Key); });
                ordered.AddRange(cards.FindAll(delegate(GradedCard item) { return recent.Contains(item.Key); }));
                syllables = new Queue<GradedCard>(ordered);
            }
            return syllables.Dequeue();
        }
        internal Exercise NextChoice(string kind)
        {
            ChoiceQuestion card = choices.Next(kind);
            return new Exercise("choice", "Выбери ответ", card.Prompt, card.Correct, false, "", null, card);
        }
    }
}
