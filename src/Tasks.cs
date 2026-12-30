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
            Key = kind + "|" + (choice == null ? (dictationResource ?? text) : choice.Id) + "|" + Question;
        }

        internal bool Matches(string input)
        {
            if (Kind == "safe") return input != null && input.Trim() == Answer;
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
        private readonly ReadingDeck reading;
        private readonly DictationDeck dictations;
        private readonly Queue<string> mix = new Queue<string>();
        private string previous = "";
        private int lastSpellingPosition = -1;
        private int safeIndex;

        internal TaskGenerator(Settings settings)
            : this(settings, new Random(), Settings.FilePath("dictation-history.txt"), Settings.FilePath("reading-history.txt")) { }
        // Kept for callers that still inspect the archived reading bank. The active
        // difficulty and exercises do not depend on a bank or old Grade/Level values.
        internal TaskGenerator(Settings settings, ReadingBank bank) : this(settings, new Random()) { }
        internal TaskGenerator(Settings settings, Random random) : this(settings, random, null, null) { }
        internal TaskGenerator(Settings settings, Random random, string historyPath, string readingPath)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            if (random == null) throw new ArgumentNullException("random");
            this.random = random;
            reading = new ReadingDeck(random, readingPath);
            dictations = new DictationDeck(random, historyPath);
        }
        internal void BeginAttack(int count, int safePosition = -1)
        {
            if (count < 8 || count > 12) throw new ArgumentOutOfRangeException("count");
            // Alternate keyboard and button exercises. Odd lengths need one
            // more keyboard slot; each half contains all its required skills.
            int buttons = count / 2;
            var choices = new List<string>(ReadingPractice.ChoiceKinds);
            Shuffle(choices);
            for (int i = 0; i < buttons - ReadingPractice.ChoiceKinds.Length; i++)
                choices.Add(choices[i]);
            var typed = new List<string> { "dictation", "dictation", "assemble", "spelling" };
            if (count - buttons >= 5) typed.Add(random.Next(2) == 0 ? "assemble" : "spelling");
            if (count - buttons == 6) typed.Add(typed[4] == "assemble" ? "spelling" : "assemble");
            // The vault occupies a keyboard slot. Prefer a duplicate skill.
            safeIndex = safePosition;
            bool safe = safeIndex >= 0;
            if (safe) typed.RemoveAt(typed.Count == 4 ? 3 : typed.Count - 1);
            Shuffle(typed);
            if (safe) typed.Insert(safeIndex % 3 == 0 ? 0 : 1, "safe");
            bool typedFirst = (safe && safeIndex % 3 == 0) || count % 2 == 1 || Array.IndexOf(ReadingPractice.ChoiceKinds, previous) >= 0 ||
                (previous.Length == 0 && random.Next(2) == 0);
            if (typedFirst && typed[0] == previous)
            {
                int other = typed.FindIndex(kind => kind != previous);
                typed[0] = typed[other];
                typed[other] = previous;
            }
            mix.Clear();
            for (int i = 0; i < count; i++)
                mix.Enqueue((i % 2 == 0) == typedFirst ? typed[i / 2] : choices[i / 2]);
            dictations.BeginAttack();
        }

        private void Shuffle(IList<string> values)
        {
            for (int i = values.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                string temp = values[i]; values[i] = values[j]; values[j] = temp;
            }
        }

        internal Exercise Next()
        {
            if (mix.Count == 0) BeginAttack(8);
            previous = mix.Dequeue();
            if (previous == "safe") return SafePuzzle.Create(random, safeIndex);
            if (previous == "dictation") return dictations.Next().ToExercise();
            if (previous == "assemble")
            {
                string[] syllables = reading.Assembly().Split(' ');
                string word = String.Concat(syllables);
                Shuffle(syllables);
                if (String.Concat(syllables) == word) Array.Reverse(syllables);
                return new Exercise("assemble", "Собери слово из слогов",
                    String.Join(" ", syllables), word, false, "");
            }
            if (previous == "spelling")
            {
                string[] words = reading.Spelling().Split(' ');
                string answer = words[0];
                Shuffle(words);
                int correct = Array.IndexOf(words, answer);
                if (correct == lastSpellingPosition)
                {
                    int other = (correct + 1 + random.Next(2)) % words.Length;
                    words[correct] = words[other]; words[other] = answer;
                    correct = other;
                }
                lastSpellingPosition = correct;
                return new Exercise("spelling", "Напечатай верное слово",
                    String.Join(" ", words), answer, false, "");
            }
            return NextChoice(previous);
        }

        // Replacing a failed card leaves the scheduled exercises untouched.
        internal Exercise NextChoice(string kind)
        {
            ChoiceQuestion card = reading.Choice(kind);
            return new Exercise("choice", "Выбери ответ", card.Prompt, card.Correct, false, "", null, card);
        }
    }
}
