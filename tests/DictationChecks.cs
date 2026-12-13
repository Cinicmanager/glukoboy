using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Bubliklyuk
{
    internal static class DictationChecks
    {
        private static readonly string[] Expected = {
            "сапоги", "собака", "корова", "ворона", "сорока",
            "малина", "бананы", "лимоны", "молоко", "кубики",
            "лопата", "панама", "ракета", "монета", "бумага",
            "вагоны", "ворота", "колено", "полено", "погода",
            "солома", "лопухи", "машина", "рыбаки", "петухи",
            "синица", "пироги", "пижама", "радуга", "голова",
            "волосы", "болото", "посуда", "кабина", "заборы",
            "золото", "пилоты", "дорога", "газета", "кулаки"
        };
        // SHA-256 values from tools/audio/dictation-manifest.json. These also
        // detect swapped recordings even when their duration and pauses look valid.
        private static readonly string[] AudioHashes = {
            "a06fdd1d3f28bfe168e241711f4eb2fa731991d45d23c8232e8b02601116bb00",
            "baf6107884f9ca51a73d313770d428de6d78a7cfe478a1344663d91b4556daf3",
            "2a2cc635754586034061f2778bb4922d6f25c804e4710562af1d83f564ad7baf",
            "e6cfddccb14f15467ccf1ff23e0a47338421465138f1e452b0595f9fad00a705",
            "32935d2a9026034191700e1be1769147112b7788ef5c82597f1a42f5a6a317e0",
            "299e1d27ef5aa357544a75c542b99c70b561f66e80d8f734e892c33ace8f07ba",
            "639f72b61476fadae936929226dc39f7536258cc325dc040e044f0860bba4930",
            "75d8e1b25d6614633d113d2f9c47f22d8514d60b8fb244ed5642cb16a01a48f7",
            "e6aad53182eda1ea4f9ba1dddc47167fafbd3f491daaf6f14e03ec2149b8b7c6",
            "1fb2318f5c2d0087e06f0ec7f9cf4002e9d3f8ef016804e51c33860c3d18cad2",
            "f43239bc7a77da107e88079e53ca804dde4fe27c93dc56303a47da9740f66dd5",
            "0e16a6eb587b9d467af1be71b92f45abf4028ae350a7a53d80de8b95e8441026",
            "713f76fc96632b0833187fa23bfdb15e9776a4c88e2e44e697de322252b2bcd7",
            "afe28ad9026d1c015a2bf956194b63d12b5bd1b21edd57fb9b4decaf63b704df",
            "55f2353ec90611720e213c72ed3a84957ac2c6f4924874a234b81204472fbb0b",
            "34c1e951f71a09162005380efa714c6c18f1adc88f412dc33f77d7f0e15cbb37",
            "8e24650cdfbfae25e01dccfd96a854f79a06fba34a5841004ee19f17e1ca4885",
            "554ae5db489d50e7c70fbc597d9ab05a0f58b576cbbb051382e6ab795e761fa9",
            "89445ef50a598d3eed2d5ed3137addb5c53c1b9659d3a8d2886e655d57c774ca",
            "e57bafb81791ff5c0a1469b7b962ca274771e49280aba7f87a2a886f20389624",
            "0b25c1a7185943103954e4ae11f664f4e8ecfb3c928e7994ee94b55e3231f009",
            "5bcfba93da81230aefe54134a8d5647789e56368906ea5f34bf496da4547cb89",
            "1b671e1f769c8e75a38c19c54a0ce9237647ce30ce3530203089f9c5de9b03f9",
            "87f89a9e2f449436dba8b8ae4cdaade4ce6afa877cfb2e1d01deb3a59629b8b5",
            "9937929d69b3465aef4f1630a4645b531c381bce340b3515e24fe75f298ec358",
            "1f80797356e2965dd5eb397e8ed34121c23d4291798290a89c36d9536d053671",
            "08dff91c0506202d0cd2dbee47ab7fe06887305a30d3568ebb598706a88cb5cd",
            "3455d10b9a68f587b3671505727d50d34e45c8bb3f6efbc2d19e0a9baf39914f",
            "607abce33e280cc8f1387617f87dda525eaa59097e2907bcdc0876fbbd61fac9",
            "bfa1c74b098f4103eb283ea55b8cc3db89407cc4b55f61f65e4b308a2e77c27e",
            "a9d1e5893c0e7006f2f7bc5b687ddb6b2ef7cc17fb88f714223b6a0b409f2ac0",
            "c8d6c9f486cfc4229ef9f99bd92f122e1e3d6cb069b50740b4b36231e0578ca1",
            "b8856058fa12fd11d4cb38d82d871d193d70da2aee5f583524086fc0f0a47a6f",
            "a3a5da9a56d65307ffc8ea2c11593f7d21fcb96df5b4ec616c1edfb170988d49",
            "cbd64ea0063f70ded6027c7f40f1937f77e3a3385a856893761418f441be3954",
            "7554837df59ac6f4499a39212dc465b22c0e08414377af1ebe170e68b79c29b8",
            "2cfe05cdb7747d1b1316727e6877d4cdd6b807a0ac6c7b462eb459ac404aae05",
            "b06ada3851faa132d1cf57e136407e98e1b6467a457cf2bc1dc0b0bf462be3f9",
            "e00c81f13a6a056d043dfc9b720dcf809e96438069564d9d846ae3858cb5a62e",
            "201365f35fe1c9a23a737fdef915f3259f2bd69f019de65f80acc1e8d0bceab4"
        };

        internal static void Run(Action<bool, string> check)
        {
            ContentAndAnswers(check);
            Audio(check);
            DeckCycles(check);
            CurrentMix(check);
        }

        private static void ContentAndAnswers(Action<bool, string> check)
        {
            check(Expected.Length == 40 && DictationBank.All.Count == Expected.Length, "Forty three-syllable dictations remain active");
            HashSet<string> texts = new HashSet<string>(), keys = new HashSet<string>();
            for (int i = 0; i < Expected.Length; i++)
            {
                DictationCard card = DictationBank.All[i];
                string id = (i + 21).ToString("00", CultureInfo.InvariantCulture);
                check(card.Id == id && card.Text == Expected[i] && texts.Add(card.Text), "Manifest text and ID " + id);
                check(card.Resource == "dictation-" + id + ".wav", "Matching recording name " + id);
                check(Regex.IsMatch(card.Text, @"^[а-яё]{6}$"),
                    "Only six-letter active words");
                check(Regex.Matches(card.Text, "[аеёиоуыэюя]").Count == 3,
                    "Three vowel nuclei per active dictation");
                check(card.SpokenSyllables.Count == 3, "Every active word uses separate spoken syllables");
                for (int syllable = 0; syllable < card.SpokenSyllables.Count; syllable++)
                    check(card.SpokenSyllables[syllable] == card.Text.Substring(syllable * 2, 2) &&
                        Regex.IsMatch(card.SpokenSyllables[syllable], @"^[бвгджзйклмнпрстфхцчшщ][аеёиоуыэюя]$"),
                        "Three easy open syllables exactly spell the word");
                Exercise exercise = card.ToExercise();
                check(exercise.Kind == "dictation" && !exercise.Numeric && exercise.Choice == null &&
                    exercise.DictationResource == card.Resource && keys.Add(exercise.Key), "Distinct typed dictation exercise");
                check(exercise.Text.IndexOf(card.Text, StringComparison.OrdinalIgnoreCase) < 0 &&
                    exercise.Instruction.IndexOf(card.Text, StringComparison.OrdinalIgnoreCase) < 0 &&
                    exercise.Question.Length == 0 && exercise.Picture == null, "No visible answer or answer picture");
                check(exercise.Matches(card.Text) && exercise.Matches(card.Text.ToLowerInvariant()) &&
                    exercise.Matches("  " + card.Text.ToUpperInvariant() + " .  "),
                    "Case, spaces and optional final period accepted");
                foreach (string wrong in new string[] { "", card.Text.Substring(0, 2), card.Text.Substring(2),
                    card.Text + " суп", card.Text + "..", card.Text + "!", card.Text.Insert(2, " "),
                    card.Text + card.Text, card.Text.Substring(0, card.Text.Length - 1),
                    Expected[(i + 1) % Expected.Length] })
                    check(!exercise.Matches(wrong), "Incomplete, changed or punctuated word rejected");
                check(exercise.Matches(card.Text), "Errors do not change the expected dictation");
            }
            check(DictationBank.Matches("ёлка", " ЕЛКА. "), "Dictation keeps existing е/ё equivalence");
            check(!DictationBank.Matches(Expected[0], null) &&
                !DictationBank.Matches(Expected[0], new string(' ', DictationBank.MaxAnswerLength) + Expected[0]),
                "Empty and excessive dictation input rejected");
            check(AnswerRules.Matches("ёж", false, " ЕЖ ") && !AnswerRules.Matches("ёж", false, "ёж."),
                "Ordinary text answer rules remain unchanged");
            check(AnswerRules.Matches("6", true, "06") && !AnswerRules.Matches("6", true, "6.") &&
                !AnswerRules.Matches("6", true, "-6"), "Numeric answer rules remain unchanged");
        }

        private static byte[] Resource(string name, Action<bool, string> check)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                check(stream != null, "Embedded audio exists: " + name);
                using (MemoryStream bytes = new MemoryStream()) { stream.CopyTo(bytes); return bytes.ToArray(); }
            }
        }
        private static short[] PcmSamples(byte[] wav, Action<bool, string> check)
        {
            check(wav.Length >= 44 && Encoding.ASCII.GetString(wav, 0, 4) == "RIFF" &&
                Encoding.ASCII.GetString(wav, 8, 4) == "WAVE", "Valid WAV container");
            check(BitConverter.ToInt32(wav, 4) + 8 == wav.Length, "WAV length is intact");
            bool format = false;
            short[] samples = null;
            for (int offset = 12; offset + 8 <= wav.Length; )
            {
                string chunk = Encoding.ASCII.GetString(wav, offset, 4);
                int length = BitConverter.ToInt32(wav, offset + 4), data = offset + 8;
                check(length >= 0 && length <= wav.Length - data, "WAV chunk within resource");
                if (chunk == "fmt ")
                {
                    check(length >= 16 && BitConverter.ToInt16(wav, data) == 1 &&
                        BitConverter.ToInt16(wav, data + 2) == 1 && BitConverter.ToInt32(wav, data + 4) == 22050 &&
                        BitConverter.ToInt32(wav, data + 8) == 44100 && BitConverter.ToInt16(wav, data + 12) == 2 &&
                        BitConverter.ToInt16(wav, data + 14) == 16, "Uncompressed mono 22050 Hz 16-bit audio");
                    format = true;
                }
                if (chunk == "data")
                {
                    check(length > 0 && length % 2 == 0, "Nonempty complete audio samples");
                    samples = new short[length / 2];
                    Buffer.BlockCopy(wav, data, samples, 0, length);
                }
                offset = data + length + length % 2;
            }
            check(format && samples != null, "WAV has format and samples");
            return samples;
        }
        private static void Audio(Action<bool, string> check)
        {
            string[] resourceNames = Assembly.GetExecutingAssembly().GetManifestResourceNames();
            for (int retired = 1; retired <= 20; retired++)
                check(Array.IndexOf(resourceNames, "dictation-" + retired.ToString("00", CultureInfo.InvariantCulture) + ".wav") < 0,
                    "Retired two-syllable recordings are not embedded in the game");
            check(Array.IndexOf(resourceNames, "dictation-intro.wav") < 0, "Retired introduction is absent");
            check(DictationBank.IntroResources.Count == 5, "Five introduction variants");
            HashSet<string> introductions = new HashSet<string>();
            foreach (string name in DictationBank.IntroResources)
            {
                byte[] introWav = Resource(name, check);
                short[] intro = PcmSamples(introWav, check);
                check(Array.Exists(intro, delegate(short value) { return value != 0; }),
                    "Introduction contains non-silent audio: " + name);
                using (SHA256 sha = SHA256.Create())
                {
                    string hash = BitConverter.ToString(sha.ComputeHash(introWav)).Replace("-", "").ToLowerInvariant();
                    check(hash != "fead5d659e35d24c69cddb89aed239074693b0e396c8f0ea33621a2138e0b34c" &&
                        introductions.Add(hash), "Distinct new introduction: " + name);
                }
            }
            check(AudioHashes.Length == Expected.Length, "One audio hash per word");
            for (int i = 0; i < Expected.Length; i++)
            {
                byte[] wav = Resource(DictationBank.All[i].Resource, check);
                using (SHA256 sha = SHA256.Create())
                    check(BitConverter.ToString(sha.ComputeHash(wav)).Replace("-", "").ToLowerInvariant() == AudioHashes[i],
                        "Audio exactly matches the three-syllable manifest: " + DictationBank.All[i].Id);
                short[] samples = PcmSamples(wav, check);
                check(samples.Length > 110250, "Each loop contains speech plus its repeat pause");
                List<int> silence = new List<int>();
                int run = 0;
                for (int sample = 0; sample <= samples.Length; sample++)
                {
                    if (sample < samples.Length && samples[sample] == 0) run++;
                    else { if (run >= 6615) silence.Add(run); run = 0; }
                }
                check(silence.Count == 3 && silence[0] == 6615 && silence[1] == 6615 && silence[2] == 110250,
                    "All active loops have exact 300/300/5000 ms pauses");
                check(samples[0] != 0 && samples[samples.Length - 110250 - 1] != 0 && samples[samples.Length - 1] == 0,
                    "Loop starts with speech and ends with precisely five seconds of silence");
            }
        }

        private static void DeckCycles(Action<bool, string> check)
        {
            // Offset the attack boundaries so a pair straddles each deck refill.
            for (int seed = 0; seed < 20; seed++)
            {
                DictationDeck deck = new DictationDeck(new Random(seed));
                HashSet<string> cycle = new HashSet<string>(), attack = new HashSet<string>();
                string previous = "";
                for (int draw = 0; draw < Expected.Length * 20; draw++)
                {
                    if (draw % Expected.Length == 0) cycle.Clear();
                    if (draw == 0 || draw % 2 == 1) { deck.BeginAttack(); attack.Clear(); }
                    DictationCard card = deck.Next();
                    check(cycle.Add(card.Id), "No repeat before all dictations are used");
                    check(attack.Add(card.Id) && previous != card.Id, "Distinct pair even across a cycle boundary");
                    previous = card.Id;
                    if ((draw + 1) % Expected.Length == 0) check(cycle.Count == Expected.Length, "Every cycle covers the complete bank");
                }
            }
        }

        private static void CurrentMix(Action<bool, string> check)
        {
            Regex arithmetic = new Regex(@"^(\d+|□) ([+−]) (\d+|□)(?: \+ (\d+))? = (\d+|□)$");
            for (int grade = 1; grade <= 3; grade++) for (int level = 1; level <= 3; level++)
            {
                TaskGenerator generator = new TaskGenerator(new Settings { Grade = grade, Level = level }, new Random(100 * grade + level));
                string previous = "";
                HashSet<string> cycle = new HashSet<string>();
                for (int attack = 0; attack < 60; attack++)
                {
                    int count = 4 + attack % 3, dictations = 0, math = 0, syllables = 0, choices = 0;
                    generator.BeginAttack(count);
                    HashSet<string> ids = new HashSet<string>();
                    for (int task = 0; task < count; task++)
                    {
                        Exercise exercise = generator.Next();
                        string subject = exercise.Kind == "syllables" || exercise.Kind == "choice" ? "russian" : exercise.Kind;
                        check(subject != previous, "Subjects alternate within and across complete attacks");
                        previous = subject;
                        check(exercise.Matches(exercise.Answer), "Every generated answer is accepted");
                        switch (exercise.Kind)
                        {
                            case "dictation":
                                dictations++;
                                if (cycle.Count == Expected.Length) cycle.Clear();
                                check(ids.Add(exercise.DictationResource) && cycle.Add(exercise.DictationResource), "Actual attacks use a full distinct dictation deck");
                                break;
                            case "syllables":
                                syllables++;
                                string[] syllableLines = exercise.Text.Split('\n');
                                string[] answerWords = exercise.Answer.Split(' ');
                                check(syllableLines.Length == 2 && answerWords.Length == 2 &&
                                    syllableLines[0].Split('+').Length == 3 && syllableLines[1].Split('+').Length == 2 &&
                                    syllableLines[0].Replace("+", "").Replace(" ", "") == answerWords[0] &&
                                    syllableLines[1].Replace("+", "").Replace(" ", "") == answerWords[1],
                                    "Current syllable task spells two words with three plus two syllables");
                                break;
                            case "choice": choices++; check(exercise.Choice != null, "Current multiple-choice task"); break;
                            case "math":
                                math++;
                                int answer = Int32.Parse(exercise.Answer, CultureInfo.InvariantCulture);
                                Match formula = arithmetic.Match(exercise.Text);
                                bool newAddition = exercise.Question.Length == 0 && exercise.Instruction == "Реши пример" &&
                                    formula.Success && formula.Groups[2].Value == "+" && !formula.Groups[4].Success &&
                                    formula.Groups[1].Value != "□" && formula.Groups[3].Value != "□" && formula.Groups[5].Value == "□";
                                check(newAddition ? answer >= 6 && answer <= 15 : answer >= 0 && answer <= 10,
                                    "Only new ordinary two-addend sums reach fifteen; other forms keep the original range");
                                if (exercise.Question.Length == 0)
                                {
                                    check(formula.Success, "Only current addition, subtraction and missing-number forms");
                                    if (exercise.Instruction == "Реши пример" && formula.Groups[2].Value == "+")
                                    {
                                        int left = Int32.Parse(formula.Groups[1].Value), right = Int32.Parse(formula.Groups[3].Value);
                                        if (newAddition)
                                            check(left >= 5 && left <= 14 && right >= 1 && right <= 9 && left + right == answer,
                                                "New ordinary sums use the intended operands and exact answer");
                                        else
                                        {
                                            int third = Int32.Parse(formula.Groups[4].Value);
                                            check(left >= 1 && left <= 3 && right >= 1 && right <= 3 && third >= 1 && third <= 3 &&
                                                left + right + third == answer, "Original addition keeps three small positive addends");
                                        }
                                    }
                                }
                                break;
                            default: check(false, "Inactive exercise reached current runtime: " + exercise.Kind); break;
                        }
                    }
                    check(dictations == 2 && math == (count == 6 ? 2 : 1) && syllables + choices == (count == 4 ? 1 : 2),
                        "Exact four/five/six task mix");
                    if (count >= 5) check(syllables == 1 && choices == 1, "Five/six tasks include both Russian formats");
                }
            }
            foreach (int count in new int[] { 0, 3, 7 })
            {
                bool rejected = false;
                try { new TaskGenerator(new Settings()).BeginAttack(count); }
                catch (ArgumentOutOfRangeException) { rejected = true; }
                check(rejected, "Only four to six tasks are accepted");
            }
        }
    }
}
