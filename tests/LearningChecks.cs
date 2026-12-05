using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Bubliklyuk
{
    internal static class LearningChecks
    {
        internal static void Run(Action<bool, string> check, string sourceBank)
        {
            check(File.ReadAllText(sourceBank, Encoding.UTF8).Replace("\r\n", "\n").TrimEnd() ==
                DefaultReadingData.Text.Replace("\r\n", "\n").TrimEnd(), "Exported and embedded reading banks match");
            Answers(check);
            Syllables(check);
            Math(check);
            ChoiceContent(check);
        }

        private static GradedReadingBank Parse(string text)
        {
            return (GradedReadingBank)typeof(GradedReadingBank).GetMethod("Parse", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { text });
        }

        private static void Answers(Action<bool, string> check)
        {
            string[] expected = { "на розе", "в реке", "у дуба", "на сосне", "в пруду", "у дома", "на горке", "у сосны", "на лугу", "у стола",
                "у ромы", "у милы", "у коли", "у димы", "у пети", "у нины", "у веры", "у коли", "у оли", "у пети" };
            List<GradedCard> cards = Parse(DefaultReadingData.Text).Get(1, 2);
            check(cards.Count == 60, "Reading count stays 60");
            for (int i = 0; i < expected.Length; i++)
            {
                GradedCard card = cards[20 + i];
                Exercise exercise = new Exercise("reading", "Прочитай", card.Text, card.Answers, false, card.Question);
                foreach (string variant in card.Answers.Split('|'))
                    check(exercise.Matches(variant) && GradedReadingBank.Matches(card, variant), "Old and new answers accepted by both matchers");
                string natural = "  " + expected[i].ToUpperInvariant().Replace(" ", "  ") + " ";
                check(exercise.Matches(natural) && GradedReadingBank.Matches(card, natural), "Natural phrase accepted: " + expected[i]);
                string noun = expected[i].Substring(expected[i].IndexOf(' ') + 1);
                string wrong = expected[i].StartsWith("на ") ? "под " + noun : "на " + noun;
                check(!exercise.Matches(wrong) && !GradedReadingBank.Matches(card, wrong), "Wrong preposition rejected: " + wrong);
            }
            GradedCard rose = cards[20], skis = cards[37];
            foreach (string wrong in new string[] { "под розе", "в розе", "на роза", "на маке", "не роза", "розе 1" })
                check(!GradedReadingBank.Matches(rose, wrong), "Reject false rose answer");
            foreach (string wrong in new string[] { "на Коли", "у коля", "у Лизы" })
                check(!GradedReadingBank.Matches(skis, wrong), "Reject false owner answer");
            string explicitRow = "custom;1;2;where;Жук на листе.;Где жук?;листе|на листе\n";
            GradedReadingBank explicitBank = Parse(explicitRow);
            check(explicitBank.Warning == "" && explicitBank.Get(1,2).Count == 1, "Custom explicit phrase parses");
            foreach (string bad in new string[] { "кот|", "кот|3", "на розе!", "на 3", new string('а',17) })
                check(Parse("bad;1;2;who;Кот спит.;Кто спит?;" + bad).Get(1,2).Count == 0, "Invalid bank answer rejected");

            StringBuilder old = new StringBuilder("# bank=2\n");
            foreach (string line in ReadingCardCompatibility.PreviousSecondQuarter.Split('\n'))
            {
                string[] fields = line.Split(';');
                if (line.StartsWith("g1q2_") && (fields[3] == "where" || fields[3] == "whose"))
                    fields[6] = String.Join("|", Array.FindAll(fields[6].Split('|'), delegate(string s) { return s.IndexOf(' ') < 0; }));
                old.AppendLine(String.Join(";", fields));
            }
            old.AppendLine(explicitRow.TrimEnd());
            List<GradedCard> previousRelease = Parse(ReadingCardCompatibility.PreviousSecondQuarter).Get(1,2);
            check(previousRelease.Count == 60, "All 1.6.2 cards are upgraded");
            for (int i = 0; i < 60; i++)
                check(previousRelease[i].Text == cards[i].Text && previousRelease[i].Answers == cards[i].Answers,
                    "1.6.2 upgrades both text and answers in memory");
            // Same ID as a built-in card, but the custom question/body/answers differ.
            string custom = old.ToString().Replace("g1q2_21;1;2;where;Оса на розе. Жук на маке.;Где оса?;розе|роза;osa",
                "g1q2_21;1;2;where;Оса под розой. Жук на маке.;Где оса?;розой|под розой;osa");
            GradedReadingBank customBank = Parse(custom);
            GradedCard changed = customBank.Get(1,2).Find(delegate(GradedCard c) { return c.Question == "Где оса?"; });
            check(GradedReadingBank.Matches(changed,"под розой") && !GradedReadingBank.Matches(changed,"на розе"), "Custom card with original ID is preserved");
            string changedAnswers = old.ToString().Replace("Где оса?;розе|роза;osa", "Где оса?;роза;osa");
            changed = Parse(changedAnswers).Get(1,2).Find(delegate(GradedCard c) { return c.Question == "Где оса?"; });
            check(changed.Answers == "роза", "Custom answer list is preserved");

            string path = Settings.FilePath("tasks.txt");
            string previous = File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : DefaultReadingData.Text;
            try
            {
                File.WriteAllText(path, old.ToString(), new UTF8Encoding(false));
                GradedReadingBank loaded = GradedReadingBank.Load();
                check(loaded.Warning == "" && loaded.Get(1,2).Count == 61, "Legacy bank and custom card retained");
                for (int i=0; i<20; i++) check(GradedReadingBank.Matches(loaded.Get(1,2)[20+i], expected[i]), "Legacy phrase upgraded in memory");
                for (int i=0; i<60; i++) check(loaded.Get(1,2)[i].Text == cards[i].Text, "Old standard text has three phrases after upgrade");
                check(File.ReadAllText(path,Encoding.UTF8) == old.ToString(), "Bank=2 file is not rewritten during compatibility upgrade");
            }
            finally { File.WriteAllText(path, previous, new UTF8Encoding(false)); }
        }

        private static void Syllables(Action<bool, string> check)
        {
            List<GradedCard> cards = GradedContent.Russian(1,2,"syll");
            check(cards.Count == 30, "Thirty two-word syllable cards");
            HashSet<string> pairs = new HashSet<string>();
            foreach (GradedCard card in cards)
            {
                string[] words = card.Answers.Split(' '), lines = card.Text.Split('\n');
                check(card.Instruction == "Собери два слова" && !card.Numeric && card.Question == "", "Active instruction asks for two words");
                check(words.Length == 2 && lines.Length == 2 && pairs.Add(card.Answers), "Unique pair with one space and two display lines");
                check(card.Answers.Length <= 13 && card.Answers.Length <= AnswerRules.MaxLength, "Word pair fits the answer field");
                for (int i = 0; i < words.Length; i++)
                {
                    string[] parts = lines[i].Split('+');
                    check(words[i].Length > 0 && words[i].Length <= 6 && parts.Length == (i == 0 ? 3 : 2),
                        "First short word has three syllables, second has two");
                    StringBuilder joined = new StringBuilder();
                    foreach (string part in parts)
                    {
                        int vowels = 0;
                        foreach (char ch in part.Trim()) if ("аеёиоуыэюя".IndexOf(ch)>=0) vowels++;
                        check(vowels == 1, "Each syllable has one vowel"); joined.Append(part.Trim());
                    }
                    check(joined.ToString() == words[i], "Each display line reconstructs its word");
                }
                Exercise exercise = new Exercise("syllables", card.Instruction, card.Text, card.Answers, false, "");
                check(exercise.Matches(card.Answers) && exercise.Matches("  " + card.Answers.ToUpperInvariant().Replace(" ", "   ") + "  "),
                    "Two-word answer accepts case and extra spaces");
                check(!exercise.Matches(words[0]) && !exercise.Matches(words[1]) &&
                    !exercise.Matches(words[1] + " " + words[0]) && !exercise.Matches(words[0] + words[1]),
                    "Incomplete, reversed, and joined word pairs are rejected");
            }
            check(GradedContent.Russian(1,1,"syll").Find(delegate(GradedCard c) { return c.Answers == "мама"; }).Text == "ма + ма", "First quarter unchanged");
            check(GradedContent.Russian(1,3,"syll").Exists(delegate(GradedCard c) { return c.Answers == "барабан"; }), "Other levels retain longer words");
        }

        private static void Math(Action<bool, string> check)
        {
            int pair = 0, triple = 0, subtract = 0, missing = 0, story = 0;
            bool sumFifteen = false;
            HashSet<string> largerExamples = new HashSet<string>();
            Regex formula = new Regex(@"^(\d+|□) ([+−]) (\d+|□)(?: \+ (\d+))? = (\d+|□)$");
            for (int maximum=3; maximum<=10; maximum++)
            {
                int pairsForMaximum = 0;
                Random random = new Random(150 + maximum);
                for (int i=0; i<4000; i++)
                {
                    GradedCard card = GradedContent.Math(1,2,maximum,random);
                    int answer = Int32.Parse(card.Answers,CultureInfo.InvariantCulture);
                    check(answer >= 0 && answer <= 15, "Every Q2 answer is at most fifteen");
                    if (card.Question.Length > 0)
                    { story++; check(answer <= maximum, "Story answers stay within MathMax"); continue; }
                    Match match = formula.Match(card.Text);
                    check(match.Success, "Valid arithmetic form: " + card.Text);
                    int a = match.Groups[1].Value == "□" ? answer : Int32.Parse(match.Groups[1].Value);
                    int b = match.Groups[3].Value == "□" ? answer : Int32.Parse(match.Groups[3].Value);
                    int c = match.Groups[4].Success ? Int32.Parse(match.Groups[4].Value) : 0;
                    int result = match.Groups[5].Value == "□" ? answer : Int32.Parse(match.Groups[5].Value);
                    bool plus = match.Groups[2].Value == "+";
                    check((plus ? a+b+c : a-b) == result, "Arithmetic is correct");
                    if (card.Instruction == "Какое число пропущено?")
                    {
                        missing++;
                        check(!match.Groups[4].Success && b>=1 && b<=3 && a<=maximum && result<=maximum && answer<=maximum,
                            "Missing-number structure and MathMax unchanged");
                    }
                    else if (plus && !match.Groups[4].Success)
                    {
                        pair++; pairsForMaximum++; largerExamples.Add(card.Text);
                        check(a>=5 && a<=14 && b>=1 && b<=9 && result<=15 && match.Groups[5].Value == "□",
                            "Two positive addends reach fifteen with one addend at least five");
                        if (result == 15) sumFifteen = true;
                    }
                    else if (plus)
                    {
                        triple++;
                        check(a>=1 && a<=3 && b>=1 && b<=3 && c>=1 && c<=3 && result<=maximum,
                            "Three small positive addends stay within MathMax");
                    }
                    else
                    {
                        subtract++;
                        check(!match.Groups[4].Success && b>=1 && b<=3 && a>=b && a<=maximum && result<=maximum,
                            "Subtraction structure and MathMax unchanged");
                    }
                }
                check(pairsForMaximum > 100, "New addition is available with every existing MathMax setting");
            }
            check(pair>1000 && triple>1000 && subtract>1000 && missing>1000 && story>1000, "All five math formats exercised");
            check(pair >= (pair + triple) * 0.4 && pair <= (pair + triple) * 0.6, "About half of ordinary additions have two addends");
            check(sumFifteen && largerExamples.Contains("9 + 4 = □") && largerExamples.Contains("8 + 7 = □") &&
                largerExamples.Contains("10 + 5 = □") && largerExamples.Contains("12 + 2 = □"), "Requested larger additions and sums of fifteen appear");
            HashSet<string> questions = new HashSet<string>(), texts = new HashSet<string>();
            string[] oldSubjects = { "яблок", "книг", "детей", "уток", "звёзд", "вагон", "роз", "чашек", "кубик", "булок", "рыб", "гриб" };
            for (int kind=0; kind<GradedContent.SecondQuarterStoryCount; kind++)
                foreach (bool plus in new bool[] { false,true })
                    for (int step=1; step<=3; step++)
                        for (int a=plus?0:step; a<=(plus?10-step:10); a++)
                        {
                            GradedCard card = GradedContent.FirstGradeSecondQuarterStory(a,step,plus,kind);
                            check(card.Answers == (plus?a+step:a-step).ToString(CultureInfo.InvariantCulture), "Story arithmetic");
                            check(card.Text.Contains(a.ToString()) && card.Text.Contains(step.ToString()), "Story includes both quantities");
                            foreach (string oldSubject in oldSubjects)
                                check(!card.Question.Contains(oldSubject), "Every story topic is renewed: " + card.Question);
                            questions.Add(card.Question); texts.Add(card.Text);
                        }
            check(questions.Count == GradedContent.SecondQuarterStoryCount && texts.Count>=500, "Every story has its own setting and varied quantities");
        }

        private static void ChoiceContent(Action<bool, string> check)
        {
            // Independent category facts check that each explicit odd-one-out rule has
            // exactly one exception, regardless of how its four options are ordered.
            string food = "syr luk sup tort sok";
            string animals = "kot pes kit koza ryba slon lisa sova rak ezh osa utka zhuk";
            Dictionary<string, string> rules = new Dictionary<string, string> {
                { "Что лишнее среди еды и напитков?", food },
                { "Что лишнее среди животных?", animals },
                { "У троих есть крылья. Кто лишний?", "sova utka osa zhuk" },
                { "У троих по четыре ноги. Кто лишний?", "kot pes lisa koza slon ezh" },
                { "Кому вода не служит домом?", "kit ryba rak" },
                { "Что появилось в природе, а не сделано людьми?", "vaza pila shar miska kukla zont dom lodka tort" },
                { "Что само не растёт?", animals + " roza grib luk" },
                { "У троих есть шерсть. У кого её нет?", "kot pes lisa koza" },
                { "Что лишнее среди растений и грибов?", "roza luk grib" },
                { "Что лишнее среди еды, питья и посуды?", food + " miska vaza" },
                { "У троих есть лапы. У кого их нет?", "kot pes lisa ezh" }
            };
            HashSet<int> correctPositions = new HashSet<int>();
            Random random = new Random(753);
            int numberPatterns = 0, shapePatterns = 0, odd = 0;
            foreach (ChoiceQuestion card in ChoiceBank.All)
            {
                foreach (string option in card.Options)
                {
                    int number;
                    check(ChoiceArt.Label(option) != option ||
                        (Int32.TryParse(option, out number) && number >= 0 && number <= 10),
                        "Every choice is a supported picture, shape, or number within ten");
                }
                correctPositions.Add(new ChoiceRound(card, random, -1, 0).CorrectIndex);
                if (card.Kind == "odd")
                {
                    odd++;
                    check(rules.ContainsKey(card.Prompt), "Odd card has an explicit, checked category");
                    HashSet<string> matches = new HashSet<string>(rules[card.Prompt].Split(' '));
                    List<string> exceptions = new List<string>();
                    foreach (string option in card.Options) if (!matches.Contains(option)) exceptions.Add(option);
                    check(exceptions.Count == 1 && exceptions[0] == card.Correct, "Exactly one correct category exception: " + card.Id);
                }
                if (card.Kind != "pattern") continue;
                check(card.Sequence.Length >= 4 && card.Sequence.Length <= 6 &&
                    card.Sequence[card.Sequence.Length - 1] == "?", "Short pattern has one final gap");
                int first;
                if (Int32.TryParse(card.Sequence[0], out first))
                {
                    numberPatterns++;
                    int step = Int32.Parse(card.Sequence[1]) - first;
                    check(System.Math.Abs(step) == 1, "Number patterns count forward or back by one");
                    for (int i = 0; i < card.Sequence.Length - 1; i++)
                    {
                        int value = Int32.Parse(card.Sequence[i]);
                        check(value == first + i * step && value >= 0 && value <= 10, "Consecutive pattern stays within ten");
                    }
                    check(Int32.Parse(card.Correct) == first + (card.Sequence.Length - 1) * step, "Number pattern answer follows the same step");
                }
                else
                {
                    shapePatterns++;
                    int known = card.Sequence.Length - 1, period = 0;
                    for (int candidate = 1; candidate <= 3 && period == 0; candidate++)
                    {
                        bool repeats = true;
                        for (int i = candidate; i < known; i++)
                            if (card.Sequence[i] != card.Sequence[i % candidate]) repeats = false;
                        if (repeats) period = candidate;
                    }
                    check(period >= 2 && known >= period + 2, "Shape pattern demonstrates a short repeating block");
                    check(card.Correct == card.Sequence[known % period], "Shape answer continues the smallest repeating block");
                }
            }
            check(odd == 30 && numberPatterns == 7 && shapePatterns == 8, "All renewed category and sequence cards checked");
            check(correctPositions.Count == 4, "First-round answers use all four positions");
        }
    }
}
